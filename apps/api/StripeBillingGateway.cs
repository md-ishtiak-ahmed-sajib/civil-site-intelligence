using System.Text.Json;
using Stripe;
using Stripe.Checkout;

namespace CivilSite.Api;

public sealed record StripeWebhookEnvelope(
    string Id,
    string Type,
    DateTimeOffset CreatedAt,
    string? UserId,
    string? CustomerId,
    string? SubscriptionId);

public sealed record StripeSubscriptionSnapshot(
    string Id,
    string CustomerId,
    string Status,
    DateTimeOffset? CurrentPeriodStart,
    DateTimeOffset? CurrentPeriodEnd,
    bool CancelAtPeriodEnd,
    IReadOnlyList<string> PriceIds);

public interface IStripeBillingGateway
{
    StripeWebhookEnvelope VerifyWebhook(string payload, string signatureHeader, string webhookSecret);
    Task<string> CreateCheckoutAsync(string userId, string? customerId, string priceId, string appUrl, CancellationToken cancellationToken);
    Task<string> CreatePortalAsync(string customerId, string appUrl, CancellationToken cancellationToken);
    Task<StripeSubscriptionSnapshot> GetSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken);
    Task<StripeSubscriptionSnapshot> CancelSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken);
}

public sealed class StripeBillingGateway(IConfiguration configuration) : IStripeBillingGateway
{
    public StripeWebhookEnvelope VerifyWebhook(string payload, string signatureHeader, string webhookSecret)
    {
        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(payload, signatureHeader, webhookSecret, 300, false);
        }
        catch (StripeException exception)
        {
            throw new StripeSignatureException("Stripe webhook signature validation failed.", exception);
        }

        using var document = JsonDocument.Parse(payload);
        var stripeObject = document.RootElement.GetProperty("data").GetProperty("object");
        var userId = Text(stripeObject, "client_reference_id")
            ?? (stripeObject.TryGetProperty("metadata", out var metadata) ? Text(metadata, "user_id") : null);
        var subscriptionId = Text(stripeObject, "subscription");
        if (subscriptionId is null && stripeEvent.Type.StartsWith("customer.subscription.", StringComparison.Ordinal))
            subscriptionId = Text(stripeObject, "id");
        if (subscriptionId is null
            && stripeObject.TryGetProperty("parent", out var parent)
            && parent.TryGetProperty("subscription_details", out var details))
            subscriptionId = Text(details, "subscription");

        return new StripeWebhookEnvelope(
            stripeEvent.Id,
            stripeEvent.Type,
            new DateTimeOffset(stripeEvent.Created.ToUniversalTime()),
            userId,
            Text(stripeObject, "customer"),
            subscriptionId);
    }

    public async Task<string> CreateCheckoutAsync(
        string userId,
        string? customerId,
        string priceId,
        string appUrl,
        CancellationToken cancellationToken)
    {
        var options = new SessionCreateOptions
        {
            Mode = "subscription",
            ClientReferenceId = userId,
            Customer = customerId,
            SuccessUrl = $"{appUrl.TrimEnd('/')}/app/account?checkout=success",
            CancelUrl = $"{appUrl.TrimEnd('/')}/app/account?checkout=cancelled",
            AllowPromotionCodes = true,
            Metadata = new Dictionary<string, string> { ["user_id"] = userId },
            LineItems = [new SessionLineItemOptions { Price = priceId, Quantity = 1 }]
        };
        var session = await new SessionService(Client()).CreateAsync(options, cancellationToken: cancellationToken);
        return session.Url ?? throw new InvalidOperationException("Stripe did not return a checkout URL.");
    }

    public async Task<string> CreatePortalAsync(string customerId, string appUrl, CancellationToken cancellationToken)
    {
        var session = await new Stripe.BillingPortal.SessionService(Client()).CreateAsync(
            new Stripe.BillingPortal.SessionCreateOptions
            {
                Customer = customerId,
                ReturnUrl = $"{appUrl.TrimEnd('/')}/app/account"
            }, cancellationToken: cancellationToken);
        return session.Url ?? throw new InvalidOperationException("Stripe did not return a portal URL.");
    }

    public async Task<StripeSubscriptionSnapshot> GetSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken) =>
        Snapshot(await new SubscriptionService(Client()).GetAsync(subscriptionId, cancellationToken: cancellationToken));

    public async Task<StripeSubscriptionSnapshot> CancelSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken)
    {
        var service = new SubscriptionService(Client());
        var current = await service.GetAsync(subscriptionId, cancellationToken: cancellationToken);
        if (string.Equals(current.Status, "canceled", StringComparison.OrdinalIgnoreCase))
            return Snapshot(current);
        return Snapshot(await service.CancelAsync(subscriptionId,
            new SubscriptionCancelOptions { InvoiceNow = false, Prorate = false }, cancellationToken: cancellationToken));
    }

    private static StripeSubscriptionSnapshot Snapshot(Subscription subscription)
    {
        var item = subscription.Items?.Data.FirstOrDefault();
        return new StripeSubscriptionSnapshot(
            subscription.Id,
            subscription.CustomerId,
            subscription.Status,
            item is null ? null : new DateTimeOffset(item.CurrentPeriodStart.ToUniversalTime()),
            item is null ? null : new DateTimeOffset(item.CurrentPeriodEnd.ToUniversalTime()),
            subscription.CancelAtPeriodEnd,
            subscription.Items?.Data.Select(value => value.Price?.Id).Where(value => !string.IsNullOrWhiteSpace(value)).Cast<string>().ToArray() ?? []);
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private StripeClient Client() => new(configuration["Stripe:SecretKey"]
        ?? throw new InvalidOperationException("Stripe secret key is not configured."));
}
