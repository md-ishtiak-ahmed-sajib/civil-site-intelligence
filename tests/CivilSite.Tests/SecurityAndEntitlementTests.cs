using CivilSite.Api;
using CivilSite.Core;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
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
    public async Task BetaDeveloperAccess_RequiresMatchingSignedClaimsAndUnlimitedFlagIsBetaOnly()
    {
        const string ownerEmail = "owner@example.test";
        const string ownerObjectId = "6ee81882-cb74-4c94-8eac-d19649944761";
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var databaseOptions = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite(connection).Options;
        await using (var database = new CivilSiteDbContext(databaseOptions))
            await database.Database.EnsureCreatedAsync();

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:ReleaseChannel"] = "beta",
            ["Billing:Mode"] = "beta_grants",
            ["BetaDeveloperAccess:Enabled"] = "true",
            ["BetaDeveloperAccess:Unlimited"] = "true",
            ["BetaDeveloperAccess:Email"] = ownerEmail,
            ["BetaDeveloperAccess:ObjectId"] = ownerObjectId
        }).Build();
        var provisioner = new BetaDeveloperEntitlementProvisioner(configuration, new TestContextFactory(databaseOptions));

        await provisioner.EnsureAsync(CreatePrincipal("owner-subject", ownerObjectId, ownerEmail), default);
        await provisioner.EnsureAsync(CreatePrincipal("owner-subject", ownerObjectId, ownerEmail), default);
        await provisioner.EnsureAsync(CreatePrincipal("wrong-object", Guid.NewGuid().ToString(), ownerEmail), default);
        await provisioner.EnsureAsync(CreatePrincipal("wrong-email", ownerObjectId, "different@example.test"), default);
        await provisioner.EnsureAsync(CreatePrincipal("wrong-scope", ownerObjectId, ownerEmail, "openid"), default);

        var now = new DateTimeOffset(2026, 8, 25, 12, 0, 0, TimeSpan.Zero);
        var policy = new CommercePolicy(CommerceModes.BetaGrants, false, "beta", ownerObjectId);
        await using var verification = new CivilSiteDbContext(databaseOptions);
        var repository = new EfReportRepository(verification);
        var owner = await repository.GetEntitlementAsync("owner-subject", default);
        Assert.Equal("pro", owner.Plan);
        Assert.Equal(EntitlementSources.BetaDeveloper, owner.EntitlementSource);
        Assert.Equal(ownerObjectId, owner.ExternalIdentityObjectId);
        Assert.Null(owner.AccessEndsAt);
        Assert.True(policy.HasProAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants, false, "beta", null).HasProAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants, false, "production", ownerObjectId).HasProAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants, false, "beta", Guid.NewGuid().ToString()).HasProAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.Disabled, false, "beta", ownerObjectId).HasProAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.Stripe, false, "beta", ownerObjectId).HasProAccess(owner, now));
        Assert.Equal("free", (await repository.GetEntitlementAsync("wrong-object", default)).Plan);
        Assert.Equal("free", (await repository.GetEntitlementAsync("wrong-email", default)).Plan);
        Assert.Equal("free", (await repository.GetEntitlementAsync("wrong-scope", default)).Plan);

        var usage = await new QuotaService(repository, new FixedClock(now), policy).GetUsageAsync("owner-subject", default);
        Assert.Equal("pro", usage.Plan);
        Assert.Equal(25, usage.ReportLimit);
        Assert.Equal(100, usage.ProjectLimit);
        Assert.False(usage.ReportsUnlimited);
        Assert.False(usage.ProjectsUnlimited);
        Assert.Equal(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero), usage.PeriodStart);
        Assert.Equal(new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), usage.PeriodEnd);

        var unlimitedPolicy = new CommercePolicy(CommerceModes.BetaGrants, false, "beta", ownerObjectId, true);
        var unlimitedQuota = new QuotaService(repository, new FixedClock(now), unlimitedPolicy);
        usage = await unlimitedQuota.GetUsageAsync("owner-subject", default);
        Assert.True(usage.ReportsUnlimited);
        Assert.True(usage.ProjectsUnlimited);
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants, false, "production", ownerObjectId, true)
            .HasUnlimitedBetaDeveloperAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.Disabled, false, "beta", ownerObjectId, true)
            .HasUnlimitedBetaDeveloperAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.Stripe, false, "beta", ownerObjectId, true)
            .HasUnlimitedBetaDeveloperAccess(owner, now));
        Assert.False(new CommercePolicy(CommerceModes.BetaGrants, false, "beta", ownerObjectId, true)
            .HasUnlimitedBetaDeveloperAccess(new EntitlementDocument
            {
                UserId = "invited-user",
                Plan = "pro",
                EntitlementSource = EntitlementSources.BetaGrant,
                AccessEndsAt = now.AddDays(7)
            }, now));

        for (var index = 0; index < 25; index++)
        {
            await repository.CreateReportAsync(new ReportDocument
            {
                Id = $"owner-report-{index}",
                UserId = "owner-subject",
                ProjectId = "quota-test",
                Site = new SiteSnapshot(29.7604, -95.3698, 1, "Houston", now),
                Status = ReportStatus.Complete,
                CreatedAt = now,
                UpdatedAt = now,
                QuotaCredited = true
            }, default, enqueue: false);
        }
        for (var index = 0; index < 100; index++)
        {
            await repository.CreateProjectAsync(new ProjectDocument
            {
                Id = $"owner-project-{index}",
                UserId = "owner-subject",
                Name = $"Project {index}",
                CreatedAt = now,
                UpdatedAt = now
            }, default);
        }

        var normalQuota = new QuotaService(repository, new FixedClock(now), policy);
        await Assert.ThrowsAsync<QuotaExceededException>(() => normalQuota.EnsureReportAllowanceAsync("owner-subject", default));
        await Assert.ThrowsAsync<ProjectLimitExceededException>(() => normalQuota.EnsureProjectAllowanceAsync("owner-subject", default));
        await unlimitedQuota.EnsureReportAllowanceAsync("owner-subject", default);
        await unlimitedQuota.EnsureProjectAllowanceAsync("owner-subject", default);

        await repository.DeleteAccountAsync("owner-subject", default);
        Assert.False(policy.HasProAccess(await repository.GetEntitlementAsync("owner-subject", default), now));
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
        beta.Configuration["BetaDeveloperAccess:Enabled"] = "true";
        beta.Configuration["BetaDeveloperAccess:Unlimited"] = "true";
        beta.Configuration["BetaDeveloperAccess:Email"] = "owner@example.test";
        beta.Configuration["BetaDeveloperAccess:ObjectId"] = "6ee81882-cb74-4c94-8eac-d19649944761";
        ProductionConfigurationValidator.Validate(beta);

        beta.Configuration["BetaDeveloperAccess:Enabled"] = "false";
        Assert.Contains("Unlimited requires BetaDeveloperAccess:Enabled=true",
            Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(beta)).Message,
            StringComparison.Ordinal);
        beta.Configuration["BetaDeveloperAccess:Enabled"] = "true";

        beta.Configuration["BetaDeveloperAccess:ObjectId"] = "not-a-guid";
        Assert.Contains("External ID object GUID",
            Assert.Throws<InvalidOperationException>(() => ProductionConfigurationValidator.Validate(beta)).Message,
            StringComparison.Ordinal);
        beta.Configuration["BetaDeveloperAccess:ObjectId"] = "6ee81882-cb74-4c94-8eac-d19649944761";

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

    private static ClaimsPrincipal CreatePrincipal(string subject, string objectId, string email, string scope = "access_as_user") =>
        new(new ClaimsIdentity([
            new Claim("sub", subject),
            new Claim("oid", objectId),
            new Claim("scp", scope),
            new Claim("emails", JsonSerializer.Serialize(new[] { email }))
        ], "test"));

    private sealed class TestContextFactory(DbContextOptions<CivilSiteDbContext> options)
        : IDbContextFactory<CivilSiteDbContext>
    {
        public CivilSiteDbContext CreateDbContext() => new(options);

        public Task<CivilSiteDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class FixedClock(DateTimeOffset value) : IClock
    {
        public DateTimeOffset UtcNow => value;
    }
}
