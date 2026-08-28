using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class NwiWetlandsProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    public string ModuleKey => "wetlands";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var box = GeoMath.BoundingBox(site);
        var common = new Dictionary<string, string>
        {
            ["geometry"] = $"{box.West.ToString("F7", CultureInfo.InvariantCulture)},{box.South.ToString("F7", CultureInfo.InvariantCulture)},{box.East.ToString("F7", CultureInfo.InvariantCulture)},{box.North.ToString("F7", CultureInfo.InvariantCulture)}",
            ["geometryType"] = "esriGeometryEnvelope",
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["f"] = "json"
        };
        var featureParameters = new Dictionary<string, string>(common)
        {
            ["outFields"] = "Wetlands.ATTRIBUTE,Wetlands.WETLAND_TYPE,Wetlands.ACRES,Wetlands.GLOBALID",
            ["returnGeometry"] = "true",
            ["outSR"] = "4326",
            ["maxAllowableOffset"] = "0.0001",
            ["geometryPrecision"] = "6",
            ["resultRecordCount"] = "100"
        };
        var countParameters = new Dictionary<string, string>(common) { ["returnCountOnly"] = "true" };
        var featureUrl = $"{options.NwiWetlandsQueryUrl}?{ProviderSupport.Query(featureParameters)}";
        var countUrl = $"{options.NwiWetlandsQueryUrl}?{ProviderSupport.Query(countParameters)}";
        var featureTask = ProviderSupport.GetAsync(client, featureUrl, cancellationToken);
        var countTask = ProviderSupport.GetAsync(client, countUrl, cancellationToken);
        await Task.WhenAll(featureTask, countTask);
        var featureResponse = await featureTask;
        var countResponse = await countTask;
        var totalCount = Count(countResponse.Content);

        using var featureDocument = ParseResponse(featureResponse.Content, "NWI feature");
        var features = featureDocument.RootElement.TryGetProperty("features", out var featureCollection)
            ? featureCollection.EnumerateArray().Take(100).ToArray()
            : [];
        // The count and feature queries are separate live requests. If the source changes
        // between them, never report fewer features than this snapshot actually stores.
        var reportedCount = Math.Max(totalCount, features.Length);
        var coverageResponse = await QueryPointCountAsync(options.NwiStatusQueryUrl, site, cancellationToken);
        var pointWetlandResponse = await QueryPointCountAsync(options.NwiWetlandsQueryUrl, site, cancellationToken);
        if (features.Length == 0)
        {
            var status = coverageResponse.Count > 0 ? ModuleStatus.NoData : ModuleStatus.OutsideCoverage;
            var summary = status == ModuleStatus.NoData
                ? "No NWI wetland or deepwater feature intersects the screening radius."
                : "The selected point is outside a returned NWI mapping-status footprint.";
            return new ModuleResult(ModuleKey, status, summary, [],
                [ProviderSupport.EvidenceFor("usfws-nwi", "USFWS National Wetlands Inventory", featureUrl,
                    featureResponse.Content + "\n" + coverageResponse.Content,
                    "NWI feature and mapping-status queries", disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
                [], ["No mapped feature does not establish absence of wetlands or regulated waters."], true,
                featureResponse.ElapsedMs + countResponse.ElapsedMs + coverageResponse.ElapsedMs + pointWetlandResponse.ElapsedMs,
                site.RadiusMiles);
        }

        var observations = new List<Observation>
        {
            new("mapped_feature_count", "Mapped NWI features intersecting radius", reportedCount.ToString(CultureInfo.InvariantCulture), ValueType: "number")
        };
        foreach (var (feature, index) in features.Select((value, index) => (value, index)))
        {
            if (!feature.TryGetProperty("attributes", out var attributes)) continue;
            var code = ProviderSupport.String(attributes, "ATTRIBUTE")
                ?? ProviderSupport.String(attributes, "Wetlands.ATTRIBUTE")
                ?? "Not reported";
            var type = ProviderSupport.String(attributes, "WETLAND_TYPE")
                ?? ProviderSupport.String(attributes, "Wetlands.WETLAND_TYPE")
                ?? "Mapped wetland/deepwater feature";
            var acres = Number(attributes, "ACRES") ?? Number(attributes, "Wetlands.ACRES");
            var geometry = feature.TryGetProperty("geometry", out var arcGeometry)
                && arcGeometry.TryGetProperty("rings", out var rings)
                ? JsonSerializer.SerializeToElement(new { type = "Polygon", coordinates = rings.Clone() })
                : (JsonElement?)null;
            observations.Add(new Observation($"wetland_{index + 1}", $"Mapped NWI feature {index + 1}",
                acres.HasValue ? $"{type} · {acres.Value:F2} acres" : type,
                ValueType: "feature", PrecisionNote: $"NWI classification code {code}.", Geometry: geometry,
                SourceRecordId: ProviderSupport.String(attributes, "GLOBALID") ?? ProviderSupport.String(attributes, "Wetlands.GLOBALID")));
        }

        var flags = pointWetlandResponse.Count > 0
            ? new[] { new AttentionFlag("nwi-point-intersection", AttentionLevel.Review, "Mapped NWI feature at the site point",
                "The selected point intersects a mapped NWI wetland/deepwater feature. Verify field conditions and jurisdiction with the appropriate agencies.", "mapped_feature_count") }
            : [];
        var warnings = new List<string>
        {
            "NWI mapped boundaries use a biological wetland definition and do not establish federal, state, Tribal, or local jurisdiction."
        };
        if (totalCount > features.Length) warnings.Add($"The map/evidence includes the first {features.Length} of {totalCount} returned features.");
        if (totalCount < features.Length) warnings.Add($"The live count response reported {totalCount}, while the feature response returned {features.Length}; this snapshot records all {features.Length} returned features.");
        var raw = new StringBuilder(featureResponse.Content).AppendLine().Append(countResponse.Content).AppendLine()
            .Append(coverageResponse.Content).AppendLine().Append(pointWetlandResponse.Content).ToString();
        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"NWI maps {reportedCount} wetland/deepwater feature{(reportedCount == 1 ? string.Empty : "s")} intersecting the screening radius.",
            observations,
            [ProviderSupport.EvidenceFor("usfws-nwi", "USFWS National Wetlands Inventory", featureUrl, raw,
                "NWI features intersecting the selected screening-radius envelope", disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
            flags, warnings, true,
            featureResponse.ElapsedMs + countResponse.ElapsedMs + coverageResponse.ElapsedMs + pointWetlandResponse.ElapsedMs,
            site.RadiusMiles);
    }

    private async Task<(int Count, string Content, long ElapsedMs)> QueryPointCountAsync(string baseUrl, SiteSnapshot site, CancellationToken cancellationToken)
    {
        var parameters = new Dictionary<string, string>
        {
            ["geometry"] = $"{site.Longitude.ToString("F7", CultureInfo.InvariantCulture)},{site.Latitude.ToString("F7", CultureInfo.InvariantCulture)}",
            ["geometryType"] = "esriGeometryPoint",
            ["inSR"] = "4326",
            ["spatialRel"] = "esriSpatialRelIntersects",
            ["returnCountOnly"] = "true",
            ["f"] = "json"
        };
        var response = await ProviderSupport.GetAsync(client, $"{baseUrl}?{ProviderSupport.Query(parameters)}", cancellationToken);
        return (Count(response.Content), response.Content, response.ElapsedMs);
    }

    private static int Count(string content)
    {
        using var document = ParseResponse(content, "NWI count");
        return document.RootElement.TryGetProperty("count", out var value) && value.TryGetInt32(out var parsed) ? parsed : 0;
    }

    private static JsonDocument ParseResponse(string content, string responseName)
    {
        var document = JsonDocument.Parse(content);
        if (!document.RootElement.TryGetProperty("error", out var error))
        {
            return document;
        }

        var message = ProviderSupport.String(error, "message") ?? "ArcGIS returned an error document.";
        document.Dispose();
        throw new JsonException($"{responseName} query failed: {message}");
    }

    private static double? Number(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetDouble(out var parsed) ? parsed : null;
}
