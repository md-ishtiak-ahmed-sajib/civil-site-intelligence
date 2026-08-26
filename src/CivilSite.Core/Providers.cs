using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Core;

public sealed class ProviderOptions
{
    public string FemaFloodLayerUrl { get; set; } = "https://hazards.fema.gov/arcgis/rest/services/public/NFHL/MapServer/28/query";
    public string FemaPanelLayerUrl { get; set; } = "https://hazards.fema.gov/arcgis/rest/services/public/NFHL/MapServer/3/query";
    public string UsgsElevationUrl { get; set; } = "https://epqs.nationalmap.gov/v1/json";
    public string UsgsWaterLocationsUrl { get; set; } = "https://api.waterdata.usgs.gov/ogcapi/v0/collections/monitoring-locations/items";
    public string UsgsWaterSeriesUrl { get; set; } = "https://api.waterdata.usgs.gov/ogcapi/v0/collections/time-series-metadata/items";
    public string UsgsHydrographyUrl { get; set; } = "https://hydro.nationalmap.gov/arcgis/rest/services/nhd/MapServer/6/query";
    public string NrcsSoilsUrl { get; set; } = "https://SDMDataAccess.sc.egov.usda.gov/Tabular/post.rest";
    public string EpaEchoUrl { get; set; } = "https://echodata.epa.gov/echo/echo_rest_services";
    public string CensusGeographiesUrl { get; set; } = "https://geocoding.geo.census.gov/geocoder/geographies/coordinates";
    public string NwsApiUrl { get; set; } = "https://api.weather.gov";
    public string NwsUserAgent { get; set; } = string.Empty;
    public string NceiApiUrl { get; set; } = "https://www.ncei.noaa.gov/access/services";
    public string UsgsEarthquakeUrl { get; set; } = "https://earthquake.usgs.gov/fdsnws/event/1";
    public string AirNowApiUrl { get; set; } = "https://www.airnowapi.org/aq";
    public string? AirNowApiKey { get; set; }
    // Keep the Nrel* configuration names for backward compatibility. The lab
    // moved its Developer Network to developer.nlr.gov in May 2026.
    public string NrelPvWattsUrl { get; set; } = "https://developer.nlr.gov/api/pvwatts/v8.json";
    public string? NrelApiKey { get; set; }
    public string NwiWetlandsQueryUrl { get; set; } = "https://fwspublicservices.wim.usgs.gov/wetlandsmapservice/rest/services/Wetlands/MapServer/0/query";
    public string NwiStatusQueryUrl { get; set; } = "https://fwspublicservices.wim.usgs.gov/wetlandsmapservice/rest/services/Wetlands_Status/MapServer/0/query";
    public string MrlcWmsUrl { get; set; } = "https://www.mrlc.gov/geoserver/mrlc_display/wms";
    public string AnnualNlcdLandCoverWmsUrl { get; set; } = "https://dmsdata.cr.usgs.gov/geoserver/mrlc_Land-Cover-Native_conus_year_data/wms";
    public string AnnualNlcdImperviousWmsUrl { get; set; } = "https://dmsdata.cr.usgs.gov/geoserver/mrlc_Fractional-Impervious-Surface-Native_conus_year_data/wms";
    public string DataGovApiUrl { get; set; } = "https://catalog.data.gov/api/3/action/package_search";
    public string NycSocrataUrl { get; set; } = "https://data.cityofnewyork.us";
    public string ChicagoSocrataUrl { get; set; } = "https://data.cityofchicago.org";
    public string DcOpenDataSearchUrl { get; set; } = "https://opendata.dc.gov/api/search/v1/collections/dataset/items";
    public string TxdotRoadwayUrl { get; set; } = "https://maps.txdot.gov/arcgis/rest/services/TxDOT_Roadway_Inventory_with_Assets_On_System/FeatureServer/0/query";
    public string TxdotProjectsUrl { get; set; } = "https://maps.txdot.gov/arcgis/rest/services/TxDOT_Projects/FeatureServer/0/query";
    public string CaltransTrafficUrl { get; set; } = "https://caltrans-gis.dot.ca.gov/arcgis/rest/services/CHhighway/Traffic_AADT/FeatureServer/0/query";
    public string CaliforniaZoningNorthUrl { get; set; } = "https://services8.arcgis.com/Xr1lDrwMv89PhjD9/arcgis/rest/services/California_Statewide_Zoning_North/FeatureServer/0/query";
    public string CaliforniaZoningSouthUrl { get; set; } = "https://services8.arcgis.com/Xr1lDrwMv89PhjD9/arcgis/rest/services/California_Statewide_Zoning_South/FeatureServer/0/query";
    public string CaliforniaGeneralPlanUrl { get; set; } = "https://services8.arcgis.com/Xr1lDrwMv89PhjD9/arcgis/rest/services/California_General_Plan_Land_Use/FeatureServer/2/query";
    public string FdotTrafficUrl { get; set; } = "https://gis.fdot.gov/arcgis/rest/services/FTO/fto_PROD/MapServer/7/query";
    public string FdotRealtimeTrafficUrl { get; set; } = "https://services1.arcgis.com/O1JpcwDW8sjYuddV/arcgis/rest/services/Real_Time_Traffic_Volume_and_Speed_Current_All_Directions_TDA/FeatureServer/0/query";
    public string? NbiDatasetPath { get; set; }
}

internal static class ProviderSupport
{
    public const string ScreeningDisclaimer =
        "Preliminary screening only. Verify source data and local requirements with qualified professionals and the authority having jurisdiction.";

