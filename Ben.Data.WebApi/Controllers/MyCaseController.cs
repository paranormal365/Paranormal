using Ben.Data.Common.Helpers;
using Ben.Data.Common.Text;
using AutoMapper;
using Ben.Data.Common.Enums;
using Ben.Data.Common.Interfaces;
using Ben.Data.Source.Context;
using Ben.Data.Source.Entities;
using Ben.Data.WebApi.Services;
using Ben.Service.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ben.Data.WebApi.Controllers;

/// <summary>
/// Client-facing case dashboard. All routes require authentication as the case's client.
/// Cases are identified by the ClientRequest that originated them; the requesting user
/// is considered the primary client for that case.
/// </summary>
[ApiController]
[Route("api/my-cases")]
[Authorize]
public sealed class MyCaseController : BenControllerBase
{
    private readonly IDbContextFactory<BenDataContext> _db;
    private readonly IMapper _mapper;
    private readonly IFileStorageService _fileStorage;
    private readonly FileMetadataExtractorService _metadataExtractor;
    private readonly IAuditLogService _auditLog;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MyCaseController> _logger;

    /// <summary>For the formatted copy of a client's message (2026-09-14) — see CaseMessageBodies.</summary>
    private readonly Services.ICmsMarkupSanitizer _sanitizer;

    /// <summary>Makes the cards for links in a client's message once it is saved (2026-09-14).</summary>
    private readonly Ben.Data.WebApi.Services.LinkPreviews.ILinkPreviewWarmer _previews;

    /// <summary>
    /// Where an invitation's letter goes: into the same save as the invite it carries (item 239b).
    /// </summary>
    private readonly Services.IOutboxEmailQueue _outbox;

    // Fixed Guid for the 'Case Evidence' upload file type seeded by UploadFileTypeSeeder
    private static readonly Guid EvidenceFileTypeId = new("20000000-0000-0000-0000-000000000001");

    public MyCaseController(IDbContextFactory<BenDataContext> db, IMapper mapper,
        IFileStorageService fileStorage, FileMetadataExtractorService metadataExtractor, IAuditLogService auditLog,
        IEmailService emailService, IConfiguration configuration, ILogger<MyCaseController> logger,
        Microsoft.Extensions.Options.IOptions<Ben.Data.Common.SiteIdentity> site,
        Services.PlatformMessageService messages,
        Services.IMediaIngestService mediaIngest,
        Services.ICmsMarkupSanitizer sanitizer,
        Ben.Data.WebApi.Services.LinkPreviews.ILinkPreviewWarmer previews,
        Services.IOutboxEmailQueue outbox)
    {
        _sanitizer = sanitizer;
        _previews = previews;
        _outbox = outbox;
        _db = db; _mapper = mapper; _fileStorage = fileStorage; _metadataExtractor = metadataExtractor; _auditLog = auditLog;
        _emailService = emailService; _configuration = configuration; _logger = logger;
        _site = site.Value;
        _messages = messages;
        _mediaIngest = mediaIngest;
    }

    private readonly Services.IMediaIngestService _mediaIngest;

    private readonly Services.PlatformMessageService _messages;

    private readonly Ben.Data.Common.SiteIdentity _site;

    /// <summary>
    /// Returns all active cases the current user can access as a client — either as the
    /// originating (primary) client, or as a secondary co-client via <see cref="CaseClientAccess"/>
    /// (including one accepted through a sub-client invite, item #4). Previously only checked
    /// primary-client ownership, so a co-client's grant was inert for browsing — they could act on
    /// individual occurrences (which already checked <see cref="IsCaseClient"/>) but never actually
    /// see the case here or on its detail page; fixed as a follow-up surfaced while adding invites.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ClientCaseListItem>>> GetMyCases(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        var accessibleCaseIds = new HashSet<Guid>();
        accessibleCaseIds.UnionWith(await db.Cases.AsNoTracking()
            .Where(c => c.ClientRequest != null && c.ClientRequest.AppUserId == userId)
            .Select(c => c.Id).ToListAsync(ct));
        accessibleCaseIds.UnionWith(await db.CaseClientAccesses.AsNoTracking()
            .Where(a => a.AppUserId == userId).Select(a => a.CaseId).ToListAsync(ct));

        var cases = await db.Cases.AsNoTracking()
            .Include(c => c.ClientRequest)
            .Include(c => c.CaseManagerAppUser)
            .Where(c => accessibleCaseIds.Contains(c.Id) && c.Status != CaseStatus.Proposed)
            .OrderByDescending(c => c.DateCaseOpened)
            .ToListAsync(ct);

        // Fetch next upcoming investigation per case in a single query
        var caseIds    = cases.Select(c => c.Id).ToList();
        var now        = DateTime.UtcNow;
        // This is a client's list of their own cases, so a case-less investigation has no place in
        // it by definition — the null check narrows the type and states that intent at once.
        var nextInvMap = await db.Investigations.AsNoTracking()
            .Where(i => i.CaseId != null
                     && caseIds.Contains(i.CaseId.Value)
                     && i.ScheduledDateTime >= now
                     && i.Status == InvestigationStatus.Scheduled)
            .GroupBy(i => i.CaseId!.Value)
            .Select(g => new { CaseId = g.Key, Next = g.Min(i => i.ScheduledDateTime) })
            .ToDictionaryAsync(x => x.CaseId, x => (DateTime?)x.Next, ct);

