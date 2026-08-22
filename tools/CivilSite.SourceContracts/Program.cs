using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

var values = args.Select((value, index) => (value, index))
    .Where(item => item.value.StartsWith("--", StringComparison.Ordinal) && item.index + 1 < args.Length)
    .ToDictionary(item => item.value, item => args[item.index + 1], StringComparer.OrdinalIgnoreCase);
var databasePath = values.GetValueOrDefault("--database")
    ?? Path.Combine("apps", "api", "data", "civil-site-local.db");

var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
    .UseSqlite($"Data Source={Path.GetFullPath(databasePath)}")
    .Options;
await using var database = new CivilSiteDbContext(options);
await DatabaseBootstrapper.InitializeAsync(database);

if (args.Contains("--list", StringComparer.OrdinalIgnoreCase))
{
    var checks = await database.SourceContractChecks.AsNoTracking().OrderBy(item => item.SourceKey).ToArrayAsync();
    if (checks.Length == 0)
    {
        Console.WriteLine("No observed source contracts. Run a Local Context report for a supported pilot area first.");
        return;
    }
    foreach (var item in checks)
    {
        Console.WriteLine($"{item.SourceKey}\t{item.Status}\t{item.SchemaChecksum}\t{item.DatasetVersion ?? "unversioned"}");
        Console.WriteLine($"  {item.Message}");
        Console.WriteLine($"  {item.Endpoint}");
    }
    return;
}

var sourceKey = values.GetValueOrDefault("--source-key");
var expectedChecksum = values.GetValueOrDefault("--checksum");
if (!args.Contains("--approve", StringComparer.OrdinalIgnoreCase)
    || string.IsNullOrWhiteSpace(sourceKey)
    || string.IsNullOrWhiteSpace(expectedChecksum))
{
    Console.Error.WriteLine("Usage: dotnet run --project tools/CivilSite.SourceContracts -- --database <sqlite-path> --list");
    Console.Error.WriteLine("   or: dotnet run --project tools/CivilSite.SourceContracts -- --database <sqlite-path> --source-key <key> --checksum <observed-sha256> --approve");
    Environment.ExitCode = 2;
    return;
}

var contract = await database.SourceContractChecks.SingleOrDefaultAsync(item => item.SourceKey == sourceKey);
if (contract is null)
{
    Console.Error.WriteLine("The source has no observed contract. Run its Local Context report before approval.");
    Environment.ExitCode = 3;
    return;
}
if (!string.Equals(contract.SchemaChecksum, expectedChecksum, StringComparison.Ordinal))
{
    Console.Error.WriteLine("Checksum mismatch. Nothing was approved; list contracts and review the current observed fields again.");
    Environment.ExitCode = 4;
    return;
}

contract.Status = "approved";
contract.Message = "Schema checksum manually approved by the installation operator.";
contract.CheckedAt = DateTimeOffset.UtcNow;
await database.SaveChangesAsync();
Console.WriteLine($"Approved {contract.SourceKey} at checksum {contract.SchemaChecksum}.");
