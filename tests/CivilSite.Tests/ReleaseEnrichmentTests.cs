using System.Net;
using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ReleaseEnrichmentTests
{
    [Fact]
    public async Task Nlcd_UsesAnnual2025AndCreatesBoundedPngArtifact()
    {
        var handler = new StubHandler(request =>
        {
            if (request.RequestUri!.Query.Contains("GetMap", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) };
            return Json("{\"type\":\"FeatureCollection\",\"features\":[{\"properties\":{\"PALETTE_INDEX\":24}}]}");
        });
        var result = await new NlcdLandCoverProvider(new HttpClient(handler), new ProviderOptions())
            .GetAsync(new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Equal("Annual NLCD CU C1.2", Assert.Single(result.Evidence).DatasetVersion);
        var artifact = Assert.Single(result.PendingArtifacts);
        Assert.Equal("nlcd-land-cover-map", artifact.Id);
        Assert.Equal(4, artifact.Bounds?.Count);
        Assert.Contains(handler.Urls, url => url.Contains("time=2025-01-01", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Nws_UsesSourceSpecificCacheDurationsAndPreservesRetrievalTime()
    {
        var handler = new StubHandler(request => Json(ResponseFor(request.RequestUri!.AbsolutePath)));
        var cache = new MemoryRawCache();
        var options = new ProviderOptions { NwsUserAgent = "CivilSiteIntelligence/1.0 (+https://example.test/support)", NwsApiUrl = "https://weather.test" };
        var provider = new NwsConditionsProvider(new HttpClient(handler), options, cache);
        var site = new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow);

        var first = await provider.GetAsync(site, default);
        var firstRequestCount = handler.Urls.Count;
        var second = await provider.GetAsync(site, default);

        Assert.Equal(5, firstRequestCount);
        Assert.Equal(firstRequestCount, handler.Urls.Count);
        Assert.Contains(cache.Durations, duration => duration == TimeSpan.FromHours(24));
        Assert.Contains(cache.Durations, duration => duration == TimeSpan.FromMinutes(2));
        Assert.Equal(3, cache.Durations.Count(duration => duration == TimeSpan.FromMinutes(10)));
        Assert.Equal(first.Evidence.Select(item => item.RetrievedAt), second.Evidence.Select(item => item.RetrievedAt));
    }

    [Fact]
    public void SourceCatalog_PinsEveryApprovedPilotAndDcIdentity()
    {
        var sources = UsSourceContractCatalog.All(new ProviderOptions());
        Assert.Equal(29, sources.Count);
        Assert.All(new[] { "nyc", "chicago", "dc", "texas", "california", "florida" }, pack => Assert.Contains(sources, source => source.Pack == pack));
        Assert.Equal("e5f571df6394497d86c1c183ca9f913e", sources.Single(source => source.Key == "dc_zoning").SourceRecordId);
        Assert.Equal("2024", sources.Single(source => source.Key == "dc_traffic").DatasetVersion);
        Assert.All(sources, source => Assert.NotEmpty(source.AllowedOutputFields));
        Assert.All(sources, source => Assert.False(string.IsNullOrWhiteSpace(source.Attribution)));
        Assert.All(sources.Where(source => source.Kind == "socrata"), source => Assert.NotEmpty(source.GeometryFields));
        Assert.DoesNotContain(sources, source => source.Endpoint.Contains("openaq", StringComparison.OrdinalIgnoreCase));
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/geo+json") };

    private static string ResponseFor(string path) => path switch
    {
        var value when value.StartsWith("/points/", StringComparison.Ordinal) => "{\"properties\":{\"forecastHourly\":\"https://weather.test/forecast\",\"observationStations\":\"https://weather.test/stations\",\"forecastZone\":\"https://weather.test/zones/TXZ001\",\"county\":\"https://weather.test/counties/TXC201\"}}",
        "/alerts/active" => "{\"features\":[]}",
        "/forecast" => "{\"properties\":{\"periods\":[{\"temperature\":80,\"temperatureUnit\":\"F\",\"shortForecast\":\"Clear\",\"startTime\":\"2026-08-17T12:00:00Z\",\"endTime\":\"2026-08-17T13:00:00Z\"}]}}",
        "/stations" => "{\"features\":[{\"id\":\"https://weather.test/stations/KABC\",\"geometry\":{\"coordinates\":[-95.4,29.8]},\"properties\":{\"name\":\"Test station\",\"stationIdentifier\":\"KABC\"}}]}",
        "/stations/KABC/observations/latest" => "{\"properties\":{\"timestamp\":\"2026-08-17T12:00:00Z\",\"textDescription\":\"Clear\",\"temperature\":{\"value\":25},\"relativeHumidity\":{\"value\":50},\"windSpeed\":{\"value\":5}}}",
        _ => "{}"
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) { Urls.Add(request.RequestUri!.ToString()); return Task.FromResult(response(request)); }
    }

    private sealed class MemoryRawCache : IRawProviderCache
    {
        private readonly Dictionary<string, RawProviderResponse> _items = [];
        public List<TimeSpan> Durations { get; } = [];
        public Task<RawProviderResponse?> GetAsync(string provider, string key, CancellationToken cancellationToken) => Task.FromResult(_items.GetValueOrDefault($"{provider}:{key}"));
        public Task SetAsync(string provider, string key, string content, string contentType, TimeSpan duration, CancellationToken cancellationToken)
        {
            Durations.Add(duration);
            var now = DateTimeOffset.UtcNow;
            var checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
            _items[$"{provider}:{key}"] = new RawProviderResponse(content, contentType, checksum, now, now.Add(duration));
            return Task.CompletedTask;
        }
    }
}
