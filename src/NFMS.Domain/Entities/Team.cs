using System.Numerics;

using NFMS.Domain.Common;
using NFMS.Domain.Enums;

namespace NFMS.Domain.Entities;

public class Team : BaseEntity, ICountryScoped
{
    public Guid CountryId { get; set; }
    public Country Country { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? City { get; set; }
    public string? HomeVenue { get; set; }
    public string OwnerUserId { get; set; } = default!;
    public TeamStatus Status { get; set; } = TeamStatus.Pending;
    public string? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    public ICollection<Player> Players { get; set; } = new List<Player>();
    public ICollection<Coach> Coaches { get; set; } = new List<Coach>();
}
