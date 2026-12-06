using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class Coach : BaseEntity, ITeamScoped
{
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = default!;
    public string UserId { get; set; } = default!;
    public string FullName { get; set; } = default!;
    public CoachRole Role { get; set; }
    public CoachSpecialty Specialty { get; set; } = CoachSpecialty.None;
    public bool IsActive { get; set; } = true;
}
