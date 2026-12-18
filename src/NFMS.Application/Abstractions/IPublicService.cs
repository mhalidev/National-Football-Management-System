using NFMS.Application.Features.Public;

namespace NFMS.Application.Abstractions;

public interface IPublicService
{
    Task<PublicPage<PublicMatchRow>> GetResultsAsync(PublicFilter f, CancellationToken ct = default);
    Task<PublicPage<PublicMatchRow>> GetFixturesAsync(PublicFilter f, CancellationToken ct = default);
    Task<PublicMatchDetail?> GetMatchAsync(Guid id, CancellationToken ct = default);
    Task<PublicFilterOptions> GetOptionsAsync(CancellationToken ct = default);
}
