using CivilSite.Core;

namespace CivilSite.Api;

public static class ProductionConfigurationValidator
{
    public static void Validate(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsProduction()) return;

        var configuration = builder.Configuration;
        var missing = new List<string>();
        Require(configuration.GetConnectionString("Postgres"), "ConnectionStrings:Postgres", missing);
        var releaseChannel = configuration["App:ReleaseChannel"];
        if (releaseChannel is not ("beta" or "production"))
            missing.Add("App:ReleaseChannel=beta|production");
        var billingMode = configuration["Billing:Mode"];
        if (!CommerceModes.IsSupported(billingMode))
            missing.Add("Billing:Mode=disabled|beta_grants|stripe");
        if (billingMode == CommerceModes.BetaGrants && releaseChannel != "beta")
            missing.Add("Billing:Mode=beta_grants is restricted to App:ReleaseChannel=beta");
        ValidateBetaDeveloperAccess(configuration, billingMode, releaseChannel, missing);
        Require(configuration["Authentication:Authority"], "Authentication:Authority", missing);
        Require(configuration["Authentication:Audience"], "Authentication:Audience", missing);
        RequireHttps(configuration["App:PublicUrl"], "App:PublicUrl", missing);
        Require(configuration["AzureMaps:ClientId"], "AzureMaps:ClientId", missing);
        RequireHttps(configuration["Storage:ServiceUri"], "Storage:ServiceUri", missing);
        Require(configuration["ServiceBus:FullyQualifiedNamespace"], "ServiceBus:FullyQualifiedNamespace", missing);
        RequireHttps(configuration["PdfRenderer:BaseUrl"], "PdfRenderer:BaseUrl", missing);
        Require(configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"], "APPLICATIONINSIGHTS_CONNECTION_STRING", missing);
        if (billingMode == CommerceModes.Stripe)
        {
            Require(configuration["Stripe:SecretKey"], "Stripe:SecretKey", missing);
            Require(configuration["Stripe:WebhookSecret"], "Stripe:WebhookSecret", missing);
            Require(configuration["Stripe:ProPriceId"], "Stripe:ProPriceId", missing);
        }
        Require(configuration["Providers:NwsUserAgent"], "Providers:NwsUserAgent", missing);
        if (billingMode != CommerceModes.Disabled)
        {
            Require(configuration["Providers:AirNowApiKey"], "Providers:AirNowApiKey", missing);
            Require(configuration["Providers:NrelApiKey"], "Providers:NrelApiKey", missing);
        }
        Require(configuration["Proxy:KnownNetwork"], "Proxy:KnownNetwork", missing);
        if (!string.IsNullOrWhiteSpace(configuration["Development:DemoPlan"]))
            missing.Add("Development:DemoPlan must be unset");
        var nws = configuration["Providers:NwsUserAgent"];
        if (!string.IsNullOrWhiteSpace(nws)
            && !System.Text.RegularExpressions.Regex.IsMatch(nws, @"^[^/\s]+/[^\s]+\s+\(\+(?:https://|mailto:).+\)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            missing.Add("Providers:NwsUserAgent (product/version and monitored HTTPS or mailto contact)");
        if (configuration.GetValue("Worker:RunInApi", true)) missing.Add("Worker:RunInApi=false");

        if (missing.Count > 0)
            throw new InvalidOperationException($"Production configuration is incomplete: {string.Join(", ", missing)}.");
    }

    private static void Require(string? value, string name, ICollection<string> missing)
    {
        if (string.IsNullOrWhiteSpace(value)) missing.Add(name);
    }

    private static void RequireHttps(string? value, string name, ICollection<string> missing)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            missing.Add($"{name} (HTTPS)");
    }

    private static void ValidateBetaDeveloperAccess(
        IConfiguration configuration,
        string? billingMode,
        string? releaseChannel,
        ICollection<string> missing)
    {
        var enabled = configuration.GetValue("BetaDeveloperAccess:Enabled", false);
        if (configuration.GetValue("BetaDeveloperAccess:Unlimited", false) && !enabled)
            missing.Add("BetaDeveloperAccess:Unlimited requires BetaDeveloperAccess:Enabled=true");
        if (!enabled) return;
        if (billingMode != CommerceModes.BetaGrants || releaseChannel != "beta")
            missing.Add("BetaDeveloperAccess:Enabled is restricted to beta_grants on App:ReleaseChannel=beta");
        if (!System.Net.Mail.MailAddress.TryCreate(configuration["BetaDeveloperAccess:Email"], out _))
            missing.Add("BetaDeveloperAccess:Email (valid email address)");
        if (!Guid.TryParse(configuration["BetaDeveloperAccess:ObjectId"], out _))
            missing.Add("BetaDeveloperAccess:ObjectId (External ID object GUID)");
    }
}
