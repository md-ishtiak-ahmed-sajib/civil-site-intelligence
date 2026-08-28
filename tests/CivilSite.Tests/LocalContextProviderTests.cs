using System.Collections.Concurrent;
using System.Net;
using System.Text;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Tests;

public sealed class LocalContextProviderTests
{
    [Fact]
    public async Task CaliforniaPack_UsesPointForPlanningLayersAndRadiusForTraffic()
    {
        var handler = new RecordingHandler(request =>
            request.RequestUri!.Host == "catalog.data.gov"
                ? "{\"result\":{\"results\":[]}}"
                : !request.RequestUri.AbsolutePath.EndsWith("/query", StringComparison.OrdinalIgnoreCase)
                    ? "{\"fields\":[{\"name\":\"OBJECTID\",\"type\":\"esriFieldTypeOID\"}]}"
                : request.RequestUri.Query.Contains("returnCountOnly=true", StringComparison.OrdinalIgnoreCase)
                    ? "{\"count\":0}"
                    : "{\"features\":[]}");
        var provider = new LocalContextProvider(new HttpClient(handler), new ProviderOptions());
        var site = Site("06", "California", "Los Angeles");

        var result = await provider.GetAsync(site, default);

        Assert.Equal(5, result.Subsources?.Count);
        var planningRequests = handler.Urls.Where(url =>
            url.Contains("California_Statewide_Zoning", StringComparison.OrdinalIgnoreCase)
            || url.Contains("California_General_Plan", StringComparison.OrdinalIgnoreCase));
        Assert.All(planningRequests, url => Assert.DoesNotContain("distance=", url, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(handler.Urls, url => url.Contains("Traffic_AADT", StringComparison.OrdinalIgnoreCase)
            && url.Contains("distance=", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(handler.Urls, url => url.Contains("esriGeometryEnvelope", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task NewYorkPack_UsesPointForZoningAndCircularRadiusForNearbyRecords()
    {
        var handler = new RecordingHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.RequestUri.Host == "catalog.data.gov") return "{\"result\":{\"results\":[]}}";
            if (path.Contains("/api/views/", StringComparison.OrdinalIgnoreCase))
                return "{\"columns\":[{\"fieldName\":\"the_geom\",\"dataTypeName\":\"multipolygon\"}]}";
            if (Uri.UnescapeDataString(request.RequestUri.Query).Contains("count(*)", StringComparison.OrdinalIgnoreCase)) return "[{\"total\":\"0\"}]";
            return "[]";
        });
        var provider = new LocalContextProvider(new HttpClient(handler), new ProviderOptions());
        var site = Site("36", "New York", "New York");

        await provider.GetAsync(site, default);

        var zoning = handler.Urls.Single(url => url.Contains("/resource/fdkv-4t4z.json", StringComparison.OrdinalIgnoreCase)
            && url.Contains("$limit=100", StringComparison.OrdinalIgnoreCase));
        var permits = handler.Urls.Single(url => url.Contains("/resource/ipu4-2q9a.json", StringComparison.OrdinalIgnoreCase)
            && url.Contains("$limit=100", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("POINT (", Uri.UnescapeDataString(zoning), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("POLYGON ((", Uri.UnescapeDataString(permits), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PinnedSchemaChange_IsIsolatedAndNeverAutoApproved()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-schema-{Guid.NewGuid():n}.db");
        try
        {
            var options = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite($"Data Source={databasePath};Pooling=False").Options;
            await using (var database = new CivilSiteDbContext(options))
            {
                await database.Database.EnsureCreatedAsync();
                database.SourceContractChecks.Add(new SourceContractCheckEntity
                {
                    SourceKey = "california_zoning_north", Endpoint = "https://approved.example/query", DatasetVersion = "source-contract-v1",
                    SchemaChecksum = new string('a', 64), Status = "approved", Message = "Approved test baseline", CheckedAt = DateTimeOffset.UtcNow
                });
                await database.SaveChangesAsync();
            }
            var handler = new RecordingHandler(request =>
                request.RequestUri!.Host == "catalog.data.gov"
                    ? "{\"result\":{\"results\":[]}}"
                    : !request.RequestUri.AbsolutePath.EndsWith("/query", StringComparison.OrdinalIgnoreCase)
                        ? "{\"fields\":[{\"name\":\"OBJECTID\",\"type\":\"esriFieldTypeOID\"}]}"
                        : request.RequestUri.Query.Contains("returnCountOnly=true", StringComparison.OrdinalIgnoreCase)
                            ? "{\"count\":0}"
                            : "{\"features\":[]}");
            var provider = new LocalContextProvider(new HttpClient(handler), new ProviderOptions(), new TestContextFactory(options));

            var result = await provider.GetAsync(Site("06", "California", "Los Angeles"), default);

            var changed = Assert.Single(result.Subsources!, item => item.Key == "california_zoning_north");
            Assert.Equal(ModuleStatus.TemporarilyUnavailable, changed.Status);
            await using var verification = new CivilSiteDbContext(options);
            Assert.Equal(new string('a', 64), (await verification.SourceContractChecks.SingleAsync(item => item.SourceKey == changed.Key)).SchemaChecksum);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    [Fact]
    public async Task FirstObservedSchema_IsStoredPendingWithReviewableFields()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-schema-pending-{Guid.NewGuid():n}.db");
        try
        {
            var options = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite($"Data Source={databasePath};Pooling=False").Options;
            await using (var database = new CivilSiteDbContext(options)) await database.Database.EnsureCreatedAsync();
            var handler = new RecordingHandler(request =>
                request.RequestUri!.Host == "catalog.data.gov"
                    ? "{\"result\":{\"results\":[]}}"
                    : !request.RequestUri.AbsolutePath.EndsWith("/query", StringComparison.OrdinalIgnoreCase)
                        ? "{\"fields\":[{\"name\":\"OBJECTID\",\"type\":\"esriFieldTypeOID\"}]}"
                        : "{\"features\":[]}");
            var provider = new LocalContextProvider(new HttpClient(handler), new ProviderOptions(), new TestContextFactory(options));

            await provider.GetAsync(Site("06", "California", "Los Angeles"), default);

            await using var verification = new CivilSiteDbContext(options);
            var pending = await verification.SourceContractChecks.SingleAsync(item => item.SourceKey == "california_zoning_north");
            Assert.Equal("pending", pending.Status);
            Assert.Contains("OBJECTID:esriFieldTypeOID", pending.Message, StringComparison.Ordinal);
            Assert.Equal(64, pending.SchemaChecksum.Length);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    [Fact]
    public async Task ImportedSourceFailure_IsIsolatedAsTemporarilyUnavailable()
    {
        var provider = new LocalContextProvider(
            new HttpClient(new RecordingHandler(_ => "{\"result\":{\"results\":[]}}")),
            new ProviderOptions(),
            new ThrowingContextFactory());

        var result = await provider.GetAsync(Site("12", "Florida", "Miami"), default);

        Assert.Equal(ModuleStatus.TemporarilyUnavailable, result.Status);
        var imported = Assert.Single(result.Subsources!, item => item.Key == "fdot_rci_weekly");
        Assert.Equal(ModuleStatus.TemporarilyUnavailable, imported.Status);
        Assert.Contains("InvalidOperationException", imported.Summary, StringComparison.Ordinal);
    }

    private static SiteSnapshot Site(string stateFips, string stateName, string placeName) => new(
        34.0522, -118.2437, 1, null, DateTimeOffset.UtcNow,
        new CensusGeography(stateName, stateFips, null, null, placeName, null, null, null,
            "https://geocoding.geo.census.gov/", "test"));

    private sealed class RecordingHandler(Func<HttpRequestMessage, string> response) : HttpMessageHandler
    {
        public ConcurrentBag<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response(request), Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class TestContextFactory(DbContextOptions<CivilSiteDbContext> options) : IDbContextFactory<CivilSiteDbContext>
    {
        public CivilSiteDbContext CreateDbContext() => new(options);
        public Task<CivilSiteDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    private sealed class ThrowingContextFactory : IDbContextFactory<CivilSiteDbContext>
    {
        public CivilSiteDbContext CreateDbContext() => throw new InvalidOperationException("simulated imported-source failure");
        public Task<CivilSiteDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<CivilSiteDbContext>(new InvalidOperationException("simulated imported-source failure"));
    }
}
