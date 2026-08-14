using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class BillingService(
    HttpClient client,
    IConfiguration configuration,
    IReportRepository repository,
    IClock clock)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration["Stripe:SecretKey"])
        && !string.IsNullOrWhiteSpace(configuration["Stripe:ProPriceId"]);

    public async Task<string> CreateCheckoutAsync(string userId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        var appUrl = configuration["App:PublicUrl"]?.TrimEnd('/') ?? "http://localhost:5173";
        var fields = new Dictionary<string, string>
        {
            ["mode"] = "subscription",
            ["line_items[0][price]"] = configuration["Stripe:ProPriceId"]!,
            ["line_items[0][quantity]"] = "1",
            ["success_url"] = $"{appUrl}/app/account?checkout=success",
            ["cancel_url"] = $"{appUrl}/app/account?checkout=cancelled",
            ["client_reference_id"] = userId,
            ["metadata[user_id]"] = userId,
            ["allow_promotion_codes"] = "true"
        };
        if (!string.IsNullOrWhiteSpace(entitlement.StripeCustomerId))
        {
            fields["customer"] = entitlement.StripeCustomerId;
        }

        using var response = await SendStripeAsync("https://api.stripe.com/v1/checkout/sessions", fields, cancellationToken);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("url").GetString()
            ?? throw new InvalidOperationException("Stripe did not return a checkout URL.");
    }

    public async Task<string> CreatePortalAsync(string userId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        if (string.IsNullOrWhiteSpace(entitlement.StripeCustomerId))
        {
            throw new InvalidOperationException("No Stripe customer is associated with this account.");
        }
        var appUrl = configuration["App:PublicUrl"]?.TrimEnd('/') ?? "http://localhost:5173";
        using var response = await SendStripeAsync("https://api.stripe.com/v1/billing_portal/sessions", new Dictionary<string, string>
        {
            ["customer"] = entitlement.StripeCustomerId,
            ["return_url"] = $"{appUrl}/app/account"
        }, cancellationToken);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("url").GetString()
            ?? throw new InvalidOperationException("Stripe did not return a portal URL.");
    }

    public async Task ProcessWebhookAsync(string payload, string signatureHeader, CancellationToken cancellationToken)
    {
        var secret = configuration["Stripe:WebhookSecret"]
            ?? throw new InvalidOperationException("Stripe webhook secret is not configured.");
        VerifySignature(payload, signatureHeader, secret);
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        var eventId = root.GetProperty("id").GetString() ?? throw new InvalidOperationException("Stripe event has no ID.");
        if (await repository.HasWebhookEventAsync(eventId, cancellationToken))
        {
            return;
        }

        var type = root.GetProperty("type").GetString();
        var stripeObject = root.GetProperty("data").GetProperty("object");
        if (type == "checkout.session.completed")
        {
            var userId = GetString(stripeObject, "client_reference_id")
                ?? (stripeObject.TryGetProperty("metadata", out var metadata) ? GetString(metadata, "user_id") : null);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
                var eventTime = UnixDate(root, "created") ?? clock.UtcNow;
                entitlement.Plan = "pro";
                entitlement.StripeCustomerId = GetString(stripeObject, "customer");
                entitlement.StripeSubscriptionId = GetString(stripeObject, "subscription");
                entitlement.CurrentPeriodStart = eventTime;
                entitlement.CurrentPeriodEnd = eventTime.AddMonths(1);
                await repository.SaveEntitlementAsync(entitlement, cancellationToken);
            }
        }
        else if (type is "customer.subscription.updated" or "customer.subscription.deleted")
        {
            var customerId = GetString(stripeObject, "customer");
            if (!string.IsNullOrWhiteSpace(customerId))
            {
                var entitlement = await repository.FindEntitlementByCustomerAsync(customerId, cancellationToken);
                if (entitlement is not null)
                {
                    var status = GetString(stripeObject, "status");
                    entitlement.Plan = status is "active" or "trialing" ? "pro" : "free";
                    entitlement.StripeSubscriptionId = GetString(stripeObject, "id");
                    entitlement.CurrentPeriodStart = UnixDate(stripeObject, "current_period_start") ?? entitlement.CurrentPeriodStart;
                    entitlement.CurrentPeriodEnd = UnixDate(stripeObject, "current_period_end") ?? entitlement.CurrentPeriodEnd;
                    entitlement.CancelAtPeriodEnd = stripeObject.TryGetProperty("cancel_at_period_end", out var cancel) && cancel.GetBoolean();
                    await repository.SaveEntitlementAsync(entitlement, cancellationToken);
                }
            }
        }

        await repository.RecordWebhookEventAsync(eventId, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendStripeAsync(string url, Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", configuration["Stripe:SecretKey"]);
        var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return response;
    }

    private static void VerifySignature(string payload, string header, string secret)
    {
        var parts = header.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2)
            .ToLookup(part => part[0], part => part[1]);
        var timestampText = parts["t"].FirstOrDefault();
        var signatures = parts["v1"].ToArray();
        if (!long.TryParse(timestampText, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp)
            || Math.Abs((DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(timestamp)).TotalMinutes) > 5)
        {
            throw new StripeSignatureException("Stripe webhook timestamp is invalid or outside the tolerance window.");
        }
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestampText}.{payload}"));
        var valid = signatures.Any(signature =>
        {
            try
            {
                return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(signature));
            }
            catch (FormatException)
            {
                return false;
            }
        });
        if (!valid)
        {
            throw new StripeSignatureException("Stripe webhook signature is invalid.");
        }
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;

    private static DateTimeOffset? UnixDate(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt64(out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Stripe billing is not configured.");
        }
    }
}
