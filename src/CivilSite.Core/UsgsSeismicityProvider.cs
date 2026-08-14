using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class UsgsSeismicityProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "seismicity";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        const double radiusMiles = 100;
        var parameters = new Dictionary<string, string>
        {
            ["format"] = "geojson",
            ["latitude"] = site.Latitude.ToString("F6", CultureInfo.InvariantCulture),
            ["longitude"] = site.Longitude.ToString("F6", CultureInfo.InvariantCulture),
            ["maxradiuskm"] = (radiusMiles * 1.609344).ToString("F3", CultureInfo.InvariantCulture),
            ["minmagnitude"] = "2.5",
            ["starttime"] = site.CapturedAt.AddYears(-10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["endtime"] = site.CapturedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
        };
        var countUrl = $"{options.UsgsEarthquakeUrl.TrimEnd('/')}/count?{ProviderSupport.Query(parameters.Where(pair => pair.Key != "format"))}";
        var eventParameters = new Dictionary<string, string>(parameters)
        {
            ["orderby"] = "magnitude",
            ["limit"] = "25"
        };
        var eventUrl = $"{options.UsgsEarthquakeUrl.TrimEnd('/')}/query?{ProviderSupport.Query(eventParameters)}";
        var countTask = ProviderSupport.GetAsync(client, countUrl, cancellationToken);
        var eventsTask = ProviderSupport.GetAsync(client, eventUrl, cancellationToken);
        await Task.WhenAll(countTask, eventsTask);
        var countResponse = await countTask;
        var eventResponse = await eventsTask;
        _ = int.TryParse(countResponse.Content.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var totalCount);

        using var document = JsonDocument.Parse(eventResponse.Content);
        var features = document.RootElement.TryGetProperty("features", out var featureCollection)
            ? featureCollection.EnumerateArray().ToArray()
            : [];
        var observations = new List<Observation>
        {
            new("catalog_event_count", "M2.5+ catalog events in ten years", totalCount.ToString(CultureInfo.InvariantCulture), ValueType: "number", ObservedAt: site.CapturedAt)
        };
        foreach (var (feature, index) in features.Take(25).Select((value, index) => (value, index)))
        {
            if (!feature.TryGetProperty("properties", out var properties)
                || !feature.TryGetProperty("geometry", out var geometry)
                || !geometry.TryGetProperty("coordinates", out var coordinates)
                || coordinates.GetArrayLength() < 2) continue;
            var longitude = coordinates[0].GetDouble();
            var latitude = coordinates[1].GetDouble();
            var depth = coordinates.GetArrayLength() > 2 ? coordinates[2].GetDouble() : (double?)null;
            var magnitude = properties.TryGetProperty("mag", out var magnitudeValue) && magnitudeValue.TryGetDouble(out var magnitudeNumber)
                ? magnitudeNumber
                : (double?)null;
            var occurredAt = properties.TryGetProperty("time", out var timeValue) && timeValue.TryGetInt64(out var epoch)
                ? DateTimeOffset.FromUnixTimeMilliseconds(epoch)
                : (DateTimeOffset?)null;
            var distanceMiles = GeoMath.DistanceMeters(site.Latitude, site.Longitude, latitude, longitude) / 1609.344;
            var place = ProviderSupport.String(properties, "place") ?? "USGS catalog event";
            observations.Add(new Observation(
                $"earthquake_{index + 1}", $"Catalog event {index + 1}",
                magnitude.HasValue ? $"M{magnitude.Value:F1} · {place}" : place,
                ValueType: "event", Latitude: latitude, Longitude: longitude,
                SourceEffectiveDate: occurredAt?.ToString("O", CultureInfo.InvariantCulture),
                PrecisionNote: depth.HasValue ? $"USGS reported depth {depth.Value:F1} km." : null,
                Geometry: geometry.Clone(), DistanceMiles: distanceMiles, ObservedAt: occurredAt,
                SourceRecordId: ProviderSupport.String(feature, "id")));
        }

        if (features.Length > 0
            && features[0].TryGetProperty("properties", out var strongest)
            && strongest.TryGetProperty("mag", out var strongestMagnitude)
            && strongestMagnitude.TryGetDouble(out var maximum))
        {
            observations.Insert(1, new Observation("maximum_catalog_magnitude", "Highest returned catalog magnitude", maximum.ToString("F1", CultureInfo.InvariantCulture), "M", "number"));
        }

        var raw = new StringBuilder(countResponse.Content).AppendLine().Append(eventResponse.Content).ToString();
        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            $"USGS reports {totalCount:N0} M2.5+ catalog event{(totalCount == 1 ? string.Empty : "s")} within 100 miles during the ten-year snapshot window.",
            observations,
            [ProviderSupport.EvidenceFor("usgs-earthquake-fdsn", "USGS Earthquake Catalog", eventUrl, raw,
                "Ten-year USGS catalog search within 100 miles; minimum magnitude 2.5",
                disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
            [],
            ["Only the 25 highest-magnitude matching events are included as map features; the count represents the full query."],
            true,
            countResponse.ElapsedMs + eventResponse.ElapsedMs,
            radiusMiles);
    }
}