        return Ok(cases.Select(c => new ClientCaseListItem(
            CaseId:                  c.Id,
            CaseReference:           $"#{c.CaseYear}-{c.OrgCaseNumber:D3}",
            Title:                   c.Title,
            City:                    c.City,
            State:                   c.State,
            Status:                  c.Status,
            CaseManagerDisplayName:  c.CaseManagerAppUser?.DisplayName,
            DateCaseOpened:          c.DateCaseOpened,
            NextInvestigationDate:   nextInvMap.GetValueOrDefault(c.Id),
            ClientRequestId:         c.ClientRequestId)));
    }

    /// <summary>
    /// Returns full case detail for the client: header, client-accessible timeline
    /// entries, and upcoming investigations.
    /// </summary>
    [HttpGet("{caseId:guid}")]
    public async Task<ActionResult<ClientCaseDetail>> GetMyCase(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);

        // Same access rule as GetMyCases — primary client OR a secondary co-client grant. See that
        // method's doc comment for why this changed.
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var c = await db.Cases.AsNoTracking()
            .Include(x => x.ClientRequest)
            .Include(x => x.CaseManagerAppUser)
            // The client's own reports, plus anything the org deliberately shared with them.
            // Previously this was "your own reports, plus public Evidence" — which meant an
            // investigator had no way to tell a client anything without publishing it to the world,
            // and notes written *for* the client were invisible to them.
            .Include(x => x.TimelineEntries.Where(e =>
                e.EntryType == CaseTimelineEntryType.ClientReport ||
                e.Visibility >= CaseTimelineVisibility.Client)
                .OrderBy(e => e.EventDateTime ?? e.DateCreated)
                .ThenBy(e => e.DateCreated).ThenBy(e => e.Id))
                .ThenInclude(e => e.Files)
                .ThenInclude(f => f.UploadFile)
            // Separate Include chain: ThenInclude above has walked down into Files, so the tag
            // collection has to be reached from TimelineEntries again or it silently comes back
            // empty — the projection reads it without complaint and the client sees no tags.
            .Include(x => x.TimelineEntries)
                .ThenInclude(e => e.ExperienceTypes)
            .FirstOrDefaultAsync(x => x.Id == caseId, ct);

        if (c is null) return NotFound();

        var investigations = await db.Investigations.AsNoTracking()
            .Where(i => i.CaseId == caseId && i.Status != InvestigationStatus.Cancelled)
            .OrderBy(i => i.ScheduledDateTime)
            .ToListAsync(ct);

        var unreadCount = await db.CaseMessages
            .CountAsync(m => m.CaseId == caseId && m.SenderSide == CaseMessageSide.Organization && !m.IsReadByClient, ct);

        var occurrences = c.TimelineEntries.Select(e => new ClientCaseOccurrence(
            Id:            e.Id,
            EntryType:     e.EntryType,
            EventDateTime: e.EventDateTime,
            Title:         e.Title,
            // Plain, for the same reason Description above is: the app draws this with Text.
            // GroupCaseView already strips tags here with PlainText.from; CaseDetailView did not,
            // so a client saw what a member did not (2026-09-20).
            Body:          PlainTextHtml.ToText(e.Body),
            BodyHtml:      e.Body,
            // Now that org-authored entries can reach this list, the client needs to know which
            // ones are theirs. Without it an investigator's note reads as something they wrote.
            FromInvestigators: e.AuthorAppUserId != userId,
            DateCreated:   e.DateCreated,
            Files:         e.Files.Select(f => new OccurrenceFileItem(
                f.UploadFileId, f.UploadFile.FileName, f.UploadFile.ContentType, f.UploadFile.FileSize)).ToList(),
            ExperienceTypeIds: e.ExperienceTypes.Select(t => t.ExperienceTypeId).ToList())).ToList();

        // Compute cancellation deadline — requires org's primary address coordinates
        var orgAddr = await db.OrganizationAddresses.AsNoTracking()
            .Where(a => a.OrganizationId == c.OrganizationId && a.Latitude != null && a.Longitude != null)
            .OrderBy(a => a.DateCreated)
            .FirstOrDefaultAsync(ct);

        double distMiles = 0.0;
        if (c.Latitude.HasValue && c.Longitude.HasValue && orgAddr?.Latitude != null && orgAddr.Longitude != null)
            distMiles = HaversineDistanceMiles((double)c.Latitude, (double)c.Longitude, (double)orgAddr.Latitude, (double)orgAddr.Longitude);

        // The case's clock and each visit's, so a client can read a visit in the place's time or
        // their own (2026-09-28): the visit's own zone, else the case's, else the group's.
        var groupZone = await db.Organizations.AsNoTracking().Where(o => o.Id == c.OrganizationId)
            .Select(o => o.TimeZoneId).FirstOrDefaultAsync(ct);
        var caseZone = Zones.Effective(c.TimeZoneId, groupZone);

        var invItems = investigations.Select(i => new ClientCaseInvestigation(
            Id:                     i.Id,
            Title:                  i.Title,
            ScheduledDateTime:      i.ScheduledDateTime,
            EndDateTime:            i.EndDateTime,
            Location:               i.Location,
            Status:                 i.Status,
            EvidenceDueDate:        i.EvidenceDueDate,
            CancellationDeadlineUtc: i.Status == InvestigationStatus.Scheduled
                ? Ben.Data.Common.Helpers.InvestigationCancellationHelper.CancellationDeadlineUtc(i.ScheduledDateTime, distMiles)
                : null,
            TimeZoneId: Zones.Effective(i.TimeZoneId, caseZone))).ToList();

        return Ok(new ClientCaseDetail(
            CaseId:                  c.Id,
            CaseReference:           $"#{c.CaseYear}-{c.OrgCaseNumber:D3}",
            Title:                   c.Title,
            City:                    c.City,
            State:                   c.State,
            Status:                  c.Status,
            Description:             PlainTextHtml.ToText(c.Description),
            DescriptionHtml:         c.Description,
            CaseManagerDisplayName:  c.CaseManagerAppUser?.DisplayName,
            DateCaseOpened:          c.DateCaseOpened,
            DateCaseClosed:          c.DateCaseClosed,
            Occurrences:             occurrences,
            Investigations:          invItems,
            UnreadMessageCount:      unreadCount,
            IsPrimaryClient:         c.ClientRequest?.AppUserId == userId,
            Contacts: await Entities.CaseContactController.ResolveAsync(db, c.OrganizationId, caseId, ct),
            TimeZoneId:              caseZone));
    }

    /// <summary>
    /// Logs a new occurrence (ClientReport timeline entry) on the client's case.
    /// Created OrgOnly; the case manager decides whether to share it further.
    /// </summary>
    [HttpPost("{caseId:guid}/occurrences")]
    public async Task<ActionResult<CaseTimelineEntryRecord>> LogOccurrence(
        Guid caseId, [FromBody] LogOccurrenceRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var entry = new CaseTimelineEntry
        {
            Id                 = Guid.NewGuid(),
            CaseId             = caseId,
            AuthorAppUserId    = userId,
            EntryType          = CaseTimelineEntryType.ClientReport,
            EventDateTime      = request.EventDateTime,
            Title              = request.Title?.Trim(),
            // SANITIZED, because a timeline entry's body is rendered as markup on the group's own
            // case screen (CaseTimeline.razor). Stored with only a Trim, this was a path from a
            // client's form straight to a MarkupString in front of an investigator — the same gap
            // the case description had before beta feedback closed it (2026-09-20).
            Body               = Entities.CaseController.CleanDescription(request.Body, _sanitizer),
            // The client always sees their own reports via the EntryType clause, so OrgOnly here
            // means "not shared onward", not "hidden from its author".
            Visibility         = CaseTimelineVisibility.OrgOnly,
            IpAddress          = HttpContext.Connection.RemoteIpAddress?.ToString(),
            DateCreated        = DateTime.UtcNow,
            CreatedByAppUserId = userId,
        };
        // The tags are checked before anything is saved. Checked after, a bad tag answered 400 for an entry
        // that had been saved, and the client's retry saved it again (site audit, 10/09/2026).
        if (!await ExperienceTypesExistAsync(db, request.ExperienceTypeIds, ct))
            return BadRequest("One or more experience types do not exist.");

        db.CaseTimelineEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        if (!await ApplyExperienceTagsAsync(db, entry.Id, request.ExperienceTypeIds, ct))
            return BadRequest("One or more experience types do not exist.");

        _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(CaseTimelineEntry), entry.Id, entry, userId, AppSources.WebApi));

        var loaded = await db.CaseTimelineEntries.AsNoTracking()
            .Include(e => e.AuthorAppUser)
            .Include(e => e.ExperienceTypes)
            .FirstAsync(e => e.Id == entry.Id, ct);
        return Ok(_mapper.Map<CaseTimelineEntryRecord>(loaded));
    }

    /// <summary>Updates an occurrence the client previously logged.</summary>
    [HttpPut("{caseId:guid}/occurrences/{entryId:guid}")]
    public async Task<ActionResult<CaseTimelineEntryRecord>> UpdateOccurrence(
        Guid caseId, Guid entryId, [FromBody] LogOccurrenceRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        var before = await db.CaseTimelineEntries.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entryId && e.CaseId == caseId
                && e.AuthorAppUserId == userId
                && e.EntryType == CaseTimelineEntryType.ClientReport, ct);
        var entry = await db.CaseTimelineEntries
            .Include(e => e.Case).ThenInclude(c => c.ClientRequest)
            .FirstOrDefaultAsync(e => e.Id == entryId && e.CaseId == caseId
                && e.AuthorAppUserId == userId
                && e.EntryType == CaseTimelineEntryType.ClientReport, ct);
        if (entry is null || before is null) return NotFound();
        if (!await IsCaseClient(db, caseId, userId, ct)) return Forbid();

        if (request.ExperienceTypeIds is not null && !await ExperienceTypesExistAsync(db, request.ExperienceTypeIds, ct))
            return BadRequest("One or more experience types do not exist.");

        entry.EventDateTime      = request.EventDateTime;
        entry.Title              = request.Title?.Trim();
        entry.Body               = Entities.CaseController.CleanDescription(request.Body, _sanitizer);
        entry.DateUpdated        = DateTime.UtcNow;
        entry.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);

        // Null means "not supplied, leave the tags alone" — the edit dialog always sends them, but
        // an older client that doesn't know about tags must not silently strip them.
        if (request.ExperienceTypeIds is not null
            && !await ApplyExperienceTagsAsync(db, entry.Id, request.ExperienceTypeIds, ct))
            return BadRequest("One or more experience types do not exist.");

        _ = TryAuditAsync(_auditLog.LogUpdateAsync(nameof(CaseTimelineEntry), entry.Id, before, entry, userId, AppSources.WebApi));

        var loaded = await db.CaseTimelineEntries.AsNoTracking()
            .Include(e => e.AuthorAppUser)
            .Include(e => e.ExperienceTypes)
            .FirstAsync(e => e.Id == entry.Id, ct);
        return Ok(_mapper.Map<CaseTimelineEntryRecord>(loaded));
    }

    /// <summary>
    /// Replaces an entry's experience tags with the supplied set. Returns false when any id isn't
    /// a real experience type, in which case nothing is written.
    /// </summary>
    /// <remarks>
    /// Ids are validated rather than trusted: they arrive from the client and land in a foreign
    /// key, so an unchecked bad value is either a 500 from the database or a dangling tag.
    /// Replace-not-merge because the picker submits the full selection — unticking a tag has to
    /// be able to remove it.
    /// </remarks>
    /// <summary>A visit's time as people at the place read it: in the investigation's zone, else its case's, else its group's.</summary>
    internal static async Task<string> VisitTimeAsync(BenDataContext db, Guid investigationId, DateTime utc, CancellationToken ct)
    {
        var chain = await db.Investigations.AsNoTracking().Where(i => i.Id == investigationId)
            .Select(i => new[] { i.TimeZoneId, i.Case != null ? i.Case.TimeZoneId : null, i.Organization.TimeZoneId })
            .FirstOrDefaultAsync(ct) ?? [];
        var zone = Ben.Data.Common.Helpers.Zones.Find(chain);
        return $"{Ben.Data.Common.Helpers.Zones.ToZone(utc, zone):MMM d, yyyy h:mm tt} {Ben.Data.Common.Helpers.Zones.Abbreviation(zone, utc)}";
    }

    private static async Task<bool> ExperienceTypesExistAsync(
        BenDataContext db, IReadOnlyList<Guid>? typeIds, CancellationToken ct)
    {
        var wanted = (typeIds ?? []).Distinct().ToList();
        return wanted.Count == 0 || await db.ExperienceTypes.CountAsync(t => wanted.Contains(t.Id), ct) == wanted.Count;
    }

    private static async Task<bool> ApplyExperienceTagsAsync(
        BenDataContext db, Guid entryId, IReadOnlyList<Guid>? typeIds, CancellationToken ct)
    {
        var wanted = (typeIds ?? []).Distinct().ToList();

        if (wanted.Count > 0)
        {
            var realCount = await db.ExperienceTypes.CountAsync(t => wanted.Contains(t.Id), ct);
            if (realCount != wanted.Count) return false;
        }

        var existing = await db.CaseTimelineEntryExperienceTypes
            .Where(t => t.CaseTimelineEntryId == entryId)
            .ToListAsync(ct);

        var untagged = existing.Where(t => !wanted.Contains(t.ExperienceTypeId))
            .Select(t => t.ExperienceTypeId).ToList();

        db.CaseTimelineEntryExperienceTypes.RemoveRange(
            existing.Where(t => !wanted.Contains(t.ExperienceTypeId)));

        foreach (var id in wanted.Where(id => existing.All(t => t.ExperienceTypeId != id)))
        {
            db.CaseTimelineEntryExperienceTypes.Add(new CaseTimelineEntryExperienceType
            {
                CaseTimelineEntryId = entryId,
                ExperienceTypeId    = id,
            });
        }

        await db.SaveChangesAsync(ct);

        // Unticking the last use of a type somebody had to invent takes the type with it, when no
        // human has endorsed it. Otherwise a typed-once mistake sits in everyone's picker for good,
        // and the group that made it has no way to clear it up.
        await TaxonomyCleanup.RemoveOrphanedExperienceTypesAsync(db, untagged, ct);
        return true;
    }

    /// <summary>Deletes an occurrence the client previously logged.</summary>
    [HttpDelete("{caseId:guid}/occurrences/{entryId:guid}")]
    public async Task<IActionResult> DeleteOccurrence(Guid caseId, Guid entryId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        var entry = await db.CaseTimelineEntries
            .Include(e => e.Case).ThenInclude(c => c.ClientRequest)
            .FirstOrDefaultAsync(e => e.Id == entryId && e.CaseId == caseId
                && e.AuthorAppUserId == userId
                && e.EntryType == CaseTimelineEntryType.ClientReport, ct);
        if (entry is null) return NotFound();
        if (!await IsCaseClient(db, caseId, userId, ct)) return Forbid();

        // Read before deleting: the join rows cascade away with the entry, so afterwards there is
        // nothing left to say which types this occurrence was the last user of.
        var taggedTypeIds = await db.CaseTimelineEntryExperienceTypes.AsNoTracking()
            .Where(x => x.CaseTimelineEntryId == entryId)
            .Select(x => x.ExperienceTypeId)
            .ToListAsync(ct);

        db.CaseTimelineEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogDeleteAsync(nameof(CaseTimelineEntry), entry.Id, entry, userId, AppSources.WebApi));

        // Ben's original case, one taxonomy over: invent a word for tonight, mistype it, delete the
        // occurrence — and without this the word outlives the thing it was invented for.
        await TaxonomyCleanup.RemoveOrphanedExperienceTypesAsync(db, taggedTypeIds, ct);
        return NoContent();
    }

    // ── Client report view (published reports only) ────────────────────────────

    [HttpGet("{caseId:guid}/reports")]
    public async Task<ActionResult<IEnumerable<CaseReportSummary>>> GetPublishedReports(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var reports = await db.CaseReports.AsNoTracking()
            .Where(r => r.CaseId == caseId && r.Status == Ben.Data.Common.Enums.CaseReportStatus.Published)
            .OrderByDescending(r => r.PublishedAt)
            .Select(r => new CaseReportSummary(r.Id, r.CaseId, r.Title, r.Status, r.ExpectedDeliveryDate, r.PublishedAt, r.DateCreated))
            .ToListAsync(ct);
        return Ok(reports);
    }

    /// <summary>Streams a published report as a PDF to the client.</summary>
    [HttpGet("{caseId:guid}/reports/{reportId:guid}/pdf")]
    public async Task<IActionResult> GetPublishedReportPdf(Guid caseId, Guid reportId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var report = await db.CaseReports.AsNoTracking()
            .Include(r => r.Sections.OrderBy(s => s.SortOrder))
                .ThenInclude(s => s.Files.OrderBy(f => f.SortOrder))
                    .ThenInclude(f => f.UploadFile)
            // The client's copy has to be the SAME document the org sees. Loading the citations
            // only on the org path would quietly hand the client a report with the field
            // sessions missing.
            .Include(r => r.Sections)
                .ThenInclude(s => s.FieldSessions.OrderBy(f => f.SortOrder))
                    .ThenInclude(f => f.FieldSessionUpload)
                        .ThenInclude(u => u.Files)
            .Include(r => r.Sections)
                .ThenInclude(s => s.FieldSessions)
                    .ThenInclude(f => f.FieldSessionUpload)
                        .ThenInclude(u => u.DocumentUploadFile)
            .FirstOrDefaultAsync(r => r.Id == reportId && r.CaseId == caseId
                && r.Status == Ben.Data.Common.Enums.CaseReportStatus.Published, ct);
        if (report is null) return NotFound();

        // Reuse the static PDF generator from CaseReportController via shared helper
        var readouts = await CaseReportReadouts.ForAsync(report.Sections.SelectMany(x => x.FieldSessions), _fileStorage, ct);
        var pdfBytes = CaseReportPdfGenerator.Generate(report, readouts);
        return File(pdfBytes, "application/pdf", CaseReportPdfGenerator.FileName(report.Title));
    }

    // ── Investigation scheduling (client responds to proposed dates) ───────────

    [HttpGet("{caseId:guid}/schedule-proposals")]
    public async Task<ActionResult<IEnumerable<ScheduleProposalDto>>> GetScheduleProposals(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var proposals = await db.InvestigationScheduleProposals.AsNoTracking()
            .Include(p => p.Slots)
            .Where(p => p.CaseId == caseId && p.Status == Ben.Data.Common.Enums.ScheduleProposalStatus.Pending)
            .OrderByDescending(p => p.DateCreated)
            .ToListAsync(ct);

        return Ok(proposals.Select(ProposalToDto));
    }

    [HttpPost("{caseId:guid}/schedule-proposals/{proposalId:guid}/accept")]
    public async Task<ActionResult<ScheduleProposalDto>> AcceptProposal(
        Guid caseId, Guid proposalId, [FromBody] AcceptProposalRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var proposal = await db.InvestigationScheduleProposals.Include(p => p.Slots)
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.CaseId == caseId
                && p.Status == Ben.Data.Common.Enums.ScheduleProposalStatus.Pending, ct);
        if (proposal is null) return NotFound();

        var slot = proposal.Slots.FirstOrDefault(s => s.Id == request.SlotId);
        if (slot is null) return BadRequest("Slot not found in this proposal.");

        // The group is a column of its own, not read through the case, so it is copied here. It was
        // left out, and the database refused the row: every client's "Accept" answered 500 (site audit,
        // 10/09/2026). The staff-side Convert had already been fixed the same way.
        var orgId = await db.Cases.Where(c => c.Id == caseId).Select(c => c.OrganizationId).FirstAsync(ct);
        var investigation = new Ben.Data.Source.Entities.Investigation
        {
            Id = Guid.NewGuid(), OrganizationId = orgId, CaseId = caseId,
            Title = "Scheduled Investigation",
            ScheduledDateTime = slot.StartDateTime,
            EndDateTime = slot.EndDateTime,
            Status = Ben.Data.Common.Enums.InvestigationStatus.Scheduled,
            Notes = $"Scheduled via date negotiation; client accepted {slot.StartDateTime:MMM d, yyyy h:mm tt}.",
            DateCreated = DateTime.UtcNow, CreatedByAppUserId = userId,
        };
        db.Investigations.Add(investigation);

        proposal.Status = Ben.Data.Common.Enums.ScheduleProposalStatus.AcceptedByClient;
        proposal.AcceptedSlotId = slot.Id;
        proposal.InvestigationId = investigation.Id;
        proposal.ClientRespondedAt = DateTime.UtcNow;
        proposal.DateUpdated = DateTime.UtcNow;
        proposal.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);
        return Ok(ProposalToDto(proposal));
    }

    [HttpPost("{caseId:guid}/schedule-proposals/{proposalId:guid}/counter")]
    public async Task<ActionResult<ScheduleProposalDto>> CounterProposal(
        Guid caseId, Guid proposalId, [FromBody] CounterProposalRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var proposal = await db.InvestigationScheduleProposals.Include(p => p.Slots)
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.CaseId == caseId
                && p.Status == Ben.Data.Common.Enums.ScheduleProposalStatus.Pending, ct);
        if (proposal is null) return NotFound();

        proposal.Status = Ben.Data.Common.Enums.ScheduleProposalStatus.Countered;
        proposal.ClientCounterDateTime = request.PreferredDateTime;
        proposal.ClientResponseNotes = request.Notes?.Trim();
        proposal.ClientRespondedAt = DateTime.UtcNow;
        proposal.DateUpdated = DateTime.UtcNow;
        proposal.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);
        return Ok(ProposalToDto(proposal));
    }

    [HttpPost("{caseId:guid}/schedule-proposals/{proposalId:guid}/decline")]
    public async Task<ActionResult<ScheduleProposalDto>> DeclineProposal(
        Guid caseId, Guid proposalId, [FromBody] DeclineProposalRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var proposal = await db.InvestigationScheduleProposals.Include(p => p.Slots)
            .FirstOrDefaultAsync(p => p.Id == proposalId && p.CaseId == caseId
                && p.Status == Ben.Data.Common.Enums.ScheduleProposalStatus.Pending, ct);
        if (proposal is null) return NotFound();

        proposal.Status = Ben.Data.Common.Enums.ScheduleProposalStatus.Declined;
        proposal.ClientResponseNotes = request.Notes?.Trim();
        proposal.ClientRespondedAt = DateTime.UtcNow;
        proposal.DateUpdated = DateTime.UtcNow;
        proposal.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);
        return Ok(ProposalToDto(proposal));
    }

    private static ScheduleProposalDto ProposalToDto(Ben.Data.Source.Entities.InvestigationScheduleProposal p) => new(
        p.Id, p.CaseId, p.Status, p.Notes, p.AcceptedSlotId,
        p.ClientCounterDateTime, p.ClientResponseNotes, p.ClientRespondedAt,
        p.InvestigationId, p.DateCreated,
        p.Slots.OrderBy(s => s.SortOrder).Select(s => new SlotDto(s.Id, s.StartDateTime, s.EndDateTime, s.SortOrder)).ToList());

    // ── Occurrence file attachments ────────────────────────────────────────────

    /// <summary>Attaches a file to an occurrence. Saved to cases/{caseId}/... path.</summary>
    [HttpPost("{caseId:guid}/occurrences/{entryId:guid}/files")]
    [Consumes("multipart/form-data")]
    [DisableRequestSizeLimit]
    [RequestFormLimits(MultipartBodyLengthLimit = Ben.Data.WebApi.Services.UploadLimitsReader.FormCeilingBytes)]
    public async Task<ActionResult<OccurrenceFileItem>> AttachFile(
        Guid caseId, Guid entryId, IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) return BadRequest("File is empty.");
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var entry = await db.CaseTimelineEntries.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == entryId && e.CaseId == caseId
                && e.AuthorAppUserId == userId, ct);
        if (entry is null) return NotFound();

        var storedName   = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
        var storagePath  = _fileStorage.CaseFilePath(caseId, storedName);
        // Ben's rule (2026-08-24): strip on ANY upload, keep what came off in the metadata table.
        // The ORIGINAL stays untouched; the derivative is what serve paths return (item 179).
        var uploadFileId = Guid.NewGuid();
        IngestedMedia ingested;
        try
        {
            ingested = await _mediaIngest.IngestAsync(file, storagePath, uploadFileId, ct);
        }
        catch (UnreadableImageException ex)
        {
            return BadRequest(ex.Message);
        }

        var uploadFile = new UploadFile
        {
            Id                 = uploadFileId,
            UploadFileTypeId   = EvidenceFileTypeId,
            AppUserId          = userId,
            FileName           = ingested.ServedFileName(file.FileName),
            StoredFileName     = storedName,
            ContentType        = ingested.ServedContentType,
            FileSize           = ingested.ServedFileSize,
            StoragePath        = storagePath,
            IsPublic           = false,
            DateCreated        = DateTime.UtcNow,
            CreatedByAppUserId = userId,
        };
        db.UploadFiles.Add(uploadFile);
        db.UploadFileMetadata.Add(ingested.Metadata);

        var entryFile = new CaseTimelineEntryFile
        {
            Id                   = Guid.NewGuid(),
            CaseTimelineEntryId  = entryId,
            UploadFileId         = uploadFile.Id,
            DateCreated          = DateTime.UtcNow,
            CreatedByAppUserId   = userId,
        };
        db.CaseTimelineEntryFiles.Add(entryFile);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(CaseTimelineEntryFile), entryFile.Id, entryFile, userId, AppSources.WebApi));

        // Metadata extraction fire-and-forget. Reads the stored file rather than capturing the
        // upload's bytes, which would keep the whole thing resident until extraction finished.
        var capturedPath  = storagePath;
        var capturedType  = file.ContentType;
        var capturedId    = uploadFile.Id;
        _ = Task.Run(async () =>
        {
            try
            {
                await using var stored = await _fileStorage.OpenReadAsync(capturedPath, CancellationToken.None);
                var meta = _metadataExtractor.Extract(capturedId, capturedType, stored);
                await using var dbMeta = await _db.CreateDbContextAsync(CancellationToken.None);
                dbMeta.UploadFileMetadata.Add(meta);
                await dbMeta.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Extraction is best-effort — never surface this to the caller — but a silent
                // failure here previously meant a systemic breakage was invisible until someone
                // noticed missing metadata.
                _logger.LogWarning(ex, "Metadata extraction failed for upload file {UploadFileId}", capturedId);
            }
        });

        return Ok(new OccurrenceFileItem(uploadFile.Id, uploadFile.FileName, uploadFile.ContentType, uploadFile.FileSize));
    }

    /// <summary>Removes a file attachment from an occurrence and deletes the stored file.</summary>
    [HttpDelete("{caseId:guid}/occurrences/{entryId:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> DetachFile(Guid caseId, Guid entryId, Guid fileId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var link = await db.CaseTimelineEntryFiles
            .Include(f => f.UploadFile)
            .FirstOrDefaultAsync(f => f.CaseTimelineEntryId == entryId && f.UploadFileId == fileId, ct);
        if (link is null) return NotFound();
        // Verify the entry belongs to this client's case
        if (!await db.CaseTimelineEntries.AnyAsync(e => e.Id == entryId && e.CaseId == caseId && e.AuthorAppUserId == userId, ct))
            return Forbid();

        var storagePath = link.UploadFile.StoragePath;
        db.CaseTimelineEntryFiles.Remove(link);
        db.UploadFiles.Remove(link.UploadFile);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogDeleteAsync(nameof(CaseTimelineEntryFile), link.Id, link, userId, AppSources.WebApi));

        if (storagePath is not null)
            await _fileStorage.DeleteAsync(storagePath, ct);

        return NoContent();
    }

    // ── Case messages ──────────────────────────────────────────────────────────

    /// <summary>Returns all messages for this case and marks org messages as read by the client.</summary>
    [HttpGet("{caseId:guid}/messages")]
    public async Task<ActionResult<IEnumerable<CaseMessageRecord>>> GetMessages(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var messages = await db.CaseMessages.AsNoTracking()
            .Include(m => m.AuthorAppUser)
            .Where(m => m.CaseId == caseId)
            .OrderBy(m => m.DateCreated)
            .ToListAsync(ct);

        // Mark unread org messages as read now that the client is viewing
        var unread = await db.CaseMessages
            .Where(m => m.CaseId == caseId && m.SenderSide == CaseMessageSide.Organization && !m.IsReadByClient)
            .ToListAsync(ct);
        if (unread.Count > 0)
        {
            unread.ForEach(m => m.IsReadByClient = true);
            await db.SaveChangesAsync(ct);
        }

        return Ok(messages.Select(ToRecord));
    }

    /// <summary>Posts a new message from the client to the org.</summary>
    [HttpPost("{caseId:guid}/messages")]
    public async Task<ActionResult<CaseMessageRecord>> PostMessage(
        Guid caseId, [FromBody] PostCaseMessageRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        // Body, BodyHtml, or both — see CaseMessageBodies for why Body stays plain text.
        if (Services.CaseMessageBodies.Normalise(request.Body, request.BodyHtml, _sanitizer) is not { } bodies)
            return BadRequest("Type a message first.");

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var msg = new Ben.Data.Source.Entities.CaseMessage
        {
            Id                = Guid.NewGuid(),
            CaseId            = caseId,
            AuthorAppUserId   = userId,
            Body              = bodies.Body,
            BodyHtml          = bodies.BodyHtml,
            SenderSide        = CaseMessageSide.Client,
            IsReadByClient    = true,
            IsReadByOrg       = false,
            DateCreated       = DateTime.UtcNow,
            CreatedByAppUserId = userId,
        };
        db.CaseMessages.Add(msg);
        await db.SaveChangesAsync(ct);
        _previews.WarmFrom(msg.Body, msg.BodyHtml, userId);

        await db.Entry(msg).Reference(m => m.AuthorAppUser).LoadAsync(ct);
        return Ok(ToRecord(msg));
    }

    /// <summary>
    /// The person whose request opened the case. Moving the case to another group, and the consent to
    /// share its history that goes with it, is theirs alone; a co-client could do both until the site
    /// audit of 10/09/2026, while every other primary-only action already asked this.
    /// </summary>
    private static Task<bool> IsPrimaryClient(Ben.Data.Source.Context.BenDataContext db, Guid caseId, Guid userId, CancellationToken ct)
        => db.Cases.AnyAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);

    // ── Reassignment of a paused case (item 84) ───────────────────────────────

    public sealed record ReassignCaseRequest(
        Guid ToOrganizationId, bool ShareHistory, bool ShareInvestigations, string? Note);

    /// <summary>
    /// Asks a new organization to take this paused case — the client's half of the two keys.
    /// </summary>
    /// <remarks>
    /// <para>Only a PAUSED case, and only its client. The consent flags are the client's alone:
    /// findings are dual-owned by the original group and the client, which is exactly why the
    /// original group's permission is not sought — the client sharing their own case's material
    /// onward is theirs to decide. The receiving organization turns the second key by accepting,
    /// and only then does anything move.</para>
    ///
    /// <para>The case STAYS paused while the proposal is pending — unlike the org-initiated flow,
    /// which marks Transferred immediately. Paused already says everything true about the case,
    /// and a rejection should leave no state to clean up.</para>
    /// </remarks>
    [HttpPost("{caseId:guid}/reassign")]
    public async Task<IActionResult> ReassignCase(
        Guid caseId, [FromBody] ReassignCaseRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsPrimaryClient(db, caseId, userId, ct)) return NotFound();

        var c = await db.Cases.FirstOrDefaultAsync(x => x.Id == caseId, ct);
        if (c is null) return NotFound();

        if (c.Status != CaseStatus.Paused)
            return BadRequest("Only a paused case can be moved to a new organization.");

        if (c.OrganizationId == request.ToOrganizationId)
            return BadRequest("That is the organization the case is already with.");

        if (!await db.Organizations.AnyAsync(o => o.Id == request.ToOrganizationId, ct))
            return BadRequest("That organization does not exist.");

        if (await db.CaseTransferLogs.AnyAsync(l =>
                l.CaseId == caseId && l.Status == CaseTransferStatus.Pending, ct))
            return BadRequest("A move is already waiting for an answer. Cancel it first, or wait.");

        // ── Item 167, the RECEIVING end only ─────────────────────────────────────
        // The case is the client's, so the CURRENT group's plan never blocks their move —
        // a free plan must not hold a client's case hostage. But the destination is a group
        // choosing to take on transferred work, and that is exactly what its plan governs.
        // Told at pick time rather than left to fail at the group's accept.
        var (receiverMay, receiverTier) = await Ben.Data.Source.Services.TierAreaResolution
            .HasCapabilityAsync(db, request.ToOrganizationId, Ben.Data.Common.Enums.TierCapability.CaseTransfers, ct);
        if (!receiverMay)
            return BadRequest(
                $"That group's plan{(receiverTier is null ? "" : $" ({receiverTier})")} does not include case "
                + "transfers, so they cannot take this case on. Pick a different group, or ask them about upgrading.");

        // Item 184, receiver end only, same as the transfer gate above: the client's move is
        // never blocked by their CURRENT group's plan, but the destination must be a group
        // whose plan covers private-residence work when this case is private.
        if (c.IsPrivateEngagement
            && await Ben.Data.WebApi.Services.PrivateCaseGate.RefusalForOtherAsync(db, request.ToOrganizationId, ct) is { } noPrivate)
            return BadRequest(noPrivate + " Pick a different group, or ask them about upgrading.");

        db.CaseTransferLogs.Add(new CaseTransferLog
        {
            Id                  = Guid.NewGuid(),
            CaseId              = caseId,
            FromOrganizationId  = c.OrganizationId,
            ToOrganizationId    = request.ToOrganizationId,
            ProposedByAppUserId = userId,
            ProposedByClient    = true,
            ShareHistory        = request.ShareHistory,
            ShareInvestigations = request.ShareInvestigations,
            Status              = CaseTransferStatus.Pending,
            TransferReason      = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            DateProposed        = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(ct);

        // The receiving group's admins hear about it — without this, the request sits in a table
        // nobody reads, which is the write-only-feature shape this codebase keeps finding.
        var admins = await db.OrganizationUserMemberships.AsNoTracking()
            .Where(m => m.OrganizationId == request.ToOrganizationId && m.IsActive
                     && (m.Role == OrganizationMemberRole.Owner || m.Role == OrganizationMemberRole.Administrator))
            .Select(m => m.AppUserId)
            .ToListAsync(ct);

        await _messages.SendAsync(
            "A client would like to move their case to your group",
            $"A client has asked your group to take over their case \"{c.Title}\".\n\n"
          + "Review it under your group's Cases → Incoming, where you can accept or decline. "
          + "What you will be able to see of the previous group's work depends on what the "
          + "client chose to share.",
            admins, userId, ct);

        return NoContent();
    }

    /// <summary>Withdraws the client's own pending move. The case was never anything but Paused.</summary>
    [HttpDelete("{caseId:guid}/reassign")]
    public async Task<IActionResult> CancelReassign(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsPrimaryClient(db, caseId, userId, ct)) return NotFound();

        var pending = await db.CaseTransferLogs.FirstOrDefaultAsync(l =>
            l.CaseId == caseId && l.Status == CaseTransferStatus.Pending && l.ProposedByClient, ct);
        if (pending is null) return NotFound("There is no pending move to withdraw.");

        pending.Status        = CaseTransferStatus.Cancelled;
        pending.DateResponded = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return NoContent();
    }

    /// <summary>The client's view of their pending move, if any.</summary>
    [HttpGet("{caseId:guid}/reassign")]
    public async Task<ActionResult<PendingReassignRecord?>> GetReassign(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var pending = await db.CaseTransferLogs.AsNoTracking()
            .Where(l => l.CaseId == caseId && l.Status == CaseTransferStatus.Pending && l.ProposedByClient)
            .Select(l => new PendingReassignRecord(
                l.Id, l.ToOrganization.Name, l.ShareHistory, l.ShareInvestigations, l.DateProposed))
            .FirstOrDefaultAsync(ct);

        return Ok(pending);
    }

    public sealed record PendingReassignRecord(
        Guid LogId, string ToOrganizationName, bool ShareHistory, bool ShareInvestigations, DateTime DateProposed);

    private static async Task<bool> IsCaseClient(Ben.Data.Source.Context.BenDataContext db, Guid caseId, Guid userId, CancellationToken ct)
    {
        // Primary client check
        if (await db.Cases.AsNoTracking()
            .Include(c => c.ClientRequest)
            .AnyAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct))
            return true;
        // Secondary co-client check
        return await db.CaseClientAccesses.AsNoTracking()
            .AnyAsync(a => a.CaseId == caseId && a.AppUserId == userId, ct);
    }

    // ── Co-client management ──────────────────────────────────────────────────

    /// <summary>Lists secondary users the primary client has granted access to this case.</summary>
    [HttpGet("{caseId:guid}/co-clients")]
    public async Task<ActionResult<IEnumerable<CoClientItem>>> GetCoClients(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        // Only the primary client can manage co-clients
        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var coClients = await db.CaseClientAccesses.AsNoTracking()
            .Include(a => a.AppUser)
            .Where(a => a.CaseId == caseId)
            .ToListAsync(ct);
        return Ok(coClients.Select(a => new CoClientItem(a.Id, a.AppUserId, a.AppUser.DisplayName ?? a.AppUser.Email!)));
    }

    /// <summary>Primary client grants another registered user access to the case.</summary>
    [HttpPost("{caseId:guid}/co-clients")]
    public async Task<ActionResult<CoClientItem>> AddCoClient(Guid caseId, [FromBody] AddCoClientRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var target = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == request.Email, ct);
        if (target is null) return BadRequest("No account found with that email address.");
        if (target.Id == userId) return BadRequest("You are already the primary client.");
        if (await db.CaseClientAccesses.AnyAsync(a => a.CaseId == caseId && a.AppUserId == target.Id, ct))
            return Conflict("This user already has access.");

        var access = new Ben.Data.Source.Entities.CaseClientAccess
        {
            Id = Guid.NewGuid(), CaseId = caseId, AppUserId = target.Id,
            DateCreated = DateTime.UtcNow, CreatedByAppUserId = userId,
        };
        db.CaseClientAccesses.Add(access);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(Ben.Data.Source.Entities.CaseClientAccess), access.Id, access, userId, AppSources.WebApi));
        return Ok(new CoClientItem(access.Id, target.Id, target.DisplayName ?? target.Email!));
    }

    /// <summary>Primary client revokes a co-client's access.</summary>
    [HttpDelete("{caseId:guid}/co-clients/{accessId:guid}")]
    public async Task<IActionResult> RemoveCoClient(Guid caseId, Guid accessId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var access = await db.CaseClientAccesses.FirstOrDefaultAsync(a => a.Id == accessId && a.CaseId == caseId, ct);
        if (access is null) return NotFound();
        db.CaseClientAccesses.Remove(access);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogDeleteAsync(nameof(Ben.Data.Source.Entities.CaseClientAccess), access.Id, access, userId, AppSources.WebApi));
        return NoContent();
    }

    // ── Sub-client invites (item #4's remaining piece — email invite for people with no account yet) ─

    /// <summary>Returns this case's pending (not accepted/revoked/expired) invites.</summary>
    [HttpGet("{caseId:guid}/invites")]
    public async Task<ActionResult<IEnumerable<CaseClientInviteRecord>>> GetInvites(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var now = DateTime.UtcNow;
        var invites = await db.CaseClientInvites.AsNoTracking()
            .Where(i => i.CaseId == caseId && i.DateAccepted == null && i.DateRevoked == null && i.DateExpires > now)
            .OrderByDescending(i => i.DateCreated)
            .ToListAsync(ct);
        return Ok(invites.Select(ToInviteRecord));
    }

    /// <summary>
    /// The single entry point for adding a secondary user to a case: primary client supplies just
    /// an email. An existing account is linked immediately (identical to the old <see cref="AddCoClient"/>
    /// path — kept alongside, untouched, for any other caller); no account yet mints a 14-day,
    /// revocable invite and — if <see cref="IEmailService.IsConfigured"/> — emails it. Either way
    /// the primary client always gets the invite link back, since email delivery is never
    /// guaranteed (unconfigured in every environment today, and a live send can still fail).
    /// </summary>
    [HttpPost("{caseId:guid}/invites")]
    public async Task<ActionResult<InviteCoClientResult>> InviteCoClient(
        Guid caseId, [FromBody] InviteCoClientRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Email)) return BadRequest("Email is required.");
        var email = request.Email.Trim();

        await using var db = await _db.CreateDbContextAsync(ct);
        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var target = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (target is not null)
        {
            if (target.Id == userId) return BadRequest("You are already the primary client.");
            if (await db.CaseClientAccesses.AnyAsync(a => a.CaseId == caseId && a.AppUserId == target.Id, ct))
                return Conflict("This user already has access.");

            var access = new Ben.Data.Source.Entities.CaseClientAccess
            {
                Id = Guid.NewGuid(), CaseId = caseId, AppUserId = target.Id,
                DateCreated = DateTime.UtcNow, CreatedByAppUserId = userId,
            };
            db.CaseClientAccesses.Add(access);
            await db.SaveChangesAsync(ct);
            _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(Ben.Data.Source.Entities.CaseClientAccess), access.Id, access, userId, AppSources.WebApi));
            return Ok(new InviteCoClientResult(
                LinkedExistingAccount: true,
                CoClient: new CoClientItem(access.Id, target.Id, target.DisplayName ?? target.Email!),
                Invite: null, EmailSent: false));
        }

        // No account yet — revoke any still-pending invite for this exact (case, email) so there's
        // only ever one live token per invitee, then mint a fresh one.
        var priorPending = await db.CaseClientInvites
            .Where(i => i.CaseId == caseId && i.Email == email && i.DateAccepted == null && i.DateRevoked == null)
            .ToListAsync(ct);
        foreach (var prior in priorPending)
        {
            prior.DateRevoked = DateTime.UtcNow;
            prior.UpdatedByAppUserId = userId;
            prior.DateUpdated = DateTime.UtcNow;
        }

        var invite = new Ben.Data.Source.Entities.CaseClientInvite
        {
            Id = Guid.NewGuid(), CaseId = caseId, Email = email,
            Token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            DateExpires = DateTime.UtcNow.AddDays(14),
            DateCreated = DateTime.UtcNow, CreatedByAppUserId = userId,
        };
        db.CaseClientInvites.Add(invite);

        // The letter is queued into THIS context before the save, so the invite, the revocation of
        // any earlier one and the letter carrying the new link are one write (item 239b). Before,
        // the invite was saved first and the letter sent after — so a letter that never got
        // written left a live invite nobody was told about, and because the outbox swallowed its
        // own failure, EmailSent still came back true and the screen never offered the link to
        // copy. EmailSent now means the letter is in the same row set as the invite.
        //
        // Still best effort: the invite succeeds without it and the screen falls back to the
        // copy-link, which is the right rule while there is that fallback.
        //
        // Queued whether or not mail is set up, so it waits in the outbox until it is (readable at
        // /admin/mail meanwhile); but EmailSent says true only when it will actually leave, so a
        // site with no mail still shows the link to copy.
        var emailSent = false;
        try
        {
            var inviter = await db.AppUsers.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            var appBaseUrl = _configuration["AppBaseUrl"]?.TrimEnd('/') ?? string.Empty;
            var inviteLink = $"{appBaseUrl}/invite/{invite.Token}";
            var inviterName = System.Net.WebUtility.HtmlEncode(inviter?.DisplayName ?? "Someone");
            var caseTitle = System.Net.WebUtility.HtmlEncode(primaryClient.Title);
            var subject = $"{inviter?.DisplayName ?? "Someone"} invited you to a case on {_site.Name}";
            var body = $"<p>{inviterName} has invited you to collaborate on the case " +
                       $"\"<strong>{caseTitle}</strong>\" on {_site.Name}.</p>" +
                       $"<p><a href=\"{inviteLink}\">Accept invitation</a></p>" +
                       $"<p>This link expires {invite.DateExpires:MMMM d, yyyy}.</p>";
            await _outbox.EnqueueAsync(db, new EmailMessage(email, subject, body), ct);
            emailSent = _emailService.IsConfigured;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Was a bare catch with nothing logged. Error, because the database log keeps
            // Error and above and a letter that never went must be findable.
            _logger.LogError(ex, "Could not queue the invitation to case {CaseId}; the link is shown to copy instead.", caseId);
        }

        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(Ben.Data.Source.Entities.CaseClientInvite), invite.Id, invite, userId, AppSources.WebApi));

        return Ok(new InviteCoClientResult(
            LinkedExistingAccount: false, CoClient: null, Invite: ToInviteRecord(invite), EmailSent: emailSent));
    }

    /// <summary>Primary client revokes a pending invite. Idempotent — revoking twice is a no-op.</summary>
    [HttpDelete("{caseId:guid}/invites/{inviteId:guid}")]
    public async Task<IActionResult> RevokeInvite(Guid caseId, Guid inviteId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var before = await db.CaseClientInvites.AsNoTracking().FirstOrDefaultAsync(i => i.Id == inviteId && i.CaseId == caseId, ct);
        if (before is null) return NotFound();
        if (before.DateRevoked is not null) return NoContent();

        var invite = await db.CaseClientInvites.FirstAsync(i => i.Id == inviteId, ct);
        invite.DateRevoked = DateTime.UtcNow;
        invite.UpdatedByAppUserId = userId;
        invite.DateUpdated = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogUpdateAsync(nameof(Ben.Data.Source.Entities.CaseClientInvite), invite.Id, before, invite, userId, AppSources.WebApi));
        return NoContent();
    }

    private static CaseClientInviteRecord ToInviteRecord(Ben.Data.Source.Entities.CaseClientInvite i) =>
        new(i.Id, i.CaseId, i.Email, i.Token, i.DateExpires, i.DateCreated);

    // ── Public display alias ────────────────────────────────────────────────────

    /// <summary>
    /// Sets how the client wants to be named on public pages and in shared documents. Empty or
    /// whitespace clears it, falling back to whatever the organization set.
    /// </summary>
    /// <remarks>
    /// Primary client only. A co-client changing how the case's client is publicly named would be
    /// deciding someone else's anonymity for them; there is no public co-client listing for them
    /// to alias anyway.
    /// </remarks>
    [HttpPut("{caseId:guid}/display-alias")]
    public async Task<ActionResult<CaseDisplayAliasRecord>> SetDisplayAlias(
        Guid caseId, [FromBody] SetCaseDisplayAliasRequest request, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var alias = request.DisplayAlias?.Trim();
        if (alias is { Length: > MaxAliasLength })
            return BadRequest($"Alias cannot exceed {MaxAliasLength} characters.");

        await using var db = await _db.CreateDbContextAsync(ct);

        var caseRow = await db.Cases.Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (caseRow is null) return Forbid();

        var before = new Ben.Data.Source.Entities.Case
        {
            Id = caseRow.Id, ClientDisplayAlias = caseRow.ClientDisplayAlias,
        };

        caseRow.ClientDisplayAlias = string.IsNullOrWhiteSpace(alias) ? null : alias;
        caseRow.DateUpdated        = DateTime.UtcNow;
        caseRow.UpdatedByAppUserId = userId;
        await db.SaveChangesAsync(ct);

        _ = TryAuditAsync(_auditLog.LogUpdateAsync(nameof(Ben.Data.Source.Entities.Case), caseRow.Id, before, caseRow, userId, AppSources.WebApi));

        return Ok(new CaseDisplayAliasRecord(
            caseRow.ClientDisplayAlias,
            caseRow.PublicPseudonym,
            // What the public actually sees right now, so the UI never has to re-derive the
            // precedence rule and get it subtly different.
            Ben.Data.WebApi.Controllers.Public.PublicClientName.For(caseRow)));
    }

    /// <summary>Returns the caller's current alias for this case plus what the public sees.</summary>
    [HttpGet("{caseId:guid}/display-alias")]
    public async Task<ActionResult<CaseDisplayAliasRecord>> GetDisplayAlias(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var caseRow = await db.Cases.AsNoTracking().FirstOrDefaultAsync(c => c.Id == caseId, ct);
        if (caseRow is null) return NotFound();

        return Ok(new CaseDisplayAliasRecord(
            caseRow.ClientDisplayAlias,
            caseRow.PublicPseudonym,
            Ben.Data.WebApi.Controllers.Public.PublicClientName.For(caseRow)));
    }

    private const int MaxAliasLength = 128;

    // ── Related people (basic-info, no account) ─────────────────────────────────

    /// <summary>Returns people referenced on this case who are not platform users.</summary>
    [HttpGet("{caseId:guid}/related-people")]
    public async Task<ActionResult<IEnumerable<CaseRelatedPersonRecord>>> GetRelatedPeople(Guid caseId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var people = await db.CaseRelatedPeople.AsNoTracking()
            .Where(p => p.CaseId == caseId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        return Ok(people.Select(ToRecord));
    }

    /// <summary>Primary client adds a basic-info reference to someone connected to the case (no account created).</summary>
    [HttpPost("{caseId:guid}/related-people")]
    public async Task<ActionResult<CaseRelatedPersonRecord>> AddRelatedPerson(
        Guid caseId, [FromBody] AddRelatedPersonRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest("Name is required.");
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var person = new Ben.Data.Source.Entities.CaseRelatedPerson
        {
            Id                 = Guid.NewGuid(),
            CaseId             = caseId,
            Name               = request.Name.Trim(),
            Age                = request.Age,
            Relationship       = request.Relationship?.Trim(),
            LivesAtProperty    = request.LivesAtProperty,
            Notes              = request.Notes?.Trim(),
            PublicLabel        = string.IsNullOrWhiteSpace(request.PublicLabel) ? null : request.PublicLabel.Trim(),
            UploadFileId       = request.UploadFileId,
            DateCreated        = DateTime.UtcNow,
            CreatedByAppUserId = userId,
        };
        if (request.UploadFileId is { } newFileId
            && !await ClientOwnsFileAsync(db, newFileId, userId, ct))
            return Forbid();
        db.CaseRelatedPeople.Add(person);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogCreateAsync(nameof(Ben.Data.Source.Entities.CaseRelatedPerson), person.Id, person, userId, AppSources.WebApi));
        return Ok(ToRecord(person));
    }

    /// <summary>Primary client edits a related person. Previously there was no way to correct one.</summary>
    [HttpPut("{caseId:guid}/related-people/{personId:guid}")]
    public async Task<ActionResult<CaseRelatedPersonRecord>> UpdateRelatedPerson(
        Guid caseId, Guid personId, [FromBody] UpdateRelatedPersonRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return BadRequest("Name is required.");
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        // Matched on both ids: a person id from another case must read as not-found rather than
        // letting one client edit a witness recorded on someone else's case.
        var person = await db.CaseRelatedPeople.FirstOrDefaultAsync(p => p.Id == personId && p.CaseId == caseId, ct);
        if (person is null) return NotFound();

        // Only a file the client uploaded themselves may be attached, or they could point a
        // witness photo at any file in the system by id.
        if (request.UploadFileId is { } fileId
            && fileId != person.UploadFileId
            && !await ClientOwnsFileAsync(db, fileId, userId, ct))
            return Forbid();

        var before = new Ben.Data.Source.Entities.CaseRelatedPerson
        {
            Id = person.Id, CaseId = person.CaseId, Name = person.Name, Age = person.Age,
            Relationship = person.Relationship, LivesAtProperty = person.LivesAtProperty,
            Notes = person.Notes, UploadFileId = person.UploadFileId,
        };

        person.Name               = request.Name.Trim();
        person.Age                = request.Age;
        person.Relationship       = request.Relationship?.Trim();
        person.LivesAtProperty    = request.LivesAtProperty;
        person.Notes              = request.Notes?.Trim();
        person.PublicLabel        = string.IsNullOrWhiteSpace(request.PublicLabel) ? null : request.PublicLabel.Trim();
        person.UploadFileId       = request.UploadFileId;
        person.DateUpdated        = DateTime.UtcNow;
        person.UpdatedByAppUserId = userId;

        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogUpdateAsync(nameof(Ben.Data.Source.Entities.CaseRelatedPerson), person.Id, before, person, userId, AppSources.WebApi));
        return Ok(ToRecord(person));
    }

    /// <summary>Whether this file exists and belongs to the caller.</summary>
    private static Task<bool> ClientOwnsFileAsync(
        BenDataContext db, Guid fileId, Guid userId, CancellationToken ct)
        => db.UploadFiles.AsNoTracking().AnyAsync(f => f.Id == fileId && f.AppUserId == userId, ct);

    /// <summary>Primary client removes a related-person reference.</summary>
    [HttpDelete("{caseId:guid}/related-people/{personId:guid}")]
    public async Task<IActionResult> RemoveRelatedPerson(Guid caseId, Guid personId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();
        await using var db = await _db.CreateDbContextAsync(ct);

        var primaryClient = await db.Cases.AsNoTracking().Include(c => c.ClientRequest)
            .FirstOrDefaultAsync(c => c.Id == caseId && c.ClientRequest != null && c.ClientRequest.AppUserId == userId, ct);
        if (primaryClient is null) return Forbid();

        var person = await db.CaseRelatedPeople.FirstOrDefaultAsync(p => p.Id == personId && p.CaseId == caseId, ct);
        if (person is null) return NotFound();
        db.CaseRelatedPeople.Remove(person);
        await db.SaveChangesAsync(ct);
        _ = TryAuditAsync(_auditLog.LogDeleteAsync(nameof(Ben.Data.Source.Entities.CaseRelatedPerson), person.Id, person, userId, AppSources.WebApi));
        return NoContent();
    }

    private static CaseRelatedPersonRecord ToRecord(Ben.Data.Source.Entities.CaseRelatedPerson p) => new()
    {
        Id              = p.Id,
        CaseId          = p.CaseId,
        Name            = p.Name,
        Age             = p.Age,
        Relationship    = p.Relationship,
        LivesAtProperty = p.LivesAtProperty,
        Notes           = p.Notes,
        PublicLabel     = p.PublicLabel,
        UploadFileId    = p.UploadFileId,
        DateCreated     = p.DateCreated,
    };

    // ── Investigation cancellation (client-initiated, time-gated) ─────────────

    [HttpPost("{caseId:guid}/investigations/{invId:guid}/cancel")]
    public async Task<ActionResult<CancellationResult>> CancelInvestigation(
        Guid caseId, Guid invId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await using var db = await _db.CreateDbContextAsync(ct);
        if (!await IsCaseClient(db, caseId, userId, ct)) return NotFound();

        var investigation = await db.Investigations.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == invId && i.CaseId == caseId, ct);
        if (investigation is null) return NotFound();
        if (investigation.Status != Ben.Data.Common.Enums.InvestigationStatus.Scheduled)
            return Conflict($"Investigation is already {investigation.Status}.");

        // Load coords for distance-based deadline calculation
        var c = await db.Cases.AsNoTracking()
            .Include(x => x.Organization)
            .FirstAsync(x => x.Id == caseId, ct);

        var orgAddr = await db.OrganizationAddresses.AsNoTracking()
            .Where(a => a.OrganizationId == c.OrganizationId && a.Latitude != null && a.Longitude != null)
            .OrderBy(a => a.DateCreated)
            .FirstOrDefaultAsync(ct);

        double distMiles = 0.0;
        if (c.Latitude.HasValue && c.Longitude.HasValue && orgAddr?.Latitude != null && orgAddr.Longitude != null)
            distMiles = HaversineDistanceMiles((double)c.Latitude, (double)c.Longitude, (double)orgAddr.Latitude, (double)orgAddr.Longitude);

        var deadline    = Ben.Data.Common.Helpers.InvestigationCancellationHelper.CancellationDeadlineUtc(investigation.ScheduledDateTime, distMiles);
        var leadHours   = (int)Ben.Data.Common.Helpers.InvestigationCancellationHelper.RequiredLeadHours(distMiles);

        if (!Ben.Data.Common.Helpers.InvestigationCancellationHelper.IsCancellationAllowed(investigation.ScheduledDateTime, distMiles))
            return UnprocessableEntity($"Cancellation window has closed. Cancellations must be made at least {leadHours} hours before the scheduled visit (deadline was {deadline:MMM d, yyyy h:mm tt} UTC).");

        // Apply cancellation and notify case manager
        var inv = await db.Investigations.FirstAsync(i => i.Id == invId, ct);
        inv.Status = Ben.Data.Common.Enums.InvestigationStatus.Cancelled;
        inv.DateUpdated = DateTime.UtcNow;
        inv.UpdatedByAppUserId = userId;

        db.CaseMessages.Add(new Ben.Data.Source.Entities.CaseMessage
        {
            Id = Guid.NewGuid(), CaseId = caseId, AuthorAppUserId = userId,
            // In the visit's own time. ToLocalTime gave the server's clock (site audit, 10/09/2026).
            Body = $"The client has canceled the investigation scheduled for {await VisitTimeAsync(db, invId, investigation.ScheduledDateTime, ct)}.",
            SenderSide = Ben.Data.Common.Enums.CaseMessageSide.Client,
            IsReadByClient = true, IsReadByOrg = false,
            DateCreated = DateTime.UtcNow, CreatedByAppUserId = userId,
        });
        await db.SaveChangesAsync(ct);
        return Ok(new CancellationResult(invId, deadline, leadHours));
    }

    // Haversine duplicated in WebApi (WebApi cannot reference Ben.Web.Library)
    private static double HaversineDistanceMiles(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 3958.8;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a    = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180)
                 * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static CaseMessageRecord ToRecord(Ben.Data.Source.Entities.CaseMessage m) => new(
        m.Id, m.CaseId, m.AuthorAppUserId,
        m.AuthorAppUser?.DisplayName ?? "Unknown",
        m.Body, m.SenderSide, m.IsReadByClient, m.IsReadByOrg, m.DateCreated, m.BodyHtml);
}

