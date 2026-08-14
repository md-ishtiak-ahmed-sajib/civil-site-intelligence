using CivilSite.Core;

namespace CivilSite.Api;

public sealed class QueuedReportWorker(IServiceScopeFactory scopeFactory, ILogger<QueuedReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
                var reportId = await repository.ClaimNextQueuedReportAsync(stoppingToken);
                if (reportId is null)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(750), stoppingToken);
                    continue;
                }
                await scope.ServiceProvider.GetRequiredService<ReportProcessor>().ProcessAsync(reportId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The report worker encountered an unexpected error.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
