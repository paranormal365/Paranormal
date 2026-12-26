using Ben.Data.Common.Enums;
using Ben.Data.Common.Mail;
using Ben.Data.Source.Context;
using Ben.Data.Source.Services;
using Ben.Data.WebApi.Services.Billing;
using Microsoft.EntityFrameworkCore;

namespace Ben.Data.WebApi.Services.Scheduling;

/// <summary>
/// Item 84's clock: the escalating warnings as a period end approaches, and the lapse when it
/// passes.
/// </summary>
/// <remarks>
/// <para><b>The three moments, per the design:</b> two weeks out, the people who handle the
/// group's money hear that billing is ending; one week out, the group is told it must warn its
/// clients that cases will need reassigning; when the date passes, the subscription lapses, the
/// group's open cases pause, and each case's clients are told directly.</para>
///
/// <para><b>Idempotency is date-keyed, not boolean.</b> Each warning records the period end it
/// was sent for, so a renewal — which is a new end date — re-arms both warnings with no clearing
/// code anywhere. The lapse itself is idempotent because it only touches subscriptions still
/// marked Active.</para>
///
/// <para><b>Pausing records the way back.</b> Every case paused here keeps its prior status in
/// <c>StatusBeforePause</c>, and reactivation (the manual provider, later the payment webhook)
/// restores it exactly — an Active investigation resumes Active. The pause is a suspension, not
/// an ending, and the data model should make un-suspending trivial and lossless.</para>
/// </remarks>
public sealed class SubscriptionLapseJob : IScheduledJob
{
    public string Name => "subscription-lapse";

    /// <summary>Open cases — the ones a lapse pauses. Everything past Summarized is finished work.</summary>
    private static readonly CaseStatus[] OpenStatuses =
        [CaseStatus.Proposed, CaseStatus.Accepted, CaseStatus.Active, CaseStatus.Summarized];

    private readonly IDbContextFactory<BenDataContext> _dbFactory;
    private readonly PlatformMessageService _messages;
    private readonly ILogger<SubscriptionLapseJob> _logger;

    private readonly ClientStatusMailer _clientMail;

    public SubscriptionLapseJob(
        IDbContextFactory<BenDataContext> dbFactory,
        PlatformMessageService messages,
        ILogger<SubscriptionLapseJob> logger,
        ClientStatusMailer clientMail)
    {
        _dbFactory = dbFactory;
        _messages  = messages;
        _logger    = logger;
        _clientMail = clientMail;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        // Each section in its own try (2026-09-17 audit). They are three unrelated duties that
        // happened to share a job, and before this a single throw in the warnings — one
        // over-length subject, one transient deadlock — stopped every lapse on the platform:
        // no case paused, no client offered another group, for as long as it kept throwing.
        // HoldExpiryJob already does it this way.
        await SectionAsync("approach warnings", () => SendApproachWarningsAsync(now, ct), ct);
        await SectionAsync("lapsing expired subscriptions", () => LapseExpiredAsync(now, ct), ct);
        await SectionAsync("offers to stranded clients",
                           () => OfferReassignmentToStrandedClientsAsync(now, ct), ct);
        await SectionAsync("lapsing expired member seats", () => LapseExpiredSeatsAsync(now, ct), ct);
    }