    public static async Task<(string Content, long ElapsedMs)> GetAsync(
        HttpClient client,
        string url,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence/0.2");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();
        return (content, stopwatch.ElapsedMilliseconds);
    }

    public static async Task<(string Content, long ElapsedMs)> PostJsonAsync(
        HttpClient client,
        string url,
        string body,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence/0.2");
        using var response = await client.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();
        return (content, stopwatch.ElapsedMilliseconds);
    }

    public static Evidence EvidenceFor(
        string providerId,
        string providerName,
        string sourceUrl,
        string content,
        string coverageNote,
        string? effectiveDate = null,
        string? disclaimer = null) =>
        new(
            providerId,
            providerName,
            sourceUrl,
            DateTimeOffset.UtcNow,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant(),
            effectiveDate,
            coverageNote,
            disclaimer ?? ScreeningDisclaimer);

    public static string Query(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Join("&", values.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

    public static string Format(double value, int decimals = 2) => value.ToString($"F{decimals}", CultureInfo.InvariantCulture);

    public static string? String(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    public static string? ArcGisDate(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var milliseconds))
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var text = value.GetString();
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : text;
    }
}

public sealed class TerrainProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "terrain";

    private sealed record TerrainSample(
        double East,
        double North,
        double Latitude,
        double Longitude,
        double Elevation,
        string Raw,
        string? Date,
        double? Resolution,
        long ElapsedMs);

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        if (!SiteValidation.IsLikelyUnitedStates(site.Latitude, site.Longitude))
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.OutsideCoverage, "Outside USGS coverage.", "USGS terrain screening is U.S.-only.");
        }

        var sampleDistance = Math.Min(site.RadiusMiles * 1609.344, 800d);
        var offsets = new (double East, double North)[]
        {
            (0, 0), (sampleDistance, 0), (-sampleDistance, 0), (0, sampleDistance), (0, -sampleDistance),
            (sampleDistance, sampleDistance), (-sampleDistance, sampleDistance),
            (sampleDistance, -sampleDistance), (-sampleDistance, -sampleDistance)
        };

        using var providerBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        providerBudget.CancelAfter(TimeSpan.FromSeconds(35));

        // The center point is the minimum useful terrain result. Surrounding samples are
        // best-effort and cannot turn a valid center elevation into a failed module.
        var center = await FetchAsync(offsets[0], site, providerBudget.Token);
        if (center is null)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.NoData, "No elevation samples were returned.", "USGS returned no usable elevation values.");
        }

        using var concurrency = new SemaphoreSlim(3, 3);
        var surroundingTasks = offsets.Skip(1).Select(async offset =>
        {
            await concurrency.WaitAsync(providerBudget.Token);
            try
            {
                return await FetchAsync(offset, site, providerBudget.Token);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
            finally
            {
                concurrency.Release();
            }
        }).ToArray();
        TerrainSample?[] surrounding;
        try
        {
            surrounding = await Task.WhenAll(surroundingTasks);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            surrounding = [];
        }

        var samples = new[] { center }.Concat(surrounding.OfType<TerrainSample>()).ToArray();
        var latency = samples.Sum(sample => sample.ElapsedMs);

        var minimum = samples.Min(sample => sample.Elevation);
        var maximum = samples.Max(sample => sample.Elevation);
        var relief = maximum - minimum;
        var spatiallyDistributed = samples.Count(sample => sample.East > 0) > 0
            && samples.Count(sample => sample.East < 0) > 0
            && samples.Count(sample => sample.North > 0) > 0
            && samples.Count(sample => sample.North < 0) > 0;
        var canEstimateSlope = samples.Length >= 5 && spatiallyDistributed && sampleDistance > 0;
        var approximateSlope = canEstimateSlope ? relief / (sampleDistance * 2) * 100 : (double?)null;
        var effectiveDate = samples.Select(sample => sample.Date).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        var sourceResolution = center.Resolution;
        var source = $"{options.UsgsElevationUrl}?x={site.Longitude.ToString(CultureInfo.InvariantCulture)}&y={site.Latitude.ToString(CultureInfo.InvariantCulture)}&units=Meters&wkid=4326";
        var combinedRaw = string.Join('\n', samples.Select(sample => sample.Raw));
        var observations = new List<Observation>
        {
            new("center_elevation", "Center elevation", ProviderSupport.Format(center.Elevation, 1), "m", "number", site.Latitude, site.Longitude, effectiveDate, "USGS EPQS point sample"),
            new("sample_count", "Usable terrain samples", samples.Length.ToString(CultureInfo.InvariantCulture), null, "number"),
            new("sampled_min_elevation", "Sampled minimum elevation", ProviderSupport.Format(minimum, 1), "m", "number"),
            new("sampled_max_elevation", "Sampled maximum elevation", ProviderSupport.Format(maximum, 1), "m", "number"),
            new("sampled_relief", "Sampled relief", ProviderSupport.Format(relief, 1), "m", "number"),
            new("source_resolution", "Source raster resolution", sourceResolution is double sourceMeters ? ProviderSupport.Format(sourceMeters, 1) : "Not reported", sourceResolution.HasValue ? "m" : null),
            new("vertical_datum", "Vertical datum", "Not reported by the EPQS response", PrecisionNote: "Confirm the source raster's vertical reference before comparing elevations with survey or design data.")
        };
        if (approximateSlope.HasValue)
            observations.Insert(5, new("approximate_slope", "Approximate sampled slope", ProviderSupport.Format(approximateSlope.Value, 1), "%", "number", PrecisionNote: $"Screening estimate from {samples.Length} spatially distributed samples; not a survey or grading surface."));

        var warnings = new List<string> { "Slope is an approximate screening metric and must not be used for grading or cut/fill design." };
        if (samples.Length < offsets.Length)
            warnings.Add($"USGS returned {samples.Length} of {offsets.Length} requested samples. Center elevation remains usable; terrain range may be incomplete.");
        if (!canEstimateSlope)
            warnings.Add("Approximate slope was omitted because fewer than five spatially distributed samples were available.");

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            $"Center elevation {ProviderSupport.Format(center.Elevation, 1)} m; {samples.Length}-point sampled relief {ProviderSupport.Format(relief, 1)} m.",
            observations,
            [ProviderSupport.EvidenceFor("usgs-epqs", "USGS Elevation Point Query Service", source, combinedRaw, "United States; point samples from The National Map", effectiveDate)],
            approximateSlope >= 10
                ? [new("terrain-steep-sample", AttentionLevel.Review, "Review terrain variability", "The sampled elevation range indicates notable terrain change within the screening area.", "approximate_slope")]
                : [],
            warnings,
            true,
            latency);
    }

    private async Task<TerrainSample?> FetchAsync(
        (double East, double North) offset,
        SiteSnapshot site,
        CancellationToken cancellationToken)
    {
        var point = GeoMath.Offset(site.Latitude, site.Longitude, offset.East, offset.North);
        var query = ProviderSupport.Query(new Dictionary<string, string>
        {
            ["x"] = point.Longitude.ToString(CultureInfo.InvariantCulture),
            ["y"] = point.Latitude.ToString(CultureInfo.InvariantCulture),
            ["units"] = "Meters",
            ["wkid"] = "4326",
            ["includeDate"] = "true"
        });
        var response = await ProviderSupport.GetAsync(client, $"{options.UsgsElevationUrl}?{query}", cancellationToken);
        using var document = JsonDocument.Parse(response.Content);
        var root = document.RootElement;
        var valueText = ProviderSupport.String(root, "value")
            ?? (root.TryGetProperty("value", out var value) ? value.ToString() : null);
        if (!double.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var elevation)) return null;
        var date = root.TryGetProperty("attributes", out var attributes)
            ? ProviderSupport.String(attributes, "AcquisitionDate")
            : null;
        var resolution = root.TryGetProperty("resolution", out var resolutionValue) && resolutionValue.TryGetDouble(out var parsedResolution)
            ? parsedResolution
            : (double?)null;
        return new TerrainSample(offset.East, offset.North, point.Latitude, point.Longitude, elevation,
            response.Content, date, resolution, response.ElapsedMs);
    }
}

