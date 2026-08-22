using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CivilSite.Core;

namespace CivilSite.Worker;

public sealed class ServiceBusReportWorker(
    IServiceScopeFactory scopeFactory,
    ServiceBusProcessor processor,
    ILogger<ServiceBusReportWorker> logger) : IHostedService, IAsyncDisposable
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        processor.ProcessMessageAsync += ProcessMessageAsync;
        processor.ProcessErrorAsync += ProcessErrorAsync;
        await processor.StartProcessingAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await processor.StopProcessingAsync(cancellationToken);
        processor.ProcessMessageAsync -= ProcessMessageAsync;
        processor.ProcessErrorAsync -= ProcessErrorAsync;
    }

    private async Task ProcessMessageAsync(ProcessMessageEventArgs args)
    {
        try
        {
            using var document = JsonDocument.Parse(args.Message.Body);
            var reportId = document.RootElement.GetProperty("reportId").GetString();
            if (string.IsNullOrWhiteSpace(reportId))
            {
                await args.DeadLetterMessageAsync(args.Message, "invalid_payload", "The reportId is missing.", args.CancellationToken);
                return;
            }

            using var scope = scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
            if (await repository.ClaimReportAsync(reportId, args.Message.DeliveryCount > 1, args.CancellationToken))
            {
                await scope.ServiceProvider.GetRequiredService<ReportProcessor>().ProcessAsync(reportId, args.CancellationToken);
            }
            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Dead-lettering a malformed report job {MessageId}.", args.Message.MessageId);
            await args.DeadLetterMessageAsync(args.Message, "invalid_json", "The report job payload was malformed.", args.CancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Report job {MessageId} failed and will be retried.", args.Message.MessageId);
            await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Service Bus receiver error from {ErrorSource}.", args.ErrorSource);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => processor.DisposeAsync();
}
