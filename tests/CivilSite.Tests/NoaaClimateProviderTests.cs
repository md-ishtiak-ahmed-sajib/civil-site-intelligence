using System.Collections.Concurrent;
using System.Net;
using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class NoaaClimateProviderTests
{
    [Fact]
    public async Task UsesVerified1991To2020CommonAccessContracts()
    {
        var handler = new RecordingHandler(request => request.RequestUri!.AbsolutePath.Contains("/search/", StringComparison.Ordinal)
            ? """
              {"results":[{"name":"USW00012918.csv","location":{"type":"point","coordinates":[-95.36,29.75]},"stations":[{"id":"USW00012918","name":"HOUSTON INTERCONTINENTAL, TX US","dataTypes":[{"id":"MLY-TAVG-NORMAL"},{"id":"MLY-PRCP-NORMAL"}]}]}]}
              """
            : """
              [{"DATE":"01","STATION":"USW00012918","MLY-TAVG-NORMAL":"53.6","MLY-PRCP-NORMAL":"4.04","MLY-SNOW-NORMAL":"0.00"}]
              """);
        var provider = new NoaaClimateProvider(new HttpClient(handler), new ProviderOptions
        {
            NceiApiUrl = "https://www.ncei.noaa.gov/access/services"
        });

        var result = await provider.GetAsync(new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow), default);

        Assert.Equal(ModuleStatus.Available, result.Status);
        Assert.Contains(result.Observations, observation => observation.Key == "annual_normal_precipitation" && observation.Value == "4.04");
        Assert.All(handler.Requests, request => Assert.Contains("dataset=normals-monthly-1991-2020", request.Url));
        Assert.DoesNotContain(handler.Requests, request => request.Headers.Contains("token", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, string> response) : HttpMessageHandler
    {
        public ConcurrentBag<(string Url, string Headers)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), request.Headers.ToString()));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response(request), Encoding.UTF8, "application/json")
            });
        }
    }
}