public sealed class SoilProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "soils";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var lon = site.Longitude.ToString("F7", CultureInfo.InvariantCulture);
        var lat = site.Latitude.ToString("F7", CultureInfo.InvariantCulture);
        var sql = "SELECT TOP 5 mu.mukey, mu.muname, c.compname, c.comppct_r, c.drainagecl, c.hydgrp, "
            + "c.slope_r, c.hydricrating, "
            + "(SELECT MIN(cr.resdept_r) FROM corestrictions cr WHERE cr.cokey = c.cokey) AS restrictive_depth_cm, "
            + "(SELECT TOP 1 cr.reskind FROM corestrictions cr WHERE cr.cokey = c.cokey ORDER BY cr.resdept_r) AS restrictive_kind "
            + "FROM mapunit mu INNER JOIN component c ON c.mukey = mu.mukey "
            + $"WHERE mu.mukey IN (SELECT * FROM SDA_Get_Mukey_from_intersection_with_WktWgs84('point({lon} {lat})')) "
            + "ORDER BY c.comppct_r DESC";
        var body = JsonSerializer.Serialize(new { query = sql, format = "JSON+COLUMNNAME" });
        var response = await ProviderSupport.PostJsonAsync(client, options.NrcsSoilsUrl, body, cancellationToken);
        using var document = JsonDocument.Parse(response.Content);
        if (!document.RootElement.TryGetProperty("Table", out var table) || table.GetArrayLength() <= 1)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.NoData, "No mapped soil component was returned.",
                "A missing map unit does not establish soil suitability.");
        }

        var headers = table[0].EnumerateArray().Select(value => value.GetString() ?? string.Empty).ToArray();
        var rows = table.EnumerateArray().Skip(1).ToArray();
        string Cell(JsonElement row, string name)
        {
            var index = Array.FindIndex(headers, header => string.Equals(header, name, StringComparison.OrdinalIgnoreCase));
            return index >= 0 && index < row.GetArrayLength() && row[index].ValueKind != JsonValueKind.Null
                ? row[index].ToString()
                : "Not reported";
        }

        var observations = new List<Observation>();
        var flags = new List<AttentionFlag>();
        foreach (var (row, index) in rows.Select((value, index) => (value, index)))
        {
            var prefix = $"component_{index + 1}";
            var name = Cell(row, "compname");
            var percent = Cell(row, "comppct_r");
            observations.Add(new Observation(prefix, $"Soil component {index + 1}", $"{name} ({percent}%)"));
            if (index == 0)
            {
                observations.Add(new("map_unit", "Map unit", Cell(row, "muname")));
                observations.Add(new("drainage_class", "Drainage class", Cell(row, "drainagecl")));
                observations.Add(new("hydrologic_group", "Hydrologic soil group", Cell(row, "hydgrp")));
                observations.Add(new("mapped_slope", "Representative mapped slope", Cell(row, "slope_r"), "%"));
                observations.Add(new("hydric_rating", "Hydric rating", Cell(row, "hydricrating")));
                var restrictiveDepth = Cell(row, "restrictive_depth_cm");
                observations.Add(new("restrictive_layer_depth", "Restrictive layer depth", restrictiveDepth, restrictiveDepth == "Not reported" ? null : "cm"));
                observations.Add(new("restrictive_layer_kind", "Restrictive layer kind", Cell(row, "restrictive_kind")));

                var hydric = Cell(row, "hydricrating");
                if (hydric.Contains("Yes", StringComparison.OrdinalIgnoreCase))
                {
                    flags.Add(new("soil-hydric", AttentionLevel.Review, "Mapped hydric component", "The dominant mapped component is reported as hydric; verify field conditions and applicable requirements.", "hydric_rating"));
                }
                if (Cell(row, "hydgrp").Contains('D', StringComparison.OrdinalIgnoreCase))
                {
                    flags.Add(new("soil-hsg-d", AttentionLevel.Review, "Low mapped infiltration group", "Hydrologic soil group D commonly indicates high runoff potential when thoroughly wetted.", "hydrologic_group"));
                }
            }
        }

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            $"NRCS returned {rows.Length} mapped soil component{(rows.Length == 1 ? string.Empty : "s")} at the site point.",
            observations,
            [ProviderSupport.EvidenceFor("nrcs-sda", "USDA NRCS Soil Data Access", options.NrcsSoilsUrl, response.Content, "Official soil survey data where published",
                disclaimer: "Mapped soils are not a geotechnical investigation and do not establish bearing capacity, groundwater, or foundation suitability.")],
            flags,
            ["The query represents the site point, not a parcel-wide subsurface characterization."],
            true,
            response.ElapsedMs);
    }
}