// ── Response records ──────────────────────────────────────────────────────────

public sealed record ClientCaseListItem(
    Guid      CaseId,
    string    CaseReference,
    string    Title,
    string    City,
    string    State,
    Ben.Data.Common.Enums.CaseStatus Status,
    string?   CaseManagerDisplayName,
    DateTime  DateCaseOpened,
    DateTime? NextInvestigationDate = null,
    // The request this case was accepted from, so a request's page can open ITS case rather than the client's first one
    // (client test pass, 2026-09-14). Additive: older apps ignore it.
    Guid?     ClientRequestId = null);

public sealed record ClientCaseDetail(
    Guid      CaseId,
    string    CaseReference,
    string    Title,
    string    City,
    string    State,
    Ben.Data.Common.Enums.CaseStatus Status,
    // <param name="Description">
    // PLAIN TEXT, always. The iPhone app draws this with SwiftUI's Text, which renders a string
    // exactly as given — so when case descriptions became a formatting editor, every client on
    // the shipped app started reading "&lt;p&gt;Things going bump in the night&lt;/p&gt;". The app
    // cannot be changed until its next build, which is the same reason CaseMessage.Body stays
    // plain and CaseMessageBodies exists. Reported by Ben, 2026-09-20.
    // </param>
    string?   Description,
    string?   CaseManagerDisplayName,
    DateTime  DateCaseOpened,
    DateTime? DateCaseClosed,
    IReadOnlyList<ClientCaseOccurrence>    Occurrences,
    IReadOnlyList<ClientCaseInvestigation> Investigations,
    int       UnreadMessageCount = 0,
    // Item #4 follow-up: the client's own reliable signal for showing primary-only management UI
    // (Shared Access, invites) — MyCaseDetail.razor previously *inferred* this from whether
    // GetCoClients happened not to throw, but the generic HTTP client swallows a 403 as an empty
    // list rather than throwing, so every co-client (old AddCoClient flow or a new invite) saw the
    // primary-only admin controls too. Surfaced only once co-clients could reach this page at all
    // (see the GetMyCase/GetMyCases fix above) — previously unreachable, now a real bug.
    bool      IsPrimaryClient = false,
    // Item 158: who the client actually talks to. Explicit contacts when the group set them,
    // otherwise the case manager stands in — never empty while a manager exists.
    IReadOnlyList<Entities.CaseContactRecord>? Contacts = null,
    // <param name="DescriptionHtml">
    // The same words with their formatting, for the website. Trailing and optional so the shipped
    // app — which has never heard of it — decodes this response exactly as before.
    // </param>
    string?   DescriptionHtml = null,
    // The clock the case reads on — its own, else its group's (2026-09-28).
    string?   TimeZoneId = null);

