using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CivilSite.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CivilSite.Tests;

public sealed class ApiLifecycleTests
{
    [Fact]
    public async Task AccountExportDeletionAndStripeReplay_AreIdempotent()
    {
        const string webhookSecret = "whsec_contract_test";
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
                ["Stripe:WebhookSecret"] = webhookSecret
            }));
            builder.ConfigureServices(services =>
                services.AddSingleton<IUnitedStatesLocationResolver, TestLocationResolver>());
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
        using (var otherUserClient = factory.CreateClient())
        {
            otherUserClient.DefaultRequestHeaders.Add("X-User-Id", "other-user");
            Assert.Equal(System.Net.HttpStatusCode.NotFound,
                (await otherUserClient.GetAsync($"/api/v1/reports/{reportIds[0]}/artifacts/{artifactId}")).StatusCode);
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
}
