using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NFMS.Infrastructure.Persistence;

namespace NFMS.Infrastructure.Health;

public class DatabaseHealthCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopes;
    public DatabaseHealthCheck(IServiceScopeFactory scopes) => _scopes = scopes;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NfmsDbContext>();
            return await db.Database.CanConnectAsync(ct)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Cannot connect to the database.");
        }
        catch (Exception ex) { return HealthCheckResult.Unhealthy("Database check failed.", ex); }
    }
}
