using NFMS.Application.Features.Teams;

namespace NFMS.Application.Abstractions;

public interface ITeamApprovalService
{
    Task<TeamActionResult> ApplyAsync(Guid teamId, TeamAction action, string? reason, CancellationToken ct = default);
}
