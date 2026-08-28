using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Core;

public sealed record ReleaseDatabaseCounts(
    int Reports,
    int Projects,
    int Entitlements,
    int OfflineCopies,
    int NbiBridges,
    int ActiveImportedFeatures,
    int DatasetVersions);

public sealed record ReleaseDatasetManifest(
    string Provider,
    string Dataset,
    string Version,
    string ResponseSha256);

public sealed record ReleaseImportedDatasetManifest(
    string SourceKey,
    string DatasetVersion,
    string SchemaChecksum,
    int ActiveRecords);

public sealed record ReleaseDatabaseManifest(
    ReleaseDatabaseCounts Counts,
    IReadOnlyList<ReleaseDatasetManifest> DatasetVersions,
    IReadOnlyList<ReleaseImportedDatasetManifest> ActiveImportedDatasets);

public static class ReleaseValidation
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task<ReleaseDatabaseManifest> CreateDatabaseManifestAsync(
        CivilSiteDbContext database,
        CancellationToken cancellationToken)
    {
        var datasets = await database.SourceDatasetVersions.AsNoTracking()
            .OrderBy(item => item.Provider)
            .ThenBy(item => item.Dataset)
            .Select(item => new ReleaseDatasetManifest(
                item.Provider,
                item.Dataset,
                item.Version,
                item.ResponseSha256))
            .ToArrayAsync(cancellationToken);
        var importedRows = await database.ImportedSpatialFeatures.AsNoTracking()
            .Where(item => item.IsActive)
            .GroupBy(item => new { item.SourceKey, item.DatasetVersion, item.SchemaChecksum })
            .Select(group => new
            {
                group.Key.SourceKey,
                group.Key.DatasetVersion,
                group.Key.SchemaChecksum,
                ActiveRecords = group.Count()
            })
            .OrderBy(item => item.SourceKey)
            .ThenBy(item => item.DatasetVersion)
            .ToArrayAsync(cancellationToken);
        var imported = importedRows
            .Select(item => new ReleaseImportedDatasetManifest(
                item.SourceKey,
                item.DatasetVersion,
                item.SchemaChecksum,
                item.ActiveRecords))
            .ToArray();

        return new ReleaseDatabaseManifest(
            new ReleaseDatabaseCounts(
                await database.Reports.CountAsync(cancellationToken),
                await database.Projects.CountAsync(cancellationToken),
                await database.Entitlements.CountAsync(cancellationToken),
                await database.OfflineCopies.CountAsync(cancellationToken),
                await database.NbiBridges.CountAsync(cancellationToken),
                imported.Sum(item => item.ActiveRecords),
                datasets.Length),
            datasets,
            imported);
    }

    public static string Sha256(ReleaseDatabaseManifest manifest) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(manifest, JsonOptions)))
            .ToLowerInvariant();
}
