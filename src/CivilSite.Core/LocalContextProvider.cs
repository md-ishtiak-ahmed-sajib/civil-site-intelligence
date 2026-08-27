using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Core;

public sealed class LocalContextProvider(
    HttpClient client,
    ProviderOptions options,
    Microsoft.EntityFrameworkCore.IDbContextFactory<CivilSiteDbContext>? contextFactory = null) : ISiteDataProvider
{
    private sealed record LocalSource(
        string Key,
        string Name,
        string Kind,
        string Endpoint,
        string? DatasetId = null,
        bool PointOnly = false,
        string? DatasetVersion = null,
        string? SourceRecordId = null,
        IReadOnlyList<string>? GeometryFields = null,
        IReadOnlyList<string>? AllowedOutputFields = null,
        string Attribution = "",
        string? ApprovedSchemaChecksum = null);
    private sealed record LocalQueryResult(SubsourceResult Status, IReadOnlyList<Observation> Observations, Evidence? Evidence, IReadOnlyList<string> Warnings, long Latency);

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

        var sources = UsSourceContractCatalog.ForGeography(options, geography)
            .Select(source => new LocalSource(source.Key, source.Name, source.Kind, source.Endpoint, source.DatasetId,
                source.PointOnly, source.DatasetVersion, source.SourceRecordId, source.GeometryFields,
                source.AllowedOutputFields, source.Attribution, source.ApprovedSchemaChecksum)).ToList();

        using var concurrency = new SemaphoreSlim(4, 4);
        var tasks = sources.Select(async source =>
        {
            await concurrency.WaitAsync(cancellationToken);
            try
            {
                try
                {
                    return source.Kind switch
                    {
                        "socrata" => await QuerySocrataAsync(source, site, cancellationToken),
                        "imported" => await QueryImportedAsync(source, site, cancellationToken),
                        _ => await QueryArcGisAsync(source, site, cancellationToken)
                    };
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    return Failed(source, exception);
                }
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
            var status = sources.Count == 0 ? ModuleStatus.OutsideCoverage
                : results.Any(result => result.Status.Status is ModuleStatus.TemporarilyUnavailable or ModuleStatus.Failed)
                    ? ModuleStatus.TemporarilyUnavailable
                    : ModuleStatus.NoData;
            var summary = status switch
            {
                ModuleStatus.OutsideCoverage => "No factual local pilot pack is configured for this jurisdiction.",
                ModuleStatus.TemporarilyUnavailable => "Configured local sources require retry or source-contract review.",
                _ => "Configured local sources responded but returned no matching records."
            };
            return new ModuleResult(ModuleKey, status,
                summary, observations, evidence, [], warnings, true,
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
                try
                {
                    return await QueryDataGovAsync(geography, site, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    return Failed(new LocalSource("data_gov_discovery", "Data.gov official dataset discovery", "catalog", options.DataGovApiUrl), exception);
                }
            }
            finally
            {
                concurrency.Release();
            }
        }
    }

    private async Task<LocalQueryResult> QueryImportedAsync(LocalSource source, SiteSnapshot site, CancellationToken cancellationToken)
    {
        if (contextFactory is null)
            return Failed(source, new InvalidOperationException("The imported-source database is unavailable."));
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var latitudeDelta = site.RadiusMiles / 69.0;
        var longitudeDelta = site.RadiusMiles / Math.Max(1, 69.172 * Math.Cos(site.Latitude * Math.PI / 180));
        List<ImportedSpatialFeatureEntity> candidates;
        if (database.Database.IsNpgsql())
        {
            var center = new NetTopologySuite.Geometries.Point(site.Longitude, site.Latitude) { SRID = 4326 };
            var radiusMeters = site.RadiusMiles * 1609.344;
            candidates = await database.ImportedSpatialFeatures.AsNoTracking()
                .Where(item => item.SourceKey == source.Key && item.IsActive && item.SpatialGeometry != null
                    && item.SpatialGeometry.Distance(center) <= radiusMeters)
                .Take(1000).ToListAsync(cancellationToken);
        }
        else
        {
            candidates = await database.ImportedSpatialFeatures.AsNoTracking()
                .Where(item => item.SourceKey == source.Key && item.IsActive
                    && item.Latitude >= site.Latitude - latitudeDelta && item.Latitude <= site.Latitude + latitudeDelta
                    && item.Longitude >= site.Longitude - longitudeDelta && item.Longitude <= site.Longitude + longitudeDelta)
                .Take(1000).ToListAsync(cancellationToken);
        }
        var matches = candidates.Select(item => new
            {
                Item = item,
                Distance = item.Latitude.HasValue && item.Longitude.HasValue
                    ? GeoMath.DistanceMeters(site.Latitude, site.Longitude, item.Latitude.Value, item.Longitude.Value) / 1609.344
                    : double.MaxValue
            })
            .Where(item => item.Distance <= site.RadiusMiles)
            .OrderBy(item => item.Distance).ToArray();
        var selected = matches.Take(100).ToArray();
        var observations = selected.Select((match, index) =>
        {
            var attributes = JsonSerializer.Deserialize<JsonElement>(match.Item.ApprovedFieldsJson);
            var geometry = JsonSerializer.Deserialize<JsonElement>(match.Item.GeometryJson);
            return new Observation($"{source.Key}_{index + 1}", source.Name, DisplayValue(attributes), ValueType: "feature",
                Latitude: match.Item.Latitude, Longitude: match.Item.Longitude, Geometry: geometry.ValueKind == JsonValueKind.Null ? null : geometry,
                DistanceMiles: match.Distance, SourceEffectiveDate: match.Item.DatasetVersion, SourceRecordId: match.Item.SourceRecordId);
        }).ToArray();
        var version = selected.FirstOrDefault()?.Item.DatasetVersion
            ?? await database.SourceDatasetVersions.Where(item => item.Provider == source.Key).Select(item => item.Version).FirstOrDefaultAsync(cancellationToken);
        var checksum = selected.FirstOrDefault()?.Item.SchemaChecksum
            ?? await database.SourceContractChecks.Where(item => item.SourceKey == source.Key).Select(item => item.SchemaChecksum).FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(version))
            return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, ModuleStatus.TemporarilyUnavailable,
                "The approved weekly FDOT snapshot has not been imported yet.", source.Endpoint), [], null,
                ["Run the FDOT ingestion job before enabling the Florida production pack."], 0);
        var status = selected.Length == 0 ? ModuleStatus.NoData : ModuleStatus.Available;
        var summary = selected.Length == 0 ? "No imported FDOT roadway centerline was found in the selected radius."
            : $"{selected.Length} of {matches.Length} nearby imported FDOT roadway record{(matches.Length == 1 ? string.Empty : "s")} returned.";
        var evidenceMaterial = string.Join('|', selected.Select(item => item.Item.SourceRecordId));
        var evidence = ProviderSupport.EvidenceFor(source.Key, source.Name, source.Endpoint, evidenceMaterial,
            "Official weekly FDOT RCI snapshot queried from the application database", version, ModuleCatalog.Get(ModuleKey).Disclaimer) with
        {
            DatasetVersion = version,
            SchemaChecksum = checksum
        };
        return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, status, summary, source.Endpoint), observations,
            evidence, matches.Length > selected.Length ? [$"Result truncated to {selected.Length} of {matches.Length} matching records."] : [], 0);
    }

    private async Task<LocalQueryResult> QueryArcGisAsync(LocalSource source, SiteSnapshot site, CancellationToken cancellationToken)
    {
        try
        {
            var metadataUrl = source.Endpoint.EndsWith("/query", StringComparison.OrdinalIgnoreCase)
                ? source.Endpoint[..^6] + "?f=json"
                : source.Endpoint.TrimEnd('/') + "?f=json";
            var metadata = await ProviderSupport.GetAsync(client, metadataUrl, cancellationToken);
            using var metadataDocument = JsonDocument.Parse(metadata.Content);
            var fields = metadataDocument.RootElement.TryGetProperty("fields", out var fieldCollection)
                ? fieldCollection.EnumerateArray().ToArray()
                : [];
            var approvedFields = fields
                .Select(field => ProviderSupport.String(field, "name"))
                .Where(name => !string.IsNullOrWhiteSpace(name) && AllowedField(source, name!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (approvedFields.Length == 0)
                throw new JsonException("The ArcGIS schema contains no approved public fields from source-contract v1.");
            var schemaFields = fields.Select(field => $"{ProviderSupport.String(field, "name")}:{ProviderSupport.String(field, "type")}").ToArray();
            var schemaChecksum = SchemaChecksum(schemaFields);
            if (await SchemaChangedAsync(source, schemaChecksum, schemaFields, cancellationToken)) return SchemaChanged(source, schemaChecksum);
            var parameters = new Dictionary<string, string>
            {
                ["where"] = "1=1",
                ["geometry"] = $"{site.Longitude.ToString("F7", CultureInfo.InvariantCulture)},{site.Latitude.ToString("F7", CultureInfo.InvariantCulture)}",
                ["geometryType"] = "esriGeometryPoint", ["inSR"] = "4326",
                ["spatialRel"] = "esriSpatialRelIntersects", ["outFields"] = string.Join(',', approvedFields),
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
            if (countDocument.RootElement.TryGetProperty("error", out _)) throw new JsonException("ArcGIS count query returned an error document.");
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
            var raw = new StringBuilder(metadata.Content).AppendLine().Append(response.Content).AppendLine().Append(countResponse.Content).ToString();
            var evidence = ProviderSupport.EvidenceFor(source.Key, source.Name, source.Endpoint, raw,
                source.PointOnly ? "Official ArcGIS feature query at the selected point" : "Official ArcGIS feature query within the selected screening radius",
                source.DatasetVersion, ModuleCatalog.Get(ModuleKey).Disclaimer) with
            {
                DatasetVersion = source.DatasetVersion ?? source.SourceRecordId ?? "source-contract-v1",
                SchemaChecksum = schemaChecksum
            };
            return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, status, summary, source.Endpoint), observations,
                evidence,
                total > features.Length ? [$"Result truncated to {features.Length} of {total} matching records."] : [],
                metadata.ElapsedMs + response.ElapsedMs + countResponse.ElapsedMs);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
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
                var name = ProviderSupport.String(column, "fieldName") ?? string.Empty;
                return (type is "point" or "multipolygon" or "polygon" or "line" or "multiline")
                    && (source.GeometryFields?.Contains(name, StringComparer.OrdinalIgnoreCase) ?? false);
            });
            if (spatial.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("The pinned Socrata geometry field is absent or changed.");
            }
            var field = ProviderSupport.String(spatial, "fieldName") ?? throw new JsonException("Spatial field has no field name.");
            var approvedFields = columns.EnumerateArray()
                .Select(column => ProviderSupport.String(column, "fieldName"))
                .Where(name => !string.IsNullOrWhiteSpace(name) && (string.Equals(name, field, StringComparison.OrdinalIgnoreCase) || AllowedField(source, name!)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var schemaFields = columns.EnumerateArray().Select(column =>
                $"{ProviderSupport.String(column, "fieldName")}:{ProviderSupport.String(column, "dataTypeName")}").ToArray();
            var schemaChecksum = SchemaChecksum(schemaFields);
            if (await SchemaChangedAsync(source, schemaChecksum, schemaFields, cancellationToken)) return SchemaChanged(source, schemaChecksum);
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
            var select = Uri.EscapeDataString(string.Join(',', approvedFields));
            var dataUrl = $"{source.Endpoint}/resource/{source.DatasetId}.json?$select={select}&$limit=100&$where={Uri.EscapeDataString(predicate)}";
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
            var evidence = ProviderSupport.EvidenceFor(source.Key, source.Name, dataUrl, raw,
                source.PointOnly ? "Official Socrata spatial query at the selected point" : "Official Socrata spatial query within the selected screening radius",
                source.DatasetVersion, ModuleCatalog.Get(ModuleKey).Disclaimer) with
            {
                DatasetVersion = source.DatasetVersion ?? $"Socrata {source.DatasetId}",
                SchemaChecksum = schemaChecksum
            };
            return new LocalQueryResult(new SubsourceResult(source.Key, source.Name, status,
                records.Length == 0 ? $"No matching record {spatialScope}." : $"{records.Length} of {returnedTotal} matching record{(returnedTotal == 1 ? string.Empty : "s")} returned {spatialScope}.", dataUrl),
                observations,
                evidence,
                total > records.Length ? [$"Result truncated to {records.Length} of {total} matching records."] : [],
                metadata.ElapsedMs + data.ElapsedMs + countData.ElapsedMs);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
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
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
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

    private static bool AllowedField(LocalSource source, string name) =>
        !Sensitive(name) && (source.AllowedOutputFields?.Contains(name, StringComparer.OrdinalIgnoreCase) ?? false);

    private static string SchemaChecksum(IEnumerable<string> fields)
    {
        var contract = string.Join('|', fields.Order(StringComparer.OrdinalIgnoreCase));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contract))).ToLowerInvariant();
    }

    private async Task<bool> SchemaChangedAsync(LocalSource source, string observedChecksum, IReadOnlyList<string> observedFields, CancellationToken cancellationToken)
    {
        var pinnedMismatch = !string.IsNullOrWhiteSpace(source.ApprovedSchemaChecksum)
            && !string.Equals(source.ApprovedSchemaChecksum, observedChecksum, StringComparison.Ordinal);
        if (contextFactory is null) return pinnedMismatch;
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var contract = await database.SourceContractChecks.SingleOrDefaultAsync(item => item.SourceKey == source.Key, cancellationToken);
        var approved = contract is not null
            && string.Equals(contract.SchemaChecksum, observedChecksum, StringComparison.Ordinal)
            && string.Equals(contract.Status, "approved", StringComparison.OrdinalIgnoreCase)
            && !pinnedMismatch;
        if (approved) return false;

        if (contract is null)
        {
            contract = new SourceContractCheckEntity
            {
                SourceKey = source.Key,
                Endpoint = source.Endpoint,
                DatasetVersion = source.DatasetVersion,
                SchemaChecksum = observedChecksum,
                Status = "pending",
                Message = DescribeSchema(observedFields),
                CheckedAt = DateTimeOffset.UtcNow
            };
            database.SourceContractChecks.Add(contract);
        }
        else if (!string.Equals(contract.Status, "approved", StringComparison.OrdinalIgnoreCase)
            && (!string.Equals(contract.SchemaChecksum, observedChecksum, StringComparison.Ordinal) || pinnedMismatch))
        {
            contract.Endpoint = source.Endpoint;
            contract.DatasetVersion = source.DatasetVersion;
            contract.SchemaChecksum = observedChecksum;
            contract.Status = "pending";
            contract.Message = DescribeSchema(observedFields);
            contract.CheckedAt = DateTimeOffset.UtcNow;
        }
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static string DescribeSchema(IReadOnlyList<string> fields)
    {
        var description = $"Observed fields: {string.Join(", ", fields.Order(StringComparer.OrdinalIgnoreCase))}";
        return description.Length <= 1000 ? description : $"{description[..970]}… (field list truncated; checksum covers the complete schema)";
    }

    private static LocalQueryResult SchemaChanged(LocalSource source, string observedChecksum) => new(
        new SubsourceResult(source.Key, source.Name, ModuleStatus.TemporarilyUnavailable,
            "The source schema changed and requires manual approval before records can be shown.", source.Endpoint), [], null,
        [$"Observed schema checksum {observedChecksum}; the pinned source contract was not changed automatically."], 0);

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
