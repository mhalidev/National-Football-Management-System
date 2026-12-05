using NFMS.Domain.Common;

namespace NFMS.Domain.Entities;

public class AuditLog : BaseEntity
{
    public string UserId { get; set; } = default!;
    public string Action { get; set; } = default!;       // e.g. "LineupLocked"
    public string EntityType { get; set; } = default!;
    public string EntityId { get; set; } = default!;
    public string? Details { get; set; }                 // JSON
    public Guid? CountryId { get; set; }
    public Guid? TeamId { get; set; }
}