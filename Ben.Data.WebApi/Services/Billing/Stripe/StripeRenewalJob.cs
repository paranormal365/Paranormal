using Ben.Data.Common.Enums;
using Ben.Data.Source.Context;
using Ben.Data.Source.Services;
using Ben.Data.WebApi.Services.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace Ben.Data.WebApi.Services.Billing.StripeIntegration;

/// <summary>
/// Charges the saved card as a period runs out, so an Active group stays active.
/// </summary>
/// <remarks>
/// <para><b>Renewal is re-banding time.</b> The price is computed fresh from the LIVE tier list
/// and the CURRENT member count — the PeriodOpener contract: a queued price reduction lands at
/// renewal precisely because renewal reads the live terms, and a group that grew re-bands the
/// same way. What was frozen last period protects last period, not this one.</para>
///
/// <para><b>A multi-period coupon keeps its promise here.</b> "50% off your first three periods"
/// was shown at the quote; the redemption's meter (<c>PeriodsRemaining</c>) says whether this
/// renewal is still inside the promise, and fulfillment moves the meter. Forever coupons have no
/// meter and simply keep applying.</para>
///
/// <para><b>Failure is the lapse machinery's job, not this one's.</b> A declined card is logged
/// and left: the pre-renewal notices have already warned, tomorrow's pass retries with a fresh
/// idempotency key, and if nothing lands before the period ends, <c>SubscriptionLapseJob</c>
/// winds the group down exactly as if no card existed. One consequence engine, not two.</para>
///
/// <para><b>Double-charge safety is layered:</b> the Stripe idempotency key is stable for the
/// period being renewed, so any retry inside Stripe's 24-hour idempotency window replays the
/// original charge rather than making a second one; the synchronous fulfillment after a success
/// advances <c>CurrentPeriodEnd</c>, which removes the subscription from tomorrow's eligibility;
/// and fulfillment itself is idempotent by payment reference, so the webhook's later delivery of
/// the same success is a no-op.</para>
///
/// <para><b>The key used to carry today's date, and that was the hole</b> (2026-09-17 audit). It
/// was written to allow "one charge attempt per period per day", but the only thing it actually
/// changed was what happened when a charge SUCCEEDED and fulfillment then failed: the row stays
/// eligible because <c>CurrentPeriodEnd</c> never advanced, and at midnight UTC the key changed,
/// so the next pass made a second, genuinely distinct charge for the same period. Fulfillment
/// being idempotent by payment reference does not help — it is a different reference.</para>
///
/// <para>Dropping the date costs nothing, because <b>Stripe expires idempotency keys after 24
/// hours</b>. A decline can still be retried the following day: by then the key has aged out of
/// Stripe's cache and the request is treated as new. The date was duplicating an expiry Stripe
/// already performs, while defeating the deduplication exactly at the boundary where it was the
/// only thing standing between a failed fulfillment and a double charge.</para>
///
/// <para><b>The key alone was not enough</b> (audit, 12/23/2026). It lasts a day, and Stripe refuses it
/// outright when anything about the charge has changed. So every renewal names its period
/// (<c>RenewalOf</c>), and the gateway first looks for a payment Stripe already took for it. What that
/// payment was for is what gets recorded.</para>
/// </remarks>
public sealed class StripeRenewalJob : IScheduledJob
{
    /// <summary>How close to its end a period must be before its renewal is charged.</summary>
    /// <remarks>Three days (Ben, 12/26/2026; it was one): a declined card gets about three tries before
    /// anything ends. The new period still starts where the old one stops. Canceling after the charge is
    /// too late for that period, so the notices, the billing page and the help all name these days.</remarks>
    public static readonly TimeSpan RenewalWindow = TimeSpan.FromDays(3);

    /// <summary>How long after a Ghost Walk month runs out its renewal is still tried.</summary>
    /// <remarks>
    /// The same two weeks a plan gets. Nothing lapses this subscription, so a declined card was tried for
    /// good, and a card that worked again months later was charged for each month that had gone by, one a
    /// day. After this the group subscribes again from its billing page, from that day.
    /// </remarks>
    public static readonly TimeSpan GhostWalkRetryLimit = SubscriptionLapseJob.RenewalGrace;

