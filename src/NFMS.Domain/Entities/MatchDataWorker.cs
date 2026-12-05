using NFMS.Domain.Common;

namespace NFMS.Domain.Entities;

public class MatchDataWorker : BaseEntity, ICountryScoped
{
    public Guid CountryId { get; set; }
    public string UserId { get; set; } = default!;
    public string FullName { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}