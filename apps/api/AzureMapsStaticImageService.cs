using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Azure.Core;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class AzureMapsStaticImageService(
    HttpClient client,
    TokenCredential credential,
    IConfiguration configuration,
    IArtifactStore artifacts,
    ILogger<AzureMapsStaticImageService> logger)
{
    public async Task<StoredSiteMap?> GetOrCreateAsync(string userId, ReportDocument report, CancellationToken cancellationToken)
    {
        var key = ArtifactKeys.SiteMap(report.Id);
        var stored = await artifacts.GetAsync(userId, key, cancellationToken);
        if (stored is not null) return ToSiteMap(stored);

        var clientId = configuration["AzureMaps:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId)) return null;
        try
        {
            var token = await credential.GetTokenAsync(new TokenRequestContext(["https://atlas.microsoft.com/.default"]), cancellationToken);
            var site = report.Site;
            var zoom = site.RadiusMiles switch { <= 0.25 => 14, <= 0.5 => 13, <= 1 => 12, <= 2 => 11, _ => 10 };
            var longitude = site.Longitude.ToString("0.######", CultureInfo.InvariantCulture);
            var latitude = site.Latitude.ToString("0.######", CultureInfo.InvariantCulture);
            var url = $"https://atlas.microsoft.com/map/static?api-version=2024-04-01&tilesetId=microsoft.base.road&zoom={zoom}&center={longitude},{latitude}&width=800&height=450&language=en-US&view=Auto";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            request.Headers.Add("x-ms-client-id", clientId);
            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            await artifacts.SaveAsync(userId, key, content, contentType, cancellationToken);
            return ToSiteMap(new StoredArtifact(content, contentType));
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Azure Maps static image capture failed; the report will be rendered without a map.");
            return null;
        }
    }

    private static StoredSiteMap ToSiteMap(StoredArtifact artifact) => new(
        artifact.Content,
        artifact.ContentType,
        Convert.ToHexString(SHA256.HashData(artifact.Content)).ToLowerInvariant());
}

public sealed record StoredSiteMap(byte[] Content, string ContentType, string Sha256)
{
    public BrandingAsset AsBrandingAsset() => new(Content, ContentType);
}
