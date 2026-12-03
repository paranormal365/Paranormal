using Ben.Data.Common.Constants;
using Ben.Data.Common.Enums;
using Ben.Data.Common.Interfaces;
using Ben.Data.Source.Context;
using Ben.Data.Source.Entities;
using Ben.Data.WebApi.Services;
using Ben.Data.WebApi.Services.Media;
using Ben.Data.WebApi.Services.Feed;
using Ben.Data.WebApi.Services.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ben.Data.WebApi.Controllers.Entities;

/// <summary>
/// Evidence from public-event attendees: the visitor's door in, and the group's review of it.
/// </summary>
/// <remarks>
/// <para>Item 111, the shape Ben chose: attendees may <b>submit</b>, a member must <b>accept</b>.
/// The submitter proves attendance, not membership — a confirmed
/// <see cref="EventAttendanceInvite"/> for this event, or being on the org's roster (a member who
/// attended submits through the same door rather than a privileged side one, so the record of who
/// offered what stays uniform).</para>
///
/// <para><b>Nothing careless with strangers' uploads:</b> a submission is visible to the
/// submitter and the group until accepted; acceptance at a public event makes it public, which
/// the submitter is told BEFORE submitting (the UI carries the sentence, and the public read
/// endpoint only ever serves accepted rows of public events).</para>
/// </remarks>
[ApiController]
[Authorize]
[Route("api/events/{eventId:guid}/evidence")]
public sealed class EventEvidenceController : BenControllerBase
{
    /// <summary>Same stored type as case evidence — it is evidence, stored under the org.</summary>
    private static readonly Guid EvidenceFileTypeId = new("20000000-0000-0000-0000-000000000001");

    private readonly IDbContextFactory<BenDataContext> _db;
    private readonly IFileStorageService _fileStorage;
    private readonly PlatformMessageService _messages;

    private readonly IMediaIngestService _mediaIngest;
    private readonly MediaRetentionPolicy _retention;
    private readonly IAvMetadataStripper _avStripper;

    private readonly Ben.Service.RepositoryService.GenericInterfaces.IOrganizationSecurityService _security;

    /// <summary>Decides the archive copy's review state on publication — see PublishToPlace.</summary>
    private readonly IFeedMediaScreener _screener;

    public EventEvidenceController(
        IDbContextFactory<BenDataContext> db, IFileStorageService fileStorage,
        PlatformMessageService messages, IMediaIngestService mediaIngest,
        IAvMetadataStripper avStripper, Ben.Service.RepositoryService.GenericInterfaces.IOrganizationSecurityService security,
        IFeedMediaScreener screener, MediaRetentionPolicy retention)
    {
        _retention   = retention;
        _db          = db;
        _fileStorage = fileStorage;
        _messages    = messages;
        _mediaIngest = mediaIngest;
        _avStripper  = avStripper;
        _security    = security;
        _screener    = screener;
    }

    /// <remarks>
    /// <para><c>PublishedToPlaceAtUtc</c> is when the submitter contributed this to the place's
    /// archive, or null. Separate from <c>Status</c>, which is the operator's verdict on their own
    /// gallery — the two answer different questions and one is not the other's shorthand.</para>
    ///
    /// <para><c>PlaceAcceptsArchive</c> is whether the event has a public place to contribute to
    /// at all.</para>
    /// </remarks>
    public sealed record EvidenceSubmissionRecord(
        Guid Id, Guid OrgCalendarEventId, string EventTitle,
        string SubmitterDisplayName, Guid UploadFileId, string FileName, string ContentType,
        string? Note, EvidenceSubmissionStatus Status, string? RejectionReason,
        DateTime DateCreated,
        DateTime? PublishedToPlaceAtUtc = null,
        bool PlaceAcceptsArchive = false,
        // When it comes off the site, or null when nothing is counting (item 233).
        DateTime? ExpiresAtUtc = null,
        // Whether the business has kept it for good.
        bool IsKept = false,
        // "Confirms" votes on it, which rank the public list (event-scenario-gaps).
        int PositiveVotes = 0,
        // When it was caught, from the file itself; null when the file does not say.
        DateTime? CaughtAtUtc = null,
        // When the organizers chose it for the place's page, and when the guest said keep it off (10/25/2026).
        DateTime? OnPlaceChosenUtc = null,
        DateTime? PlaceOptOutUtc = null);

