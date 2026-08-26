using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure.Identity;
using Azure.Storage.Blobs;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;

var arguments = args.Select((value, index) => (value, index))
    .Where(item => item.value.StartsWith("--", StringComparison.Ordinal) && item.index + 1 < args.Length)
    .ToDictionary(item => item.value[2..], item => args[item.index + 1], StringComparer.OrdinalIgnoreCase);

var hasFile = arguments.TryGetValue("file", out var inputPath) && File.Exists(inputPath);
Uri? parsedBlobUri = null;
var hasBlob = arguments.TryGetValue("blob-uri", out var blobUri)
    && Uri.TryCreate(blobUri, UriKind.Absolute, out parsedBlobUri)
    && parsedBlobUri.Scheme == Uri.UriSchemeHttps;
Uri? parsedSourceZipUri = null;
var hasSourceZip = arguments.TryGetValue("source-zip-url", out var sourceZipUrl)
    && Uri.TryCreate(sourceZipUrl, UriKind.Absolute, out parsedSourceZipUri)
    && IsApprovedFhwaSource(parsedSourceZipUri);
Uri? parsedStagingBlobUri = null;
var hasStagingBlob = arguments.TryGetValue("stage-blob-uri", out var stagingBlobUri)
    && Uri.TryCreate(stagingBlobUri, UriKind.Absolute, out parsedStagingBlobUri)
    && IsAzureBlobUri(parsedStagingBlobUri);
if ((hasFile ? 1 : 0) + (hasBlob ? 1 : 0) + (hasSourceZip ? 1 : 0) != 1
    || (hasSourceZip && !hasStagingBlob)
    || !arguments.TryGetValue("year", out var datasetYear)
    || datasetYear.Length != 4 || !datasetYear.All(char.IsAsciiDigit))
{
    Console.Error.WriteLine("Usage: NBI ingest (--file <FHWA.csv> | --blob-uri <private-blob-https-url> | --source-zip-url <official-fhwa-zip> --stage-blob-uri <private-blob-https-url>) --year <YYYY> [--database <path>] [--connection <postgres>] [--delimiter <,|tab>]");
    return 2;
}
var approveSchema = args.Contains("--approve-schema", StringComparer.OrdinalIgnoreCase);

string? temporaryDirectory = null;
Uri? evidenceBlobUri = hasBlob ? parsedBlobUri : null;
var sourceEndpoint = hasBlob
    ? parsedBlobUri!.GetLeftPart(UriPartial.Path)
    : hasSourceZip
        ? parsedSourceZipUri!.GetLeftPart(UriPartial.Path)
        : "https://www.fhwa.dot.gov/bridge/nbi.cfm";
if (hasSourceZip)
{
    temporaryDirectory = Path.Combine(Path.GetTempPath(), $"civil-site-nbi-{Guid.NewGuid():N}");
    Directory.CreateDirectory(temporaryDirectory);
    var zipPath = Path.Combine(temporaryDirectory, "fhwa-nbi.zip");
    var extractedPath = Path.Combine(temporaryDirectory, "fhwa-nbi-delimited.txt");

    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
    using var response = await http.GetAsync(parsedSourceZipUri, HttpCompletionOption.ResponseHeadersRead);
    response.EnsureSuccessStatusCode();
    if (response.RequestMessage?.RequestUri is not { } finalUri || !IsApprovedFhwaSource(finalUri))
        throw new InvalidOperationException("The FHWA download redirected outside the approved official host and path.");
    await using (var download = await response.Content.ReadAsStreamAsync())
    await using (var destination = File.Create(zipPath))
        await download.CopyToAsync(destination);

    await using (var zipInput = File.OpenRead(zipPath))
    {
        var zipChecksum = Convert.ToHexString(await SHA256.HashDataAsync(zipInput)).ToLowerInvariant();
        Console.WriteLine($"Downloaded official FHWA archive SHA-256 {zipChecksum}.");
    }

    using (var archive = ZipFile.OpenRead(zipPath))
    {
        var dataEntries = archive.Entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Name)
                && (entry.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                    || entry.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (dataEntries.Length != 1)
            throw new InvalidDataException("The official FHWA archive must contain exactly one delimited text data file.");
        dataEntries[0].ExtractToFile(extractedPath);
    }

    var stagingClient = new BlobClient(parsedStagingBlobUri!, new DefaultAzureCredential());
    await stagingClient.UploadAsync(extractedPath, overwrite: true);
    evidenceBlobUri = parsedStagingBlobUri;
    inputPath = extractedPath;
    Console.WriteLine($"Staged the approved FHWA data file in private Blob Storage at {parsedStagingBlobUri!.GetLeftPart(UriPartial.Path)}.");
}

