using System.Net;
using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ProviderReliabilityTests
{
    [Fact]
    public async Task Terrain_KeepsCenterResultWhenOneSurroundingSampleFails_AndBoundsConcurrency()
    {
        var handler = new TerrainHandler();
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        var provider = new TerrainProvider(client, new ProviderOptions());

        var result = await provider.GetAsync(new SiteSnapshot(29.7604, -95.3698, 0.25, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Contains(result.Observations, item => item.Key == "center_elevation");
        Assert.Equal("8", result.Observations.Single(item => item.Key == "sample_count").Value);
        Assert.Contains(result.Warnings, warning => warning.Contains("8 of 9", StringComparison.Ordinal));
        Assert.InRange(handler.MaximumConcurrency, 2, 3);
    }

    [Fact]
    public async Task Flood_KeepsOfficialPanelMetadataWhenZoneLayerIsDegraded()
    {
        using var client = new HttpClient(new FloodHandler());
        var provider = new FloodProvider(client, new ProviderOptions());

        var result = await provider.GetAsync(new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.TemporarilyUnavailable, result.Status);
        Assert.Equal("fema_zone_degraded", result.DiagnosticCode);
        Assert.Contains(result.Observations, item => item.Key == "firm_panel" && item.Value == "48201C0670N");
        Assert.DoesNotContain(result.Observations, item => item.Key == "flood_zone");
    }

    [Fact]
    public async Task Flood_MapsFemaNoDataElevationSentinelToNotReported()
    {
        using var client = new HttpClient(new FloodNoDataElevationHandler());
        var provider = new FloodProvider(client, new ProviderOptions());

        var result = await provider.GetAsync(new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        var observation = Assert.Single(result.Observations, item => item.Key == "static_bfe");
        Assert.Equal("Not reported", observation.Value);
        Assert.Null(observation.Unit);
    }

    private sealed class TerrainHandler : HttpMessageHandler
    {
        private int _calls;
        private int _concurrency;
        public int MaximumConcurrency { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls);
            var active = Interlocked.Increment(ref _concurrency);
            MaximumConcurrency = Math.Max(MaximumConcurrency, active);
            try
            {
                await Task.Delay(20, cancellationToken);
                if (call == 9) throw new HttpRequestException("simulated perimeter outage");
                var json = $"{{\"value\":{10 + call},\"resolution\":1,\"attributes\":{{\"AcquisitionDate\":\"2025-01-01\"}}}}";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            }
            finally
            {
                Interlocked.Decrement(ref _concurrency);
            }
        }
    }

    private sealed class FloodHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.Contains("/28/query", StringComparison.Ordinal))
                return Task.FromException<HttpResponseMessage>(new HttpRequestException("simulated FEMA zone outage"));
            const string panel = "{\"features\":[{\"attributes\":{\"FIRM_PAN\":\"48201C0670N\",\"EFF_DATE\":1735689600000,\"FIRM_STS\":\"Effective\"}}]}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(panel, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class FloodNoDataElevationHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri!.AbsolutePath.Contains("/28/query", StringComparison.Ordinal)
                ? "{\"features\":[{\"attributes\":{\"FLD_ZONE\":\"X\",\"ZONE_SUBTY\":\"AREA OF MINIMAL FLOOD HAZARD\",\"SFHA_TF\":\"F\",\"STATIC_BFE\":-9999.0,\"LEN_UNIT\":\"Feet\",\"SOURCE_CIT\":\"48201C_STUDY1\"}}]}"
                : "{\"error\":{\"message\":\"simulated panel outage\"}}";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