public sealed class FloodProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "flood";

    private static string FemaNumberOrNotReported(JsonElement attributes, string propertyName)
    {
        var rawValue = ProviderSupport.String(attributes, propertyName);
        if (string.IsNullOrWhiteSpace(rawValue)) return "Not reported";

        return decimal.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var numericValue)
            && numericValue == -9999m
            ? "Not reported"
            : rawValue;
    }

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var geometry = $"{site.Longitude.ToString(CultureInfo.InvariantCulture)},{site.Latitude.ToString(CultureInfo.InvariantCulture)}";
        var query = ProviderSupport.Query(new Dictionary<string, string>
        {
            ["geometry"] = geometry,
            ["geometryType"] = "esriGeometryPoint",
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["outFields"] = "FLD_ZONE,ZONE_SUBTY,SFHA_TF,STATIC_BFE,DEPTH,LEN_UNIT,SOURCE_CIT",
            ["returnGeometry"] = "false",
            ["f"] = "json"
        });
        var sourceUrl = $"{options.FemaFloodLayerUrl}?{query}";
        var panelQuery = ProviderSupport.Query(new Dictionary<string, string>
        {
            ["geometry"] = geometry,
            ["geometryType"] = "esriGeometryPoint",
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["outFields"] = "FIRM_ID,FIRM_PAN,PANEL,SUFFIX,EFF_DATE,FIRM_STS,SOURCE_CIT",
            ["returnGeometry"] = "false",
            ["f"] = "json"
        });
        var panelUrl = $"{options.FemaPanelLayerUrl}?{panelQuery}";
        async Task<((string Content, long ElapsedMs)? Response, Exception? Error)> TryGetAsync(string url)
        {
            try
            {
                return (await ProviderSupport.GetAsync(client, url, cancellationToken), null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return (null, exception);
            }
        }

        var responses = await Task.WhenAll(TryGetAsync(sourceUrl), TryGetAsync(panelUrl));
        var floodResponse = responses[0];
        var panelResponseResult = responses[1];
        var observations = new List<Observation>();
        var evidence = new List<Evidence>();
        var warnings = new List<string>();
        long panelLatency = 0;
        if (panelResponseResult.Response is { } panelResponse)
        {
            panelLatency = panelResponse.ElapsedMs;
            using var panelDocument = JsonDocument.Parse(panelResponse.Content);
            if (panelDocument.RootElement.TryGetProperty("error", out var panelError))
            {
                warnings.Add($"The FEMA panel service returned an error: {ProviderSupport.String(panelError, "message") ?? "unknown error"}.");
            }
            else if (panelDocument.RootElement.TryGetProperty("features", out var panelFeatures) && panelFeatures.GetArrayLength() > 0)
            {
                var panel = panelFeatures[0].GetProperty("attributes");
                var panelNumber = ProviderSupport.String(panel, "FIRM_PAN")
                    ?? string.Concat(ProviderSupport.String(panel, "PANEL"), ProviderSupport.String(panel, "SUFFIX"));
                var effectiveDate = ProviderSupport.ArcGisDate(panel, "EFF_DATE");
                observations.Add(new("firm_panel", "FIRM panel", string.IsNullOrWhiteSpace(panelNumber) ? "Not reported" : panelNumber));
                observations.Add(new("firm_effective_date", "Panel effective date", effectiveDate ?? "Not reported", SourceEffectiveDate: effectiveDate));
                observations.Add(new("firm_status", "Panel status", ProviderSupport.String(panel, "FIRM_STS") ?? "Not reported"));
                evidence.Add(ProviderSupport.EvidenceFor("fema-nfhl-panel", "FEMA NFHL FIRM Panels", panelUrl, panelResponse.Content, "Effective NFHL panel footprint at the selected point", effectiveDate,
                    "Panel metadata is screening information. Confirm the current effective map through the FEMA Map Service Center and local floodplain administrator."));
            }
            else
            {
                warnings.Add("No FEMA FIRM panel footprint was returned at the selected point.");
            }
        }
        else if (panelResponseResult.Error is { } panelError)
        {
            warnings.Add($"FEMA panel metadata is temporarily unavailable ({panelError.GetType().Name}).");
        }

        if (floodResponse.Response is not { } response)
        {
            if (observations.Count > 0)
            {
                warnings.Add($"FEMA flood-zone features are temporarily unavailable ({floodResponse.Error?.GetType().Name ?? "request failure"}).");
                return new ModuleResult(
                    ModuleKey,
                    ModuleStatus.TemporarilyUnavailable,
                    "FEMA panel metadata is available; the live flood-zone layer could not be retrieved.",
                    observations,
                    evidence,
                    [],
                    warnings,
                    true,
                    panelLatency,
                    DiagnosticCode: "fema_zone_degraded");
            }

            throw floodResponse.Error ?? new HttpRequestException("FEMA flood-zone data is temporarily unavailable.");
        }

        using var document = JsonDocument.Parse(response.Content);
        if (document.RootElement.TryGetProperty("error", out var error))
        {
            throw new HttpRequestException($"FEMA service error: {ProviderSupport.String(error, "message")}");
        }

        if (!document.RootElement.TryGetProperty("features", out var features) || features.GetArrayLength() == 0)
        {
            evidence.Insert(0, ProviderSupport.EvidenceFor("fema-nfhl", "FEMA National Flood Hazard Layer", sourceUrl, response.Content, "NFHL mapped communities"));
            return new ModuleResult(
                ModuleKey,
                observations.Count > 0 ? ModuleStatus.Available : ModuleStatus.NoData,
                "No NFHL flood-hazard feature intersected the selected point; this is not a finding of no flood risk.",
                observations,
                evidence,
                [],
                [.. warnings, "No intersecting feature is not a statement of no flood risk. Check effective maps, local studies, and unmapped hazards."],
                true,
                response.ElapsedMs + panelLatency);
        }

        var attributes = features[0].GetProperty("attributes");
        var zone = ProviderSupport.String(attributes, "FLD_ZONE") ?? "Not reported";
        var sfha = ProviderSupport.String(attributes, "SFHA_TF") ?? "Not reported";
        var subtype = ProviderSupport.String(attributes, "ZONE_SUBTY") ?? "Not reported";
        var bfe = FemaNumberOrNotReported(attributes, "STATIC_BFE");
        var unit = bfe == "Not reported" ? null : ProviderSupport.String(attributes, "LEN_UNIT");
        var sourceCitation = ProviderSupport.String(attributes, "SOURCE_CIT");
        var flags = string.Equals(sfha, "T", StringComparison.OrdinalIgnoreCase)
            || zone.StartsWith('A') || zone.StartsWith('V')
            ? new[] { new AttentionFlag("fema-sfha", AttentionLevel.Elevated, "Mapped special flood hazard area", "The site point intersects a FEMA feature commonly associated with the Special Flood Hazard Area. Obtain an official determination and verify effective mapping.", "flood_zone") }
            : [];

        observations.InsertRange(0,
        [
            new("flood_zone", "Flood zone", zone),
            new("zone_subtype", "Zone subtype", subtype),
            new("sfha_indicator", "SFHA indicator", sfha),
            new("static_bfe", "Static base flood elevation", bfe, unit),
            new("source_citation", "Source citation", sourceCitation ?? "Not reported")
        ]);
        evidence.Insert(0, ProviderSupport.EvidenceFor("fema-nfhl", "FEMA National Flood Hazard Layer", sourceUrl, response.Content, "NFHL mapped communities", sourceCitation,
            "This is not an official flood-zone determination, elevation certificate, or substitute for the effective FIRM and local floodplain administrator."));

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            $"The selected point intersects FEMA flood zone {zone}.",
            observations,
            evidence,
            flags,
            [.. warnings, "Flood mapping can be revised and does not represent every flood mechanism."],
            true,
            response.ElapsedMs + panelLatency);
    }
}