var options = new DbContextOptionsBuilder<CivilSiteDbContext>();
var connection = arguments.GetValueOrDefault("connection") ?? Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
if (!string.IsNullOrWhiteSpace(connection))
{
    options.UseNpgsql(connection, npgsql => npgsql.UseNetTopologySuite());
}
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

await using var input = hasFile
    ? File.OpenRead(inputPath!)
    : hasSourceZip
        ? File.OpenRead(inputPath!)
        : await new BlobClient(parsedBlobUri!, new DefaultAzureCredential()).OpenReadAsync(cancellationToken: default);
using var sourceHash = SHA256.Create();
using var hashingInput = new CryptoStream(input, sourceHash, CryptoStreamMode.Read);
using var parser = new TextFieldParser(hashingInput)
{
    TextFieldType = FieldType.Delimited,
    HasFieldsEnclosedInQuotes = true,
    TrimWhiteSpace = true
};
parser.SetDelimiters(arguments.GetValueOrDefault("delimiter")?.Equals("tab", StringComparison.OrdinalIgnoreCase) == true ? "\t" : arguments.GetValueOrDefault("delimiter", ","));
var headers = parser.ReadFields() ?? throw new InvalidOperationException("The input file has no header row.");
var normalizedHeaders = headers.Select(value => value.Trim()).Where(value => value.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
var requiredAliases = new[]
{
    new[] { "BID01", "STRUCTURE_NUMBER_008", "STRUCTURE_NUMBER", "STRUCTURE_NUMBER_008_1" },
    new[] { "BF05", "LAT_016", "LATITUDE" },
    new[] { "BF06", "LONG_017", "LONGITUDE" },
    new[] { "BL01", "STATE_CODE_001", "STATE" },
    new[] { "SUBMITTED_BY" },
    new[] { "FED_AGENCY" }
};
if (requiredAliases.Any(group => !group.Any(normalizedHeaders.Contains)))
    throw new InvalidOperationException("The FHWA schema is missing a required bridge identifier, coordinate, or state-code field.");
var schemaChecksum = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
    string.Join('|', normalizedHeaders.Order(StringComparer.OrdinalIgnoreCase))))).ToLowerInvariant();
