using CivilSite.Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics.Metrics;

namespace CivilSite.Api;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Meter Meter = new("CivilSiteIntelligence.Api");
    private static readonly Counter<long> Rejections = Meter.CreateCounter<long>("api.rejections");
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
            OutsideUnitedStatesException => (StatusCodes.Status422UnprocessableEntity, "Location outside supported coverage"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            QuotaExceededException or ProjectLimitExceededException => (StatusCodes.Status429TooManyRequests, "Plan limit reached"),
            StripeSignatureException => (StatusCodes.Status400BadRequest, "Invalid webhook signature"),
            HttpRequestException => (StatusCodes.Status502BadGateway, "Upstream service unavailable"),
            InvalidOperationException => (StatusCodes.Status503ServiceUnavailable, "Service is not configured or unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected server error")
        };

        if (status >= 500)
        {
            logger.LogError(exception, "API request failed with status {StatusCode}.", status);
        }
        else
        {
            logger.LogWarning(exception, "API request rejected with status {StatusCode}.", status);
        }
        Rejections.Add(1,
            new KeyValuePair<string, object?>("status", status),
            new KeyValuePair<string, object?>("exception", exception.GetType().Name));

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError ? "The request could not be completed." : exception.Message,
            Instance = context.Request.Path
        }, cancellationToken);
        return true;
    }
}

public sealed class StripeSignatureException(string message) : InvalidOperationException(message);