public sealed class WaterProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "water";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var box = GeoMath.BoundingBox(site);
        var bbox = string.Join(',', new[] { box.West, box.South, box.East, box.North }.Select(value => value.ToString("F7", CultureInfo.InvariantCulture)));
        var waterUrl = $"{options.UsgsWaterLocationsUrl}?{ProviderSupport.Query(new Dictionary<string, string> { ["bbox"] = bbox, ["limit"] = "10", ["f"] = "json" })}";
        var hydroQuery = ProviderSupport.Query(new Dictionary<string, string>
        {
            ["geometry"] = $"{site.Longitude.ToString(CultureInfo.InvariantCulture)},{site.Latitude.ToString(CultureInfo.InvariantCulture)}",
            ["geometryType"] = "esriGeometryPoint",
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["distance"] = (site.RadiusMiles * 1609.344).ToString("F0", CultureInfo.InvariantCulture),
            ["units"] = "esriSRUnit_Meter",
            ["outFields"] = "GNIS_NAME,FTYPE,LengthKM,ReachCode",
            ["returnGeometry"] = "true",
            ["outSR"] = "4326",
            ["resultRecordCount"] = "10",
            ["f"] = "json"
        });
        var hydroUrl = $"{options.UsgsHydrographyUrl}?{hydroQuery}";
        var waterTask = ProviderSupport.GetAsync(client, waterUrl, cancellationToken);
        var hydroTask = ProviderSupport.GetAsync(client, hydroUrl, cancellationToken);
        await Task.WhenAll(waterTask, hydroTask);
        var water = await waterTask;
        var hydro = await hydroTask;

        var observations = new List<Observation>();
        var warnings = new List<string>();
        var evidence = new List<Evidence>();
        var monitoringLocations = new List<(int Index, string Id)>();
        using (var document = JsonDocument.Parse(water.Content))
        {
            if (document.RootElement.TryGetProperty("features", out var features))
            {
                var nearbyCount = 0;
                foreach (var feature in features.EnumerateArray())
                {
                    var properties = feature.GetProperty("properties");
                    var name = ProviderSupport.String(properties, "monitoring_location_name") ?? "Unnamed monitoring location";
                    var type = ProviderSupport.String(properties, "site_type") ?? "Unknown type";
                    var id = ProviderSupport.String(properties, "id") ?? "Unknown ID";
                    double? lat = null;
                    double? lon = null;
                    if (feature.TryGetProperty("geometry", out var geometry)
                        && geometry.TryGetProperty("coordinates", out var coordinates)
                        && coordinates.GetArrayLength() >= 2)
                    {
                        lon = coordinates[0].GetDouble();
                        lat = coordinates[1].GetDouble();
                    }
                    var distanceMeters = lat.HasValue && lon.HasValue
                        ? GeoMath.DistanceMeters(site.Latitude, site.Longitude, lat.Value, lon.Value)
                        : (double?)null;
                    if (distanceMeters > site.RadiusMiles * 1609.344) continue;
                    nearbyCount++;
                    if (nearbyCount > 5) continue;
                    var distance = distanceMeters.HasValue ? $" · {distanceMeters.Value / 1609.344:F2} mi" : string.Empty;
                    observations.Add(new($"monitoring_location_{nearbyCount}", $"Monitoring location {nearbyCount}", $"{name} — {type} ({id}){distance}", Latitude: lat, Longitude: lon));
                    if (id != "Unknown ID") monitoringLocations.Add((nearbyCount, id));
                }
                observations.Insert(0, new("monitoring_location_count", "Nearby monitoring locations", nearbyCount.ToString(CultureInfo.InvariantCulture), ValueType: "integer"));
            }
        }

        var seriesTasks = monitoringLocations.Select(async location =>
        {
            var url = $"{options.UsgsWaterSeriesUrl}?{ProviderSupport.Query(new Dictionary<string, string>
            {
                ["monitoring_location_id"] = location.Id,
                ["limit"] = "10",
                ["f"] = "json"
            })}";
            try
            {
                var result = await ProviderSupport.GetAsync(client, url, cancellationToken);
                return (location.Index, location.Id, Url: url, result.Content, result.ElapsedMs, Error: (string?)null);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return (location.Index, location.Id, Url: url, Content: (string?)null, ElapsedMs: 0L, Error: exception.GetType().Name);
            }
        });
        foreach (var series in await Task.WhenAll(seriesTasks))
        {
            if (series.Content is null)
            {
                warnings.Add($"Time-series metadata for {series.Id} is temporarily unavailable ({series.Error}).");
                continue;
            }
            using var seriesDocument = JsonDocument.Parse(series.Content);
            var descriptions = new List<string>();
            string? latestEnd = null;
            if (seriesDocument.RootElement.TryGetProperty("features", out var seriesFeatures))
            {
                foreach (var feature in seriesFeatures.EnumerateArray())
                {
                    var properties = feature.GetProperty("properties");
                    var parameter = ProviderSupport.String(properties, "parameter_name") ?? "Unnamed parameter";
                    var period = ProviderSupport.String(properties, "computation_period_identifier");
                    var unit = ProviderSupport.String(properties, "unit_of_measure");
                    var end = ProviderSupport.String(properties, "end");
                    if (!string.IsNullOrWhiteSpace(end) && string.CompareOrdinal(end, latestEnd) > 0) latestEnd = end;
                    var detail = string.Join(", ", new[] { period, unit }.Where(value => !string.IsNullOrWhiteSpace(value)));
                    var description = string.IsNullOrWhiteSpace(detail) ? parameter : $"{parameter} ({detail})";
                    if (!descriptions.Contains(description, StringComparer.OrdinalIgnoreCase)) descriptions.Add(description);
                }
            }
            observations.Add(new($"monitoring_series_{series.Index}", $"Available series at monitoring location {series.Index}",
                descriptions.Count == 0 ? "No time-series metadata returned" : string.Join("; ", descriptions.Take(6)),
                SourceEffectiveDate: latestEnd,
                PrecisionNote: "Availability is based on USGS time-series metadata; inspect the source before relying on recency."));
            evidence.Add(ProviderSupport.EvidenceFor("usgs-water-series", "USGS Water Data time-series metadata", series.Url, series.Content,
                $"Series associated with monitoring location {series.Id}", latestEnd));
            water = (water.Content, water.ElapsedMs + series.ElapsedMs);
        }

        using (var document = JsonDocument.Parse(hydro.Content))
        {
            if (document.RootElement.TryGetProperty("features", out var features))
            {
                observations.Add(new("hydrography_feature_count", "Nearby hydrography features", features.GetArrayLength().ToString(CultureInfo.InvariantCulture), ValueType: "integer"));
                foreach (var (feature, index) in features.EnumerateArray().Take(5).Select((value, index) => (value, index)))
                {
                    var attributes = feature.GetProperty("attributes");
                    var name = ProviderSupport.String(attributes, "GNIS_NAME");
                    var type = ProviderSupport.String(attributes, "FTYPE") ?? "Flowline";
                    var distance = MinimumGeometryDistance(site, feature);
                    var description = string.IsNullOrWhiteSpace(name) ? type : $"{name} — {type}";
                    if (distance.HasValue) description += $" · {distance.Value / 1609.344:F2} mi";
                    observations.Add(new($"hydrography_{index + 1}", $"Water feature {index + 1}", description));
                }
            }
            else
            {
                warnings.Add("The hydrography service returned no nearby features.");
            }
        }

        if (observations.Count == 0)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.NoData, "No nearby water records were returned.", "No record does not establish absence of surface water or drainage constraints.");
        }

        warnings.Add("Distances and mapped hydrography are screening information, not a jurisdictional waters or drainage determination.");
        evidence.Insert(0, ProviderSupport.EvidenceFor("usgs-water", "USGS Water Data APIs", waterUrl, water.Content, "USGS monitoring locations within the screening bounding box"));
        evidence.Add(ProviderSupport.EvidenceFor("usgs-nhd", "USGS National Hydrography Dataset", hydroUrl, hydro.Content, "Mapped NHD flowlines within the screening radius"));
        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            "Nearby mapped hydrography and USGS monitoring locations were screened.",
            observations,
            evidence,
            [],
            warnings,
            true,
            water.ElapsedMs + hydro.ElapsedMs);
    }

    private static double? MinimumGeometryDistance(SiteSnapshot site, JsonElement feature)
    {
        if (!feature.TryGetProperty("geometry", out var geometry) || !geometry.TryGetProperty("paths", out var paths)) return null;
        double? minimum = null;
        foreach (var path in paths.EnumerateArray())
        foreach (var coordinate in path.EnumerateArray())
        {
            if (coordinate.GetArrayLength() < 2) continue;
            var distance = GeoMath.DistanceMeters(site.Latitude, site.Longitude, coordinate[1].GetDouble(), coordinate[0].GetDouble());
            minimum = !minimum.HasValue || distance < minimum ? distance : minimum;
        }
        return minimum;
    }
}

