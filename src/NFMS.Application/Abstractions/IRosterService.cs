using NFMS.Application.Features.Roster;

namespace NFMS.Application.Abstractions;

public interface IRosterService
{
    Task<RosterResult> AddPlayerAsync(AddPlayerRequest request, CancellationToken ct = default);
    Task<RosterResult> ReleasePlayerAsync(Guid playerId, string? reason, CancellationToken ct = default);
}