    private readonly IDbContextFactory<BenDataContext> _dbFactory;
    private readonly IStripeGateway _stripe;
    private readonly StripeFulfillmentService _fulfillment;
    private readonly ILogger<StripeRenewalJob> _log;

    public StripeRenewalJob(
        IDbContextFactory<BenDataContext> dbFactory, IStripeGateway stripe,
        StripeFulfillmentService fulfillment, ILogger<StripeRenewalJob> log)
    {
        _dbFactory = dbFactory;
        _stripe = stripe;
        _fulfillment = fulfillment;
        _log = log;
    }

    public string Name => "stripe-renewals";

    public async Task RunAsync(CancellationToken ct)
    {
        if (!_stripe.IsConfigured) return;

        var now = DateTime.UtcNow;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        // Due: an Active, uncancelled Stripe subscription whose period ends inside the window —
        // or has already ended without lapsing yet, which is a decline being retried.
        //
        // Deliberately NOT filtered on a saved card. A group on a 100%-off trial never saw a card
        // form, so it has neither a customer nor a payment method — and it is exactly the group
        // whose next period must still be granted, because that period is free and there is
        // nothing to collect. Requiring a card here made "your first three months are free"
        // deliver one month and then lapse. Whether a card is NEEDED is a question about the
        // price, so it is asked in RenewOneAsync once the price is known.
        var due = await db.OrganizationSubscriptions.AsNoTracking()
            .Where(s => s.ProviderName == "Stripe"
                     && s.Status == SubscriptionStatus.Active
                     && !s.CancelAtPeriodEnd
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd <= now + RenewalWindow)
            .ToListAsync(ct);

        foreach (var sub in due)
        {
            try
            {
                await RenewOneAsync(db, sub, now, ct);
            }
            catch (Exception ex)
            {
                // One group's bad state must not stop the rest of the run — the scheduler's own
                // rule, applied per row.
                _log.LogError(ex, "Renewal failed unexpectedly for organization {OrganizationId}.",
                    sub.OrganizationId);
            }
        }

        // ── overflow seats, same window, their holder's own card ─────────────
        var dueSeats = await db.MemberSeatSubscriptions.AsNoTracking()
            .Include(s => s.Organization)
            .Where(s => s.ProviderName == "Stripe"
                     && s.Status == SubscriptionStatus.Active
                     && s.ProviderCustomerRef != null
                     && s.ProviderPaymentMethodRef != null
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd <= now + RenewalWindow)
            .ToListAsync(ct);

        foreach (var seat in dueSeats)
        {
            try
            {
                await RenewSeatAsync(db, seat, now, ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Seat renewal failed unexpectedly for seat {SeatId}.", seat.Id);
            }
        }

        // ── Ghost Walk Tour subscriptions (10/21/2026), same window, the group's saved card ──
        //
        // Renewed only while the subscription is on sale. Ben's rule is that turning it off hides
        // it and says nothing about it; charging a card every month for something the group can no
        // longer see on its billing page would be the opposite. The month already paid runs out,
        // and while it is off, tours are not held back by it, so nothing is lost.
        var ghostWalkOffer = await Services.Tours.GhostWalkOffer.ReadAsync(db, ct);
        if (!ghostWalkOffer.OnSale) return;

        // Not filtered on a saved card: a month whose route credits cover the whole bill is renewed
        // for nothing and needs no card. Whether a card is needed is asked once the bill is known.
        var tooLate = now - GhostWalkRetryLimit;
        var dueGhostWalks = await db.GhostWalkSubscriptions.AsNoTracking()
            .Include(s => s.Organization)
            .Where(s => s.ProviderName == "Stripe"
                     && s.Status == SubscriptionStatus.Active
                     && !s.CancelAtPeriodEnd
                     && s.CurrentPeriodEnd != null
                     && s.CurrentPeriodEnd > tooLate
                     && s.CurrentPeriodEnd <= now + RenewalWindow)
            .ToListAsync(ct);

        foreach (var walk in dueGhostWalks)
        {
            try
            {
                await RenewGhostWalkAsync(db, walk, ghostWalkOffer.MonthlyPrice, now, ct);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Ghost Walk renewal failed unexpectedly for organization {OrganizationId}.",
                    walk.OrganizationId);
            }
        }
    }

