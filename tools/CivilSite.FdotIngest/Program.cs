using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

const string sourceKey = "fdot_rci_weekly";
const string metadataUrl = "https://gis.fdot.gov/arcgis/rest/services/RCI_Layers/FeatureServer/29";
const string queryUrl = metadataUrl + "/query";
string[] approvedFields =
[
    "OBJECTID", "ROADWAY", "STROADNO", "NHS", "SISFACTP", "FUNCLASS", "NOLANES_R", "NOLANES_L",
    "SECTADT", "MAXSPEED_R", "MAXSPEED_L", "URBSIZE", "MPOAREA", "DISTRICT", "COUNTYDOT", "COUNTY",
    "MNG_DIST", "BEGIN_POST", "END_POST", "TYPEROAD", "RDACCESS", "STATEXPT"
];

var arguments = args.Select((value, index) => (value, index))
    .Where(item => item.value.StartsWith("--", StringComparison.Ordinal) && item.index + 1 < args.Length)
    .ToDictionary(item => item.value[2..], item => args[item.index + 1], StringComparer.OrdinalIgnoreCase);
var approveSchema = args.Contains("--approve-schema", StringComparer.OrdinalIgnoreCase);
var version = arguments.GetValueOrDefault("version", DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
var options = new DbContextOptionsBuilder<CivilSiteDbContext>();
var configuredConnection = arguments.GetValueOrDefault("connection") ?? Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
if (!string.IsNullOrWhiteSpace(configuredConnection)) options.UseNpgsql(configuredConnection, npgsql => npgsql.UseNetTopologySuite());
else
{
    var path = Path.GetFullPath(arguments.GetValueOrDefault("database", "civil-site.db"));
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    options.UseSqlite($"Data Source={path}");
}

await using var database = new CivilSiteDbContext(options.Options);
if (database.Database.IsNpgsql())
{
    if (!await database.Database.CanConnectAsync()) throw new InvalidOperationException("The migrated PostgreSQL database is unavailable.");
}
else await DatabaseBootstrapper.InitializeAsync(database);
await database.ImportedSpatialFeatures.Where(item => item.SourceKey == sourceKey && item.DatasetVersion == version && !item.IsActive).ExecuteDeleteAsync();

using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
client.DefaultRequestHeaders.UserAgent.ParseAdd("CivilSiteIntelligence-FDOT-Ingest/1.0");
var metadata = await client.GetStringAsync(metadataUrl + "?f=json");
using var metadataDocument = JsonDocument.Parse(metadata);
var actualFields = metadataDocument.RootElement.GetProperty("fields").EnumerateArray()
    .Select(field => field.GetProperty("name").GetString() ?? string.Empty).ToHashSet(StringComparer.OrdinalIgnoreCase);
var schemaMaterial = metadataDocument.RootElement.GetProperty("fields").EnumerateArray()
    .Select(field => $"{field.GetProperty("name").GetString()}:{field.GetProperty("type").GetString()}")
    .Order(StringComparer.OrdinalIgnoreCase);
var schemaChecksum = Sha256(string.Join('|', schemaMaterial));
var missing = approvedFields.Where(field => !actualFields.Contains(field)).ToArray();
var existingContract = await database.SourceContractChecks.FindAsync(sourceKey);
var requiresApproval = existingContract is null
    || !string.Equals(existingContract.SchemaChecksum, schemaChecksum, StringComparison.Ordinal)
    || !string.Equals(existingContract.Status, "approved", StringComparison.OrdinalIgnoreCase);
if (missing.Length > 0 || requiresApproval)
{
    if (existingContract is null)
    {
        existingContract = new SourceContractCheckEntity
        {
            SourceKey = sourceKey, Endpoint = metadataUrl, DatasetVersion = version, SchemaChecksum = schemaChecksum,
            Status = "pending_approval", Message = "The first FDOT schema observation requires manual approval.", CheckedAt = DateTimeOffset.UtcNow
        };
        database.SourceContractChecks.Add(existingContract);
    }
    else
    {
        existingContract.Endpoint = metadataUrl; existingContract.DatasetVersion = version; existingContract.CheckedAt = DateTimeOffset.UtcNow;
        existingContract.Status = missing.Length > 0 || !string.Equals(existingContract.SchemaChecksum, schemaChecksum, StringComparison.Ordinal)
            ? "schema_changed" : "pending_approval";
        existingContract.Message = $"Observed schema {schemaChecksum}; approved schema {existingContract.SchemaChecksum}. Manual review is required.";
    }
    await database.SaveChangesAsync();
    if (missing.Length > 0)
        throw new InvalidOperationException($"FDOT schema contract changed. Missing fields: {string.Join(", ", missing)}");
    if (!approveSchema)
        throw new InvalidOperationException($"FDOT schema {schemaChecksum} is not approved. Review it, then rerun with --approve-schema.");
    existingContract.SchemaChecksum = schemaChecksum;
    existingContract.Status = "approved";
    existingContract.Message = "FDOT schema was explicitly approved for import.";
    existingContract.CheckedAt = DateTimeOffset.UtcNow;
    await database.SaveChangesAsync();
}

var importedAt = DateTimeOffset.UtcNow;
var offset = 0;
var imported = 0;
const int pageSize = 1000;
while (true)
{
    var parameters = new Dictionary<string, string>
    {
        ["where"] = "1=1", ["outFields"] = string.Join(',', approvedFields), ["returnGeometry"] = "true",
        ["outSR"] = "4326", ["orderByFields"] = "OBJECTID", ["resultOffset"] = offset.ToString(CultureInfo.InvariantCulture),
        ["resultRecordCount"] = pageSize.ToString(CultureInfo.InvariantCulture), ["f"] = "json"
    };
    var url = queryUrl + "?" + string.Join('&', parameters.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
    var content = await client.GetStringAsync(url);
    using var document = JsonDocument.Parse(content);
    if (document.RootElement.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.ToString());
    var features = document.RootElement.TryGetProperty("features", out var collection) ? collection.EnumerateArray().ToArray() : [];
    foreach (var feature in features)
    {
        var attributes = feature.GetProperty("attributes");
        var recordId = attributes.GetProperty("OBJECTID").ToString();
        var geometry = feature.TryGetProperty("geometry", out var geometryValue) ? geometryValue.GetRawText() : "null";
        var spatialGeometry = SpatialGeometry(geometryValue);
        var point = spatialGeometry?.Centroid;
        var approved = approvedFields.ToDictionary(field => field,
            field => attributes.TryGetProperty(field, out var value) ? JsonSerializer.Deserialize<object?>(value.GetRawText()) : null,
            StringComparer.OrdinalIgnoreCase);
        database.ImportedSpatialFeatures.Add(new ImportedSpatialFeatureEntity
        {
            Id = $"{sourceKey}:{version}:{recordId}", SourceKey = sourceKey, DatasetVersion = version,
            SourceRecordId = recordId, GeometryJson = geometry, Latitude = point?.Y, Longitude = point?.X,
            SpatialGeometry = spatialGeometry,
            ApprovedFieldsJson = JsonSerializer.Serialize(approved), SchemaChecksum = schemaChecksum,
            ImportedAt = importedAt, IsActive = false
        });
        imported++;
    }
    await database.SaveChangesAsync();
    database.ChangeTracker.Clear();
    if (features.Length < pageSize) break;
    offset += features.Length;
    Console.WriteLine($"Staged {imported:N0} FDOT roadway records...");
}

await using (var transaction = await database.Database.BeginTransactionAsync())
{
    await database.ImportedSpatialFeatures.Where(item => item.SourceKey == sourceKey && item.IsActive)
        .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsActive, false));
    await database.ImportedSpatialFeatures.Where(item => item.SourceKey == sourceKey && item.DatasetVersion == version)
        .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsActive, true));
    var sourceVersion = await database.SourceDatasetVersions.FindAsync(sourceKey, "rci-top-30");
    if (sourceVersion is null)
    {
        sourceVersion = new SourceDatasetVersionEntity
        {
            Provider = sourceKey, Dataset = "rci-top-30", Version = version,
            ResponseSha256 = Sha256(metadata), ImportedAt = importedAt
        };
        database.SourceDatasetVersions.Add(sourceVersion);
    }
    else
    {
        sourceVersion.Version = version; sourceVersion.ResponseSha256 = Sha256(metadata); sourceVersion.ImportedAt = importedAt;
    }
    var contractCheck = await database.SourceContractChecks.FindAsync(sourceKey)
        ?? throw new InvalidOperationException("The FDOT schema must be explicitly approved before activation.");
    contractCheck.Endpoint = metadataUrl; contractCheck.DatasetVersion = version; contractCheck.SchemaChecksum = schemaChecksum;
    contractCheck.Status = "approved"; contractCheck.Message = $"FDOT RCI Top 30 source-contract v1 imported {imported:N0} records."; contractCheck.CheckedAt = importedAt;
    await database.SaveChangesAsync();
    await transaction.CommitAsync();
}

Console.WriteLine($"FDOT weekly RCI import complete: {imported:N0} records, version {version}, schema {schemaChecksum}.");
return 0;

static Geometry? SpatialGeometry(JsonElement geometry)
{
    if (geometry.ValueKind != JsonValueKind.Object || !geometry.TryGetProperty("paths", out var paths)) return null;
    var factory = new GeometryFactory(new PrecisionModel(), 4326);
    var lines = paths.EnumerateArray().Select(path => path.EnumerateArray()
            .Where(point => point.ValueKind == JsonValueKind.Array && point.GetArrayLength() >= 2)
            .Select(point => new Coordinate(point[0].GetDouble(), point[1].GetDouble())).ToArray())
        .Where(coordinates => coordinates.Length >= 2)
        .Select(factory.CreateLineString).ToArray();
    return lines.Length switch { 0 => null, 1 => lines[0], _ => factory.CreateMultiLineString(lines) };
}

static string Sha256(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
