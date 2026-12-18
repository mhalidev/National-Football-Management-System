using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NFMS.Application.Abstractions;

namespace NFMS.Infrastructure.BackgroundJobs;

public class MatchLifecycleWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<MatchLifecycleWorker> _log;
    private readonly WorkerHeartbeat _beat;

    public MatchLifecycleWorker(IServiceScopeFactory scopes, ILogger<MatchLifecycleWorker> log, WorkerHeartbeat beat)
    { _scopes = scopes; _log = log; _beat = beat; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); } catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IMatchLifecycleService>();
                var changed = await service.AdvanceAsync(stoppingToken);
                if (changed > 0) _log.LogInformation("Match lifecycle: {Count} change(s).", changed);
                _beat.LastRunUtc = DateTime.UtcNow;
                _beat.LastError = null;
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _beat.LastRunUtc = DateTime.UtcNow;
                _beat.LastError = ex.GetType().Name;
                _log.LogError(ex, "Match lifecycle run failed.");
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
