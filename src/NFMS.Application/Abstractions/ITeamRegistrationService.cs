using NFMS.Application.Features.Teams;

namespace NFMS.Application.Abstractions;

public interface ITeamRegistrationService
{
    Task<RegisterTeamResult> RegisterAsync(RegisterTeamRequest request, CancellationToken ct = default);
}
