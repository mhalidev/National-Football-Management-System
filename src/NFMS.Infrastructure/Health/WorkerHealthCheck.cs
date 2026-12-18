using Microsoft.Extensions.Diagnostics.HealthChecks;
using NFMS.Infrastructure.BackgroundJobs;

namespace NFMS.Infrastructure.Health;

public class WorkerHealthCheck : IHealthCheck
{
    private readonly WorkerHeartbeat _beat;
    public WorkerHealthCheck(WorkerHeartbeat beat) => _beat = beat;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        if (!_beat.Enabled) return Task.FromResult(HealthCheckResult.Healthy("Jobs disabled on this instance."));

        var last = _beat.LastRunUtc ?? _beat.StartedAtUtc;
        if (DateTime.UtcNow - last > TimeSpan.FromMinutes(3))
            return Task.FromResult(HealthCheckResult.Unhealthy("Background worker has stalled."));
        if (_beat.LastError is not null)
            return Task.FromResult(HealthCheckResult.Degraded("Last background run failed."));
        return Task.FromResult(HealthCheckResult.Healthy());
    }
}