    /// <summary>
    /// One more month of the Ghost Walk Tour subscription: today's price for each route it pays for,
    /// plus or minus the route changes waiting from last month.
    /// </summary>
    /// <remarks>
    /// <para>The live price, like every renewal here: what was frozen last month protects last month.
    /// The route changes are Stripe's default proration — the days a route was added or given up
    /// mid-month, settled on this bill rather than charged on the day.</para>
    ///
    /// <para>When last month's credits come to more than this bill, nothing is charged, the month
    /// opens anyway, and what is left is carried to the next bill. The idempotency key is stable for
    /// the month being renewed, for the reason the class remarks give.</para>
    /// </remarks>
    private async Task RenewGhostWalkAsync(
        BenDataContext db, Ben.Data.Source.Entities.GhostWalkSubscription walk, decimal price, DateTime now,
        CancellationToken ct)
    {
        var routes = Math.Max(1, walk.Quantity);
        var changes = await Services.Tours.GhostWalkRoutes.UnsettledAsync(db, walk.Id, now, ct);
        var pending = changes.Sum(c => c.ProratedAmount);
        var bill = Math.Round(price * routes + pending, 2, MidpointRounding.AwayFromZero);
        var payable = Math.Max(0m, bill);
        var carry = Math.Min(0m, bill);

        var (_, taxRate) = await TaxResolver.ForOrganizationAsync(db, walk.OrganizationId, ct);
        var tax = TaxResolver.TaxOn(payable, taxRate);
        var periodStart = walk.CurrentPeriodEnd!.Value;
        var inv = System.Globalization.CultureInfo.InvariantCulture;

        var metadata = new Dictionary<string, string>
        {
            [StripeFulfillmentService.CheckoutFacts.Keys.GhostWalk] = walk.OrganizationId.ToString(),
            [StripeFulfillmentService.CheckoutFacts.Keys.User] = walk.CreatedByAppUserId.ToString(),
            [StripeFulfillmentService.CheckoutFacts.Keys.Payable] = payable.ToString(inv),
            [StripeFulfillmentService.CheckoutFacts.Keys.TaxRate] = taxRate.ToString(inv),
            [StripeFulfillmentService.CheckoutFacts.Keys.TaxAmount] = tax.ToString(inv),
            [StripeFulfillmentService.CheckoutFacts.Keys.PeriodStart] = periodStart.ToString("O"),
            [StripeFulfillmentService.CheckoutFacts.Keys.GhostWalkRoutes] = routes.ToString(inv),
            [StripeFulfillmentService.CheckoutFacts.Keys.GhostWalkUnit] = price.ToString(inv),
            [StripeFulfillmentService.CheckoutFacts.Keys.GhostWalkCarry] = carry.ToString(inv),
        };
        // Up to the last change on this bill, not up to now: the time of the attempt made every retry a
        // different request, which Stripe refuses under the same key (audit, 12/23/2026).
        if (changes.Count > 0)
            metadata[StripeFulfillmentService.CheckoutFacts.Keys.GhostWalkSettleBefore] = changes[^1].ChangedUtc.ToString("O");

        if (payable == 0m)
        {
            await _fulfillment.FulfillAsync(new StripeCompletedCheckout(
                $"ghostwalk-free-{walk.Id:N}-{periodStart:yyyyMMdd}", null,
                walk.ProviderCustomerRef, walk.ProviderPaymentMethodRef, metadata), ct);
            return;
        }

        if (walk.ProviderCustomerRef is null || walk.ProviderPaymentMethodRef is null)
        {
            // No card to charge: the month runs out, and new routes and dates wait for a subscription.
            _log.LogWarning("Ghost Walk renewal for organization {OrganizationId} owes ${Payable} and has no card on file.",
                walk.OrganizationId, payable);
            return;
        }

        var outcome = await _stripe.ChargeSavedCardAsync(new StripeRenewalCharge(
            walk.ProviderCustomerRef, walk.ProviderPaymentMethodRef,
            payable + tax,
            $"IsHaunted Ghost Walk Tour subscription renewal — {walk.Organization.Name}, {routes} tour {(routes == 1 ? "route" : "routes")}",
            metadata,
            IdempotencyKey: $"ghostwalk-{walk.Id:N}-{periodStart:yyyyMMdd}",
            RenewalOf: Period(metadata, StripeFulfillmentService.CheckoutFacts.Keys.GhostWalk)), ct);

        if (!outcome.Succeeded)
        {
            _log.LogWarning(
                "Ghost Walk renewal declined for organization {OrganizationId}: {Reason} (intent {Intent}). Tomorrow retries.",
                walk.OrganizationId, outcome.FailureReason, outcome.PaymentIntentRef);
            return;
        }

        await _fulfillment.FulfillAsync(new StripeCompletedCheckout(
            outcome.PaymentIntentRef, outcome.PaymentIntentRef,
            walk.ProviderCustomerRef, walk.ProviderPaymentMethodRef, outcome.PaidFor ?? metadata), ct);
    }