public sealed record ClientCaseOccurrence(
    Guid      Id,
    Ben.Data.Common.Enums.CaseTimelineEntryType EntryType,
    DateTime? EventDateTime,
    string?   Title,
    string?   Body,
    bool      FromInvestigators,   // true when the org wrote this, false when the client did
    DateTime  DateCreated,
    IReadOnlyList<OccurrenceFileItem> Files,
    // Returned as well as accepted: a tag the client sets but can never see back would be a
    // write-only control, and they'd have no way to tell whether it took.
    IReadOnlyList<Guid> ExperienceTypeIds,
    // <param name="BodyHtml">
    // The same words with their formatting, for the website. Trailing and optional, so the
    // shipped app decodes this exactly as before.
    // </param>
    string?   BodyHtml = null);

public sealed record OccurrenceFileItem(
    Guid   FileId,
    string FileName,
    string ContentType,
    long   FileSize);

public sealed record ClientCaseInvestigation(
    Guid       Id,
    string     Title,
    DateTime   ScheduledDateTime,
    DateTime?  EndDateTime,
    string?    Location,
    Ben.Data.Common.Enums.InvestigationStatus Status,
    DateTime?  EvidenceDueDate = null,
    DateTime?  CancellationDeadlineUtc = null,
    // The clock the visit happens on: its own, else its case's (2026-09-28).
    string?    TimeZoneId = null);

