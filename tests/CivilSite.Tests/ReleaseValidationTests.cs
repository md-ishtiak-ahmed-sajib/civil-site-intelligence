using System.Text.Json;
using CivilSite.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Tests;

public sealed class ReleaseValidationTests
{
    [Fact]
    public async Task DatabaseManifest_ContainsOnlyAggregateRecoveryEvidence()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite(connection).Options;
        await using var database = new CivilSiteDbContext(options);
        await database.Database.EnsureCreatedAsync();

        database.Reports.Add(new ReportEntity
        {
            Id = "sensitive-report-id",
            UserId = "sensitive-user-id",
            ProjectId = "sensitive-project-id",
            Status = nameof(ReportStatus.Complete),
            Json = "{}",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            QuotaCredited = true
        });
        database.SourceDatasetVersions.Add(new SourceDatasetVersionEntity
        {
            Provider = "fhwa",
            Dataset = "nbi",
            Version = "2025",
            ResponseSha256 = new string('a', 64),
            ImportedAt = DateTimeOffset.UtcNow
        });
        database.ImportedSpatialFeatures.Add(new ImportedSpatialFeatureEntity
        {
            Id = "feature-1",
            SourceKey = "fdot-rci",
            DatasetVersion = "2026-08-26",
            SourceRecordId = "sensitive-source-record",
            GeometryJson = "{}",
            ApprovedFieldsJson = "{}",
            SchemaChecksum = new string('b', 64),
            ImportedAt = DateTimeOffset.UtcNow,
            IsActive = true
        });
        await database.SaveChangesAsync();

        var first = await ReleaseValidation.CreateDatabaseManifestAsync(database, default);
        var second = await ReleaseValidation.CreateDatabaseManifestAsync(database, default);
        Assert.Equal(1, first.Counts.Reports);
        Assert.Equal(1, first.Counts.ActiveImportedFeatures);
        Assert.Equal(1, first.Counts.DatasetVersions);
        Assert.Equal("2025", Assert.Single(first.DatasetVersions).Version);
        Assert.Equal("fdot-rci", Assert.Single(first.ActiveImportedDatasets).SourceKey);
        Assert.Equal(ReleaseValidation.Sha256(first), ReleaseValidation.Sha256(second));

        var serialized = JsonSerializer.Serialize(first);
        Assert.DoesNotContain("sensitive-report-id", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("sensitive-user-id", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("sensitive-project-id", serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("sensitive-source-record", serialized, StringComparison.Ordinal);
    }
}
