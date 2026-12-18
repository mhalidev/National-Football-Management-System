namespace NFMS.Application.Abstractions;

public interface IMatchLifecycleService
{
    // Moves due matches forward. Returns how many matches changed state.
    Task<int> AdvanceAsync(CancellationToken ct = default);
}
