using NFMS.Domain.Common;

namespace NFMS.Domain.Entities;

public class Country : BaseEntity
{
    public string Name { get; set; } = default!;
    public string IsoCode { get; set; } = default!;
    public ICollection<Team> Teams { get; set; } = new List<Team>();
}