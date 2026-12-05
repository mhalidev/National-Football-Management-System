namespace NFMS.Domain.Common;

public interface ICountryScoped { Guid CountryId { get; set; } }
public interface ITeamScoped { Guid TeamId { get; set; } }