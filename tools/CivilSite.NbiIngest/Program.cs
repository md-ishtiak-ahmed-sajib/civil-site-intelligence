using System.Globalization;
using System.Text.Json;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;

var arguments = args.Select((value, index) => (value, index))
    .Where(item => item.value.StartsWith("--", StringComparison.Ordinal) && item.index + 1 < args.Length)
    .ToDictionary(item => item.value[2..], item => args[item.index + 1], StringComparer.OrdinalIgnoreCase);

if (!arguments.TryGetValue("file", out var inputPath) || !File.Exists(inputPath)
    || !arguments.TryGetValue("year", out var datasetYear))
{
    Console.Error.WriteLine("Usage: dotnet run --project tools/CivilSite.NbiIngest -- --file <FHWA.csv> --year <YYYY> [--database <path>] [--connection <postgres>] [--delimiter <,|tab>]");
    return 2;
}

var options = new DbContextOptionsBuilder<CivilSiteDbContext>();
if (arguments.TryGetValue("connection", out var connection))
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
await database.Database.EnsureCreatedAsync();
await database.NbiBridges.Where(bridge => bridge.DatasetYear == datasetYear).ExecuteDeleteAsync();

using var parser = new TextFieldParser(inputPath)
{
    TextFieldType = FieldType.Delimited,
    HasFieldsEnclosedInQuotes = true,
    TrimWhiteSpace = true
};
parser.SetDelimiters(arguments.GetValueOrDefault("delimiter")?.Equals("tab", StringComparison.OrdinalIgnoreCase) == true ? "\t" : arguments.GetValueOrDefault("delimiter", ","));
var headers = parser.ReadFields() ?? throw new InvalidOperationException("The input file has no header row.");
var imported = 0;
var skipped = 0;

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
    if (string.IsNullOrWhiteSpace(structureNumber) || !latitude.HasValue || !longitude.HasValue)
    {
        skipped++;
        continue;
    }

    database.NbiBridges.Add(new NbiBridgeEntity
    {
        Id = $"{datasetYear}:{structureNumber}",
        DatasetYear = datasetYear,
        StructureNumber = structureNumber,
        FacilityCarried = Value(row, "BF03", "FACILITY_CARRIED_007", "FACILITY_CARRIED"),
        FeatureIntersected = Value(row, "BF02", "FEATURES_DESC_006A", "FEATURES_INTERSECTED"),
        Latitude = latitude.Value,
        Longitude = longitude.Value,
        OwnerState = Value(row, "BL01", "STATE_CODE_001", "STATE"),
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
Console.WriteLine($"FHWA {datasetYear} ingestion complete: {imported:N0} imported, {skipped:N0} skipped.");
return 0;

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
