using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class NlcdLandCoverProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    private sealed record RasterSource(
        string Url,
        string Layer,
        string? ImperviousUrl,
        string? ImperviousLayer,
        string? Time,
        string Year,
        string DatasetVersion,
        string Region);
    private static readonly IReadOnlyDictionary<int, string> LandCoverClasses = new Dictionary<int, string>
    {
        [11] = "Open Water", [12] = "Perennial Ice/Snow", [21] = "Developed, Open Space",
        [22] = "Developed, Low Intensity", [23] = "Developed, Medium Intensity", [24] = "Developed, High Intensity",
        [31] = "Barren Land", [41] = "Deciduous Forest", [42] = "Evergreen Forest", [43] = "Mixed Forest",
        [52] = "Shrub/Scrub", [71] = "Grassland/Herbaceous", [81] = "Pasture/Hay", [82] = "Cultivated Crops",
        [90] = "Woody Wetlands", [95] = "Emergent Herbaceous Wetlands"
    };

    public string ModuleKey => "land_cover";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var source = SourceFor(site);
        if (source is null)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.OutsideCoverage,
                "No supported NLCD layer is configured for this U.S. territory.",
                "Annual NLCD coverage and publication year vary by region.");
        }

        var sampleDistance = site.RadiusMiles * 1609.344 * 0.7;
        var offsets = new (double East, double North)[]
        {
            (0, 0), (sampleDistance, 0), (-sampleDistance, 0), (0, sampleDistance), (0, -sampleDistance),
            (sampleDistance, sampleDistance), (-sampleDistance, sampleDistance),
            (sampleDistance, -sampleDistance), (-sampleDistance, -sampleDistance)
        };
        var tasks = offsets.Select(async offset =>
        {
            var point = GeoMath.Offset(site.Latitude, site.Longitude, offset.East, offset.North);
            var response = await QueryAsync(source.Layer, source.Url, source.Time, point.Latitude, point.Longitude, cancellationToken);
            return (point.Latitude, point.Longitude, response.Content, response.ElapsedMs, Value: PaletteValue(response.Content));
        }).ToArray();
        var samples = await Task.WhenAll(tasks);
        var valid = samples.Where(sample => sample.Value.HasValue).ToArray();
        if (valid.Length == 0)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.NoData,
                "NLCD returned no land-cover classifications for the sampled area.",
                "A missing raster value does not establish a land-use or environmental conclusion.");
        }

        var observations = new List<Observation>();
        var center = samples[0].Value;
        if (center.HasValue)
        {
            observations.Add(new Observation("center_land_cover", "Center land-cover class", ClassName(center.Value),
                SourceEffectiveDate: source.Year, Latitude: site.Latitude, Longitude: site.Longitude,
                SourceRecordId: center.Value.ToString(CultureInfo.InvariantCulture)));
        }
        foreach (var group in valid.GroupBy(sample => sample.Value!.Value).OrderByDescending(group => group.Count()))
        {
            var percent = group.Count() / (double)valid.Length * 100;
            observations.Add(new Observation($"sample_share_{group.Key}", $"Approximate sampled share · {ClassName(group.Key)}",
                percent.ToString("F0", CultureInfo.InvariantCulture), "%", "number", SourceEffectiveDate: source.Year,
                PrecisionNote: $"{group.Count()} of {valid.Length} evenly distributed screening samples; not a raster area calculation."));
        }

        string? imperviousRaw = null;
        long imperviousLatency = 0;
        if (!string.IsNullOrWhiteSpace(source.ImperviousLayer) && !string.IsNullOrWhiteSpace(source.ImperviousUrl))
        {
            var impervious = await QueryAsync(source.ImperviousLayer, source.ImperviousUrl, source.Time, site.Latitude, site.Longitude, cancellationToken);
            imperviousRaw = impervious.Content;
            imperviousLatency = impervious.ElapsedMs;
            var value = PaletteValue(impervious.Content);
            if (value.HasValue)
            {
                observations.Add(new Observation("center_impervious_surface", "Center modeled impervious surface",
                    value.Value.ToString(CultureInfo.InvariantCulture), "%", "number", site.Latitude, site.Longitude,
                    source.Year, "NLCD modeled fractional impervious surface at the center raster cell."));
            }
        }

        var raw = new StringBuilder(string.Join('\n', samples.Select(sample => sample.Content)));
        if (imperviousRaw is not null) raw.AppendLine().Append(imperviousRaw);
        var warnings = new List<string> { "Sample percentages summarize nine cells and are not parcel-wide or survey-grade area calculations." };
        var pendingArtifacts = new List<PendingEvidenceArtifact>();
        try
        {
            var map = await GetMapAsync(source, site, cancellationToken);
            pendingArtifacts.Add(new PendingEvidenceArtifact(
                "nlcd-land-cover-map", "usgs-nlcd", "land-cover-map", "image/png", map.Content,
                map.Bounds, source.DatasetVersion, map.SourceUrl, DateTimeOffset.UtcNow));
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidDataException)
        {
            warnings.Add($"The clipped NLCD map image was unavailable ({exception.GetType().Name}); normalized land-cover observations remain valid.");
        }

        var evidence = ProviderSupport.EvidenceFor("usgs-nlcd", "USGS / MRLC Annual National Land Cover Database", source.Url,
            raw.ToString(), $"{source.Region} raster samples within the selected screening radius", source.Year,
            ModuleCatalog.Get(ModuleKey).Disclaimer) with { DatasetVersion = source.DatasetVersion };
        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"NLCD {source.Year} classifies the center as {ClassName(center ?? valid[0].Value!.Value)}; nine-point screening samples were summarized.",
            observations,
            [evidence],
            [],
            warnings,
            true,
            samples.Sum(sample => sample.ElapsedMs) + imperviousLatency,
            site.RadiusMiles) { PendingArtifacts = pendingArtifacts };
    }

    private async Task<(string Content, long ElapsedMs)> QueryAsync(string layer, string serviceUrl, string? time, double latitude, double longitude, CancellationToken cancellationToken)
    {
        const double delta = 0.001;
        var parameters = new Dictionary<string, string>
        {
            ["service"] = "WMS", ["version"] = "1.3.0", ["request"] = "GetFeatureInfo",
            ["layers"] = layer, ["query_layers"] = layer, ["crs"] = "CRS:84",
            ["bbox"] = $"{(longitude - delta).ToString("F7", CultureInfo.InvariantCulture)},{(latitude - delta).ToString("F7", CultureInfo.InvariantCulture)},{(longitude + delta).ToString("F7", CultureInfo.InvariantCulture)},{(latitude + delta).ToString("F7", CultureInfo.InvariantCulture)}",
            ["width"] = "101", ["height"] = "101", ["i"] = "50", ["j"] = "50",
            ["info_format"] = "application/json", ["feature_count"] = "1"
        };
        if (!string.IsNullOrWhiteSpace(time)) parameters["time"] = time;
        return await ProviderSupport.GetAsync(client, $"{serviceUrl}?{ProviderSupport.Query(parameters)}", cancellationToken);
    }

    private async Task<(byte[] Content, IReadOnlyList<double> Bounds, string SourceUrl)> GetMapAsync(
        RasterSource source,
        SiteSnapshot site,
        CancellationToken cancellationToken)
    {
        var latitudeDelta = site.RadiusMiles / 69.0;
        var longitudeDelta = site.RadiusMiles / Math.Max(1, 69.172 * Math.Cos(site.Latitude * Math.PI / 180));
        IReadOnlyList<double> bounds =
        [site.Longitude - longitudeDelta, site.Latitude - latitudeDelta, site.Longitude + longitudeDelta, site.Latitude + latitudeDelta];
        var parameters = new Dictionary<string, string>
        {
            ["service"] = "WMS", ["version"] = "1.3.0", ["request"] = "GetMap",
            ["layers"] = source.Layer, ["styles"] = string.Empty, ["crs"] = "CRS:84",
            ["bbox"] = string.Join(',', bounds.Select(value => value.ToString("F7", CultureInfo.InvariantCulture))),
            ["width"] = "1024", ["height"] = "1024", ["format"] = "image/png", ["transparent"] = "true"
        };
        if (!string.IsNullOrWhiteSpace(source.Time)) parameters["time"] = source.Time;
        var url = $"{source.Url}?{ProviderSupport.Query(parameters)}";
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (content.Length < 8 || !content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            throw new InvalidDataException("The NLCD map service did not return a PNG image.");
        return (content, bounds, url);
    }

    private static int? PaletteValue(string content)
    {
        using var document = JsonDocument.Parse(content);
        if (!document.RootElement.TryGetProperty("features", out var features)
            || features.ValueKind != JsonValueKind.Array
            || features.GetArrayLength() == 0
            || !features[0].TryGetProperty("properties", out var properties)
            || !properties.TryGetProperty("PALETTE_INDEX", out var value)) return null;
        return value.TryGetInt32(out var parsed) ? parsed : null;
    }

    private static string ClassName(int value) => LandCoverClasses.TryGetValue(value, out var name) ? $"{name} ({value})" : $"Class {value}";

    private RasterSource? SourceFor(SiteSnapshot site)
    {
        if (site.Latitude is >= 24 and <= 50 && site.Longitude is >= -125 and <= -66)
            return new RasterSource(options.AnnualNlcdLandCoverWmsUrl, "Land-Cover-Native_conus_year_data",
                options.AnnualNlcdImperviousWmsUrl, "Fractional-Impervious-Surface-Native_conus_year_data",
                "2025-01-01T00:00:00.000Z", "2025", "Annual NLCD CU C1.2", "conterminous United States");
        if (site.Latitude is >= 51 and <= 72 && site.Longitude is >= -180 and <= -129)
            return new RasterSource(options.MrlcWmsUrl, "NLCD_2016_Land_Cover_AK", null, null, null, "2016", "Legacy NLCD 2016 Alaska", "Alaska");
        if (site.Latitude is >= 18 and <= 23 && site.Longitude is >= -161 and <= -154)
            return new RasterSource(options.MrlcWmsUrl, "NLCD_2001_Land_Cover_HI", null, null, null, "2001", "Legacy NLCD 2001 Hawaii", "Hawaii");
        if (site.Latitude is >= 17 and <= 19 && site.Longitude is >= -68 and <= -65)
            return new RasterSource(options.MrlcWmsUrl, "NLCD_2001_Land_Cover_PR", null, null, null, "2001", "Legacy NLCD 2001 Puerto Rico", "Puerto Rico");
        return null;
    }
}
