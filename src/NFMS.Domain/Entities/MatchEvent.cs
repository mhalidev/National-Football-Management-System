using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class MatchEvent : BaseEntity
{
    public Guid MatchId { get; set; }
    public Match Match { get; set; } = default!;
    public MatchEventType Type { get; set; }
    public int Minute { get; set; }
    public Guid TeamId { get; set; }
    public Guid PlayerId { get; set; }          // scorer, carded, or player going off
    public Guid? RelatedPlayerId { get; set; }  // assist, or substitute coming on
}