    // ── the visitor's door ────────────────────────────────────────────────────

    /// <summary>Offers one file of evidence for the event the caller attended.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = Ben.Data.WebApi.Services.UploadLimitsReader.FormCeilingBytes)]
    public async Task<ActionResult<EvidenceSubmissionRecord>> Submit(
        Guid eventId, [FromForm] string? note, IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest("File is empty.");

        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        var evt = await db.OrgCalendarEvents.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (evt is null) return NotFound();

        if (!evt.IsPublic)
            return BadRequest("Only public events take visitor evidence.");

        // A hosted event (item 235) answers for itself: its own switch, its own deadline, and its
        // confirmed guests count as having attended (event-scenario-gaps).
        var hosted = evt.HostedEventId is Guid hostedId
            ? await db.HostedEvents.AsNoTracking().Include(h => h.Nights)
                .FirstOrDefaultAsync(h => h.Id == hostedId, ct)
            : null;
        if (hosted is not null
            && HostedEventEvidence.WhyClosed(hosted, [.. hosted.Nights], DateTime.UtcNow) is { } closed)
            return BadRequest(closed);

        var attended = await AttendedAsync(db, eventId, evt.OrganizationId, userId, ct)
                    || (hosted is not null && await HostedEventEvidence.HadAPlaceAsync(db, hosted.Id, userId, ct));
        if (!attended)
            return BadRequest("Evidence can be offered by people who attended this event.");

        var storedName  = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
        var storagePath = _fileStorage.OrgFilePath(evt.OrganizationId, $"event-evidence/{storedName}");
        // Ben's rule (2026-08-24): strip on ANY upload, keep what came off in the metadata table.
        // The ORIGINAL stays untouched; the derivative is what serve paths return (item 179).
        var uploadFileId = Guid.NewGuid();
        IngestedMedia ingested;
        try
        {
            ingested = await _mediaIngest.IngestAsync(file, storagePath, uploadFileId, ct,
                (await MediaStrippingPolicy.ForOrganizationAsync(db, _avStripper, evt.OrganizationId, ct)).Strips);
        }
        catch (UnreadableImageException ex)
        {
            return BadRequest(ex.Message);
        }

        // ── how long it may be, and how long it stays (item 233) ─────────────
        // Read AFTER ingest, because the duration comes out of the file itself. A recording over
        // the plan's length is refused in words and its bytes are dropped rather than left on the
        // disk with no row pointing at them.
        var rules = await _retention.RulesForAsync(evt.OrganizationId, ct);
        if (MediaRetentionPolicy.WhyTooLong(
                rules, ingested.ServedContentType, ingested.Metadata.DurationSeconds) is { } tooLong)
        {
            await _mediaIngest.DeleteAllAsync(storagePath, ct);
            return BadRequest(tooLong);
        }

        var now = DateTime.UtcNow;
        var uploadFile = new UploadFile
        {
            Id = uploadFileId, UploadFileTypeId = EvidenceFileTypeId, AppUserId = userId,
            FileName = ingested.ServedFileName(file.FileName), StoredFileName = storedName,
            ContentType = ingested.ServedContentType, FileSize = ingested.ServedFileSize,
            StoragePath = storagePath, IsPublic = false,
            DateCreated = now, CreatedByAppUserId = userId,
        };
        MediaRetentionPolicy.Stamp(uploadFile, rules, now);
        db.UploadFiles.Add(uploadFile);
        db.UploadFileMetadata.Add(ingested.Metadata);

        var submission = new EventEvidenceSubmission
        {
            Id                   = Guid.NewGuid(),
            OrgCalendarEventId   = eventId,
            SubmittedByAppUserId = userId,
            UploadFileId         = uploadFile.Id,
            Note                 = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Status               = EvidenceSubmissionStatus.Pending,
            DateCreated          = DateTime.UtcNow,
            CreatedByAppUserId   = userId,
        };
        db.EventEvidenceSubmissions.Add(submission);
        await db.SaveChangesAsync(ct);

        return Ok(await ToRecordAsync(db, submission.Id, ct));
    }

