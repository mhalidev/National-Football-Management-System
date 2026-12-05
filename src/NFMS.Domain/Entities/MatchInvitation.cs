using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class MatchInvitation : BaseEntity, ICountryScoped
{
    public Guid CountryId { get; set; }
    public Guid FromTeamId { get; set; }
    public Team FromTeam { get; set; } = default!;
    public Guid ToTeamId { get; set; }
    public Team ToTeam { get; set; } = default!;
    public DateTime ProposedAtUtc { get; set; }
    public string Venue { get; set; } = default!;
    public MatchKind MatchKind { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public DateTime? RespondedAtUtc { get; set; }
}