    /// <summary>The two facts that name one renewal: who it is for, and the period it opens.</summary>
    private static Dictionary<string, string> Period(IReadOnlyDictionary<string, string> metadata, string who) => new()
    {
        [who] = metadata[who],
        [StripeFulfillmentService.CheckoutFacts.Keys.PeriodStart] =
            metadata[StripeFulfillmentService.CheckoutFacts.Keys.PeriodStart],
    };

    private async Task RenewSeatAsync(
        BenDataContext db, Ben.Data.Source.Entities.MemberSeatSubscription seat,
        DateTime now, CancellationToken ct)
    {
        // A member who left the group is not charged for a seat they no longer occupy — the
        // seat simply runs out. Nothing lapses it; an expired seat with an inactive membership
        // is its own explanation on the admin screen.
        // A closed account counts as gone too. Closing does not end memberships, so a closed account's
        // seat kept renewing and its card kept being charged (site audit, 10/09/2026).
        var stillMember = await db.OrganizationUserMemberships.AsNoTracking()
            .AnyAsync(m => m.OrganizationId == seat.OrganizationId
                        && m.AppUserId == seat.AppUserId && m.IsActive, ct)
            && await db.AppUsers.AsNoTracking().AnyAsync(u => u.Id == seat.AppUserId && u.DateClosed == null, ct);
        if (!stillMember)
        {
            _log.LogInformation(
                "Seat {SeatId} not renewed — the member has left {OrganizationName}.",
                seat.Id, seat.Organization.Name);
            return;
        }

        // Nor for a seat the group's plan now covers (2026-09-17 audit).
        //
        // A seat exists for one reason: the group had outgrown its band when this person joined.
        // Nothing revisited that. A group on Small (five) whose sixth member took a $5 seat, then
        // upgraded to Standard (twenty-five), went on paying Standard's price — which covers that
        // member — while the member went on paying $5 a month of their own money for a place the
        // group had already bought. Both charges are real, both recur, and nothing on either
        // billing page says the other exists. It is the group's own upgrade that starts it, so the
        // better the group does the longer it runs.
        //
        // Only the unambiguous case is decided here: when the band covers EVERYBODY, nobody is in
        // overflow and every seat stops. A band that covers some but not all of the members
        // holding seats needs a rule about WHICH seats survive — oldest absorbed first, or newest
        // — and that is a pricing decision rather than a defect, so it is left as it is and
        // recorded for Ben rather than invented here.
        var bandCoversEveryone = await BandCoversEveryoneAsync(db, seat.OrganizationId, ct);
        if (bandCoversEveryone)
        {
            _log.LogInformation(
                "Seat {SeatId} not renewed — {OrganizationName}'s plan now covers every member.",
                seat.Id, seat.Organization.Name);
            return;
        }

        // The frozen price, forever: the offer said what the ride costs, and the seat's own price
        // is never re-read from the live world — what varies is only whether it is owed at all.
        var (_, taxRate) = await TaxResolver.ForOrganizationAsync(db, seat.OrganizationId, ct);
        var tax = TaxResolver.TaxOn(seat.PriceAtStart, taxRate);
        var periodStart = seat.CurrentPeriodEnd!.Value;
        var metadata = new Dictionary<string, string>
        {
            [StripeFulfillmentService.CheckoutFacts.Keys.Seat] = seat.Id.ToString(),
            [StripeFulfillmentService.CheckoutFacts.Keys.PeriodStart] = periodStart.ToString("O"),
        };

        var outcome = await _stripe.ChargeSavedCardAsync(new StripeRenewalCharge(
            seat.ProviderCustomerRef!, seat.ProviderPaymentMethodRef!,
            seat.PriceAtStart + tax,
            $"IsHaunted member seat renewal — {seat.Organization.Name}",
            metadata,
            // Stable for this seat and this period, exactly as the organization path above
            // (2026-09-17 audit). This one kept the current date after that fix, so the hole the
            // class remarks describe was still open here: a charge that succeeds while fulfilment
            // fails leaves CurrentPeriodEnd unadvanced, the seat stays eligible, and at midnight
            // UTC the key changes and Stripe takes a second, genuinely distinct payment.
            IdempotencyKey: $"seat-{seat.Id:N}-{periodStart:yyyyMMdd}",
            RenewalOf: Period(metadata, StripeFulfillmentService.CheckoutFacts.Keys.Seat)), ct);

        if (!outcome.Succeeded)
        {
            _log.LogWarning(
                "Seat renewal declined for {SeatId}: {Reason} (intent {Intent}). Tomorrow retries.",
                seat.Id, outcome.FailureReason, outcome.PaymentIntentRef);
            return;
        }

        await _fulfillment.FulfillAsync(new StripeCompletedCheckout(
            outcome.PaymentIntentRef, outcome.PaymentIntentRef,
            seat.ProviderCustomerRef, seat.ProviderPaymentMethodRef,
            outcome.PaidFor ?? metadata), ct);
    }

