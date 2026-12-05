using NFMS.Domain.Common;

namespace NFMS.Domain.Entities;

public class Lineup : BaseEntity, ITeamScoped
{
    public Guid MatchId { get; set; }
    public Match Match { get; set; } = default!;
    public Guid TeamId { get; set; }
    public string? Formation { get; set; }        // e.g. "4-3-3"
    public bool IsLocked { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public string? LockedByUserId { get; set; }
    public ICollection<LineupPlayer> Players { get; set; } = new List<LineupPlayer>();
}

public class LineupPlayer : BaseEntity
{
    public Guid LineupId { get; set; }
    public Lineup Lineup { get; set; } = default!;
    public Guid PlayerId { get; set; }
    public bool IsStarter { get; set; }           // false = bench
    public int? PitchSlot { get; set; }           // position on the pitch view
}