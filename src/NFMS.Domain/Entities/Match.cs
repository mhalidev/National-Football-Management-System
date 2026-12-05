using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class Match : BaseEntity, ICountryScoped
{
    public Guid CountryId { get; set; }
    public Guid? InvitationId { get; set; }

    public Guid HomeTeamId { get; set; }
    public Team HomeTeam { get; set; } = default!;
    public Guid AwayTeamId { get; set; }
    public Team AwayTeam { get; set; } = default!;

    public DateTime MatchDateUtc { get; set; }
    public int DurationMinutes { get; set; } = 90;
    public string Venue { get; set; } = default!;
    public MatchKind MatchKind { get; set; }
    public MatchStatus Status { get; set; } = MatchStatus.Scheduled;

    public int? HomeScore { get; set; }
    public int? AwayScore { get; set; }

    public Guid? AssignedWorkerId { get; set; }
    public MatchDataWorker? AssignedWorker { get; set; }
    public DateTime? WorkerNotifiedAtUtc { get; set; }   // prevents duplicate alerts
    public DateTime? CompletedAtUtc { get; set; }

    public ICollection<MatchEvent> Events { get; set; } = new List<MatchEvent>();
    public ICollection<Lineup> Lineups { get; set; } = new List<Lineup>();
}
