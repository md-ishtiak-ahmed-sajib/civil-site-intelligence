using CivilSite.Api;
using CivilSite.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CivilSite.Tests;

public sealed class SecurityAndEntitlementTests
{
    [Fact]
    public void ApiScopeValidation_AcceptsOnlyTheDelegatedAccessScope()
    {
        var valid = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("scp", "openid access_as_user profile")], "test"));
        var mapped = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("http://schemas.microsoft.com/identity/claims/scope", "openid access_as_user profile")], "test"));
        var missing = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("scp", "openid profile")], "test"));

        Assert.True(valid.HasScope(UserContext.AccessAsUserScope));
        Assert.True(mapped.HasScope(UserContext.AccessAsUserScope));
        Assert.False(missing.HasScope(UserContext.AccessAsUserScope));
        Assert.False(new ClaimsPrincipal().HasScope(UserContext.AccessAsUserScope));
    }

    [Theory]
    [InlineData("https://www.fema.gov/flood-maps", false)]
    [InlineData("https://hazards.fema.gov/arcgis/rest/services/public/NFHL/MapServer", true)]
    [InlineData("http://www.fema.gov/flood-maps", false)]
    [InlineData("https://unapproved-source.example.gov/record", false)]
    [InlineData("https://example.com/redirect", false)]
    [InlineData("javascript:alert(1)", false)]
    public void SourceLinks_RequireHttpsAndAnApprovedHost(string value, bool expected) =>
        Assert.Equal(expected, SourceLinkPolicy.IsApproved(value));

    [Fact]
    public void PastDueEntitlement_ExpiresAfterOneGracePeriod()
    {
        var now = new DateTimeOffset(2026, 8, 21, 0, 0, 0, TimeSpan.Zero);
        var entitlement = new EntitlementDocument
        {
            UserId = "billing-user", Plan = "pro", StripeStatus = "past_due", GraceEndsAt = now.AddDays(7)
        };
        Assert.True(entitlement.HasProAccess(now.AddDays(6)));
        Assert.False(entitlement.HasProAccess(now.AddDays(8)));
        entitlement.StripeStatus = "active";
        Assert.True(entitlement.HasProAccess(now.AddDays(8)));
    }

    [Fact]
    public void DevelopmentEntitlement_EnablesProWithoutChangingProductionStripeRules()
    {
        var entitlement = new EntitlementDocument
        {
            UserId = "demo-user", Plan = "pro", StripeStatus = "development"
        };
        Assert.True(entitlement.HasProAccess(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CommercePolicy_IsolatesBetaStripeAndDisabledEntitlements()
    {
        var now = new DateTimeOffset(2026, 8, 24, 0, 0, 0, TimeSpan.Zero);
        var grant = new EntitlementDocument
        {
            UserId = "beta-user", Plan = "pro", EntitlementSource = EntitlementSources.BetaGrant,
            AccessEndsAt = now.AddDays(7)
        };
        var beta = new CommercePolicy(CommerceModes.BetaGrants);
        Assert.True(beta.HasProAccess(grant, now));
        Assert.False(beta.HasProAccess(grant, now.AddDays(8)));
        Assert.False(new CommercePolicy(CommerceModes.Stripe).HasProAccess(grant, now));
        Assert.False(new CommercePolicy(CommerceModes.Disabled).HasProAccess(grant, now));

        var stripe = new EntitlementDocument
        {
            UserId = "stripe-user", Plan = "pro", EntitlementSource = EntitlementSources.Stripe,
            StripeStatus = "active"
        };
        Assert.True(new CommercePolicy(CommerceModes.Stripe).HasProAccess(stripe, now));
        Assert.False(beta.HasProAccess(stripe, now));
    }

    [Fact]
    public void CommercePolicy_AllowsDevelopmentEntitlementOnlyWhenExplicitlyEnabled()
    {
        var entitlement = new EntitlementDocument
        {
            UserId = "demo-user", Plan = "pro", EntitlementSource = EntitlementSources.Development,
            StripeStatus = "development"
        };
        Assert.True(new CommercePolicy(CommerceModes.BetaGrants, true).HasProAccess(entitlement, DateTimeOffset.UtcNow));
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants).HasProAccess(entitlement, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ProductionApiConfiguration_FailsClosedAndAcceptsCompleteSettings()
    {
        var incomplete = CreateProductionBuilder([]);
        var failure = Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(incomplete));
        Assert.Contains("ConnectionStrings:Postgres", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Worker:RunInApi=false", failure.Message, StringComparison.Ordinal);

        var complete = CreateProductionBuilder(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=private.example;Database=civilsite;Username=app;Password=not-a-real-secret",
            ["App:ReleaseChannel"] = "production",
            ["Billing:Mode"] = "stripe",
            ["Authentication:Authority"] = "https://login.example.test/tenant",
            ["Authentication:Audience"] = "api://civil-site",
            ["App:PublicUrl"] = "https://app.example.test",
            ["AzureMaps:ClientId"] = "maps-client",
            ["Storage:ServiceUri"] = "https://storage.example.test",
            ["ServiceBus:FullyQualifiedNamespace"] = "bus.example.test",
            ["PdfRenderer:BaseUrl"] = "https://pdf.example.test",
            ["APPLICATIONINSIGHTS_CONNECTION_STRING"] = "InstrumentationKey=00000000-0000-0000-0000-000000000000",
            ["Stripe:SecretKey"] = "configured",
            ["Stripe:WebhookSecret"] = "configured",
            ["Stripe:ProPriceId"] = "price_pro",
            ["Providers:NwsUserAgent"] = "CivilSiteIntelligence/1.0 (+https://app.example.test/support)",
            ["Providers:AirNowApiKey"] = "configured",
            ["Providers:NrelApiKey"] = "configured",
            ["Proxy:KnownNetwork"] = "10.20.0.0/23",
            ["Worker:RunInApi"] = "false"
        });
        ProductionConfigurationValidator.Validate(complete);

        var freeOnly = CreateProductionBuilder(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=private.example;Database=civilsite;Username=app;Password=not-a-real-secret",
            ["App:ReleaseChannel"] = "production",
            ["Billing:Mode"] = "disabled",
            ["Authentication:Authority"] = "https://login.example.test/tenant",
            ["Authentication:Audience"] = "api://civil-site",
            ["App:PublicUrl"] = "https://app.example.test",
            ["AzureMaps:ClientId"] = "maps-client",
            ["Storage:ServiceUri"] = "https://storage.example.test",
            ["ServiceBus:FullyQualifiedNamespace"] = "bus.example.test",
            ["PdfRenderer:BaseUrl"] = "https://pdf.example.test",
            ["APPLICATIONINSIGHTS_CONNECTION_STRING"] = "InstrumentationKey=00000000-0000-0000-0000-000000000000",
            ["Providers:NwsUserAgent"] = "CivilSiteIntelligence/1.0 (+https://app.example.test/support)",
            ["Proxy:KnownNetwork"] = "10.20.0.0/23",
            ["Worker:RunInApi"] = "false"
        });
        ProductionConfigurationValidator.Validate(freeOnly);

        var beta = CreateProductionBuilder(freeOnly.Configuration.AsEnumerable()
            .Where(item => item.Value is not null)
            .ToDictionary(item => item.Key, item => item.Value));
        beta.Configuration["App:ReleaseChannel"] = "beta";
        beta.Configuration["Billing:Mode"] = "beta_grants";
        beta.Configuration["Providers:AirNowApiKey"] = "airnow-test";
        beta.Configuration["Providers:NrelApiKey"] = "nrel-test";
        ProductionConfigurationValidator.Validate(beta);

        beta.Configuration["Providers:NrelApiKey"] = null;
        Assert.Contains("Providers:NrelApiKey",
            Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(beta)).Message,
            StringComparison.Ordinal);

        var unsafeBeta = CreateProductionBuilder(freeOnly.Configuration.AsEnumerable()
            .Where(item => item.Value is not null)
            .ToDictionary(item => item.Key, item => item.Value));
        unsafeBeta.Configuration["Billing:Mode"] = "beta_grants";
        Assert.Contains("restricted to App:ReleaseChannel=beta",
            Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(unsafeBeta)).Message,
            StringComparison.Ordinal);

        complete.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Development:DemoPlan"] = "pro"
        });
        Assert.Contains("Development:DemoPlan must be unset",
            Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(complete)).Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void StripeGateway_VerifiesOfficialSignatureAndRejectsTampering()
    {
        const string secret = "whsec_test_only_contract";
        var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_signature_contract",
            type = "checkout.session.completed",
            created,
            data = new { @object = new { @object = "checkout.session", client_reference_id = "user-1", customer = "cus_1", subscription = "sub_1" } }
        });
        var digest = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{created}.{payload}"));
        var signature = $"t={created},v1={Convert.ToHexString(digest).ToLowerInvariant()}";
        var gateway = new StripeBillingGateway(new ConfigurationBuilder().Build());

        var envelope = gateway.VerifyWebhook(payload, signature, secret);
        Assert.Equal("evt_signature_contract", envelope.Id);
        Assert.Equal("user-1", envelope.UserId);
        Assert.Throws<StripeSignatureException>(() => gateway.VerifyWebhook(payload + " ", signature, secret));
    }

    private static WebApplicationBuilder CreateProductionBuilder(
        IEnumerable<KeyValuePair<string, string?>> settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(Program).Assembly.FullName
        });
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }
}
