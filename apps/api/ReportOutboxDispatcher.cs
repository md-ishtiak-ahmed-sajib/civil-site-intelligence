using Azure.Messaging.ServiceBus;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class ReportOutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    ServiceBusSender sender,
    ILogger<ReportOutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
                var dispatched = await repository.DispatchNextReportAsync(async (reportId, token) =>
                {
                    var message = new ServiceBusMessage(BinaryData.FromObjectAsJson(new { reportId }))
                    {
                        MessageId = reportId,
                        Subject = "report.created",
                        ContentType = "application/json"
                    };
                    message.ApplicationProperties["schemaVersion"] = 1;
                    await sender.SendMessageAsync(message, token);
                }, stoppingToken);

                if (!dispatched)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unable to dispatch the next report outbox message.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
