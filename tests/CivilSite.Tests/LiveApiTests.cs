using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CivilSite.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CivilSite.Tests;

public sealed class LiveApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    [Fact]
    [Trait("Category", "Live")]
    public async Task HoustonReport_CompletesWithEvidenceAndPdf()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-{Guid.NewGuid():n}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Path"] = databasePath,
                ["Worker:RunInApi"] = "true"
            }));
        });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "live-test-user");

        var response = await client.PostAsJsonAsync("/api/v1/reports", new CreateReportRequest(
            null, 29.7604, -95.3698, 0.25, "Houston live adapter test"));
        response.EnsureSuccessStatusCode();
        var report = await response.Content.ReadFromJsonAsync<ReportDocument>(JsonOptions);
        Assert.NotNull(report);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        while (report.Status is ReportStatus.Queued or ReportStatus.Running)
        {
            await Task.Delay(750, timeout.Token);
            report = await client.GetFromJsonAsync<ReportDocument>($"/api/v1/reports/{report.Id}", JsonOptions, timeout.Token);
            Assert.NotNull(report);
        }

        Assert.Contains(report.Status, new[] { ReportStatus.Complete, ReportStatus.Partial });
        Assert.True(report.QuotaCredited);
        Assert.Contains(report.Modules.Values, module => module.Status == ModuleStatus.Available && module.Evidence.Count > 0);
        var pdf = await client.GetAsync($"/api/v1/reports/{report.Id}/pdf", timeout.Token);
        pdf.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.True((await pdf.Content.ReadAsByteArrayAsync(timeout.Token)).Length > 500);

        // The WebApplicationFactory owns the SQLite connection until asynchronous disposal.
        // The unique database lives in the operating-system temp directory and is safe to reap later.
    }

    [Fact]
    [Trait("Category", "Live")]
    public async Task HoustonClimate_UsesCurrentNceiNormalsContract()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var result = await new NoaaClimateProvider(client, new ProviderOptions()).GetAsync(
            new SiteSnapshot(29.7604, -95.3698, 1, "Houston", DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Contains(result.Observations, observation => observation.Key == "normal_period" && observation.Value == "1991–2020");
        Assert.Contains(result.Evidence, evidence => evidence.SourceUrl.Contains("dataset=normals-monthly-1991-2020", StringComparison.Ordinal));
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        return options;
    }
}
