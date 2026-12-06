using NFMS.Application.Features.Oversight;

namespace NFMS.Application.Abstractions;

public interface IOversightService
{
    Task<OversightPage?> GetAsync(OversightFilter filter, CancellationToken ct = default);
}