    /// <summary>
    /// Whether the group's standing band now has room for every active member, so no one is in
    /// overflow and no seat is owed.
    /// </summary>
    /// <remarks>
    /// Mirrors the question <see cref="OverflowSeats.MaybeOfferSeatAsync"/> asks when it offers a
    /// seat, so the two cannot disagree about what "past the band" means. Answers false whenever
    /// it cannot tell — no standing subscription, no tier, a tier row that has gone — because a
    /// seat that stops billing on a missing row would quietly cancel a debt the group still owes.
    /// </remarks>
    private static async Task<bool> BandCoversEveryoneAsync(
        BenDataContext db, Guid organizationId, CancellationToken ct)
    {
        var sub = await db.OrganizationSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrganizationId == organizationId, ct);
        if (sub is null || sub.Status != SubscriptionStatus.Active
            || sub.SubscriptionTierId is not { } tierId) return false;

        var bandMax = await db.SubscriptionTiers.AsNoTracking()
            .Where(t => t.Id == tierId)
            .Select(t => t.MaxMembers)
            .FirstOrDefaultAsync(ct);

        // An unbounded band covers everybody by definition; that is what unbounded means.
        if (bandMax is not { } max) return true;

        var members = await db.OrganizationUserMemberships.AsNoTracking()
            .CountAsync(m => m.OrganizationId == organizationId && m.IsActive, ct);

