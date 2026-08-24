using CivilSite.Core;

namespace CivilSite.Api;

public sealed class BillingService(
    IConfiguration configuration,
    IReportRepository repository,
    IStripeBillingGateway stripe,
    IClock clock,
    CommercePolicy commercePolicy)
{
    private static readonly TimeSpan PaymentGrace = TimeSpan.FromDays(7);

    public bool IsConfigured => commercePolicy.UsesStripe
        && !string.IsNullOrWhiteSpace(configuration["Stripe:SecretKey"])
        && !string.IsNullOrWhiteSpace(configuration["Stripe:WebhookSecret"])
        && !string.IsNullOrWhiteSpace(configuration["Stripe:ProPriceId"]);

    public async Task<string> CreateCheckoutAsync(string userId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        return await stripe.CreateCheckoutAsync(userId, entitlement.StripeCustomerId,
            configuration["Stripe:ProPriceId"]!, PublicUrl(), cancellationToken);
    }

    public async Task<string> CreatePortalAsync(string userId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        if (string.IsNullOrWhiteSpace(entitlement.StripeCustomerId))
            throw new InvalidOperationException("No Stripe customer is associated with this account.");
        return await stripe.CreatePortalAsync(entitlement.StripeCustomerId, PublicUrl(), cancellationToken);
    }

    public async Task ProcessWebhookAsync(string payload, string signatureHeader, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var secret = configuration["Stripe:WebhookSecret"]
            ?? throw new InvalidOperationException("Stripe webhook secret is not configured.");
        var envelope = stripe.VerifyWebhook(payload, signatureHeader, secret);
        if (await repository.HasWebhookEventAsync(envelope.Id, cancellationToken)) return;

        if (envelope.Type is not ("checkout.session.completed" or "customer.subscription.created"
            or "customer.subscription.updated" or "customer.subscription.deleted"
            or "invoice.payment_failed" or "invoice.payment_succeeded"))
        {
            await repository.ApplyBillingEventAsync(new BillingEventUpdate(
                envelope.Id, envelope.Type, envelope.CreatedAt, null, null, null,
                "free", "ignored", null, null, false, null, "ignored_unhandled_type"), cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(envelope.SubscriptionId))
        {
            await repository.ApplyBillingEventAsync(new BillingEventUpdate(
                envelope.Id, envelope.Type, envelope.CreatedAt, envelope.UserId, envelope.CustomerId, null,
                "free", "invalid", null, null, false, null, "ignored_missing_subscription"), cancellationToken);
            return;
        }

        var subscription = await stripe.GetSubscriptionAsync(envelope.SubscriptionId, cancellationToken);
        var configuredPrice = configuration["Stripe:ProPriceId"]!;
        var priceMatches = subscription.PriceIds.Contains(configuredPrice, StringComparer.Ordinal);
        var current = !string.IsNullOrWhiteSpace(envelope.UserId)
            ? await repository.GetEntitlementAsync(envelope.UserId, cancellationToken)
            : await repository.FindEntitlementByCustomerAsync(subscription.CustomerId, cancellationToken);
        DateTimeOffset? graceEndsAt = subscription.Status == "past_due" && priceMatches
            ? current?.GraceEndsAt ?? envelope.CreatedAt.Add(PaymentGrace)
            : null;
        var pro = priceMatches && (subscription.Status is "active" or "trialing"
            || subscription.Status == "past_due" && graceEndsAt > clock.UtcNow);
        var outcome = !priceMatches ? "rejected_wrong_price"
            : subscription.Status == "past_due" ? "payment_grace"
            : pro ? "pro_active" : "pro_inactive";

        await repository.ApplyBillingEventAsync(new BillingEventUpdate(
            envelope.Id, envelope.Type, envelope.CreatedAt, envelope.UserId,
            subscription.CustomerId, subscription.Id, pro ? "pro" : "free", subscription.Status,
            subscription.CurrentPeriodStart, subscription.CurrentPeriodEnd,
            subscription.CancelAtPeriodEnd, graceEndsAt, outcome), cancellationToken);
    }

    public async Task CancelForAccountDeletionAsync(string userId, CancellationToken cancellationToken)
    {
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        if (string.IsNullOrWhiteSpace(entitlement.StripeSubscriptionId)) return;
        if (!commercePolicy.UsesStripe)
            throw new InvalidOperationException("A Stripe-linked account cannot be deleted while Stripe billing is inactive.");
        if (string.Equals(entitlement.StripeStatus, "canceled", StringComparison.OrdinalIgnoreCase)) return;
        EnsureConfigured();
        var canceled = await stripe.CancelSubscriptionAsync(entitlement.StripeSubscriptionId, cancellationToken);
        entitlement.Plan = "free";
        entitlement.StripeStatus = canceled.Status;
        entitlement.CancelAtPeriodEnd = false;
        entitlement.GraceEndsAt = null;
        entitlement.CurrentPeriodEnd = canceled.CurrentPeriodEnd ?? clock.UtcNow;
        await repository.SaveEntitlementAsync(entitlement, cancellationToken);
    }

    private string PublicUrl() => configuration["App:PublicUrl"]?.TrimEnd('/')
        ?? throw new InvalidOperationException("The public application URL is not configured.");

    private void EnsureConfigured()
    {
        if (!commercePolicy.UsesStripe)
            throw new InvalidOperationException("Stripe billing is not offered in this release.");
        if (!IsConfigured) throw new InvalidOperationException("Stripe billing is not configured.");
    }
}
