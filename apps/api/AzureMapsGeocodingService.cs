using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class AzureMapsGeocodingService(HttpClient client, TokenCredential credential, IConfiguration configuration)
{
    private const string Scope = "https://atlas.microsoft.com/.default";
    private const string ApiVersion = "2026-01-01";

    public Task<IReadOnlyList<LocationSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length > 200)
        {
            throw new ArgumentException("Enter an address or place name containing 1 to 200 characters.", nameof(query));
        }

        var url = $"https://atlas.microsoft.com/geocode?api-version={ApiVersion}&top=5&view=US&countryRegion=US&query={Uri.EscapeDataString(query.Trim())}";
        return RequestAsync(url, cancellationToken);
    }

    public async Task<LocationSearchResult?> ReverseAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        SiteValidation.ValidateCoordinates(latitude, longitude);
        var coordinates = $"{longitude.ToString(CultureInfo.InvariantCulture)},{latitude.ToString(CultureInfo.InvariantCulture)}";
        var results = await RequestAsync($"https://atlas.microsoft.com/reverseGeocode?api-version={ApiVersion}&view=US&coordinates={coordinates}", cancellationToken);
        return results.FirstOrDefault();
    }

    private async Task<IReadOnlyList<LocationSearchResult>> RequestAsync(string url, CancellationToken cancellationToken)
    {
        var mapsClientId = configuration["AzureMaps:ClientId"];
        if (string.IsNullOrWhiteSpace(mapsClientId))
        {
            throw new InvalidOperationException("Azure Maps is not configured.");
        }

        var token = await credential.GetTokenAsync(new TokenRequestContext([Scope]), cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        request.Headers.Add("x-ms-client-id", mapsClientId);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(content);
        if (!document.RootElement.TryGetProperty("features", out var features))
        {
            return [];
        }

        var results = new List<LocationSearchResult>();
        foreach (var feature in features.EnumerateArray())
        {
            if (!feature.TryGetProperty("geometry", out var geometry)
                || !geometry.TryGetProperty("coordinates", out var coordinates)
                || coordinates.GetArrayLength() < 2)
            {
                continue;
            }

            var properties = feature.TryGetProperty("properties", out var propertyValue) ? propertyValue : default;
            var address = properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty("address", out var addressValue)
                ? addressValue
                : default;
            var label = address.ValueKind == JsonValueKind.Object && address.TryGetProperty("formattedAddress", out var formatted)
                ? formatted.GetString()
                : null;
            label ??= properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty("name", out var name) ? name.GetString() : null;
            var confidence = properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty("confidence", out var confidenceValue)
                ? confidenceValue.GetString()
                : null;
            var countryCode = address.ValueKind == JsonValueKind.Object
                && address.TryGetProperty("countryRegion", out var countryRegion)
                && countryRegion.ValueKind == JsonValueKind.Object
                && countryRegion.TryGetProperty("iso", out var iso)
                    ? iso.GetString()
                    : null;
            if (!string.IsNullOrWhiteSpace(countryCode) && !countryCode.Equals("US", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!string.IsNullOrWhiteSpace(label))
            {
                results.Add(new LocationSearchResult(label, coordinates[1].GetDouble(), coordinates[0].GetDouble(), confidence));
            }
        }

        return results;
    }
}
