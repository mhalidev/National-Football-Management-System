using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class PlayerReport : BaseEntity, ITeamScoped
{
    public Guid TeamId { get; set; }
    public Guid PlayerId { get; set; }
    public Player Player { get; set; } = default!;
    public Guid CoachId { get; set; }
    public Coach Coach { get; set; } = default!;
    public ReportType Type { get; set; }
    public decimal? Rating { get; set; }           // 0-10
    public int? FitnessScore { get; set; }         // 0-100
    public string? InjuryStatus { get; set; }
    public string Summary { get; set; } = default!;
}