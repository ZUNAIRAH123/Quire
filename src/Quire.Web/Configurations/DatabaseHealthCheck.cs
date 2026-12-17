using Microsoft.Extensions.Diagnostics.HealthChecks;
using Quire.Web.Data;

namespace Quire.Web.Configurations;

/// <summary>Answers "can the application reach its database?" at /health/ready.</summary>
public class DatabaseHealthCheck(ApplicationDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database cannot be reached.");
}
