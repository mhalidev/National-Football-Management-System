using NFMS.Application.Features.Dashboard;

namespace NFMS.Application.Abstractions;

public interface IDashboardService
{
    Task<CountryDashboardDto?> GetCountryDashboardAsync(CancellationToken ct = default);
}