    /// <summary>
    /// An overflow seat whose period ended without being paid for stops being billed.
    /// </summary>
    /// <remarks>
    /// <para><b>Nothing lapsed a seat before this</b> (2026-09-17 audit), and the consequence was
    /// not merely an unpaid seat left Active. <c>StripeRenewalJob</c> selects seats on
    /// <c>Status == Active &amp;&amp; CurrentPeriodEnd &lt;= now + RenewalWindow</c>, so a seat whose card
    /// declined matched that window <b>forever</b> — retried every pass, indefinitely.</para>
    ///
    /// <para><b>And it back-charged.</b> Fulfilment dates the new period from the metadata's
    /// period start, which is the stale end — so when the card finally worked, the seat advanced
    /// one month, was still in the past, and was charged again the next day. Six missed months
    /// became six charges in six days for one month of service. The organization path never had
    /// this because THIS job removes it from <c>Status == Active</c>; seats were simply never
    /// added here.</para>
    ///
    /// <para>The same rule the organizations use one method up: the period ended, so it lapsed.
    /// The holder is told, because a seat going quiet is something they would otherwise discover
    /// from a bank statement.</para>
    /// </remarks>
    private async Task LapseExpiredSeatsAsync(DateTime now, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var expired = await db.MemberSeatSubscriptions
            .Include(s => s.Organization)
            .Where(s => s.Status == SubscriptionStatus.Active
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd <= now)
            .ToListAsync(ct);

        foreach (var seat in expired)
        {
            seat.Status      = SubscriptionStatus.Lapsed;
            seat.DateUpdated = now;

            // Per seat, for the same reason every other notice in this job is: the letter commits
            // on its own, so a marker saved after the loop would be discarded by the next throw
            // and the same person written to again.
            await db.SaveChangesAsync(ct);

            try
            {
                await _messages.SendAsync(
                    $"Your place in {seat.Organization.Name} was not renewed",
                    // Says WHAT happened, not why. A seat reaches here from a declined card and
                    // also from the group upgrading to a band that covers everybody — in the
                    // second case there is nothing wrong and nothing to pay, and a letter
                    // announcing a failed payment would send somebody to their bank over good
                    // news. The billing page is where the reason lives.
                    $"Your own paid place in {seat.Organization.Name} has ended, so it is no "
                  + "longer being charged.\n\n"
                  + "Nothing you have recorded is affected, and you are still a member of the "
                  + "group. Your billing page shows whether anything is owed, and a place can be "
                  + "paid for again from there if you need one.",
                    [seat.AppUserId], seat.AppUserId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The seat has already stopped billing, which is the part that costs money. A
                // letter that would not send must not undo that or stop the next seat.
                _logger.LogWarning(ex,
                    "Seat {SeatId} lapsed but its holder could not be told.", seat.Id);
            }
        }

        if (expired.Count > 0)
            _logger.LogInformation("{Count} member seats lapsed and will not be charged again.",
                                   expired.Count);
    }

    /// <summary>Runs one duty, and lets the other two happen if it fails.</summary>
    private async Task SectionAsync(string what, Func<Task> section, CancellationToken ct)
    {
        try { await section(); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Logged at Error, not Warning: a section that stopped is work nobody did.
            _logger.LogError(ex, "The subscription-lapse job could not finish {What}.", what);
        }
    }


    /// <summary>Everyone on the client's side of a case: the primary client and any co-clients.</summary>
    /// <remarks>
    /// <para><b>The primary client has no <c>CaseClientAccess</c> row.</b> They reach their case
    /// through <c>Case.ClientRequest.AppUserId</c> — the request they submitted — and the access
    /// table holds only co-clients, who are added by invitation. <c>MyCaseController.IsCaseClient</c>
    /// checks both, which is why the client side works everywhere it is asked properly.</para>
    ///
    /// <para><b>Both notices here asked only the access table</b>, so the one person who most needed
    /// telling — the client whose home is being investigated, who opened the case — was never told
    /// their case had been paused, and was never offered the reassignment that the thirty-day
    /// notice exists to offer. Only invited co-clients heard anything, and a case with no
    /// co-clients (the common shape) notified nobody at all while the job reported success.</para>
    ///
    /// <para>Found on Ben's question, 2026-08-26: "if they have a case and their paid subscription
    /// expires, is that still handled by pausing everything and notifying the client?" The pausing
    /// was. The notifying was not.</para>
    /// </remarks>
    private static async Task<List<Guid>> ClientsOfCaseAsync(
        BenDataContext db, Guid caseId, CancellationToken ct)
    {
        var recipients = await db.CaseClientAccesses.AsNoTracking()
            .Where(a => a.CaseId == caseId)
            .Select(a => a.AppUserId)
            .ToListAsync(ct);

        var primary = await db.Cases.AsNoTracking()
            .Where(c => c.Id == caseId && c.ClientRequest != null)
            .Select(c => (Guid?)c.ClientRequest!.AppUserId)
            .FirstOrDefaultAsync(ct);

        // Front of the list, and never twice — a primary client may also hold an access row.
        if (primary is { } id && id != Guid.Empty && !recipients.Contains(id))
            recipients.Insert(0, id);

        return recipients;
    }

    // ── the two warnings ──────────────────────────────────────────────────────

    private async Task SendApproachWarningsAsync(DateTime now, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var approaching = await db.OrganizationSubscriptions
            .Include(s => s.Organization)
            .Where(s => s.Status == SubscriptionStatus.Active
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd > now
                     && s.CurrentPeriodEnd <= now.AddDays(14))
            .ToListAsync(ct);

        foreach (var sub in approaching)
        {
            var end = sub.CurrentPeriodEnd!.Value;
            var recipients = await _messages.BillingRecipientsAsync(sub.OrganizationId, ct);

            // Item 184 Phase D: a lapse also unpublishes published private-engagement cases, and
            // that consequence belongs in the warning — nobody should learn it from the lapse.
            var publishedPrivate = await db.Cases.AsNoTracking()
                .CountAsync(c => c.OrganizationId == sub.OrganizationId
                              && c.IsPublic && c.IsPrivateEngagement, ct);
            var unpublishWarning = publishedPrivate == 0 ? "" :
                $"\n\nYour group has {publishedPrivate} published private-residence "
              + (publishedPrivate == 1 ? "case" : "cases")
              + " — if the period lapses, "
              + (publishedPrivate == 1 ? "it" : "they")
              + " will come off the public site until the plan is renewed. Nothing is deleted, "
              + "and republishing after renewal is one click.";

            // ── Is this a renewal, or the end of a free ride? (item 195) ──────
            // The same date means two different things to two different groups, and the notice
            // was written for only one of them. Telling somebody who has never been charged that
            // renewing "keeps everything exactly as it is" is not a small inaccuracy: they read
            // reassurance and then meet a first invoice, which is being misled by us rather than
            // surprised by circumstance. Ben called this "the moment the relationship is won or
            // lost", so it is worth the extra query to say the true thing.
            var redemption = await db.CouponRedemptions.AsNoTracking()
                .Where(r => r.OrganizationId == sub.OrganizationId)
                .OrderByDescending(r => r.RedeemedAtUtc)
                .FirstOrDefaultAsync(ct);
            var trialEnding = redemption is not null && CouponMath.IsLastFreePeriod(redemption, sub.PriceAtPeriodStart);

            // The card is charged up to three days before the date (Ben, 12/26/2026), so whoever is
            // deciding whether to stop has to hear that day too. Not said when no card will be charged:
            // none saved, the renewal turned off, or the next period free.
            var nextIsFree = redemption is not null && CouponMath.IsFreeRide(redemption);
            var cardIsCharged = sub is { ProviderName: "Stripe", CancelAtPeriodEnd: false,
                                         ProviderCustomerRef: not null, ProviderPaymentMethodRef: not null }
                             && !nextIsFree;
            var chargedFrom = end - Billing.StripeIntegration.StripeRenewalJob.RenewalWindow;
            var cardLine = !cardIsCharged ? "" :
                $"\n\nWe'll charge your saved card on or after {chargedFrom:MM/dd/yyyy}. If you don't want "
              + "to renew, contact us before then.";

            // What they will actually pay. Named, because "your trial is ending" without a number
            // makes the reader go looking, and a price found by hunting feels like one that was
            // hidden.
            var priceLine = await NextPriceLineAsync(db, sub, ct);

            if (sub.TwoWeekNoticeSentForPeriodEnd != end)
            {
                var subject = trialEnding
                    ? $"{sub.Organization.Name}: your free trial ends {end:MM/dd/yyyy}"
                    : $"{sub.Organization.Name}: your subscription period ends {end:MM/dd/yyyy}";

                var body = trialEnding
                    ? $"Your group's free trial ends on {end:MM/dd/yyyy}.\n\n"
                      + $"After that, keeping the plan you are on costs {priceLine}. Nothing "
                      + "changes about how the site works — the only change is that it starts "
                      + "being billed.\n\n"
                      + (cardIsCharged
                            ? "If you would rather not continue, your group keeps read access to everything, but "
                            : "If you would rather not continue, you do not have to do anything, and "
                              + "you will not be charged. Your group keeps read access to everything, but ")
                      + "nothing new can be added and open cases are paused for your clients."
                    : $"Your group's paid period ends on {end:MM/dd/yyyy}.\n\n"
                      + "Renewing before then keeps everything exactly as it is. If the period "
                      + "ends without renewal, your group keeps read access to everything, but "
                      + "nothing new can be added and open cases are paused for your clients.";

                // Posted as well as shown. A plan about to lapse is the notice a group most needs
                // while they are NOT on the site — by the time they next sign in, it has lapsed.
                await _messages.SendAsync(subject, body + cardLine + unpublishWarning,
                    recipients, sub.CreatedByAppUserId, ct, MailKinds.SubscriptionLapsing);

                // Saved immediately, not after the loop (2026-09-17 audit). The mail commits in
                // its own context, so a later organization throwing used to discard this marker
                // while the letter had already gone — and the same group was written to again
                // every five minutes, indefinitely. TierChangeNoticeJob saves per item for
                // exactly this reason.
                sub.TwoWeekNoticeSentForPeriodEnd = end;
                await db.SaveChangesAsync(ct);
            }

            if (end <= now.AddDays(7) && sub.OneWeekNoticeSentForPeriodEnd != end)
            {
                // The one-week message carries the obligation the design assigns to the GROUP:
                // their clients hear from the platform only when the date actually passes, so the
                // human conversation has to happen first, and this is the prompt for it.
                await _messages.SendAsync(
                    trialEnding
                        ? $"{sub.Organization.Name}: one week of your trial left"
                        : $"{sub.Organization.Name}: one week left — tell your clients",
                    (trialEnding
                        ? $"Your group's free trial ends on {end:MM/dd/yyyy} — one week from "
                          + $"now, after which the plan costs {priceLine}.\n\n"
                          + "If you are continuing, there is nothing to do. If you are not, "
                          + "please tell your clients directly: when the date passes their cases "
                          + "will be paused, and they will be offered the choice of another "
                          + "organization. That news should come from you before it comes from "
                          + "the platform."
                        : $"Your group's paid period ends on {end:MM/dd/yyyy} — one week from "
                          + "now.\n\n"
                          + "If you are not renewing, please tell your clients directly: when the "
                          + "date passes their cases will be paused, and they will be offered the "
                          + "choice of another organization. That news should come from you "
                          + "before it comes from the platform.")
                  + cardLine + unpublishWarning,
                    recipients, sub.CreatedByAppUserId, ct);

                sub.OneWeekNoticeSentForPeriodEnd = end;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    /// <summary>
    /// What the plan costs once the free ride ends, written the way a person says it.
    /// </summary>
    /// <remarks>
    /// <para>Falls back to a plain phrase rather than inventing a number. A notice that names the
    /// wrong price is worse than one that names none — the first is a broken promise and the
    /// second is a link to click — so an unresolvable price says so and points at the page that
    /// always knows.</para>
    ///
    /// <para>The frozen <c>ListPrice</c> on the redemption is deliberately NOT used: it was
    /// correct when the coupon was taken and the group may have grown bands since. What the
    /// reader needs is what they are about to be charged.</para>
    /// </remarks>
    private static async Task<string> NextPriceLineAsync(
        BenDataContext db, OrganizationSubscription sub, CancellationToken ct)
    {
        if (sub.SubscriptionTierId is not { } tierId) return "what your plan lists";

        var price = await db.SubscriptionTierPrices.AsNoTracking()
            .Where(p => p.SubscriptionTierId == tierId && p.Interval == sub.Interval && p.IsActive)
            .Select(p => (decimal?)p.Price)
            .FirstOrDefaultAsync(ct);

        if (price is not { } amount) return "what your plan lists";

        // The WHOLE period's price, for a business billed per tour (2026-09-17 audit).
        //
        // A tier's price is a UNIT price for an unbanded business tier — "$29 per month is for a
        // single tour no matter how many times scheduled" — so quoting it raw told a business with
        // three tours $29.00 when the invoice is $87.00. This is the same defect the admin coupon
        // path already carries a fix and a comment for; it was simply never carried across to the
        // letter. The letter is the worse place for it: its entire purpose is that the first
        // invoice is not a surprise.
        var banded = await db.SubscriptionTiers.AsNoTracking()
            .Where(t => t.Id == tierId).Select(t => t.IsBandedByMembers).FirstOrDefaultAsync(ct);

        if (!banded && SubscriptionTierResolver.IsBusinessKind(sub.Organization.Kind))
        {
            // The LIVE count, because that is what the renewal will actually be billed for.
            var tours = TourBilling.Units(
                sub.Organization.Kind,
                await BillableUnits.ActiveToursAsync(db, sub.OrganizationId, ct));
            amount = TourBilling.ListPrice(amount, tours);
        }

        return $"{amount:C} {PerPeriod(sub.Interval)}";
    }

    /// <summary>The cadence as a person would say it, for a sentence rather than a label.</summary>
    /// <remarks>
    /// This was <c>Interval == Yearly ? "year" : "month"</c>, so every cadence that is neither told
    /// the reader "per month" (2026-09-17 audit). A group on quarterly billing was quoted its
    /// QUARTERLY price per month — the figure and the cadence both wrong, in the direction that
    /// understates what is about to be taken by three, in the one letter whose job is to make sure
    /// the charge is expected. CouponMath.Describe and StripeFulfillmentService.Cadence already
    /// spell all four out; this is the third such list, and the first one that was wrong.
    /// </remarks>
    private static string PerPeriod(BillingInterval interval) => interval switch
    {
        BillingInterval.Monthly    => "per month",
        BillingInterval.Quarterly  => "per quarter",
        BillingInterval.HalfYearly => "every six months",
        BillingInterval.Yearly     => "per year",
        _                          => "per period",
    };

    // ── the lapse ─────────────────────────────────────────────────────────────

    private async Task LapseExpiredAsync(DateTime now, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var expired = await db.OrganizationSubscriptions
            .Include(s => s.Organization)
            .Where(s => s.Status == SubscriptionStatus.Active
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd <= now)
            .ToListAsync(ct);

        foreach (var sub in expired)
        {
            // ── a missed renewal gets two weeks, once a year (Ben, 10/09/2026) ──
            // A plan that was meant to renew (Stripe, not cancelled) and reached its end unpaid keeps going
            // while the renewal job retries it, instead of lapsing the night the card declined. Never
            // extended, and one per paying person in any twelve months across all their groups ("once per
            // user per year"); after that a missed renewal lapses on its date. A group that cancelled ends on
            // the date it chose.
            if (sub.ProviderName == "Stripe" && !sub.CancelAtPeriodEnd)
            {
                if (sub.GraceForPeriodEnd == sub.CurrentPeriodEnd)
                {
                    if (sub.GraceUntilUtc > now) continue;   // still inside its two weeks
                }
                else
                {
                    var payer = sub.UpdatedByAppUserId ?? sub.CreatedByAppUserId;
                    var yearAgo = now.AddDays(-365);
                    var hadOneThisYear = await db.OrganizationSubscriptions.AsNoTracking()
                        .AnyAsync(o => o.GraceGrantedToAppUserId == payer && o.GraceGrantedUtc > yearAgo, ct);
                    if (!hadOneThisYear)
                    {
                        sub.GraceForPeriodEnd       = sub.CurrentPeriodEnd;
                        sub.GraceUntilUtc           = now.Add(RenewalGrace);
                        sub.GraceGrantedUtc         = now;
                        sub.GraceGrantedToAppUserId = payer;
                        sub.DateUpdated             = now;
                        await db.SaveChangesAsync(ct);
                        await TellOfGraceAsync(sub, ct);
                        continue;
                    }
                }
            }

            sub.Status      = SubscriptionStatus.Lapsed;
            sub.LapsedAtUtc = now;

            var openCases = await db.Cases
                .Where(c => c.OrganizationId == sub.OrganizationId && OpenStatuses.Contains(c.Status))
                .ToListAsync(ct);

            var pausedForMail = new List<(Case Case, CaseStatus Before)>();
            foreach (var c in openCases)
            {
                pausedForMail.Add((c, c.Status));
                c.StatusBeforePause = c.Status;
                c.Status            = CaseStatus.Paused;
                c.DateUpdated       = now;
            }

            // Item 184 Phase D: published private-engagement cases come off the public site —
            // ALL of them, not just open ones; a closed case is published just as publicly. The
            // way back is remembered per case (the StatusBeforePause pattern), and republishing
            // is a deliberate click after renewal, never automatic.
            var publishedPrivate = await db.Cases
                .Where(c => c.OrganizationId == sub.OrganizationId
                         && c.IsPublic && c.IsPrivateEngagement)
                .ToListAsync(ct);
            foreach (var c in publishedPrivate)
            {
                c.IsPublic              = false;
                c.WasPublicBeforeLapse  = true;
                c.DateUpdated           = now;
            }

            await db.SaveChangesAsync(ct);
            // Item 206: each client hears their case is paused, in the site's own words.
            foreach (var (pausedCase, before) in pausedForMail)
                await _clientMail.CaseStatusChangedAsync(db, pausedCase, before, ct);

            // Clients are told per case, after the pause is real — a message about a pause that
            // then failed to commit would be worse than a late one.
            foreach (var c in openCases)
            {
                var clients = await ClientsOfCaseAsync(db, c.Id, ct);

                if (clients.Count == 0) continue;

                await _messages.SendAsync(
                    $"Your case \"{c.Title}\" is paused",
                    $"{sub.Organization.Name}'s subscription has ended, so your case "
                  + $"\"{c.Title}\" is paused.\n\n"
                  + "Nothing has been lost: everything collected so far stays available to you. "
                  + "If the group renews, the case resumes exactly where it left off. You may "
                  + "also choose to move your case to a different organization — and if you do, "
                  + "you decide what carries over.",
                    clients, sub.CreatedByAppUserId, ct);
            }

            _logger.LogInformation(
                "Subscription for organization {OrgId} lapsed; paused {Count} open case(s), unpublished {Unpublished} private case(s).",
                sub.OrganizationId, openCases.Count, publishedPrivate.Count);
        }
    }

    /// <summary>How long a missed renewal keeps the plan going while the payment is retried.</summary>
    public static readonly TimeSpan RenewalGrace = TimeSpan.FromDays(14);

    /// <summary>Tells the people who handle the group's money that the renewal didn't go through, and until when.</summary>
    private async Task TellOfGraceAsync(Ben.Data.Source.Entities.OrganizationSubscription sub, CancellationToken ct)
    {
        try
        {
            var recipients = await _messages.BillingRecipientsAsync(sub.OrganizationId, ct);
            if (recipients.Count == 0) return;
            var until = sub.GraceUntilUtc!.Value;
            await _messages.SendAsync(
                $"{sub.Organization.Name}'s plan payment didn't go through",
                $"The payment to renew {sub.Organization.Name}'s plan didn't go through, so your plan is "
              + $"continuing for two more weeks, until {until:MM/dd/yyyy}, while we try again each day.\n\n"
              + "Nothing changes in the meantime. To pay now, or to use a different card, open your group's "
              + "billing page and choose Subscribe. If the payment still hasn't gone through by then, the plan ends: your group keeps "
              + "everything it has recorded, open cases are paused, and renewing starts them again.",
                recipients, sub.CreatedByAppUserId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The grace is already given, which is the part that matters; a letter that will not send must not undo it.
            _logger.LogWarning(ex, "Renewal grace given to organization {OrgId}, but nobody could be told.", sub.OrganizationId);
        }
    }

    // ── the stranded-client notice, thirty days in ────────────────────────────

    /// <summary>
    /// A month after a lapse, the clients still paused are told about their way out (item 184
    /// Phase D): the reassignment flow that has been theirs all along.
    /// </summary>
    /// <remarks>
    /// <para><b>Thirty days, not immediately:</b> the lapse-day message says the group may renew,
    /// and most lapses are late payments, not endings. A month of silence is the signal the
    /// group is not coming back soon — that is when pointing clients elsewhere is a service
    /// rather than an incitement.</para>
    ///
    /// <para>Stamped once per lapse via <c>StrandedClientNoticeSentAtUtc</c>; reactivation clears
    /// the stamp so a future lapse re-arms it.</para>
    /// </remarks>
    private async Task OfferReassignmentToStrandedClientsAsync(DateTime now, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var stranded = await db.OrganizationSubscriptions
            .Include(s => s.Organization)
            .Where(s => s.Status == SubscriptionStatus.Lapsed
                     && s.LapsedAtUtc != null
                     && s.LapsedAtUtc <= now.AddDays(-30)
                     && s.StrandedClientNoticeSentAtUtc == null)
            .ToListAsync(ct);

        foreach (var sub in stranded)
        {
            // Exactly the cases the lapse paused — StatusBeforePause is the marker, same as
            // reactivation's restore. A case paused for any other reason is not this story.
            var pausedCases = await db.Cases.AsNoTracking()
                .Where(c => c.OrganizationId == sub.OrganizationId
                         && c.Status == CaseStatus.Paused
                         && c.StatusBeforePause != null)
                .ToListAsync(ct);

            foreach (var c in pausedCases)
            {
                var clients = await ClientsOfCaseAsync(db, c.Id, ct);
                if (clients.Count == 0) continue;

                await _messages.SendAsync(
                    $"Your case \"{c.Title}\" — you can move it to another group",
                    $"Your case \"{c.Title}\" has been paused for a month, because "
                  + $"{sub.Organization.Name}'s subscription has not been renewed.\n\n"
                  + "You do not have to keep waiting. From your case page you can propose moving "
                  + "it to a different organization — you choose the group, and you choose what "
                  + "carries over. Nothing moves until the new group accepts, and if "
                  + $"{sub.Organization.Name} renews first, everything simply resumes here.",
                    clients, sub.CreatedByAppUserId, ct);
            }

            // Per subscription, for the same reason as the two notices above — and it matters
            // more here, because these letters go to CLIENTS rather than to staff.
            sub.StrandedClientNoticeSentAtUtc = now;
            await db.SaveChangesAsync(ct);
        }
    }
}
