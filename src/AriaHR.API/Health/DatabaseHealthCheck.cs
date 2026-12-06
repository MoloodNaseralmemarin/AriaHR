using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using AriaHR.Modules.Identity.Infrastructure.Persistence;

namespace AriaHR.API.Health;

/// <summary>
/// Readiness probe for the SQL Server database backing the Identity module.
/// </summary>
/// <remarks>
/// The API previously had no way to answer "is the database reachable?" from the
/// hosting environment, so a bad production connection string surfaced only as an
/// opaque HTTP 500 on the first data access (for example the login OTP call).
/// The probe never exposes the connection string or SQL error text: callers only
/// receive a status and a short, non-sensitive description.
/// </remarks>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(8);

    private readonly IdentityDbContext _dbContext;

    public DatabaseHealthCheck(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(ProbeTimeout);

        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(timeoutSource.Token);

            return canConnect
                ? HealthCheckResult.Healthy("SQL Server connection succeeded.")
                : HealthCheckResult.Unhealthy(
                    "SQL Server was reached but the database could not be opened. " +
                    "Verify the database name and the SQL login permissions.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy(
                "SQL Server connection could not be established. Verify the server address, port 1433, network access and the SQL login.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "SQL Server connection failed. Verify the connection string, SQL login and firewall rules.",
                exception);
        }
    }
}