public sealed class EnvironmentProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "environment";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var searchUrl = $"{options.EpaEchoUrl}.get_facilities?{ProviderSupport.Query(new Dictionary<string, string>
        {
            ["output"] = "JSON",
            ["p_lat"] = site.Latitude.ToString(CultureInfo.InvariantCulture),
            ["p_long"] = site.Longitude.ToString(CultureInfo.InvariantCulture),
            ["p_radius"] = site.RadiusMiles.ToString(CultureInfo.InvariantCulture),
            ["responseset"] = "25"
        })}";
        var search = await ProviderSupport.GetAsync(client, searchUrl, cancellationToken);
        using var searchDocument = JsonDocument.Parse(search.Content);
        var results = searchDocument.RootElement.GetProperty("Results");
        var queryId = ProviderSupport.String(results, "QueryID")
            ?? throw new InvalidOperationException("EPA ECHO did not return a query identifier.");
        var queryRows = ProviderSupport.String(results, "QueryRows") ?? "0";

        var box = GeoMath.BoundingBox(site);
        var mapUrl = $"{options.EpaEchoUrl}.get_map?{ProviderSupport.Query(new Dictionary<string, string>
        {
            ["output"] = "JSON", ["qid"] = queryId,
            ["c1_lat"] = box.South.ToString(CultureInfo.InvariantCulture), ["c1_long"] = box.West.ToString(CultureInfo.InvariantCulture),
            ["c2_lat"] = box.North.ToString(CultureInfo.InvariantCulture), ["c2_long"] = box.East.ToString(CultureInfo.InvariantCulture)
        })}";
        var map = await ProviderSupport.GetAsync(client, mapUrl, cancellationToken);
        using var mapDocument = JsonDocument.Parse(map.Content);
        var observations = new List<Observation>
        {
            new("facility_count", "Matching ECHO facilities", queryRows, ValueType: "integer")
        };
        var flags = new List<AttentionFlag>();
        if (mapDocument.RootElement.TryGetProperty("MapOutput", out var mapOutput)
            && mapOutput.TryGetProperty("MapData", out var mapData))
        {
            foreach (var (facility, index) in mapData.EnumerateArray()
                         .Where(item => string.Equals(ProviderSupport.String(item, "TYPE"), "Facility", StringComparison.OrdinalIgnoreCase))
                         .Take(10)
                         .Select((value, index) => (value, index)))
            {
                var name = ProviderSupport.String(facility, "NAME") ?? "Unnamed facility";
                var formal = ProviderSupport.String(facility, "FormalCount") ?? "0";
                double? latitude = double.TryParse(ProviderSupport.String(facility, "LAT"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ? lat : null;
                double? longitude = double.TryParse(ProviderSupport.String(facility, "LON"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ? lon : null;
                var distance = latitude.HasValue && longitude.HasValue
                    ? $" · {GeoMath.DistanceMeters(site.Latitude, site.Longitude, latitude.Value, longitude.Value) / 1609.344:F2} mi"
                    : string.Empty;
                observations.Add(new($"facility_{index + 1}", $"Facility {index + 1}", $"{name}{distance} — formal actions reported: {formal}", Latitude: latitude, Longitude: longitude));
                if (int.TryParse(formal, out var count) && count > 0)
                {
                    flags.Add(new($"echo-formal-{index + 1}", AttentionLevel.Review, "Review nearby ECHO record", $"ECHO reports {count} formal action(s) for {name}. Review the detailed facility record and reporting periods.", $"facility_{index + 1}"));
                }
            }
        }

        var status = queryRows == "0" ? ModuleStatus.NoData : ModuleStatus.Available;
        return new ModuleResult(
            ModuleKey,
            status,
            queryRows == "0" ? "ECHO returned no matching facilities." : $"ECHO returned {queryRows} matching facility records.",
            observations,
            [ProviderSupport.EvidenceFor("epa-echo", "US EPA ECHO", searchUrl, search.Content + map.Content, "ECHO records within the selected search radius",
                disclaimer: "ECHO is a screening source. A record does not establish contamination, and no record does not establish environmental clearance or compliance.")],
            flags,
            ["Facility coordinates and program records can be incomplete, duplicated, delayed, or associated with multiple regulatory programs."],
            true,
            search.ElapsedMs + map.ElapsedMs);
    }
}

public sealed class TransportationProvider(IDbContextFactory<CivilSiteDbContext> contextFactory) : ISiteDataProvider
{
    public string ModuleKey => "transportation";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var year = await database.NbiBridges.AsNoTracking().Select(bridge => bridge.DatasetYear).OrderByDescending(value => value).FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(year))
        {
            return ModuleResult.Unavailable(
                ModuleKey,
                ModuleStatus.TemporarilyUnavailable,
                "The annual NBI/SNBI dataset has not been loaded.",
                "Run the CivilSite.NbiIngest command with the latest FHWA annual CSV before querying transportation data.",
                true) with { DiagnosticCode = "dataset_required" };
        }
        var box = GeoMath.BoundingBox(site);
        var candidates = await database.NbiBridges.AsNoTracking()
            .Where(bridge => bridge.DatasetYear == year
                && bridge.Latitude >= box.South && bridge.Latitude <= box.North
                && bridge.Longitude >= box.West && bridge.Longitude <= box.East)
            .ToListAsync(cancellationToken);
        var nearby = candidates
            .Select(bridge => new { Bridge = bridge, Distance = GeoMath.DistanceMeters(site.Latitude, site.Longitude, bridge.Latitude, bridge.Longitude) })
            .Where(item => item.Distance <= site.RadiusMiles * 1609.344)
            .OrderBy(item => item.Distance)
            .Take(10)
            .ToArray();

        var source = "https://www.fhwa.dot.gov/bridge/nbi.cfm";
        if (nearby.Length == 0)
        {
            return new ModuleResult(ModuleKey, ModuleStatus.NoData, "No bridge record in the loaded annual dataset falls within the screening radius.",
                [new Observation("bridge_count", "Nearby NBI/SNBI bridges", "0", ValueType: "integer")],
                [ProviderSupport.EvidenceFor("fhwa-nbi", "FHWA National Bridge Inventory", source, $"dataset={year};count=0", $"Locally indexed FHWA annual dataset {year}", year)],
                [], ["No inventory record does not establish absence of structures, restrictions, or transportation constraints."], false, 0,
                DataFreshness: CivilSite.Core.DataFreshness.Imported);
        }

        var observations = new List<Observation>
        {
            new("bridge_count", "Nearby NBI/SNBI bridges", nearby.Length.ToString(CultureInfo.InvariantCulture), ValueType: "integer")
        };
        var flags = new List<AttentionFlag>();
        foreach (var (item, index) in nearby.Select((value, index) => (value, index)))
        {
            var bridge = item.Bridge;
            var name = string.IsNullOrWhiteSpace(bridge.FacilityCarried) ? bridge.StructureNumber : bridge.FacilityCarried;
            var condition = FirstReported(bridge.DeckCondition, bridge.SuperstructureCondition, bridge.SubstructureCondition, bridge.CulvertCondition);
            observations.Add(new($"bridge_{index + 1}", $"Bridge {index + 1}",
                $"{name} — {item.Distance / 1609.344:F2} mi — condition {condition ?? "not reported"}",
                Latitude: bridge.Latitude, Longitude: bridge.Longitude, SourceEffectiveDate: bridge.DatasetYear));
            if (double.TryParse(condition, NumberStyles.Float, CultureInfo.InvariantCulture, out var rating) && rating <= 4)
            {
                flags.Add(new($"bridge-condition-{index + 1}", AttentionLevel.Review, "Review nearby bridge inventory condition",
                    $"The loaded FHWA record for {name} contains a component condition rating of {condition}. Confirm the current record and applicable restrictions.", $"bridge_{index + 1}"));
            }
        }
        var raw = string.Join('\n', nearby.Select(item => item.Bridge.RawFieldsJson));
        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"{nearby.Length} bridge record{(nearby.Length == 1 ? string.Empty : "s")} found in the loaded {year} FHWA dataset.",
            observations,
            [ProviderSupport.EvidenceFor("fhwa-nbi", "FHWA National Bridge Inventory", source, raw, $"Locally indexed FHWA annual dataset {year}", year,
                "Inventory and condition fields are screening information, may lag inspections, and do not establish load capacity, clearance, or route suitability.")],
            flags, ["Verify current bridge data and route restrictions with the owner agency."], false, 0,
            DataFreshness: CivilSite.Core.DataFreshness.Imported);
    }

    private static string? FirstReported(params string?[] values) => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value) && value != "N");
}
