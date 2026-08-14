using System.Globalization;
using System.Net.Http.Headers;
using Azure.Core;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class AzureMapsStaticImageService(
    HttpClient client,
    TokenCredential credential,
    IConfiguration configuration,
    ILogger<AzureMapsStaticImageService> logger)
{
    public async Task<BrandingAsset?> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var clientId = configuration["AzureMaps:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId)) return null;
        try
        {
            var token = await credential.GetTokenAsync(new TokenRequestContext(["https://atlas.microsoft.com/.default"]), cancellationToken);
            var zoom = site.RadiusMiles switch { <= 0.25 => 14, <= 0.5 => 13, <= 1 => 12, <= 2 => 11, _ => 10 };
            var longitude = site.Longitude.ToString("0.######", CultureInfo.InvariantCulture);
            var latitude = site.Latitude.ToString("0.######", CultureInfo.InvariantCulture);
            var url = $"https://atlas.microsoft.com/map/static?api-version=2024-04-01&tilesetId=microsoft.base.road&zoom={zoom}&center={longitude},{latitude}&width=800&height=450&language=en-US&view=Auto";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            request.Headers.Add("x-ms-client-id", clientId);
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return new BrandingAsset(await response.Content.ReadAsByteArrayAsync(cancellationToken), response.Content.Headers.ContentType?.MediaType ?? "image/png");
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Azure Maps static image capture failed; the report will be rendered without a map.");
            return null;
        }
    }
}
