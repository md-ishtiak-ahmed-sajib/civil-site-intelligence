using System.Security.Claims;
using System.Text.Json;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Api;

public sealed class BetaDeveloperEntitlementProvisioner(
    IConfiguration configuration,
    IDbContextFactory<CivilSiteDbContext> contextFactory)
{
    private static readonly string[] EmailClaimTypes =
        ["email", "emails", "preferred_username", ClaimTypes.Email];

    public async Task EnsureAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("BetaDeveloperAccess:Enabled", false)
            || !string.Equals(configuration["App:ReleaseChannel"], "beta", StringComparison.Ordinal)
            || !string.Equals(configuration["Billing:Mode"], CommerceModes.BetaGrants, StringComparison.Ordinal)
            || principal.Identity?.IsAuthenticated != true
            || !principal.HasScope(UserContext.AccessAsUserScope))
        {
            return;
        }

        var expectedEmail = configuration["BetaDeveloperAccess:Email"]?.Trim();
        var expectedObjectId = configuration["BetaDeveloperAccess:ObjectId"]?.Trim();
        var objectId = principal.FindFirstValue("oid");
        if (string.IsNullOrWhiteSpace(expectedEmail)
            || string.IsNullOrWhiteSpace(expectedObjectId)
            || !string.Equals(objectId, expectedObjectId, StringComparison.OrdinalIgnoreCase)
            || !HasExpectedEmail(principal, expectedEmail))
        {
            return;
        }

        var userId = principal.GetUserId();
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entitlement = await database.Entitlements
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        if (entitlement is not null
            && string.Equals(entitlement.EntitlementSource, EntitlementSources.BetaDeveloper, StringComparison.OrdinalIgnoreCase)
            && string.Equals(entitlement.ExternalIdentityObjectId, expectedObjectId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(entitlement.Plan, "pro", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (entitlement is not null
            && (!string.IsNullOrWhiteSpace(entitlement.StripeCustomerId)
                || !string.IsNullOrWhiteSpace(entitlement.StripeSubscriptionId)))
        {
            return;
        }

        entitlement ??= new EntitlementEntity { UserId = userId };
        if (database.Entry(entitlement).State == EntityState.Detached)
            database.Entitlements.Add(entitlement);

        entitlement.Plan = "pro";
        entitlement.EntitlementSource = EntitlementSources.BetaDeveloper;
        entitlement.ExternalIdentityObjectId = expectedObjectId;
        entitlement.AccessEndsAt = null;
        entitlement.CurrentPeriodStart = null;
        entitlement.CurrentPeriodEnd = null;
        entitlement.CancelAtPeriodEnd = false;
        entitlement.StripeStatus = null;
        entitlement.StripeCustomerId = null;
        entitlement.StripeSubscriptionId = null;
        entitlement.LastStripeEventCreatedAt = null;
        entitlement.GraceEndsAt = null;
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.ChangeTracker.Clear();
            var persisted = await database.Entitlements.AsNoTracking()
                .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
            if (persisted is null
                || !string.Equals(persisted.EntitlementSource, EntitlementSources.BetaDeveloper, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(persisted.ExternalIdentityObjectId, expectedObjectId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(persisted.Plan, "pro", StringComparison.OrdinalIgnoreCase))
            {
                throw;
            }
        }
    }

    internal static bool HasExpectedEmail(ClaimsPrincipal principal, string expectedEmail) =>
        principal.Claims
            .Where(claim => EmailClaimTypes.Contains(claim.Type, StringComparer.OrdinalIgnoreCase))
            .SelectMany(claim => ExpandClaimValue(claim.Value))
            .Any(value => string.Equals(value.Trim(), expectedEmail.Trim(), StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> ExpandClaimValue(string value)
    {
        if (!value.StartsWith("[", StringComparison.Ordinal))
            return [value];

        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!)
                    .ToArray()
                : [value];
        }
        catch (JsonException)
        {
            return [value];
        }
    }
}