    /// <summary>The caller's own submissions for this event, with their review state.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IEnumerable<EvidenceSubmissionRecord>>> Mine(
        Guid eventId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        return Ok(await ProjectAsync(db.EventEvidenceSubmissions.AsNoTracking()
            .Where(s => s.OrgCalendarEventId == eventId && s.SubmittedByAppUserId == userId), ct));
    }

    /// <summary>
    /// Everything this account has ever offered, across every event — the guest's own copy.
    /// </summary>
    /// <remarks>
    /// <para><b>Both sides keep what the guest contributed</b> (Ben, 2026-08-31). The operator
    /// curates what the EVENT publishes; that is a decision about their gallery, not a transfer of
    /// ownership of somebody else's photograph. Before this there was no route to a submission
    /// except through the event it belonged to, and only once accepted — so a guest whose evidence
    /// was declined had handed over the only copy the product would show them.</para>
    ///
    /// <para><b>One file, two references — not two copies.</b> The bytes already carry the
    /// submitter as <c>UploadFile.AppUserId</c>; what was missing was a door, not a duplicate.
    /// Copying every guest upload would double storage on the one feature designed to attract
    /// volume, and the codebase prefers binding over copying everywhere else for the same
    /// reason.</para>
    ///
    /// <para><b>It is not charged to the guest.</b> The bytes live under the organization's path
    /// and are the operator's cost, on the operator's plan. Counting them against the guest's free
    /// allowance as well would bill one file to two people.</para>
    /// </remarks>
    [HttpGet("~/api/my-evidence")]
    public async Task<ActionResult<IEnumerable<EvidenceSubmissionRecord>>> MineEverywhere(
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        return Ok(await ProjectAsync(db.EventEvidenceSubmissions.AsNoTracking()
            .Where(s => s.SubmittedByAppUserId == userId)
            .OrderByDescending(s => s.DateCreated), ct));
    }

    // ── the guest's own publication, to the place ─────────────────────────────

    /// <summary>
    /// Publishes this submission to the archive of the place the event was held at.
    /// </summary>
    /// <remarks>
    /// <para><b>The guest's act, not the operator's.</b> A tour walks the same route every week,
    /// which makes public events the one activity that happens repeatedly at fixed locations —
    /// exactly what a location-keyed archive needs. Whether a photograph joins that record is for
    /// the person who took it, under their own name.</para>
    ///
    /// <para><b>Independent of the operator's verdict, in both directions.</b> A photograph
    /// declined for the event's gallery is still the photographer's to contribute here; one
    /// accepted is not thereby published here. Consenting to somebody's gallery is not consent
    /// to publish.</para>
    ///
    /// <para>Post-moderation, as the field archive settled it: approved on publication unless a
    /// real screener is configured, and pulled the moment anybody flags it.</para>
    /// </remarks>
    [HttpPost("{submissionId:guid}/publish-to-place")]
    public async Task<IActionResult> PublishToPlace(
        Guid eventId, Guid submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        var submission = await db.EventEvidenceSubmissions
            .Include(e => e.OrgCalendarEvent).ThenInclude(e => e.Place)
            .FirstOrDefaultAsync(e => e.Id == submissionId && e.OrgCalendarEventId == eventId, ct);

        // Same answer for "no such submission" and "not yours" — whether somebody else's exists
        // is not a thing to let a caller probe for.
        if (submission is null || submission.SubmittedByAppUserId != userId) return NotFound();

        if (submission.OrgCalendarEvent.PlaceId is null)
            return BadRequest("This event isn't recorded at a place yet, so there is no archive to add it to.");

        if (submission.OrgCalendarEvent.Place!.Kind != PlaceKind.PublicLocation)
            return BadRequest("The archive is for public places. This event was held somewhere private.");

        if (submission.PublishedToPlaceAtUtc is not null) return NoContent();   // already there

        submission.PublishedToPlaceAtUtc = DateTime.UtcNow;
        // Fail closed if a real classifier exists; approved on publication when none does, which
        // is what post-moderation means for a solo operator who cannot staff a daily queue.
        submission.ArchiveReviewState = _screener.IsAutomatic
            ? FeedMediaReviewState.Pending
            : FeedMediaReviewState.Approved;
        submission.DateUpdated = DateTime.UtcNow;
        submission.UpdatedByAppUserId = userId;

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Takes it back off the place's archive. The paid half, as for field sessions.</summary>
    [HttpDelete("{submissionId:guid}/publish-to-place")]
    public async Task<IActionResult> RetractFromPlace(
        Guid eventId, Guid submissionId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        var submission = await db.EventEvidenceSubmissions
            .FirstOrDefaultAsync(e => e.Id == submissionId && e.OrgCalendarEventId == eventId, ct);
        if (submission is null || submission.SubmittedByAppUserId != userId) return NotFound();

        // The same bargain the field archive strikes: publishing is free, taking it back is not.
        // One rule for both, from one place, or the two come to disagree.
        if (await Services.Billing.PaidPlan.WhyCannotKeepPrivateAsync(db, userId, ct) is { } paidOnly)
            return StatusCode(StatusCodes.Status402PaymentRequired, paidOnly);

        submission.PublishedToPlaceAtUtc = null;
        submission.DateUpdated = DateTime.UtcNow;
        submission.UpdatedByAppUserId = userId;

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// The guest's no to the organizers showing this on the place's page (Ben, 10/25/2026), or taking it back.
    /// Free, and honored at any time — before the piece is chosen, during the week's notice, or after it shows.
    /// </summary>
    [HttpPost("{submissionId:guid}/keep-off-place")]
    public Task<IActionResult> KeepOffPlace(Guid eventId, Guid submissionId, CancellationToken ct)
        => SetKeptOffAsync(eventId, submissionId, true, ct);

    [HttpDelete("{submissionId:guid}/keep-off-place")]
    public Task<IActionResult> AllowOnPlace(Guid eventId, Guid submissionId, CancellationToken ct)
        => SetKeptOffAsync(eventId, submissionId, false, ct);

    private async Task<IActionResult> SetKeptOffAsync(Guid eventId, Guid submissionId, bool keepOff, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        var submission = await db.EventEvidenceSubmissions
            .FirstOrDefaultAsync(e => e.Id == submissionId && e.OrgCalendarEventId == eventId, ct);
        if (submission is null || submission.SubmittedByAppUserId != userId) return NotFound();

        submission.PlaceOptOutUtc = keepOff ? submission.PlaceOptOutUtc ?? DateTime.UtcNow : null;
        submission.DateUpdated = DateTime.UtcNow;
        submission.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Reports published evidence, hiding it until a moderator looks.</summary>
    /// <remarks>
    /// Needs an account for the reason the field archive's flag does: one flag hides, so an
    /// anonymous version would let anybody erase the archive.
    /// </remarks>
    [HttpPost("{submissionId:guid}/flag")]
    public async Task<IActionResult> FlagPublished(
        Guid eventId, Guid submissionId, [FromBody] FlagEvidenceRequest? request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        var submission = await db.EventEvidenceSubmissions
            .FirstOrDefaultAsync(e => e.Id == submissionId
                                   && e.OrgCalendarEventId == eventId
                                   && e.PublishedToPlaceAtUtc != null, ct);
        if (submission is null) return NotFound();

        if (submission.ArchiveReviewState != FeedMediaReviewState.Held)
        {
            submission.ArchiveReviewState = FeedMediaReviewState.Held;
            submission.ArchiveReviewNote = string.IsNullOrWhiteSpace(request?.Reason)
                ? "Flagged by a reader."
                : $"Flagged: {request!.Reason!.Trim()}";
            submission.DateUpdated = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        return NoContent();
    }

    /// <param name="Reason">Optional, and shown to the moderator rather than to the contributor.</param>
    public sealed record FlagEvidenceRequest(string? Reason);

    // ── the group's review ────────────────────────────────────────────────────

    /// <summary>
    /// Everything waiting on this organization's answer, and anything on a clock.
    /// </summary>
    /// <remarks>
    /// <para>Pending submissions are the queue's original job. Item 233 added the second half:
    /// a file with an expiry the business has not stopped is <b>also</b> waiting on them, whatever
    /// verdict it already has — deciding to keep something almost always happens after accepting
    /// it, and a queue that only listed pending work put the keep out of reach for exactly the
    /// files most likely to need it.</para>
    ///
    /// <para>Soonest to go first, so the list is ordered by how much time is left rather than by
    /// when somebody uploaded.</para>
    /// </remarks>
    [HttpGet("~/api/organizations/{orgId:guid}/evidence-submissions")]
    public async Task<ActionResult<IEnumerable<EvidenceSubmissionRecord>>> Queue(
        Guid orgId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await using var db = await _db.CreateDbContextAsync(ct);

        if (!await MayAsync(orgId, OrganizationSecurityAction.Read, ct)) return Forbid();

        return Ok(await ProjectAsync(db.EventEvidenceSubmissions.AsNoTracking()
            .Where(s => s.OrgCalendarEvent.OrganizationId == orgId
                     && (s.Status == EvidenceSubmissionStatus.Pending
                      || (s.UploadFile.ExpiresAtUtc != null && s.UploadFile.KeptAtUtc == null)))
            .OrderBy(s => s.UploadFile.ExpiresAtUtc ?? DateTime.MaxValue)
            .ThenBy(s => s.DateCreated), ct));
    }

    public sealed record ReviewEvidenceRequest(bool Accept, string? Reason);

    /// <summary>A member's verdict. Accepting at a public event makes the file public.</summary>
    [HttpPut("~/api/organizations/{orgId:guid}/evidence-submissions/{id:guid}/review")]
    public async Task<ActionResult<EvidenceSubmissionRecord>> Review(
        Guid orgId, Guid id, [FromBody] ReviewEvidenceRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await using var db = await _db.CreateDbContextAsync(ct);

        if (!await MayAsync(orgId, OrganizationSecurityAction.Update, ct)) return Forbid();

        var submission = await db.EventEvidenceSubmissions
            .Include(s => s.OrgCalendarEvent).Include(s => s.UploadFile)
            .FirstOrDefaultAsync(s => s.Id == id && s.OrgCalendarEvent.OrganizationId == orgId, ct);
        if (submission is null) return NotFound();

        if (submission.Status != EvidenceSubmissionStatus.Pending)
            return BadRequest("This submission has already been reviewed.");

        if (!request.Accept && string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest("Give the submitter a reason — a bare no helps nobody.");

        submission.Status              = request.Accept
            ? EvidenceSubmissionStatus.Accepted
            : EvidenceSubmissionStatus.Rejected;
        submission.ReviewedByAppUserId = userId;
        submission.DateReviewed        = DateTime.UtcNow;
        submission.RejectionReason     = request.Accept ? null : request.Reason!.Trim();
        submission.DateUpdated         = submission.DateReviewed;
        submission.UpdatedByAppUserId  = userId;

        // Item 87's bargain, enforced at the byte level: accepted evidence at a public event is
        // public, so the file itself becomes fetchable on the anonymous path the public event
        // page uses. Rejected files stay private to the submitter.
        // Not at a private home: those findings stay with the people who were there (10/25/2026).
        if (request.Accept && await Services.Events.EventFindings.OpenToAllAsync(db, submission.OrgCalendarEventId, ct))
            submission.UploadFile.IsPublic = true;

        // An event sharing everything public on its location's page chooses this piece now; the guest's week
        // starts today and the message below says so (10/25/2026).
        var onPlace = request.Accept && submission.OrgCalendarEvent.HostedEventId is { } hostedForPlace
            && await db.HostedEvents.AnyAsync(h => h.Id == hostedForPlace && h.FindingsPublishedUtc != null
                                                && h.FindingsOnPlace == FindingsOnPlace.AllPublic
                                                && h.Place.Kind == PlaceKind.PublicLocation, ct);
        if (onPlace) submission.OnPlaceChosenUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        await _messages.SendAsync(
            request.Accept
                ? $"Your evidence from \"{submission.OrgCalendarEvent.Title}\" was accepted"
                : $"Your evidence from \"{submission.OrgCalendarEvent.Title}\" was declined",
            request.Accept
                ? "The group has accepted your submission into the event's record — thank you for contributing. "
                + (submission.UploadFile.IsPublic
                    ? "It's public with the event's findings."
                    : "It's shared with the people who were there; the organizers may make the findings public later.")
                + (onPlace
                    ? $" It will also show on the event's location page from {DateTime.UtcNow.Add(HostedEventFindingsController.NoticeWeek):MM/dd/yyyy}."
                    + " If you'd rather it didn't, choose Keep it off on your evidence on the website."
                    : "")
                : $"The group declined this submission: {submission.RejectionReason}",
            [submission.SubmittedByAppUserId], userId, ct);

        return Ok(await ToRecordAsync(db, submission.Id, ct));
    }

    // ── the public record ─────────────────────────────────────────────────────

    /// <summary>Accepted evidence at a public event — the visitor half of the public record.</summary>
    [HttpGet("accepted")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<EvidenceSubmissionRecord>>> Accepted(
        Guid eventId, CancellationToken ct)
    {
        await using var db = await _db.CreateDbContextAsync(ct);

        // Anonymous, so the event's own publicity is the gate — a private event's accepted
        // submissions are not served here regardless of their state — and findings from a private home
        // go only to the people who were there (10/25/2026).
        if (!await Services.Events.EventFindings.MaySeeAsync(db, eventId, GetCurrentUserId(), ct)) return NotFound();

        return Ok(await RankedAcceptedAsync(db, eventId, ct));
    }

    /// <summary>
    /// An event's accepted evidence, most positive votes first and then the earliest caught (Ben's
    /// scenario, 10/21/2026: "ranked by number of positive votes then by the time of the evidence").
    /// </summary>
    /// <remarks>
    /// "The time of the evidence" is when it was recorded, read from the file; a file that says
    /// nothing falls back to when it was offered. Shared with the CMS evidence section and the app.
    /// </remarks>
    internal static async Task<List<EvidenceSubmissionRecord>> RankedAcceptedAsync(
        BenDataContext db, Guid calendarEventId, CancellationToken ct)
    {
        var accepted = await ProjectAsync(db.EventEvidenceSubmissions.AsNoTracking()
            .Where(s => s.OrgCalendarEventId == calendarEventId
                     && s.Status == EvidenceSubmissionStatus.Accepted), ct);

        var files = accepted.Select(a => a.UploadFileId).ToList();
        var votes = await HostedEventEvidence.PositiveVotesAsync(db, files, ct);
        var caught = await HostedEventEvidence.CaughtAsync(db, files, ct);

        return [.. HostedEventEvidence.Rank(
            accepted.Select(a => a with
            {
                PositiveVotes = votes.GetValueOrDefault(a.UploadFileId),
                CaughtAtUtc = caught.TryGetValue(a.UploadFileId, out var at) ? at : null,
                // The guest's say over the place's page is between them and the organizers, not for the public list.
                OnPlaceChosenUtc = null,
                PlaceOptOutUtc = null,
            }),
            a => a.PositiveVotes,
            a => a.CaughtAtUtc ?? a.DateCreated)];
    }

    /// <summary>
    /// Streams one ACCEPTED submission's bytes anonymously, or 404.
    /// </summary>
    /// <remarks>
    /// The gate runs entirely on the review state before any file row is read — the
    /// authors-see-what-visitors-cannot rule's mechanical half: the public event page is read
    /// signed out, so the bytes must be too, and only acceptance opens them. A pending or
    /// rejected submission, or any submission at a private event, is a 404 indistinguishable
    /// from an id that never existed.
    /// </remarks>
    [HttpGet("{submissionId:guid}/file")]
    [AllowAnonymous]
    public async Task<IActionResult> FileBytes(Guid eventId, Guid submissionId, CancellationToken ct)
    {
        await using var db = await _db.CreateDbContextAsync(ct);

        // The public route: an accepted submission at an event whose findings this reader may see — anybody at
        // a public event, only the people who were there at a private home (10/25/2026).
        var allowed = await db.EventEvidenceSubmissions.AsNoTracking()
                          .AnyAsync(s => s.Id == submissionId
                                      && s.OrgCalendarEventId == eventId
                                      && s.Status == EvidenceSubmissionStatus.Accepted, ct)
                      && await Services.Events.EventFindings.MaySeeAsync(db, eventId, GetCurrentUserId(), ct);

        // The archive route: published by its photographer to the place's public record, and not
        // currently held. Independent of the operator's verdict — see ArchiveEvidencePublication.
        if (!allowed)
            allowed = await Controllers.Public.ArchiveEvidencePublication.MayServeAsync(db, submissionId, ct);

        // And the owner's route, whatever the verdict (Ben, 2026-08-31). Until this, a guest whose
        // evidence was pending or declined had NO way to reach their own photograph through the
        // site: they had handed over the only copy the product would show them, and a decline made
        // it unreachable. The operator curates what the EVENT publishes; they do not thereby come
        // to own what somebody else photographed.
        if (!allowed && GetCurrentUserId() is var userId && userId != Guid.Empty)
        {
            allowed = await db.EventEvidenceSubmissions.AsNoTracking()
                .AnyAsync(s => s.Id == submissionId
                            && s.OrgCalendarEventId == eventId
                            && s.SubmittedByAppUserId == userId, ct);
        }

        if (!allowed) return NotFound();

        var file = await db.EventEvidenceSubmissions.AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => s.UploadFile)
            .FirstAsync(ct);

        if (!string.IsNullOrEmpty(file.StoragePath))
        {
            var stream = await _fileStorage.OpenReadAsync(file.StoragePath, ct);
            // enableRangeProcessing: a player asks for the piece it needs; without it Safari will not start at all and nothing can seek (2026-09-17).
            return File(stream, file.ContentType, file.FileName, enableRangeProcessing: true);
        }

        return file.FileData is not null
            ? File(file.FileData, file.ContentType, file.FileName)
            : NotFound();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    /// <summary>Attendance: a confirmed invite for this event, or being on the group's roster.</summary>
    private async Task<bool> AttendedAsync(
        BenDataContext db, Guid eventId, Guid orgId, Guid userId, CancellationToken ct)
    {
        if (await db.EventAttendanceInvites.AnyAsync(i =>
                i.OrgCalendarEventId == eventId && i.ConfirmedByAppUserId == userId, ct))
            return true;

        return await IsOrgMemberAsync(db, orgId, userId, ct);
    }

    /// <summary>Whether the caller may take <paramref name="action"/> on the group's calendar.</summary>
    /// <remarks>
    /// <para>The review queue and the verdict on a submission used to ask bare membership. Accepting
    /// a submission at a public event <b>makes the attendee's file public</b> — a publication
    /// decision, taken in the group's name, that every member could make regardless of what they
    /// had been granted.</para>
    ///
    /// <para>Events live under the Calendar area (<c>OrgCalendar</c>), so that is the grant asked
    /// for: reading the queue is Read, deciding a submission is Update.</para>
    ///
    /// <para><b>This does not replace <see cref="IsOrgMemberAsync"/>,</b> which stays for
    /// <see cref="AttendedAsync"/> — being on the roster counts as having attended the group's own
    /// event, and that genuinely is a question about belonging, not about permission. The two were
    /// one helper serving both purposes, which is how the wrong one ended up guarding the
    /// verdict.</para>
    /// </remarks>
    private Task<bool> MayAsync(Guid orgId, OrganizationSecurityAction action, CancellationToken ct)
        => User.IsInRole(Ben.Data.Common.Constants.RoleNames.SuperAdmin)
            ? Task.FromResult(true)
            : _security.MayAsync(GetCurrentUserId(), orgId,
                  OrganizationPermissionArea.Calendar, action, ct);

    // SuperAdmin first, membership second — see CaseFileController.IsOrgMember for why.
    private async Task<bool> IsOrgMemberAsync(BenDataContext db, Guid orgId, Guid userId, CancellationToken ct)
        => User.IsInRole(Ben.Data.Common.Constants.RoleNames.SuperAdmin)
        || await db.OrganizationUserMemberships.AnyAsync(m =>
            m.OrganizationId == orgId && m.AppUserId == userId && m.IsActive, ct);

    private static async Task<List<EvidenceSubmissionRecord>> ProjectAsync(
        IQueryable<EventEvidenceSubmission> query, CancellationToken ct) =>
        await query.Select(s => new EvidenceSubmissionRecord(
            s.Id, s.OrgCalendarEventId, s.OrgCalendarEvent.Title,
            s.SubmittedByAppUser.DisplayName ?? s.SubmittedByAppUser.UserName ?? "Attendee",
            s.UploadFileId, s.UploadFile.FileName, s.UploadFile.ContentType,
            s.Note, s.Status, s.RejectionReason, s.DateCreated,
            s.PublishedToPlaceAtUtc,
            // Whether the button should be offered at all. Computed here rather than in the page,
            // because "is there an archive to contribute to" is a fact about the event, and a page
            // deciding it for itself is how a screen comes to offer what the server refuses.
            s.OrgCalendarEvent.PlaceId != null
                && s.OrgCalendarEvent.Place!.Kind == PlaceKind.PublicLocation,
            // Item 233: how long it has left, and whether somebody stopped the clock.
            s.UploadFile.ExpiresAtUtc,
            s.UploadFile.KeptAtUtc != null,
            0, null,
            s.OnPlaceChosenUtc,
            s.PlaceOptOutUtc)).ToListAsync(ct);

    private static async Task<EvidenceSubmissionRecord> ToRecordAsync(
        BenDataContext db, Guid id, CancellationToken ct) =>
        (await ProjectAsync(db.EventEvidenceSubmissions.AsNoTracking().Where(s => s.Id == id), ct)).Single();
}