// ExperienceTypeIds: optional tags from the shared experience taxonomy. Investigators already
// read and filter these on the org timeline; letting the client set them means the person who was
// actually there gets to say what kind of thing it was. Null means "not supplied, leave as-is".
public sealed record LogOccurrenceRequest(
    DateTime? EventDateTime,
    string?   Title,
    string?   Body,
    IReadOnlyList<Guid>? ExperienceTypeIds = null);

/// <summary>A message to post: plain <c>Body</c> (the app), formatted <c>BodyHtml</c> (the website), or both.</summary>
public sealed record PostCaseMessageRequest(string? Body = null, string? BodyHtml = null);

public sealed record CaseMessageRecord(
    Guid   Id,
    Guid   CaseId,
    Guid   AuthorAppUserId,
    string AuthorDisplayName,
    string Body,
    Ben.Data.Common.Enums.CaseMessageSide SenderSide,
    bool   IsReadByClient,
    bool   IsReadByOrg,
    DateTime DateCreated,
    // Added 2026-09-14, last and optional so the shipped app's decoder is untouched — see CaseMessageBodies.
    string? BodyHtml = null);

public sealed record CaseReportSummary(
    Guid                                   Id,
    Guid                                   CaseId,
    string                                 Title,
    Ben.Data.Common.Enums.CaseReportStatus Status,
    DateTime?                              ExpectedDeliveryDate,
    DateTime?                              PublishedAt,
    DateTime                               DateCreated);

