using NFMS.Application.Features.Coaches;
using NFMS.Application.Features.Roster;

namespace NFMS.Application.Abstractions;

public interface ICoachService
{
    Task<RosterResult> AddCoachAsync(AddCoachRequest request, CancellationToken ct = default);
    Task<RosterResult> RemoveCoachAsync(Guid coachId, string? reason, CancellationToken ct = default);
}
