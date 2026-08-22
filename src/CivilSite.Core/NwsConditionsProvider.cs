using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class NwsConditionsProvider(HttpClient client, ProviderOptions options, IRawProviderCache? rawCache = null) : ISiteDataProvider
{
    private sealed record NwsResponse(string Content, long ElapsedMs, DateTimeOffset RetrievedAt, string ResponseSha256);
    public string ModuleKey => "conditions";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.NwsUserAgent)
            || !options.NwsUserAgent.Contains('(')
            || !(options.NwsUserAgent.Contains('@') || options.NwsUserAgent.Contains("http", StringComparison.OrdinalIgnoreCase)))
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.Failed,
                "NWS access is not configured.",
                "Configure Providers:NwsUserAgent with the product name and a monitored contact email or URL before enabling this source.");
        }

        var pointUrl = $"{options.NwsApiUrl.TrimEnd('/')}/points/{site.Latitude.ToString("F4", CultureInfo.InvariantCulture)},{site.Longitude.ToString("F4", CultureInfo.InvariantCulture)}";
        var point = await GetCachedAsync(pointUrl, TimeSpan.FromHours(24), cancellationToken);
        using var pointDocument = JsonDocument.Parse(point.Content);
        if (!pointDocument.RootElement.TryGetProperty("properties", out var pointProperties))
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.OutsideCoverage,
                "NWS did not return forecast metadata for this point.",
                "Weather coverage is provider-specific and a missing response is not a statement about current conditions.");
        }

        var alertUrl = $"{options.NwsApiUrl.TrimEnd('/')}/alerts/active?point={site.Latitude.ToString("F4", CultureInfo.InvariantCulture)},{site.Longitude.ToString("F4", CultureInfo.InvariantCulture)}";
        var forecastUrl = ProviderSupport.String(pointProperties, "forecastHourly");
        var stationsUrl = ProviderSupport.String(pointProperties, "observationStations");
        var alertsTask = GetCachedAsync(alertUrl, TimeSpan.FromMinutes(2), cancellationToken);
        var forecastTask = string.IsNullOrWhiteSpace(forecastUrl) ? null : GetCachedAsync(forecastUrl, TimeSpan.FromMinutes(10), cancellationToken);
        var stationsTask = string.IsNullOrWhiteSpace(stationsUrl) ? null : GetCachedAsync(stationsUrl, TimeSpan.FromMinutes(10), cancellationToken);

        var observations = new List<Observation>();
        var flags = new List<AttentionFlag>();
        var warnings = new List<string>
        {
            "Weather observations and forecasts are time-sensitive snapshots, not an emergency notification service."
        };
        var raw = new StringBuilder(point.Content);
        var evidence = new List<Evidence> { EvidenceFor("NWS point metadata", pointUrl, point, "Official NWS point and zone metadata") };
        long latency = point.ElapsedMs;

        AddZone("forecast_zone", "Forecast zone", ProviderSupport.String(pointProperties, "forecastZone"));
        AddZone("county_zone", "County zone", ProviderSupport.String(pointProperties, "county"));
        AddZone("fire_weather_zone", "Fire weather zone", ProviderSupport.String(pointProperties, "fireWeatherZone"));

        var alerts = await alertsTask;
        latency += alerts.ElapsedMs;
        raw.AppendLine().Append(alerts.Content);
        evidence.Add(EvidenceFor("NWS active alerts", alertUrl, alerts, "Official active alerts for the selected point"));
        using (var alertDocument = JsonDocument.Parse(alerts.Content))
        {
            var features = alertDocument.RootElement.TryGetProperty("features", out var alertFeatures)
                ? alertFeatures.EnumerateArray().Take(5).ToArray()
                : [];
            observations.Add(new Observation("active_alert_count", "Active NWS alerts", features.Length.ToString(CultureInfo.InvariantCulture), ValueType: "number", ObservedAt: site.CapturedAt));
            foreach (var (feature, index) in features.Select((value, index) => (value, index)))
            {
                if (!feature.TryGetProperty("properties", out var properties)) continue;
                var eventName = ProviderSupport.String(properties, "event") ?? "NWS alert";
                var severity = ProviderSupport.String(properties, "severity") ?? "Unknown";
                var urgency = ProviderSupport.String(properties, "urgency") ?? "Unknown";
                var sent = ParseDate(properties, "sent");
                var expires = ParseDate(properties, "expires");
                var geometry = feature.TryGetProperty("geometry", out var geometryValue) && geometryValue.ValueKind != JsonValueKind.Null
                    ? geometryValue.Clone()
                    : (JsonElement?)null;
                observations.Add(new Observation(
                    $"alert_{index + 1}", $"Active alert {index + 1}", $"{eventName} · {severity} · {urgency}",
                    ValueType: "alert", SourceEffectiveDate: sent?.ToString("O", CultureInfo.InvariantCulture),
                    Geometry: geometry, ObservedAt: sent, ValidThrough: expires,
                    SourceRecordId: ProviderSupport.String(properties, "id")));
                flags.Add(new AttentionFlag(
                    $"nws-alert-{index + 1}", AlertLevel(severity), eventName,
                    $"NWS reports an active {severity.ToLowerInvariant()} alert with {urgency.ToLowerInvariant()} urgency for this point. Verify the current alert through NWS.",
                    $"alert_{index + 1}"));
            }
        }

        if (forecastTask is not null)
        {
            try
            {
                var forecast = await forecastTask;
                latency += forecast.ElapsedMs;
                raw.AppendLine().Append(forecast.Content);
                evidence.Add(EvidenceFor("NWS hourly forecast", forecastUrl!, forecast, "Official hourly forecast for the selected point"));
                using var document = JsonDocument.Parse(forecast.Content);
                if (document.RootElement.TryGetProperty("properties", out var properties)
                    && properties.TryGetProperty("periods", out var periods))
                {
                    var next = periods.EnumerateArray().Take(24).ToArray();
                    var temperatures = next
                        .Where(period => period.TryGetProperty("temperature", out var value) && value.TryGetDouble(out _))
                        .Select(period => period.GetProperty("temperature").GetDouble())
                        .ToArray();
                    var unit = next.Select(period => ProviderSupport.String(period, "temperatureUnit")).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                    if (temperatures.Length > 0)
                    {
                        observations.Add(new Observation("forecast_24h_range", "Next 24-hour forecast temperature range",
                            $"{temperatures.Min():F0}–{temperatures.Max():F0}", unit, "number",
                            ObservedAt: site.CapturedAt,
                            ValidThrough: next.Select(period => ParseDate(period, "endTime")).LastOrDefault(value => value.HasValue)));
                    }
                    var first = next.FirstOrDefault();
                    if (first.ValueKind == JsonValueKind.Object)
                    {
                        observations.Add(new Observation("forecast_summary", "Current hourly forecast",
                            ProviderSupport.String(first, "shortForecast") ?? "Not reported",
                            ObservedAt: ParseDate(first, "startTime"), ValidThrough: ParseDate(first, "endTime")));
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException or HttpRequestException)
            {
                warnings.Add($"The hourly forecast subsource was unavailable: {exception.GetType().Name}.");
            }
        }

        if (stationsTask is not null)
        {
            try
            {
                var stations = await stationsTask;
                latency += stations.ElapsedMs;
                raw.AppendLine().Append(stations.Content);
                evidence.Add(EvidenceFor("NWS observation stations", stationsUrl!, stations, "Official observation-station lookup for the selected point"));
                using var stationDocument = JsonDocument.Parse(stations.Content);
                var station = stationDocument.RootElement.TryGetProperty("features", out var stationFeatures)
                    ? stationFeatures.EnumerateArray().FirstOrDefault()
                    : default;
                var stationIdUrl = station.ValueKind == JsonValueKind.Object ? ProviderSupport.String(station, "id") : null;
                if (!string.IsNullOrWhiteSpace(stationIdUrl))
                {
                    var latestUrl = $"{stationIdUrl.TrimEnd('/')}/observations/latest";
                    var latest = await GetCachedAsync(latestUrl, TimeSpan.FromMinutes(10), cancellationToken);
                    latency += latest.ElapsedMs;
                    raw.AppendLine().Append(latest.Content);
                    evidence.Add(EvidenceFor("NWS latest observation", latestUrl, latest, "Latest official observation reported by the selected station"));
                    using var latestDocument = JsonDocument.Parse(latest.Content);
                    if (latestDocument.RootElement.TryGetProperty("properties", out var latestProperties))
                    {
                        var observedAt = ParseDate(latestProperties, "timestamp");
                        var stationProperties = station.TryGetProperty("properties", out var value) ? value : default;
                        observations.Add(new Observation("observation_station", "Observation station",
                            ProviderSupport.String(stationProperties, "name") ?? stationIdUrl.Split('/').Last(),
                            Latitude: Coordinate(station, 1), Longitude: Coordinate(station, 0), ObservedAt: observedAt,
                            SourceRecordId: ProviderSupport.String(stationProperties, "stationIdentifier")));
                        observations.Add(new Observation("current_conditions", "Latest reported conditions",
                            ProviderSupport.String(latestProperties, "textDescription") ?? "Not reported", ObservedAt: observedAt));
                        AddMeasurement(latestProperties, "temperature", "air_temperature", "Air temperature", "°C", observedAt);
                        AddMeasurement(latestProperties, "relativeHumidity", "relative_humidity", "Relative humidity", "%", observedAt);
                        AddMeasurement(latestProperties, "windSpeed", "wind_speed", "Wind speed", "km/h", observedAt);
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException or HttpRequestException)
            {
                warnings.Add($"The latest-observation subsource was unavailable: {exception.GetType().Name}.");
            }
        }

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            flags.Count > 0 ? $"NWS reports {flags.Count} active alert{(flags.Count == 1 ? string.Empty : "s")} for the site point." : "NWS returned current point conditions with no active alert in this snapshot.",
            observations,
            evidence,
            flags,
            warnings,
            true,
            latency);

        void AddZone(string key, string label, string? url)
        {
            if (!string.IsNullOrWhiteSpace(url)) observations.Add(new Observation(key, label, url.Split('/').Last(), SourceRecordId: url));
        }

        void AddMeasurement(JsonElement properties, string propertyName, string key, string label, string fallbackUnit, DateTimeOffset? observedAt)
        {
            if (!properties.TryGetProperty(propertyName, out var measurement)
                || !measurement.TryGetProperty("value", out var value)
                || value.ValueKind == JsonValueKind.Null
                || !value.TryGetDouble(out var parsed)) return;
            observations.Add(new Observation(key, label, parsed.ToString("F1", CultureInfo.InvariantCulture), fallbackUnit, "number", ObservedAt: observedAt));
        }
    }

    private async Task<NwsResponse> GetCachedAsync(string url, TimeSpan duration, CancellationToken cancellationToken)
    {
        if (rawCache is not null)
        {
            var cached = await rawCache.GetAsync("nws", url, cancellationToken);
            if (cached is not null)
                return new NwsResponse(cached.Content, 0, cached.RetrievedAt, cached.ResponseSha256);
        }

        var response = await GetAsync(url, cancellationToken);
        if (rawCache is not null)
        {
            await rawCache.SetAsync("nws", url, response.Content, "application/geo+json", duration, cancellationToken);
            var stored = await rawCache.GetAsync("nws", url, cancellationToken);
            if (stored is not null)
                return new NwsResponse(stored.Content, response.ElapsedMs, stored.RetrievedAt, stored.ResponseSha256);
        }
        return response;
    }

    private async Task<NwsResponse> GetAsync(string url, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(options.NwsUserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/geo+json"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();
        var retrievedAt = DateTimeOffset.UtcNow;
        var checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
        return new NwsResponse(content, stopwatch.ElapsedMilliseconds, retrievedAt, checksum);
    }

    private static Evidence EvidenceFor(string label, string url, NwsResponse response, string coverage) => new(
        "nws-api", $"NOAA National Weather Service API · {label}", url, response.RetrievedAt,
        response.ResponseSha256, null, coverage, ModuleCatalog.Get("conditions").Disclaimer,
        DatasetVersion: "api.weather.gov-v1");

    private static DateTimeOffset? ParseDate(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : null;

    private static double? Coordinate(JsonElement feature, int index) =>
        feature.TryGetProperty("geometry", out var geometry)
        && geometry.TryGetProperty("coordinates", out var coordinates)
        && coordinates.ValueKind == JsonValueKind.Array
        && coordinates.GetArrayLength() > index
        && coordinates[index].TryGetDouble(out var value)
            ? value
            : null;

    private static AttentionLevel AlertLevel(string severity) => severity.ToLowerInvariant() switch
    {
        "extreme" or "severe" => AttentionLevel.Elevated,
        "moderate" => AttentionLevel.Review,
        _ => AttentionLevel.Information
    };
}
