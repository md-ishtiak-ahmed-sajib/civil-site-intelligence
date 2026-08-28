using System.Net;
using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ProviderReliabilityTests
{
    [Theory]
    [InlineData("31061094", false, 31.10303888888889)]
    [InlineData("087341348", true, -87.570_411_111_111_11)]
    [InlineData("157581438", true, -157.97066111111112)]
    [InlineData("-95.3698", true, -95.3698)]
    public void FhwaPackedCoordinates_AreParsedUsingTheOfficialDmsLayout(string value, bool longitude, double expected)
    {
        var actual = FhwaNbiCoordinateParser.Parse(value, longitude);

        Assert.NotNull(actual);
        Assert.Equal(expected, actual.Value, precision: 6);
    }

    [Theory]
    [InlineData("18990000", false)]
    [InlineData("18129999", false)]
    [InlineData("91000000", false)]
    public void FhwaPackedCoordinates_RejectInvalidMinutesOrSeconds(string value, bool longitude)
    {
        Assert.Null(FhwaNbiCoordinateParser.Parse(value, longitude));
    }

    [Fact]
    public async Task Wetlands_UsesQualifiedFieldsAndParsesMappedFeatures()
    {
        var handler = new WetlandsHandler(errorFeatures: false);
        using var client = new HttpClient(handler);
        var provider = new NwiWetlandsProvider(client, new ProviderOptions());

        var result = await provider.GetAsync(new SiteSnapshot(29.3, -94.79, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Contains(result.Observations, item => item.Key == "wetland_1" && item.Value.Contains("Estuarine", StringComparison.Ordinal));
        Assert.Contains(handler.Urls, url => url.Contains("Wetlands.ATTRIBUTE", StringComparison.Ordinal));
        Assert.Contains(handler.Urls, url => url.Contains("maxAllowableOffset=0.0001", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Wetlands_RejectsArcGisErrorDocumentsInsteadOfReportingNoData()
    {
        using var client = new HttpClient(new WetlandsHandler(errorFeatures: true));
        var provider = new NwiWetlandsProvider(client, new ProviderOptions());

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() =>
            provider.GetAsync(new SiteSnapshot(29.3, -94.79, 1, null, DateTimeOffset.UtcNow), default));
    }

    [Fact]
    public async Task Wetlands_DoesNotReportFewerFeaturesThanTheSnapshotContains()
    {
        using var client = new HttpClient(new WetlandsHandler(errorFeatures: false, count: 0));
        var provider = new NwiWetlandsProvider(client, new ProviderOptions());

        var result = await provider.GetAsync(new SiteSnapshot(29.3, -94.79, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Equal("1", result.Observations.Single(item => item.Key == "mapped_feature_count").Value);
        Assert.Contains("NWI maps 1 wetland/deepwater feature", result.Summary, StringComparison.Ordinal);
        Assert.Contains(result.Warnings, warning => warning.Contains("count response reported 0", StringComparison.Ordinal));
    }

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

    private sealed class WetlandsHandler(bool errorFeatures, int count = 1) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            Urls.Add(url);
            string json;
            if (url.Contains("returnCountOnly=true", StringComparison.OrdinalIgnoreCase))
            {
                json = $"{{\"count\":{count}}}";
            }
            else if (errorFeatures)
            {
                json = "{\"error\":{\"code\":400,\"message\":\"Failed to execute query.\"}}";
            }
            else
            {
                json = "{\"features\":[{\"attributes\":{\"Wetlands.ATTRIBUTE\":\"M1UBL\",\"Wetlands.WETLAND_TYPE\":\"Estuarine and Marine Deepwater\",\"Wetlands.ACRES\":2.5,\"Wetlands.GLOBALID\":\"wetland-1\"},\"geometry\":{\"rings\":[[[-94.8,29.3],[-94.7,29.3],[-94.7,29.4],[-94.8,29.3]]]}}]}";
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        }
    }
}
