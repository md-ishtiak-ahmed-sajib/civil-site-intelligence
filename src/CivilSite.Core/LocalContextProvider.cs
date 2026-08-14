using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class LocalContextProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    private sealed record LocalSource(string Key, string Name, string Kind, string Endpoint, string? DatasetId = null, bool PointOnly = false);
    private sealed record LocalQueryResult(SubsourceResult Status, IReadOnlyList<Observation> Observations, Evidence? Evidence, IReadOnlyList<string> Warnings, long Latency);

    private static readonly LocalSource[] NycSources =
    [
        new("nyc_pluto", "NYC PLUTO planning-lot context", "socrata", "https://data.cityofnewyork.us", "64uk-42ks", true),
        new("nyc_zoning", "NYC Zoning Tax Lot", "socrata", "https://data.cityofnewyork.us", "fdkv-4t4z", true),
        new("nyc_dob_permits", "NYC DOB Permit Issuance", "socrata", "https://data.cityofnewyork.us", "ipu4-2q9a"),
        new("nyc_dob_now", "NYC DOB NOW approved permits", "socrata", "https://data.cityofnewyork.us", "rbx6-tga4"),
        new("nyc_violations", "NYC DOB violations", "socrata", "https://data.cityofnewyork.us", "3h2n-5cm9"),
        new("nyc_traffic", "NYC automated traffic counts", "socrata", "https://data.cityofnewyork.us", "7ym2-wayt"),
        new("nyc_closures", "NYC construction street closures", "socrata", "https://data.cityofnewyork.us", "i6b5-j7bu"),
        new("nyc_capital", "NYC capital projects", "socrata", "https://data.cityofnewyork.us", "n7gv-k5yt"),
        new("nyc_catch_basins", "NYC DEP catch basins", "socrata", "https://data.cityofnewyork.us", "2w2g-fk3i")
    ];

    private static readonly LocalSource[] ChicagoSources =
    [
        new("chi_zoning", "Chicago zoning districts", "socrata", "https://data.cityofchicago.org", "dj47-wfun", true),
        new("chi_permits", "Chicago building permits", "socrata", "https://data.cityofchicago.org", "ydr8-5enu"),
        new("chi_violations", "Chicago building violations", "socrata", "https://data.cityofchicago.org", "22u3-xenr"),
        new("chi_traffic", "Chicago average daily traffic", "socrata", "https://data.cityofchicago.org", "gc7y-n4xa"),
        new("chi_moratorium", "Chicago roadway construction moratoriums", "socrata", "https://data.cityofchicago.org", "ndbz-vy4e")
    ];

    public string ModuleKey => "local_context";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var geography = site.Geography;
        if (geography is null)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "Local pack selection requires Census geography.",
                "Retry after the U.S. jurisdiction lookup succeeds.", true);
        }

        var sources = new List<LocalSource>();
        var place = geography.PlaceName ?? string.Empty;
        if (geography.StateFips == "36" && place.Contains("New York", StringComparison.OrdinalIgnoreCase)) sources.AddRange(NycSources);
        if (geography.StateFips == "17" && place.Contains("Chicago", StringComparison.OrdinalIgnoreCase)) sources.AddRange(ChicagoSources);
        if (geography.StateFips == "11") sources.AddRange(await ResolveDcSourcesAsync(site.CapturedAt.Year, cancellationToken));
        if (geography.StateFips == "48")
        {
            sources.Add(new("txdot_roadway", "TxDOT roadway inventory", "arcgis", options.TxdotRoadwayUrl));
            sources.Add(new("txdot_projects", "TxDOT planned projects", "arcgis", options.TxdotProjectsUrl));
        }
        if (geography.StateFips == "06")
        {
            sources.Add(new("california_zoning_north", "California statewide zoning · north", "arcgis", options.CaliforniaZoningNorthUrl, PointOnly: true));
            sources.Add(new("california_zoning_south", "California statewide zoning · south", "arcgis", options.CaliforniaZoningSouthUrl, PointOnly: true));
            sources.Add(new("california_general_plan", "California General Plan Land Use", "arcgis", options.CaliforniaGeneralPlanUrl, PointOnly: true));
            sources.Add(new("caltrans_traffic", "Caltrans Traffic AADT", "arcgis", options.CaltransTrafficUrl));
        }
        if (geography.StateFips == "12")
        {
            sources.Add(new("fdot_aadt", "FDOT annual average daily traffic", "arcgis", options.FdotTrafficUrl));
            sources.Add(new("fdot_realtime", "FDOT active traffic monitoring", "arcgis", options.FdotRealtimeTrafficUrl));
        }

        using var concurrency = new SemaphoreSlim(4, 4);
        var tasks = sources.Select(async source =>
        {
            await concurrency.WaitAsync(cancellationToken);
            try
            {
                return source.Kind == "socrata"
                    ? await QuerySocrataAsync(source, site, cancellationToken)
                    : await QueryArcGisAsync(source, site, cancellationToken);
            }
            finally
            {
                concurrency.Release();
            }
        }).ToList();
        tasks.Add(RunDataGovAsync());
        var results = await Task.WhenAll(tasks);
        var available = results.Where(result => result.Status.Status == ModuleStatus.Available).ToArray();
        var observations = results.SelectMany(result => result.Observations).ToArray();
        var evidence = results.Where(result => result.Evidence is not null).Select(result => result.Evidence!).ToArray();
        var warnings = results.SelectMany(result => result.Warnings).Distinct().ToList();
        if (sources.Count == 0)
            warnings.Add("No factual state/local pilot pack is configured for this jurisdiction; only official catalog discovery is shown.");

        if (available.Length == 0)
        {
            return new ModuleResult(ModuleKey, ModuleStatus.OutsideCoverage,
                "No configured official local source returned usable information.", observations, evidence, [], warnings, true,
                results.Sum(result => result.Latency), site.RadiusMiles, results.Select(result => result.Status).ToArray());
        }

        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"{available.Length} official local/discovery subsource{(available.Length == 1 ? string.Empty : "s")} returned usable information.",
            observations, evidence, [], warnings, true, results.Sum(result => result.Latency), site.RadiusMiles,
            results.Select(result => result.Status).ToArray());

        async Task<LocalQueryResult> RunDataGovAsync()
        {
            await concurrency.WaitAsync(cancellationToken);
            try
            {
                return await QueryDataGovAsync(geography, site, cancellationToken);
            }
            finally
            {
                concurrency.Release();
            }
        }
    }

    private async Task<IReadOnlyList<LocalSource>> ResolveDcSourcesAsync(int year, CancellationToken cancellationToken)
    {
        var queries = new[]
        {
            ("dc_zoning", "DC zoning lookup", "Zoning Lookup Layer"),
            ("dc_building_permits", $"DC building permits {year}", $"Building Permits in {year}"),
            ("dc_occupancy_permits", $"DC occupancy permits {year}", $"Occupancy Permits in {year}"),
            ("dc_traffic", "DC latest traffic volume", "Traffic Volume"),
            ("dc_projects", "DC ProTrack projects", "ProTrack Project Line"),
            ("dc_ms4", "DC MS4 sewer shed", "MS4 Sewer Shed"),
            ("dc_storm_sewer", "DC storm sewer system", "Storm Sewer System")
        };
        var output = new List<LocalSource>();
        foreach (var (key, name, query) in queries)
        {
            var url = $"{options.DcOpenDataSearchUrl}?q={Uri.EscapeDataString(query)}&limit=10";
            var response = await ProviderSupport.GetAsync(client, url, cancellationToken);
            using var document = JsonDocument.Parse(response.Content);
            if (!document.RootElement.TryGetProperty("features", out var features)) continue;
            var match = features.EnumerateArray()
                .Where(feature => feature.TryGetProperty("properties", out _))
                .OrderByDescending(feature => ParseYear(ProviderSupport.String(feature.GetProperty("properties"), "title")))
                .FirstOrDefault(feature =>
                {
                    var properties = feature.GetProperty("properties");
                    var title = ProviderSupport.String(properties, "title") ?? string.Empty;
                    return title.Contains(query.Replace(year.ToString(CultureInfo.InvariantCulture), string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)
                        || title.Equals(query, StringComparison.OrdinalIgnoreCase);
                });
            if (match.ValueKind != JsonValueKind.Object || !match.TryGetProperty("properties", out var matchProperties)) continue;
            var endpoint = ProviderSupport.String(matchProperties, "url");
            if (!string.IsNullOrWhiteSpace(endpoint)) output.Add(new LocalSource(key, name, "arcgis", endpoint.TrimEnd('/') + "/query", PointOnly: key == "dc_zoning"));
        }
        return output;
    }

    private async Task<LocalQueryResult> QueryArcGisAsync(LocalSource source, SiteSnapshot site, CancellationToken cancellationToken)
    {
        try
        {
            var parameters = new Dictionary<string, string>
            {
                ["where"] = "1=1",
                ["geometry"] = $"{site.Longitude.ToString("F7", CultureInfo.InvariantCulture)},{site.Latitude.ToString("F7", CultureInfo.InvariantCulture)}",
                ["geometryType"] = "esriGeometryPoint", ["inSR"] = "4326",
                ["spatialRel"] = "esriSpatialRelIntersects", ["outFields"] = "*",
                ["returnGeometry"] = "true", ["outSR"] = "4326", ["resultRecordCount"] = "100", ["f"] = "json"
            };
            if (!source.PointOnly)
            {
                parameters["distance"] = (site.RadiusMiles * 1609.344).ToString("F1", CultureInfo.InvariantCulture);
                parameters["units"] = "esriSRUnit_Meter";
            }
            var url = $"{source.Endpoint}?{ProviderSupport.Query(parameters)}";
            var countParameters = new Dictionary<string, string>(parameters)
            {
                ["returnGeometry"] = "false",
                ["returnCountOnly"] = "true"
            };
            countParameters.Remove("outFields");
            countParameters.Remove("outSR");
            countParameters.Remove("resultRecordCount");
            var countUrl = $"{source.Endpoint}?{ProviderSupport.Query(countParameters)}";
            var responses = await Task.WhenAll(
                ProviderSupport.GetAsync(client, url, cancellationToken),
                ProviderSupport.GetAsync(client, countUrl, cancellationToken));
            var response = responses[0];
            var countResponse = responses[1];
            using var document = JsonDocument.Parse(response.Content);
            using var countDocument = JsonDocument.Parse(countResponse.Content);
            if (document.RootElement.TryGetProperty("error", out _)) throw new JsonException("ArcGIS source returned an error document.");
            var total = countDocument.RootElement.TryGetProperty("count", out var countValue) && countValue.TryGetInt32(out var parsedCount)
                ? parsedCount
                : 0;
            var features = document.RootElement.TryGetProperty("features", out var collection)
                ? collection.EnumerateArray().Take(100).ToArray()
                : [];
            var observations = features.Select((feature, index) => ToArcGisObservation(source, feature, index, site))
                .OrderBy(observation => observation.DistanceMiles ?? double.MaxValue).ToArray();
            var status = features.Length == 0 ? ModuleStatus.NoData : ModuleStatus.Available;
            var spatialScope = source.PointOnly ? "at the selected point" : "in the selected radius";
            var returnedTotal = Math.Max(total, features.Length);
            var summary = features.Length == 0
                ? $"No matching feature {spatialScope}."
                : $"{features.Length} of {returnedTotal} matching record{(returnedTotal == 1 ? string.Empty : "s")} returned {spatialScope}.";
            var raw = new StringBuilder(response.Content).AppendLine().Append(countResponse.Content).ToString();
            return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, status, summary, source.Endpoint), observations,
                ProviderSupport.EvidenceFor(source.Key, source.Name, source.Endpoint, raw,
                    source.PointOnly ? "Official ArcGIS feature query at the selected point" : "Official ArcGIS feature query within the selected screening radius",
                    disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer),
                total > features.Length ? [$"Result truncated to {features.Length} of {total} matching records."] : [],
                response.ElapsedMs + countResponse.ElapsedMs);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return Failed(source, exception);
        }
    }

    private async Task<LocalQueryResult> QuerySocrataAsync(LocalSource source, SiteSnapshot site, CancellationToken cancellationToken)
    {
        try
        {
            var metadataUrl = $"{source.Endpoint}/api/views/{source.DatasetId}.json";
            var metadata = await ProviderSupport.GetAsync(client, metadataUrl, cancellationToken);
            using var metadataDocument = JsonDocument.Parse(metadata.Content);
            if (!metadataDocument.RootElement.TryGetProperty("columns", out var columns)) throw new JsonException("Socrata metadata has no columns.");
            var spatial = columns.EnumerateArray().FirstOrDefault(column =>
            {
                var type = ProviderSupport.String(column, "dataTypeName") ?? string.Empty;
                return type is "point" or "multipolygon" or "polygon" or "line" or "multiline";
            });
            if (spatial.ValueKind != JsonValueKind.Object)
            {
                return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, ModuleStatus.NoData,
                    "The official dataset exposes no queryable public geometry.", metadataUrl), [],
                    ProviderSupport.EvidenceFor(source.Key, source.Name, metadataUrl, metadata.Content,
                        "Official Socrata dataset metadata", disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer), [], metadata.ElapsedMs);
            }
            var field = ProviderSupport.String(spatial, "fieldName") ?? throw new JsonException("Spatial field has no field name.");
            var spatialType = ProviderSupport.String(spatial, "dataTypeName") ?? "point";
            string predicate;
            if (spatialType == "point")
            {
                var distanceMeters = source.PointOnly ? 1 : site.RadiusMiles * 1609.344;
                predicate = $"within_circle({field},{site.Latitude.ToString("F7", CultureInfo.InvariantCulture)},{site.Longitude.ToString("F7", CultureInfo.InvariantCulture)},{distanceMeters.ToString("F1", CultureInfo.InvariantCulture)})";
            }
            else
            {
                var spatialWkt = source.PointOnly
                    ? $"POINT ({site.Longitude.ToString("F7", CultureInfo.InvariantCulture)} {site.Latitude.ToString("F7", CultureInfo.InvariantCulture)})"
                    : CircleWkt(site, 36);
                predicate = $"intersects({field}, '{spatialWkt}')";
            }
            var dataUrl = $"{source.Endpoint}/resource/{source.DatasetId}.json?$limit=100&$where={Uri.EscapeDataString(predicate)}";
            var countUrl = $"{source.Endpoint}/resource/{source.DatasetId}.json?$select=count(*)%20as%20total&$where={Uri.EscapeDataString(predicate)}";
            var responses = await Task.WhenAll(
                ProviderSupport.GetAsync(client, dataUrl, cancellationToken),
                ProviderSupport.GetAsync(client, countUrl, cancellationToken));
            var data = responses[0];
            var countData = responses[1];
            using var dataDocument = JsonDocument.Parse(data.Content);
            using var countDocument = JsonDocument.Parse(countData.Content);
            var records = dataDocument.RootElement.ValueKind == JsonValueKind.Array ? dataDocument.RootElement.EnumerateArray().Take(100).ToArray() : [];
            var total = countDocument.RootElement.ValueKind == JsonValueKind.Array
                && countDocument.RootElement.GetArrayLength() > 0
                && int.TryParse(ProviderSupport.String(countDocument.RootElement[0], "total"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTotal)
                    ? parsedTotal
                    : records.Length;
            var observations = records.Select((record, index) => ToSocrataObservation(source, record, field, index, site))
                .OrderBy(observation => observation.DistanceMiles ?? double.MaxValue).ToArray();
            var status = records.Length == 0 ? ModuleStatus.NoData : ModuleStatus.Available;
            var raw = new StringBuilder(metadata.Content).AppendLine().Append(data.Content).AppendLine().Append(countData.Content).ToString();
            var spatialScope = source.PointOnly ? "at the selected point" : "in the selected radius";
            var returnedTotal = Math.Max(total, records.Length);
            return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, status,
                records.Length == 0 ? $"No matching record {spatialScope}." : $"{records.Length} of {returnedTotal} matching record{(returnedTotal == 1 ? string.Empty : "s")} returned {spatialScope}.", dataUrl),
                observations,
                ProviderSupport.EvidenceFor(source.Key, source.Name, dataUrl, raw,
                    source.PointOnly ? "Official Socrata spatial query at the selected point" : "Official Socrata spatial query within the selected screening radius",
                    disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer),
                total > records.Length ? [$"Result truncated to {records.Length} of {total} matching records."] : [],
                metadata.ElapsedMs + data.ElapsedMs + countData.ElapsedMs);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return Failed(source, exception);
        }
    }

    private async Task<LocalQueryResult> QueryDataGovAsync(CensusGeography geography, SiteSnapshot site, CancellationToken cancellationToken)
    {
        var location = geography.PlaceName ?? geography.CountyName ?? geography.StateName ?? "United States";
        var query = $"{location} {geography.StateName} zoning building permits transportation infrastructure";
        var url = $"{options.DataGovApiUrl}?q={Uri.EscapeDataString(query)}&rows=10";
        try
        {
            var response = await ProviderSupport.GetAsync(client, url, cancellationToken);
            using var document = JsonDocument.Parse(response.Content);
            var packages = document.RootElement.TryGetProperty("result", out var result)
                && result.TryGetProperty("results", out var results)
                    ? results.EnumerateArray().Take(10).ToArray()
                    : [];
            var observations = packages.Select((package, index) => new Observation(
                $"official_dataset_link_{index + 1}", "Related official dataset · discovery only",
                ProviderSupport.String(package, "title") ?? "Official catalog result", ValueType: "link",
                PrecisionNote: ProviderSupport.String(package, "notes"),
                SourceRecordId: ProviderSupport.String(package, "name") is string name ? $"https://catalog.data.gov/dataset/{name}" : null)).ToArray();
            var status = packages.Length == 0 ? ModuleStatus.NoData : ModuleStatus.Available;
            return new LocalQueryResult(new SubsourceResult("data_gov_discovery", "Data.gov official dataset discovery", status,
                packages.Length == 0 ? "No related catalog link returned." : $"{packages.Length} metadata link{(packages.Length == 1 ? string.Empty : "s")} returned; no site fact was inferred.", url), observations,
                ProviderSupport.EvidenceFor("data-gov-discovery", "Data.gov Catalog API", url, response.Content,
                    "Metadata discovery scoped to the resolved U.S. jurisdiction", disclaimer: "Catalog metadata and links are discovery only and are not observations about the site."),
                ["Data.gov catalog matches are links only and do not affect attention flags or factual site conclusions."], response.ElapsedMs);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            return Failed(new LocalSource("data_gov_discovery", "Data.gov official dataset discovery", "catalog", url), exception);
        }
    }

    private static Observation ToArcGisObservation(LocalSource source, JsonElement feature, int index, SiteSnapshot site)
    {
        var attributes = feature.TryGetProperty("attributes", out var value) ? value : default;
        var geometryValue = feature.TryGetProperty("geometry", out var geometry) ? geometry : default;
        var geoJson = ArcGisGeometry(geometryValue);
        var latitude = Number(geometryValue, "y");
        var longitude = Number(geometryValue, "x");
        var distance = latitude.HasValue && longitude.HasValue
            ? GeoMath.DistanceMeters(site.Latitude, site.Longitude, latitude.Value, longitude.Value) / 1609.344
            : (double?)null;
        return new Observation($"{source.Key}_{index + 1}", source.Name, DisplayValue(attributes), ValueType: "feature",
            Latitude: latitude, Longitude: longitude, Geometry: geoJson, DistanceMiles: distance,
            SourceRecordId: Identifier(attributes));
    }

    private static Observation ToSocrataObservation(LocalSource source, JsonElement record, string geometryField, int index, SiteSnapshot site)
    {
        var geometry = record.TryGetProperty(geometryField, out var geometryValue) && geometryValue.ValueKind == JsonValueKind.Object
            ? geometryValue.Clone()
            : (JsonElement?)null;
        double? longitude = null;
        double? latitude = null;
        if (geometry.HasValue && geometry.Value.TryGetProperty("coordinates", out var coordinates)
            && coordinates.ValueKind == JsonValueKind.Array && coordinates.GetArrayLength() >= 2
            && coordinates[0].TryGetDouble(out var lon) && coordinates[1].TryGetDouble(out var lat))
        {
            longitude = lon;
            latitude = lat;
        }
        var distance = latitude.HasValue && longitude.HasValue
            ? GeoMath.DistanceMeters(site.Latitude, site.Longitude, latitude.Value, longitude.Value) / 1609.344
            : (double?)null;
        return new Observation($"{source.Key}_{index + 1}", source.Name, DisplayValue(record, geometryField), ValueType: "feature",
            Latitude: latitude, Longitude: longitude, Geometry: geometry, DistanceMiles: distance, SourceRecordId: Identifier(record));
    }

    private static JsonElement? ArcGisGeometry(JsonElement geometry)
    {
        if (geometry.ValueKind != JsonValueKind.Object) return null;
        if (geometry.TryGetProperty("x", out var x) && geometry.TryGetProperty("y", out var y))
            return JsonSerializer.SerializeToElement(new { type = "Point", coordinates = new[] { x.GetDouble(), y.GetDouble() } });
        if (geometry.TryGetProperty("rings", out var rings))
            return JsonSerializer.SerializeToElement(new { type = "Polygon", coordinates = rings.Clone() });
        if (geometry.TryGetProperty("paths", out var paths))
            return JsonSerializer.SerializeToElement(new { type = "MultiLineString", coordinates = paths.Clone() });
        return null;
    }

    private static string DisplayValue(JsonElement attributes, string? excluded = null)
    {
        if (attributes.ValueKind != JsonValueKind.Object) return "Official source record";
        var preferred = new[] { "project_name", "name", "permit_no", "permit_number", "permit_", "job__", "address", "street_name", "zone", "zoning", "route", "roadway", "aadt" };
        foreach (var candidate in preferred)
        {
            var property = attributes.EnumerateObject().FirstOrDefault(item =>
                !item.Name.Equals(excluded, StringComparison.OrdinalIgnoreCase)
                && item.Name.Contains(candidate, StringComparison.OrdinalIgnoreCase)
                && !Sensitive(item.Name)
                && item.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number);
            if (!string.IsNullOrWhiteSpace(property.Name) && !string.IsNullOrWhiteSpace(property.Value.ToString()))
                return property.Value.ToString();
        }
        return "Official source record";
    }

    private static string? Identifier(JsonElement attributes)
    {
        if (attributes.ValueKind != JsonValueKind.Object) return null;
        var property = attributes.EnumerateObject().FirstOrDefault(item =>
            item.Name.Contains("objectid", StringComparison.OrdinalIgnoreCase)
            || item.Name.Equals("id", StringComparison.OrdinalIgnoreCase)
            || item.Name.Contains("permit_no", StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(property.Name) ? null : property.Value.ToString();
    }

    private static bool Sensitive(string name) =>
        name.Contains("owner", StringComparison.OrdinalIgnoreCase)
        || name.Contains("applicant", StringComparison.OrdinalIgnoreCase)
        || name.Contains("contact", StringComparison.OrdinalIgnoreCase)
        || name.Contains("phone", StringComparison.OrdinalIgnoreCase)
        || name.Contains("email", StringComparison.OrdinalIgnoreCase);

    private static double? Number(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.TryGetDouble(out var parsed) ? parsed : null;

    private static int ParseYear(string? value)
    {
        if (value is null) return 0;
        for (var year = DateTime.UtcNow.Year + 1; year >= 2000; year--)
            if (value.Contains(year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)) return year;
        return 0;
    }

    private static string CircleWkt(SiteSnapshot site, int vertices)
    {
        var latitudeRadians = site.Latitude * Math.PI / 180;
        var latitudeDegrees = site.RadiusMiles / 69.0;
        var longitudeDegrees = site.RadiusMiles / Math.Max(1, 69.172 * Math.Cos(latitudeRadians));
        var points = Enumerable.Range(0, vertices + 1).Select(index =>
        {
            var angle = 2 * Math.PI * index / vertices;
            var longitude = site.Longitude + longitudeDegrees * Math.Cos(angle);
            var latitude = site.Latitude + latitudeDegrees * Math.Sin(angle);
            return $"{longitude.ToString("F7", CultureInfo.InvariantCulture)} {latitude.ToString("F7", CultureInfo.InvariantCulture)}";
        });
        return $"POLYGON (({string.Join(", ", points)}))";
    }

    private static LocalQueryResult Failed(LocalSource source, Exception exception) => new(
        new SubsourceResult(source.Key, source.Name, ModuleStatus.TemporarilyUnavailable,
            $"The source could not be queried ({exception.GetType().Name}).", source.Endpoint), [], null,
        [$"{source.Name} was isolated as unavailable; other local subsources continued."], 0);
}
