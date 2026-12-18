using NFMS.Application.Features.MatchResults;

namespace NFMS.Application.Abstractions;

public interface IMatchResultService
{
    Task<IReadOnlyList<AssignedMatchRow>> ListAssignedAsync(CancellationToken ct = default);
    Task<EntryMatch?> GetEntryAsync(Guid matchId, CancellationToken ct = default);
    Task<ResultOutcome> SubmitAsync(SubmitMatchResultRequest request, CancellationToken ct = default);
}