var contract = await database.SourceContractChecks.FindAsync("fhwa_nbi_annual");
if (contract is null)
{
    contract = new SourceContractCheckEntity
    {
        SourceKey = "fhwa_nbi_annual", Endpoint = sourceEndpoint,
        DatasetVersion = datasetYear, SchemaChecksum = schemaChecksum,
        Status = approveSchema ? "approved" : "pending_approval",
        Message = approveSchema ? "The FHWA NBI/SNBI schema was explicitly approved." : "The first FHWA NBI/SNBI schema requires manual approval.",
        CheckedAt = DateTimeOffset.UtcNow
    };
    database.SourceContractChecks.Add(contract);
    await database.SaveChangesAsync();
    if (!approveSchema) throw new InvalidOperationException($"FHWA schema {schemaChecksum} requires review. Rerun with --approve-schema after approval.");
}
else if (!string.Equals(contract.SchemaChecksum, schemaChecksum, StringComparison.Ordinal))
{
    contract.DatasetVersion = datasetYear;
    contract.Status = "schema_changed";
    contract.Message = $"Observed schema {schemaChecksum}; approved schema {contract.SchemaChecksum}. Manual review is required.";
    contract.CheckedAt = DateTimeOffset.UtcNow;
    await database.SaveChangesAsync();
    if (!approveSchema) throw new InvalidOperationException($"FHWA schema changed from {contract.SchemaChecksum} to {schemaChecksum}. Manual review is required.");
    contract.SchemaChecksum = schemaChecksum;
    contract.Status = "approved";
    contract.Message = "The changed FHWA NBI/SNBI schema was explicitly approved.";
    await database.SaveChangesAsync();
}
else if (!string.Equals(contract.Status, "approved", StringComparison.OrdinalIgnoreCase))
{
    if (!approveSchema) throw new InvalidOperationException($"FHWA schema {schemaChecksum} is pending manual approval. Rerun with --approve-schema after review.");
    contract.Status = "approved";
    contract.Message = "The FHWA NBI/SNBI schema was explicitly approved.";
    contract.CheckedAt = DateTimeOffset.UtcNow;
    await database.SaveChangesAsync();
}
var imported = 0;
var skipped = 0;
var seenBridgeIds = new HashSet<string>(StringComparer.Ordinal);
await using var transaction = await database.Database.BeginTransactionAsync();
await database.NbiBridges.Where(bridge => bridge.DatasetYear == datasetYear).ExecuteDeleteAsync();

while (!parser.EndOfData)
{
    var fields = parser.ReadFields();
    if (fields is null)
    {
        continue;
    }
    var row = headers.Select((header, index) => new { header, value = index < fields.Length ? fields[index] : string.Empty })
        .ToDictionary(item => item.header.Trim(), item => item.value.Trim(), StringComparer.OrdinalIgnoreCase);
    var structureNumber = Value(row, "BID01", "STRUCTURE_NUMBER_008", "STRUCTURE_NUMBER", "STRUCTURE_NUMBER_008_1");
    var latitude = Coordinate(Value(row, "BF05", "LAT_016", "LATITUDE"), false);
    var longitude = Coordinate(Value(row, "BF06", "LONG_017", "LONGITUDE"), true);
    var ownerState = Value(row, "BL01", "STATE_CODE_001", "STATE");
    var submittedBy = Value(row, "SUBMITTED_BY");
    var federalAgency = Value(row, "FED_AGENCY");
    if (string.IsNullOrWhiteSpace(structureNumber) || string.IsNullOrWhiteSpace(ownerState)
        || string.IsNullOrWhiteSpace(submittedBy) || string.IsNullOrWhiteSpace(federalAgency)
        || !latitude.HasValue || !longitude.HasValue)
    {
        skipped++;
        continue;
    }

    var bridgeId = $"{datasetYear}:{ownerState}:{structureNumber}:{submittedBy}:{federalAgency}";
    if (!seenBridgeIds.Add(bridgeId))
        throw new InvalidDataException($"The FHWA source contains duplicate composite bridge key {bridgeId}.");

    database.NbiBridges.Add(new NbiBridgeEntity
    {
        Id = bridgeId,
        DatasetYear = datasetYear,
        StructureNumber = structureNumber,
        FacilityCarried = Value(row, "BF03", "FACILITY_CARRIED_007", "FACILITY_CARRIED"),
        FeatureIntersected = Value(row, "BF02", "FEATURES_DESC_006A", "FEATURES_INTERSECTED"),
        Latitude = latitude.Value,
        Longitude = longitude.Value,
        OwnerState = ownerState,
        DeckCondition = Value(row, "BC01", "DECK_COND_058", "DECK_CONDITION_RATING"),
        SuperstructureCondition = Value(row, "BC02", "SUPERSTRUCTURE_COND_059", "SUPERSTRUCTURE_CONDITION_RATING"),
        SubstructureCondition = Value(row, "BC03", "SUBSTRUCTURE_COND_060", "SUBSTRUCTURE_CONDITION_RATING"),
        CulvertCondition = Value(row, "BC04", "CULVERT_COND_062", "CULVERT_CONDITION_RATING"),
        RawFieldsJson = JsonSerializer.Serialize(row)
    });
    imported++;
    if (imported % 1000 == 0)
    {
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();
        Console.WriteLine($"Imported {imported:N0} bridges...");
    }
}

