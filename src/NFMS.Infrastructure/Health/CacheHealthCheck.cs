using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace NFMS.Infrastructure.Health;

// Cache down = Degraded (site still works, only slower), not Unhealthy.
public class CacheHealthCheck : IHealthCheck
{
    private readonly IDistributedCache _cache;
    public CacheHealthCheck(IDistributedCache cache) => _cache = cache;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            await _cache.SetStringAsync("nfms:health", "ok",
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30) }, ct);
            return await _cache.GetStringAsync("nfms:health", ct) == "ok"
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Degraded("Cache read-back failed.");
        }
        catch (Exception ex) { return HealthCheckResult.Degraded("Cache unavailable.", ex); }
    }
}