public sealed record AcceptProposalRequest(Guid SlotId);
public sealed record CounterProposalRequest(DateTime PreferredDateTime, string? Notes);
public sealed record DeclineProposalRequest(string? Notes);

public sealed record ScheduleProposalDto(
    Guid                                              Id,
    Guid                                              CaseId,
    Ben.Data.Common.Enums.ScheduleProposalStatus      Status,
    string?                                           Notes,
    Guid?                                             AcceptedSlotId,
    DateTime?                                         ClientCounterDateTime,
    string?                                           ClientResponseNotes,
    DateTime?                                         ClientRespondedAt,
    Guid?                                             InvestigationId,
    DateTime                                          DateCreated,
    IReadOnlyList<SlotDto>                            Slots);

public sealed record SlotDto(Guid Id, DateTime StartDateTime, DateTime? EndDateTime, int SortOrder);

public sealed record CancellationResult(Guid InvestigationId, DateTime DeadlineUtc, int RequiredLeadHours);

public sealed record CoClientItem(Guid AccessId, Guid AppUserId, string DisplayName);
public sealed record AddCoClientRequest(string Email);

public sealed record InviteCoClientRequest(string Email);

/// <summary>
/// Result of <see cref="MyCaseController.InviteCoClient"/> — exactly one of <see cref="CoClient"/>
/// (existing account, linked immediately) or <see cref="Invite"/> (no account yet) is set.
/// </summary>
public sealed record InviteCoClientResult(bool LinkedExistingAccount, CoClientItem? CoClient, CaseClientInviteRecord? Invite, bool EmailSent);

/// <summary>A pending sub-client invite, as returned to the inviting primary client — includes the
/// raw <see cref="Token"/> so the UI can render a "Copy Link" action.</summary>
public sealed record CaseClientInviteRecord(Guid Id, Guid CaseId, string Email, string Token, DateTime DateExpires, DateTime DateCreated);