await database.SaveChangesAsync();
_ = hashingInput.ReadByte();
var checksum = Convert.ToHexString(sourceHash.Hash ?? throw new InvalidOperationException("The FHWA source checksum could not be finalized.")).ToLowerInvariant();
var sourceVersion = await database.SourceDatasetVersions.FindAsync("fhwa-nbi", "national-bridge-inventory");
if (sourceVersion is null)
{
    sourceVersion = new SourceDatasetVersionEntity
    {
        Provider = "fhwa-nbi", Dataset = "national-bridge-inventory", Version = datasetYear,
        EffectiveDate = datasetYear, ResponseSha256 = checksum,
        BlobUri = evidenceBlobUri?.GetLeftPart(UriPartial.Path),
        ImportedAt = DateTimeOffset.UtcNow
    };
    database.SourceDatasetVersions.Add(sourceVersion);
}
else
{
    sourceVersion.Version = datasetYear;
    sourceVersion.EffectiveDate = datasetYear;
    sourceVersion.ResponseSha256 = checksum;
    sourceVersion.BlobUri = evidenceBlobUri?.GetLeftPart(UriPartial.Path);
    sourceVersion.ImportedAt = DateTimeOffset.UtcNow;
}
await database.SaveChangesAsync();
contract.DatasetVersion = datasetYear;
contract.Status = "approved";
contract.Message = $"Approved FHWA NBI/SNBI schema imported {imported:N0} bridge records.";
contract.CheckedAt = DateTimeOffset.UtcNow;
await database.SaveChangesAsync();
await transaction.CommitAsync();
Console.WriteLine($"FHWA {datasetYear} ingestion complete: {imported:N0} imported, {skipped:N0} skipped, SHA-256 {checksum}.");
if (temporaryDirectory is not null)
    Directory.Delete(temporaryDirectory, recursive: true);
return 0;

static bool IsApprovedFhwaSource(Uri uri) => uri.Scheme == Uri.UriSchemeHttps
    && uri.Host.Equals("www.fhwa.dot.gov", StringComparison.OrdinalIgnoreCase)
    && uri.AbsolutePath.StartsWith("/bridge/nbi/", StringComparison.OrdinalIgnoreCase);

static bool IsAzureBlobUri(Uri uri) => uri.Scheme == Uri.UriSchemeHttps
    && uri.Host.EndsWith(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase)
    && string.IsNullOrEmpty(uri.Query);

static string? Value(IReadOnlyDictionary<string, string> row, params string[] aliases)
{
    foreach (var alias in aliases)
    {
        if (row.TryGetValue(alias, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }
    }
    return null;
}

static double? Coordinate(string? text, bool longitude)
{
    if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
    {
        return null;
    }
    var limit = longitude ? 180d : 90d;
    if (Math.Abs(value) <= limit)
    {
        return longitude && value > 0 ? -value : value;
    }

    var absolute = Math.Abs(value);
    var degreeFactor = longitude ? 10_000_000d : 1_000_000d;
    var degrees = Math.Floor(absolute / degreeFactor);
    var remainder = absolute - degrees * degreeFactor;
    var minutes = Math.Floor(remainder / 10_000d);
    var seconds = (remainder - minutes * 10_000d) / 100d;
    var decimalDegrees = degrees + minutes / 60d + seconds / 3600d;
    return longitude ? -decimalDegrees : decimalDegrees * Math.Sign(value);
}
