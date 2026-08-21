using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CivilSite.Api;

public sealed class DependencyHealthCheck(
    IDbContextFactory<CivilSiteDbContext> contextFactory,
    IServiceProvider services) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
            if (!await database.Database.CanConnectAsync(cancellationToken))
                return HealthCheckResult.Unhealthy("The report database is unavailable.");

            var blob = services.GetService<BlobContainerClient>();
            if (blob is not null && !(await blob.ExistsAsync(cancellationToken)).Value)
                return HealthCheckResult.Unhealthy("The report artifact container is unavailable.");

            var sender = services.GetService<ServiceBusSender>();
            if (sender is not null)
            {
                using var batch = await sender.CreateMessageBatchAsync(cancellationToken);
            }

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("A required application dependency is unavailable.", exception);
        }
    }
}
