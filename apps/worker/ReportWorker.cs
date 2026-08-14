using CivilSite.Core;

namespace CivilSite.Worker;

public sealed class ReportWorker(IServiceScopeFactory scopeFactory, ILogger<ReportWorker> logger) : BackgroundService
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
                    await Task.Delay(750, stoppingToken);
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
                logger.LogError(exception, "Unable to process the next report job.");
                await Task.Delay(2000, stoppingToken);
            }
        }
    }
}
