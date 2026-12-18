using NFMS.Application.Features.Roster;
using NFMS.Application.Features.Workers;

namespace NFMS.Application.Abstractions;

public interface IWorkerAdminService
{
    Task<RosterResult> AddWorkerAsync(AddWorkerRequest request, CancellationToken ct = default);
    Task<RosterResult> AssignAsync(Guid matchId, Guid workerId, CancellationToken ct = default);
}
