using NFMS.Application.Features.Lineups;

namespace NFMS.Application.Abstractions;

public interface ILineupService
{
    Task<LineupResult> SaveAsync(SaveLineupRequest request, CancellationToken ct = default);
}
