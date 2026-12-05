using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class Player : BaseEntity, ITeamScoped
{
    public Guid TeamId { get; set; }
    public Team Team { get; set; } = default!;
    public string UserId { get; set; } = default!;
    public string FullName { get; set; } = default!;
    public int ShirtNumber { get; set; }
    public PlayerPosition Position { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public bool IsActive { get; set; } = true;   // false = released
}