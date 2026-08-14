using System.Collections.Concurrent;
using System.Net;
using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class LocalContextProviderTests
{
    [Fact]
    public async Task CaliforniaPack_UsesPointForPlanningLayersAndRadiusForTraffic()
    {
        var handler = new RecordingHandler(request =>
            request.RequestUri!.Host == "catalog.data.gov"
                ? "{\"result\":{\"results\":[]}}"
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
            if (request.RequestUri.Query.Contains("$select", StringComparison.OrdinalIgnoreCase)) return "[{\"total\":\"0\"}]";
            return "[]";
        });
        var provider = new LocalContextProvider(new HttpClient(handler), new ProviderOptions());
        var site = Site("36", "New York", "New York");

        await provider.GetAsync(site, default);

        var zoning = handler.Urls.Single(url => url.Contains("/resource/fdkv-4t4z.json", StringComparison.OrdinalIgnoreCase)
            && !url.Contains("$select", StringComparison.OrdinalIgnoreCase));
        var permits = handler.Urls.Single(url => url.Contains("/resource/ipu4-2q9a.json", StringComparison.OrdinalIgnoreCase)
            && !url.Contains("$select", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("POINT (", Uri.UnescapeDataString(zoning), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("POLYGON ((", Uri.UnescapeDataString(permits), StringComparison.OrdinalIgnoreCase);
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
}
