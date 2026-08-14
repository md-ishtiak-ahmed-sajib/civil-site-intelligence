using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class NoaaClimateProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    private const double RadiusMiles = 50;
    private const string Dataset = "normals-monthly-1991-2020";
    private static readonly Dictionary<string, (string Label, string Unit)> DataTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MLY-TAVG-NORMAL"] = ("Monthly normal average temperature", "°F"),
        ["MLY-TMAX-NORMAL"] = ("Monthly normal maximum temperature", "°F"),
        ["MLY-TMIN-NORMAL"] = ("Monthly normal minimum temperature", "°F"),
        ["MLY-PRCP-NORMAL"] = ("Monthly normal precipitation", "in"),
        ["MLY-SNOW-NORMAL"] = ("Monthly normal snowfall", "in")
    };

    public string ModuleKey => "climate";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var extent = GeoMath.BoundingBox(new SiteSnapshot(site.Latitude, site.Longitude, RadiusMiles, null, site.CapturedAt));
        var dataTypeList = string.Join(',', DataTypes.Keys);
        var searchParameters = new Dictionary<string, string>
        {
            ["dataset"] = Dataset,
            ["bbox"] = $"{extent.North.ToString("F5", CultureInfo.InvariantCulture)},{extent.West.ToString("F5", CultureInfo.InvariantCulture)},{extent.South.ToString("F5", CultureInfo.InvariantCulture)},{extent.East.ToString("F5", CultureInfo.InvariantCulture)}",
            ["dataTypes"] = dataTypeList,
            ["limit"] = "1000",
            ["offset"] = "0"
        };
        var searchUrl = $"{options.NceiApiUrl.TrimEnd('/')}/search/v1/data?{ProviderSupport.Query(searchParameters)}";
        var searchResponse = await GetAsync(searchUrl, cancellationToken);
        using var searchDocument = JsonDocument.Parse(searchResponse.Content);
        var candidates = searchDocument.RootElement.TryGetProperty("results", out var searchResults)
            ? searchResults.EnumerateArray().Select(ParseCandidate)
                .Where(candidate => candidate is not null && candidate.Qualified)
                .Select(candidate => candidate!)
                .Select(candidate => candidate with
                {
                    DistanceMiles = GeoMath.DistanceMeters(site.Latitude, site.Longitude, candidate.Latitude, candidate.Longitude) / 1609.344
                })
                .Where(candidate => candidate.DistanceMiles <= RadiusMiles)
                .OrderBy(candidate => candidate.DistanceMiles)
                .ToArray()
            : [];

        if (candidates.Length == 0)
        {
            return new ModuleResult(ModuleKey, ModuleStatus.OutsideCoverage,
                "No qualified NOAA 1991–2020 monthly-normal station was found within 50 miles.", [],
                [ProviderSupport.EvidenceFor("noaa-ncei-normal-search", "NOAA NCEI Common Access", searchUrl,
                    searchResponse.Content, "Qualified 1991–2020 monthly-normal stations within 50 miles",
                    "1991-2020", ModuleCatalog.Get(ModuleKey).Disclaimer)],
                [], ["A farther station is not substituted because local representativeness would be unclear."], true,
                searchResponse.ElapsedMs, RadiusMiles);
        }

        var selected = candidates[0];
        var dataParameters = new Dictionary<string, string>
        {
            ["dataset"] = Dataset,
            ["stations"] = selected.StationId,
            ["dataTypes"] = dataTypeList,
            ["format"] = "json",
            ["includeAttributes"] = "false",
            ["startDate"] = "0001-01-01",
            ["endDate"] = "9996-12-31",
            ["units"] = "standard"
        };
        var dataUrl = $"{options.NceiApiUrl.TrimEnd('/')}/data/v1?{ProviderSupport.Query(dataParameters)}";
        var dataResponse = await GetAsync(dataUrl, cancellationToken);
        using var dataDocument = JsonDocument.Parse(dataResponse.Content);
        var rows = dataDocument.RootElement.ValueKind == JsonValueKind.Array
            ? dataDocument.RootElement.EnumerateArray()
                .Where(row => int.TryParse(ProviderSupport.String(row, "DATE"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var month) && month is >= 1 and <= 12)
                .OrderBy(row => int.Parse(ProviderSupport.String(row, "DATE")!, CultureInfo.InvariantCulture))
                .ToArray()
            : [];

        var observations = new List<Observation>
        {
            new("climate_station", "Climate normals station", selected.Name,
                Latitude: selected.Latitude, Longitude: selected.Longitude, DistanceMiles: selected.DistanceMiles,
                SourceEffectiveDate: "1991-2020", SourceRecordId: selected.StationId),
            new("normal_period", "Climate normal period", "1991–2020")
        };

        foreach (var (dataType, definition) in DataTypes)
        {
            var monthly = rows.Select(row => Number(row, dataType)).Where(value => value.HasValue).Select(value => value!.Value).ToArray();
            if (monthly.Length == 0) continue;
            observations.Add(new Observation(dataType.ToLowerInvariant().Replace('-', '_'), definition.Label,
                string.Join(", ", monthly.Select(value => value.ToString("0.##", CultureInfo.InvariantCulture))),
                definition.Unit, "number_series", SourceEffectiveDate: "1991-2020",
                PrecisionNote: $"{monthly.Length} monthly value{(monthly.Length == 1 ? string.Empty : "s")} reported in calendar order."));
            if (dataType == "MLY-PRCP-NORMAL")
                observations.Add(new Observation("annual_normal_precipitation", "Annual normal precipitation",
                    monthly.Sum().ToString("0.##", CultureInfo.InvariantCulture), definition.Unit, "number",
                    SourceEffectiveDate: "1991-2020", PrecisionNote: "Sum of reported monthly normals."));
            if (dataType == "MLY-SNOW-NORMAL")
                observations.Add(new Observation("annual_normal_snowfall", "Annual normal snowfall",
                    monthly.Sum().ToString("0.##", CultureInfo.InvariantCulture), definition.Unit, "number",
                    SourceEffectiveDate: "1991-2020", PrecisionNote: "Sum of reported monthly normals."));
            if (dataType == "MLY-TAVG-NORMAL")
                observations.Add(new Observation("annual_mean_normal_temperature", "Mean annual normal temperature",
                    monthly.Average().ToString("0.##", CultureInfo.InvariantCulture), definition.Unit, "number",
                    SourceEffectiveDate: "1991-2020", PrecisionNote: "Mean of reported monthly normal temperatures."));
        }

        var raw = new StringBuilder(searchResponse.Content).AppendLine().Append(dataResponse.Content).ToString();
        var evidence = ProviderSupport.EvidenceFor("noaa-ncei-normal", "NOAA NCEI Common Access", dataUrl, raw,
            "Nearest qualified 1991–2020 monthly-normal station within 50 miles", "1991-2020", ModuleCatalog.Get(ModuleKey).Disclaimer);
        if (observations.Count <= 2)
        {
            return new ModuleResult(ModuleKey, ModuleStatus.NoData,
                "The nearest qualified NOAA station did not return the requested monthly normal values.", observations, [evidence], [],
                ["Station presence does not guarantee every normal element is published."], true,
                searchResponse.ElapsedMs + dataResponse.ElapsedMs, RadiusMiles);
        }

        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"NOAA 1991–2020 climate normals were found {selected.DistanceMiles:F1} miles from the site.",
            observations, [evidence], [],
            ["Normals provide climate context and are not design precipitation, intensity-duration-frequency criteria, or a forecast."],
            true, searchResponse.ElapsedMs + dataResponse.ElapsedMs, RadiusMiles);
    }

    private async Task<(string Content, long ElapsedMs)> GetAsync(string url, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence/0.2");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();
        return (content, stopwatch.ElapsedMilliseconds);
    }

    private static StationCandidate? ParseCandidate(JsonElement value)
    {
        if (!Coordinates(value, out var latitude, out var longitude)) return null;
        var station = value.TryGetProperty("stations", out var stations)
            && stations.ValueKind == JsonValueKind.Array && stations.GetArrayLength() > 0
                ? stations[0]
                : default;
        var stationId = ProviderSupport.String(station, "id")
            ?? Path.GetFileNameWithoutExtension(ProviderSupport.String(value, "name"));
        if (string.IsNullOrWhiteSpace(stationId)) return null;
        var availableTypes = station.ValueKind == JsonValueKind.Object && station.TryGetProperty("dataTypes", out var types)
            ? types.EnumerateArray().Select(type => ProviderSupport.String(type, "id")).Where(type => type is not null).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        var qualified = availableTypes.Contains("MLY-PRCP-NORMAL")
            && (availableTypes.Contains("MLY-TAVG-NORMAL") || availableTypes.Contains("MLY-TMAX-NORMAL") && availableTypes.Contains("MLY-TMIN-NORMAL"));
        return new StationCandidate(stationId, ProviderSupport.String(station, "name") ?? stationId,
            latitude, longitude, qualified, double.MaxValue);
    }

    private static bool Coordinates(JsonElement element, out double latitude, out double longitude)
    {
        latitude = longitude = 0;
        var coordinates = element.TryGetProperty("location", out var location) && location.TryGetProperty("coordinates", out var locationCoordinates)
            ? locationCoordinates
            : element.TryGetProperty("centroid", out var centroid) ? centroid : default;
        return coordinates.ValueKind == JsonValueKind.Array && coordinates.GetArrayLength() >= 2
            && coordinates[0].TryGetDouble(out longitude) && coordinates[1].TryGetDouble(out latitude);
    }

    private static double? Number(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var parsedNumber)) return parsedNumber;
        return double.TryParse(value.ToString().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedText) ? parsedText : null;
    }

    private sealed record StationCandidate(string StationId, string Name, double Latitude, double Longitude, bool Qualified, double DistanceMiles);
}
