namespace CivilSite.Core;

public static class CommerceModes
{
    public const string Disabled = "disabled";
    public const string BetaGrants = "beta_grants";
    public const string Stripe = "stripe";

    public static bool IsSupported(string? value) =>
        value is Disabled or BetaGrants or Stripe;
}

public static class EntitlementSources
{
    public const string Development = "development";
    public const string BetaGrant = "beta_grant";
    public const string BetaDeveloper = "beta_developer";
    public const string Stripe = "stripe";
}

public sealed class CommercePolicy
{
    public CommercePolicy(
        string mode,
        bool allowDevelopmentEntitlements = false,
        string? releaseChannel = null,
        string? betaDeveloperObjectId = null,
        bool betaDeveloperUnlimited = false)
    {
        if (!CommerceModes.IsSupported(mode))
            throw new ArgumentException("Billing mode must be disabled, beta_grants, or stripe.", nameof(mode));

        Mode = mode;
        AllowDevelopmentEntitlements = allowDevelopmentEntitlements;
        ReleaseChannel = releaseChannel;
        BetaDeveloperObjectId = betaDeveloperObjectId;
        BetaDeveloperUnlimited = betaDeveloperUnlimited;
    }

    public string Mode { get; }
    public bool AllowDevelopmentEntitlements { get; }
    public string? ReleaseChannel { get; }
    public string? BetaDeveloperObjectId { get; }
    public bool BetaDeveloperUnlimited { get; }
    public bool UsesStripe => Mode == CommerceModes.Stripe;

    public bool HasProAccess(EntitlementDocument entitlement, DateTimeOffset now)
    {
        if (!string.Equals(entitlement.Plan, "pro", StringComparison.OrdinalIgnoreCase)) return false;

        if (string.Equals(entitlement.EntitlementSource, EntitlementSources.Development, StringComparison.OrdinalIgnoreCase)
            || string.Equals(entitlement.StripeStatus, EntitlementSources.Development, StringComparison.OrdinalIgnoreCase))
            return AllowDevelopmentEntitlements;

        if (Mode == CommerceModes.Disabled) return false;

        if (Mode == CommerceModes.BetaGrants
            && string.Equals(entitlement.EntitlementSource, EntitlementSources.BetaDeveloper, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(ReleaseChannel, "beta", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(BetaDeveloperObjectId)
                && string.Equals(entitlement.ExternalIdentityObjectId, BetaDeveloperObjectId, StringComparison.OrdinalIgnoreCase);
        }

        if (Mode == CommerceModes.BetaGrants)
            return string.Equals(entitlement.EntitlementSource, EntitlementSources.BetaGrant, StringComparison.OrdinalIgnoreCase)
                && entitlement.AccessEndsAt > now;

        if (!string.IsNullOrWhiteSpace(entitlement.EntitlementSource)
            && !string.Equals(entitlement.EntitlementSource, EntitlementSources.Stripe, StringComparison.OrdinalIgnoreCase))
            return false;

        return entitlement.HasStripeProAccess(now);
    }

    public bool HasUnlimitedBetaDeveloperAccess(EntitlementDocument entitlement, DateTimeOffset now) =>
        BetaDeveloperUnlimited
        && Mode == CommerceModes.BetaGrants
        && string.Equals(ReleaseChannel, "beta", StringComparison.Ordinal)
        && string.Equals(entitlement.EntitlementSource, EntitlementSources.BetaDeveloper, StringComparison.OrdinalIgnoreCase)
        && HasProAccess(entitlement, now);
}