        return members <= max;
    }

    private async Task RenewOneAsync(
        BenDataContext db, Ben.Data.Source.Entities.OrganizationSubscription sub,
        DateTime now, CancellationToken ct)
    {
        // ── re-band from the live world ──────────────────────────────────────
        var tiers = await db.SubscriptionTiers.AsNoTracking()
            .Include(t => t.Prices).ToListAsync(ct);
        if (SubscriptionTierResolver.Validate(tiers) is { } broken)
        {
            _log.LogError("Renewals cannot price: {Problem}. Nothing was charged.", broken);
            return;
        }

        var kind = await db.Organizations.AsNoTracking()
            .Where(o => o.Id == sub.OrganizationId).Select(o => o.Kind).FirstOrDefaultAsync(ct);
        // Re-counted from the live world: members for a group, tours for a business (item 233).
        // A tour retired since last period drops out here; one added mid-period was already
        // paid for its remainder and is simply counted again.
        var priced = await BillableUnits.PriceAsync(db, tiers, sub.OrganizationId, kind, sub.Interval, ct);
        if (priced is null)
        {
            // The tier stopped selling this cadence since last period. Charging a different
            // cadence than agreed is not an option; the lapse machinery will speak for us.
            _log.LogWarning(
                "Organization {OrganizationId} renews {Interval} but its plan no longer sells it — skipped.",
                sub.OrganizationId, sub.Interval);
            return;
        }
        var tier = priced.Tier;
        var members = priced.Members;
        var listPrice = priced.ListPrice;

        // ── the coupon's continuing promise ──────────────────────────────────
        var payable = listPrice;
        var discount = 0m;
        string? couponCode = null;
        var redemption = await db.CouponRedemptions.AsNoTracking()
            .Include(r => r.Coupon)
            .Where(r => r.OrganizationId == sub.OrganizationId)
            .OrderByDescending(r => r.RedeemedAtUtc)
            .FirstOrDefaultAsync(ct);
        if (redemption is not null && CouponMath.IsStillApplying(redemption))
        {
            var price = CouponMath.PriceFor(listPrice, redemption.Coupon);
            payable = price.Payable;
            discount = price.Discount;
            couponCode = await db.CouponCodes.AsNoTracking()
                .Where(c => c.Id == redemption.CouponCodeId)
                .Select(c => c.Code)
                .FirstOrDefaultAsync(ct);
        }

        var (_, taxRate) = await TaxResolver.ForOrganizationAsync(db, sub.OrganizationId, ct);
        var tax = TaxResolver.TaxOn(payable, taxRate);

        var periodStart = sub.CurrentPeriodEnd!.Value;
        var facts = new StripeFulfillmentService.CheckoutFacts(
            sub.OrganizationId, tier.Id, sub.Interval, members,
            payable, taxRate, tax,
            // Renewal has no person at a keyboard; the row is attributed to whoever set the
            // subscription up, which is also who the pre-renewal notices were addressed to.
            sub.UpdatedByAppUserId ?? sub.CreatedByAppUserId,
            couponCode, listPrice, discount, periodStart,
            TourCount: tier.IsBandedByMembers ? 0 : priced.Units);

        // ── a free continuing period skips the card entirely ─────────────────
        if (payable == 0m)
        {
            await _fulfillment.FulfillAsync(new StripeCompletedCheckout(
                $"renew-free-{sub.Id:N}-{periodStart:yyyyMMdd}",
                null, sub.ProviderCustomerRef, sub.ProviderPaymentMethodRef,
                facts.ToMetadata()), ct);
            return;
        }

        // Something IS owed, and there is no card on file — a trial that has run out of free
        // periods, or a subscription whose card was never saved. Nothing to charge and nothing to
        // grant: the period simply ends, and SubscriptionLapseJob owns that consequence exactly as
        // it owns a decline. The pre-renewal notices have already told them (CouponMath's
        // IsLastFreePeriod writes the trial-ending wording), so this is the moment they were warned
        // about rather than a surprise.
        if (sub.ProviderCustomerRef is null || sub.ProviderPaymentMethodRef is null)
        {
            _log.LogInformation(
                "Organization {OrganizationId} owes ${Payable} at renewal but has no saved card — "
              + "not charged; the lapse job owns the consequence.",
                sub.OrganizationId, payable);
            return;
        }

        var metadata = facts.ToMetadata();
        var outcome = await _stripe.ChargeSavedCardAsync(new StripeRenewalCharge(
            sub.ProviderCustomerRef, sub.ProviderPaymentMethodRef,
            payable + tax,
            $"IsHaunted renewal — {tier.Name}, {BillableUnits.Describe(priced)}",
            metadata,
            // Stable for this subscription and this period — see the class remarks. Adding the
            // current date here is what allowed a second charge across a midnight boundary.
            IdempotencyKey: $"renew-{sub.Id:N}-{periodStart:yyyyMMdd}",
            RenewalOf: Period(metadata, StripeFulfillmentService.CheckoutFacts.Keys.Organization)), ct);

        if (!outcome.Succeeded)
        {
            _log.LogWarning(
                "Renewal charge declined for organization {OrganizationId}: {Reason} (intent {Intent}). "
              + "Tomorrow's pass retries; SubscriptionLapseJob owns the consequence.",
                sub.OrganizationId, outcome.FailureReason, outcome.PaymentIntentRef);
            return;
        }

        // Fulfilled here and now rather than waiting on the webhook, so a renewal is never
        // hostage to webhook registration; the webhook's own delivery no-ops by reference.
        await _fulfillment.FulfillAsync(new StripeCompletedCheckout(
            outcome.PaymentIntentRef, outcome.PaymentIntentRef,
            sub.ProviderCustomerRef, sub.ProviderPaymentMethodRef,
            outcome.PaidFor ?? metadata), ct);
    }
}
