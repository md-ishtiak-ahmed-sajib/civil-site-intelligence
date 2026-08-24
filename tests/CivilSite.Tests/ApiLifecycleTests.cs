using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CivilSite.Core;
using CivilSite.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CivilSite.Tests;

public sealed class ApiLifecycleTests
{
    [Fact]
    public async Task DisabledCommerce_ReturnsSafeBillingProblemAndAllowsDeletionWithoutStripe()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-free-release-{Guid.NewGuid():n}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Path"] = databasePath,
                ["Worker:RunInApi"] = "false",
                ["Development:DemoPlan"] = "free",
                ["Billing:Mode"] = "disabled"
            }));
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "free-release-user");

        var checkout = await client.PostAsync("/api/v1/billing/checkout", null);
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, checkout.StatusCode);
        using var problem = JsonDocument.Parse(await checkout.Content.ReadAsStringAsync());
        Assert.Equal("Service is not configured or unavailable", problem.RootElement.GetProperty("title").GetString());

        var webhook = await client.PostAsync("/api/v1/webhooks/stripe", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, webhook.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/account")).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
            await repository.SaveEntitlementAsync(new EntitlementDocument
            {
                UserId = "linked-free-release-user",
                Plan = "pro",
                EntitlementSource = EntitlementSources.Stripe,
                StripeSubscriptionId = "sub_must_not_be_orphaned",
                StripeStatus = "active"
            }, default);
        }
        client.DefaultRequestHeaders.Remove("X-User-Id");
        client.DefaultRequestHeaders.Add("X-User-Id", "linked-free-release-user");
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, (await client.DeleteAsync("/api/v1/account")).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
            Assert.Equal("sub_must_not_be_orphaned",
                (await repository.GetEntitlementAsync("linked-free-release-user", default)).StripeSubscriptionId);
        }
    }

    [Fact]
    public async Task AccountExportDeletionAndStripeReplay_AreIdempotent()
    {
        const string webhookSecret = "whsec_contract_test";
        const string proPrice = "price_contract_pro";
        var stripe = new TestStripeGateway(proPrice);
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-lifecycle-{Guid.NewGuid():n}.db");
        var artifactPath = Path.Combine(Path.GetTempPath(), $"civil-site-artifacts-{Guid.NewGuid():n}");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Path"] = databasePath,
                ["Storage:LocalPath"] = artifactPath,
                ["Worker:RunInApi"] = "false",
                ["Billing:Mode"] = "stripe",
                ["Stripe:SecretKey"] = "sk_test_contract",
                ["Stripe:WebhookSecret"] = webhookSecret,
                ["Stripe:ProPriceId"] = proPrice
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IUnitedStatesLocationResolver, TestLocationResolver>();
                services.AddSingleton<IStripeBillingGateway>(stripe);
            });
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "lifecycle-user");

        var projectResponse = await client.PostAsJsonAsync("/api/v1/projects", new CreateProjectRequest("Lifecycle project"));
        projectResponse.EnsureSuccessStatusCode();
        var project = await projectResponse.Content.ReadFromJsonAsync<ProjectDocument>();
        Assert.NotNull(project);
        var renameResponse = await client.PutAsJsonAsync($"/api/v1/projects/{project.Id}", new UpdateProjectRequest("Renamed lifecycle project"));
        renameResponse.EnsureSuccessStatusCode();
        Assert.Equal("Renamed lifecycle project", (await renameResponse.Content.ReadFromJsonAsync<ProjectDocument>())?.Name);

        var foreignResponse = await client.PostAsJsonAsync(
            "/api/v1/reports",
            new CreateReportRequest(project.Id, 43.6532, -79.3832, 1, "Toronto"));
        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, foreignResponse.StatusCode);
        Assert.Empty(await client.GetFromJsonAsync<ReportDocument[]>("/api/v1/reports") ?? []);

        var createReport = new CreateReportRequest(project.Id, 29.7604, -95.3698, 1, "Houston test site");
        var reportIds = new List<string>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var reportRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reports") { Content = JsonContent.Create(createReport) };
            reportRequest.Headers.Add("Idempotency-Key", "lifecycle-create-report");
            var reportResponse = await client.SendAsync(reportRequest);
            reportResponse.EnsureSuccessStatusCode();
            using var reportDocument = JsonDocument.Parse(await reportResponse.Content.ReadAsStringAsync());
            reportIds.Add(reportDocument.RootElement.GetProperty("id").GetString()!);
        }
        Assert.Equal(reportIds[0], reportIds[1]);
        using (var reportsDocument = JsonDocument.Parse(await client.GetStringAsync("/api/v1/reports")))
            Assert.Single(reportsDocument.RootElement.EnumerateArray());

        var evidenceBytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl2nS8AAAAASUVORK5CYII=");
        const string artifactId = "owner-scope-test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
            var artifactStore = scope.ServiceProvider.GetRequiredService<IArtifactStore>();
            var report = await repository.GetReportAsync("lifecycle-user", reportIds[0], default);
            Assert.NotNull(report);
            report.Modules["land_cover"] = new ModuleResult("land_cover", ModuleStatus.Available, "Artifact test", [],
                [new Evidence("nlcd", "Annual NLCD", "https://www.mrlc.gov/", DateTimeOffset.UtcNow,
                    Convert.ToHexString(SHA256.HashData(evidenceBytes)).ToLowerInvariant(), "2025", "CONUS", "Screening only.",
                    "Annual NLCD CU C1.2", null,
                    [new EvidenceArtifactReference(artifactId, "land-cover-map", "image/png",
                        Convert.ToHexString(SHA256.HashData(evidenceBytes)).ToLowerInvariant(), [-95.4, 29.7, -95.3, 29.8],
                        "Annual NLCD CU C1.2", "https://www.mrlc.gov/", DateTimeOffset.UtcNow)])], [], [], false, 0);
            await repository.SaveReportAsync(report, default);
            await artifactStore.SaveAsync("lifecycle-user", ArtifactKeys.Evidence(report.Id, artifactId), evidenceBytes, "image/png", default);
        }
        Assert.Equal(evidenceBytes, await client.GetByteArrayAsync($"/api/v1/reports/{reportIds[0]}/artifacts/{artifactId}"));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var artifactStore = scope.ServiceProvider.GetRequiredService<IArtifactStore>();
            await artifactStore.SaveAsync("lifecycle-user", ArtifactKeys.SiteMap(reportIds[0]), evidenceBytes, "image/png", default);
        }
        var mapResponse = await client.GetAsync($"/api/v1/reports/{reportIds[0]}/map");
        mapResponse.EnsureSuccessStatusCode();
        Assert.Equal(Convert.ToHexString(SHA256.HashData(evidenceBytes)).ToLowerInvariant(), mapResponse.Headers.GetValues("X-Artifact-Sha256").Single());
        Assert.Equal(reportIds[0], mapResponse.Headers.GetValues("X-Snapshot-Id").Single());
        using (var otherUserClient = factory.CreateClient())
        {
            otherUserClient.DefaultRequestHeaders.Add("X-User-Id", "other-user");
            Assert.Equal(System.Net.HttpStatusCode.NotFound,
                (await otherUserClient.GetAsync($"/api/v1/reports/{reportIds[0]}/artifacts/{artifactId}")).StatusCode);
            Assert.Equal(System.Net.HttpStatusCode.NotFound,
                (await otherUserClient.GetAsync($"/api/v1/reports/{reportIds[0]}/map")).StatusCode);
        }
        var refreshIds = new List<string>();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/reports/{reportIds[0]}/refresh");
            refreshRequest.Headers.Add("Idempotency-Key", "lifecycle-refresh-report");
            var refreshResponse = await client.SendAsync(refreshRequest);
            refreshResponse.EnsureSuccessStatusCode();
            using var refreshDocument = JsonDocument.Parse(await refreshResponse.Content.ReadAsStringAsync());
            refreshIds.Add(refreshDocument.RootElement.GetProperty("id").GetString()!);
        }
        Assert.Equal(refreshIds[0], refreshIds[1]);
        using (var reportsDocument = JsonDocument.Parse(await client.GetStringAsync("/api/v1/reports")))
            Assert.Equal(2, reportsDocument.RootElement.GetArrayLength());

        using (var readiness = JsonDocument.Parse(await client.GetStringAsync("/api/v1/providers/readiness")))
        {
            var items = readiness.RootElement.EnumerateArray().ToArray();
            Assert.Contains(items, item => item.GetProperty("module").GetString() == "climate" && item.GetProperty("state").GetString() == "plan_required");
            Assert.Contains(items, item => item.GetProperty("module").GetString() == "transportation" && item.GetProperty("state").GetString() == "dataset_required");
            Assert.Contains(items, item => item.GetProperty("module").GetString() == "azure_maps" && item.GetProperty("state").GetString() == "configuration_required");
        }

        var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = JsonSerializer.Serialize(new
        {
            id = "evt_idempotent_checkout",
            type = "checkout.session.completed",
            created,
            data = new
            {
                @object = new
                {
                    client_reference_id = "lifecycle-user",
                    customer = "cus_lifecycle",
                    subscription = "sub_lifecycle"
                }
            }
        });
        var signature = Signature(payload, webhookSecret, created);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/stripe")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("Stripe-Signature", signature);
            var webhookResponse = await client.SendAsync(request);
            webhookResponse.EnsureSuccessStatusCode();
        }

        var usage = await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage");
        Assert.NotNull(usage);
        Assert.Equal("pro", usage.Plan);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(created), usage.PeriodStart);

        stripe.Status = "past_due";
        await SendWebhookAsync(client, "evt_payment_failed", "invoice.payment_failed", created + 10, webhookSecret);
        usage = await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage");
        Assert.Equal("pro", usage?.Plan);
        Assert.Equal("past_due", usage?.BillingStatus);
        Assert.NotNull(usage?.GraceEndsAt);

        stripe.Status = "active";
        stripe.PriceIds = ["price_not_ours"];
        await SendWebhookAsync(client, "evt_wrong_price", "customer.subscription.updated", created + 20, webhookSecret);
        usage = await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage");
        Assert.Equal("free", usage?.Plan);

        stripe.PriceIds = [proPrice];
        await SendWebhookAsync(client, "evt_old_active", "customer.subscription.updated", created + 15, webhookSecret);
        Assert.Equal("free", (await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage"))?.Plan);

        await SendWebhookAsync(client, "evt_payment_recovered", "invoice.payment_succeeded", created + 30, webhookSecret);
        usage = await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage");
        Assert.Equal("pro", usage?.Plan);
        Assert.Equal("active", usage?.BillingStatus);
        Assert.Null(usage?.GraceEndsAt);

        var logoBytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl2nS8AAAAASUVORK5CYII=");
        using (var logoForm = new MultipartFormDataContent())
        {
            logoForm.Add(new ByteArrayContent(logoBytes), "logo", "company.png");
            var logoUpload = await client.PutAsync("/api/v1/account/branding/logo", logoForm);
            logoUpload.EnsureSuccessStatusCode();
        }
        Assert.True((await client.GetFromJsonAsync<BrandingStatus>("/api/v1/account/branding"))?.HasLogo);
        var logoDownload = await client.GetByteArrayAsync("/api/v1/account/branding/logo");
        Assert.Equal(logoBytes, logoDownload);

        var export = await client.GetAsync("/api/v1/account/export");
        export.EnsureSuccessStatusCode();
        using var exportDocument = JsonDocument.Parse(await export.Content.ReadAsStringAsync());
        Assert.Single(exportDocument.RootElement.GetProperty("projects").EnumerateArray());
        Assert.Equal("pro", exportDocument.RootElement.GetProperty("entitlement").GetProperty("plan").GetString());
        Assert.False(exportDocument.RootElement.GetProperty("entitlement").TryGetProperty("stripeCustomerId", out _));

        stripe.FailCancellation = true;
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, (await client.DeleteAsync("/api/v1/account")).StatusCode);
        Assert.NotEmpty(await client.GetFromJsonAsync<ProjectDocument[]>("/api/v1/projects") ?? []);
        stripe.FailCancellation = false;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var billing = scope.ServiceProvider.GetRequiredService<BillingService>();
            await billing.CancelForAccountDeletionAsync("lifecycle-user", default);
            await billing.CancelForAccountDeletionAsync("lifecycle-user", default);
        }
        Assert.Equal(1, stripe.SuccessfulCancellationCalls);
        var deletion = await client.DeleteAsync("/api/v1/account");
        Assert.Equal(System.Net.HttpStatusCode.NoContent, deletion.StatusCode);
        Assert.Empty(await client.GetFromJsonAsync<ProjectDocument[]>("/api/v1/projects") ?? []);
        Assert.Equal("free", (await client.GetFromJsonAsync<UsageSummary>("/api/v1/usage"))?.Plan);
        Assert.False((await client.GetFromJsonAsync<BrandingStatus>("/api/v1/account/branding"))?.HasLogo);
        Assert.True(!Directory.Exists(artifactPath) || !Directory.EnumerateFileSystemEntries(artifactPath).Any());
    }

    private static string Signature(string payload, string secret, long timestamp)
    {
        var bytes = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return $"t={timestamp},v1={Convert.ToHexString(bytes).ToLowerInvariant()}";
    }

    private static async Task SendWebhookAsync(HttpClient client, string id, string type, long created, string secret)
    {
        var payload = JsonSerializer.Serialize(new
        {
            id,
            type,
            created,
            data = new { @object = new { client_reference_id = "lifecycle-user", customer = "cus_lifecycle", subscription = "sub_lifecycle" } }
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/stripe")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Stripe-Signature", Signature(payload, secret, created));
        (await client.SendAsync(request)).EnsureSuccessStatusCode();
    }

    private sealed class TestLocationResolver : IUnitedStatesLocationResolver
    {
        public Task<CensusGeography?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken)
        {
            if (Math.Abs(latitude - 43.6532) < 0.001 && Math.Abs(longitude + 79.3832) < 0.001)
                return Task.FromResult<CensusGeography?>(null);

            return Task.FromResult<CensusGeography?>(new CensusGeography(
                "Texas", "48", "Harris County", "201", "Houston", "35000", "48201310000", "482013100001000",
                "https://geocoding.geo.census.gov/", "test evidence"));
        }
    }

    private sealed class TestStripeGateway(string proPrice) : IStripeBillingGateway
    {
        private DateTimeOffset eventCreated;
        public string Status { get; set; } = "active";
        public IReadOnlyList<string> PriceIds { get; set; } = [proPrice];
        public bool FailCancellation { get; set; }
        public int SuccessfulCancellationCalls { get; private set; }

        public StripeWebhookEnvelope VerifyWebhook(string payload, string signatureHeader, string webhookSecret)
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            var stripeObject = root.GetProperty("data").GetProperty("object");
            eventCreated = DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("created").GetInt64());
            return new StripeWebhookEnvelope(
                root.GetProperty("id").GetString()!, root.GetProperty("type").GetString()!,
                eventCreated,
                stripeObject.GetProperty("client_reference_id").GetString(),
                stripeObject.GetProperty("customer").GetString(),
                stripeObject.GetProperty("subscription").GetString());
        }

        public Task<string> CreateCheckoutAsync(string userId, string? customerId, string priceId, string appUrl, CancellationToken cancellationToken) =>
            Task.FromResult("https://checkout.stripe.com/test");

        public Task<string> CreatePortalAsync(string customerId, string appUrl, CancellationToken cancellationToken) =>
            Task.FromResult("https://billing.stripe.com/test");

        public Task<StripeSubscriptionSnapshot> GetSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken) =>
            Task.FromResult(new StripeSubscriptionSnapshot(subscriptionId, "cus_lifecycle", Status,
                eventCreated, eventCreated.AddMonths(1), false, PriceIds));

        public Task<StripeSubscriptionSnapshot> CancelSubscriptionAsync(string subscriptionId, CancellationToken cancellationToken)
        {
            if (FailCancellation) throw new InvalidOperationException("Simulated Stripe cancellation failure.");
            SuccessfulCancellationCalls++;
            return Task.FromResult(new StripeSubscriptionSnapshot(subscriptionId, "cus_lifecycle", "canceled",
                DateTimeOffset.UtcNow.AddMonths(-1), DateTimeOffset.UtcNow, false, [proPrice]));
        }
    }
}
