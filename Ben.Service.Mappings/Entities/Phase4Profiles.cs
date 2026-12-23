using AutoMapper;
using Ben.Data.Source.Entities;
using Ben.Service.Models.Entities;

public class OrgMessageProfile : Profile
{
    public OrgMessageProfile()
    {
        CreateMap<OrgMessage, OrgMessageRecord>()
            .ForMember(d => d.AuthorDisplayName,
                       o => o.MapFrom(s => s.AuthorAppUser != null ? s.AuthorAppUser.DisplayName : null))
            .ForMember(d => d.ReplyCount, o => o.MapFrom(s => s.Replies.Count))
            .ForMember(d => d.IsReadByCurrentUser, o => o.Ignore()); // set manually in controller
    }
}

public class OrgCalendarEventTypeProfile : Profile
{
    public OrgCalendarEventTypeProfile()
    {
        CreateMap<OrgCalendarEventType, OrgCalendarEventTypeRecord>();
    }
}

public class OrganizationMemberLevelProfile : Profile
{
    public OrganizationMemberLevelProfile()
    {
        // SuggestedRoleIds is filled by the controller from a separate table (step 5), not
        // projected off the entity — said explicitly so the mapping does not quietly clear it.
        CreateMap<OrganizationMemberLevel, OrganizationMemberLevelRecord>()
            .ForMember(d => d.SuggestedRoleIds, o => o.Ignore());
    }
}

public class OrgCalendarEventProfile : Profile
{
    public OrgCalendarEventProfile()
    {
        CreateMap<OrgCalendarEvent, OrgCalendarEventRecord>()
            .ForMember(d => d.EventTypeName,  o => o.MapFrom(s => s.EventType != null ? s.EventType.Name : null))
            .ForMember(d => d.EventTypeColor, o => o.MapFrom(s => s.EventType != null ? s.EventType.ColorClass : null))
            .ForMember(d => d.CaseReference,  o => o.MapFrom(s => s.Case != null ? $"#{s.Case.CaseYear}-{s.Case.OrgCaseNumber:D3}" : null))
            // Item 234: PLACES, not rows — one sign-up may hold several. Every row written before
            // seats existed holds exactly one, so this equals what it used to count.
            .ForMember(d => d.AttendeeCount,  o => o.MapFrom(s =>
                s.Attendees.Where(a => a.RsvpStatus == Ben.Data.Common.Enums.RsvpStatus.Accepted)
                           .Sum(a => a.Seats < 1 ? 1 : a.Seats)))
            // What is waiting on the business for this date, so a list of nights can say so
            // without a second call per row.
            .ForMember(d => d.SeatsWaiting, o => o.MapFrom(s =>
                s.Attendees.Count(a => a.SeatStatus == Ben.Data.Common.Enums.TourSeatStatus.Requested)))
            // Flattened here so a caller rendering an event needs no second lookup just to show
            // where it is. Street and city only — the full postal form is more than a calendar row
            // can use, and the address itself is one click away.
            .ForMember(d => d.OrganizationAddressLabel, o => o.MapFrom(s =>
                s.OrganizationAddress != null
                    ? s.OrganizationAddress.StreetAddress1 + ", " + s.OrganizationAddress.City + " " + s.OrganizationAddress.State
                    : null))
            // Item 233. The name is flattened so a calendar row can say which tour it is without
            // a second lookup. Guides carry no photograph here — that needs the photo table, and
            // a mapping profile is the wrong place to reach for it — so the controller fills them
            // in where a guest-facing answer needs the face.
            .ForMember(d => d.TourName, o => o.MapFrom(s => s.Tour != null ? s.Tour.Name : null))
            .ForMember(d => d.Guides, o => o.MapFrom(s =>
                s.Guides.OrderBy(g => g.SortOrder).Select(g => new Ben.Service.Models.Entities.EventGuideRecord(
                    g.AppUserId,
                    g.AppUser.DisplayName ?? g.AppUser.Handle ?? "A guide",
                    g.AppUser.Handle,
                    (Guid?)null)).ToList()));
    }
}

public class OrgCalendarEventAttendeeProfile : Profile
{
    public OrgCalendarEventAttendeeProfile()
    {
        CreateMap<OrgCalendarEventAttendee, OrgCalendarEventAttendeeRecord>()
            .ForMember(d => d.DisplayName, o => o.MapFrom(s => s.AppUser != null ? s.AppUser.DisplayName : null))
            // Item 234: a business approving a seat needs to be able to reach the person. Their
            // address is already theirs to see — they are coming on the walk.
            .ForMember(d => d.Email, o => o.MapFrom(s => s.AppUser != null ? s.AppUser.Email : null));
    }
}
