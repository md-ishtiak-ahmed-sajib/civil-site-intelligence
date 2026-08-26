using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Core;

public sealed class CivilSiteDbContext(DbContextOptions<CivilSiteDbContext> options) : DbContext(options)
{
    public DbSet<ReportEntity> Reports => Set<ReportEntity>();
    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();
    public DbSet<EntitlementEntity> Entitlements => Set<EntitlementEntity>();
    public DbSet<WebhookEventEntity> WebhookEvents => Set<WebhookEventEntity>();
    public DbSet<NbiBridgeEntity> NbiBridges => Set<NbiBridgeEntity>();
    public DbSet<ReportDispatchEntity> ReportDispatches => Set<ReportDispatchEntity>();
    public DbSet<OfflineCopyEntity> OfflineCopies => Set<OfflineCopyEntity>();
    public DbSet<ProviderCacheEntryEntity> ProviderCacheEntries => Set<ProviderCacheEntryEntity>();
    public DbSet<SourceDatasetVersionEntity> SourceDatasetVersions => Set<SourceDatasetVersionEntity>();
    public DbSet<ImportedSpatialFeatureEntity> ImportedSpatialFeatures => Set<ImportedSpatialFeatureEntity>();
    public DbSet<SourceContractCheckEntity> SourceContractChecks => Set<SourceContractCheckEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReportEntity>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.UserId, item.CreatedAt });
            entity.HasIndex(item => new { item.Status, item.CreatedAt });
            entity.Property(item => item.Status).HasMaxLength(32);
            entity.Property(item => item.Json).HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
        });
        modelBuilder.Entity<ProjectEntity>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.UserId, item.UpdatedAt });
            entity.Property(item => item.Name).HasMaxLength(80);
        });
        modelBuilder.Entity<EntitlementEntity>(entity =>
        {
            entity.HasKey(item => item.UserId);
            entity.HasIndex(item => item.ExternalIdentityObjectId).IsUnique();
            entity.Property(item => item.StripeStatus).HasMaxLength(40);
            entity.Property(item => item.EntitlementSource).HasMaxLength(40);
            entity.Property(item => item.ExternalIdentityObjectId).HasMaxLength(64);
        });
        modelBuilder.Entity<WebhookEventEntity>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Type).HasMaxLength(120);
            entity.Property(item => item.Outcome).HasMaxLength(80);
        });
        modelBuilder.Entity<NbiBridgeEntity>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => item.DatasetYear);
            entity.HasIndex(item => new { item.Latitude, item.Longitude });
            entity.Property(item => item.RawFieldsJson).HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
        });
        modelBuilder.Entity<ReportDispatchEntity>(entity =>
        {
            entity.HasKey(item => item.ReportId);
            entity.HasIndex(item => new { item.PublishedAt, item.CreatedAt });
            entity.Property(item => item.LastError).HasMaxLength(1000);
        });
        modelBuilder.Entity<OfflineCopyEntity>(entity =>
        {
            entity.HasKey(item => new { item.UserId, item.ReportId, item.DeviceId });
            entity.HasIndex(item => new { item.UserId, item.SavedAt });
            entity.Property(item => item.DeviceId).HasMaxLength(80);
        });
        modelBuilder.Entity<ProviderCacheEntryEntity>(entity =>
        {
            entity.HasKey(item => item.Key);
            entity.HasIndex(item => item.ExpiresAt);
            entity.Property(item => item.Provider).HasMaxLength(80);
            entity.Property(item => item.Content).HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
            entity.Property(item => item.ResponseSha256).HasMaxLength(64);
        });
        modelBuilder.Entity<SourceDatasetVersionEntity>(entity =>
        {
            entity.HasKey(item => new { item.Provider, item.Dataset });
            entity.Property(item => item.Provider).HasMaxLength(80);
            entity.Property(item => item.Dataset).HasMaxLength(160);
            entity.Property(item => item.Version).HasMaxLength(80);
            entity.Property(item => item.ResponseSha256).HasMaxLength(64);
            entity.Property(item => item.BlobUri).HasMaxLength(1000);
        });
        modelBuilder.Entity<ImportedSpatialFeatureEntity>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.SourceKey, item.IsActive, item.DatasetVersion });
            entity.HasIndex(item => new { item.Latitude, item.Longitude });
            entity.Property(item => item.SourceKey).HasMaxLength(80);
            entity.Property(item => item.DatasetVersion).HasMaxLength(80);
            entity.Property(item => item.SourceRecordId).HasMaxLength(160);
            entity.Property(item => item.GeometryJson).HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
            entity.Property(item => item.ApprovedFieldsJson).HasColumnType(Database.IsNpgsql() ? "jsonb" : "TEXT");
            entity.Property(item => item.SchemaChecksum).HasMaxLength(64);
            if (Database.IsNpgsql()) entity.Property(item => item.SpatialGeometry).HasColumnType("geography(Geometry,4326)");
            else entity.Ignore(item => item.SpatialGeometry);
        });
        modelBuilder.Entity<SourceContractCheckEntity>(entity =>
        {
            entity.HasKey(item => item.SourceKey);
            entity.Property(item => item.SourceKey).HasMaxLength(80);
            entity.Property(item => item.Endpoint).HasMaxLength(1000);
            entity.Property(item => item.DatasetVersion).HasMaxLength(80);
            entity.Property(item => item.SchemaChecksum).HasMaxLength(64);
            entity.Property(item => item.Status).HasMaxLength(40);
            entity.Property(item => item.Message).HasMaxLength(1000);
        });
    }
}

public static class DatabaseBootstrapper
{
    public static async Task InitializeAsync(CivilSiteDbContext database, CancellationToken cancellationToken = default)
    {
        if (database.Database.IsNpgsql())
        {
            await database.Database.MigrateAsync(cancellationToken);
            return;
        }

        await database.Database.EnsureCreatedAsync(cancellationToken);
        var sql = database.Database.IsNpgsql()
            ? """
              CREATE TABLE IF NOT EXISTS "ReportDispatches" (
                "ReportId" text NOT NULL PRIMARY KEY,
                "CreatedAt" timestamp with time zone NOT NULL,
                "PublishedAt" timestamp with time zone NULL,
                "AttemptCount" integer NOT NULL DEFAULT 0,
                "LastError" character varying(1000) NULL
              );
              CREATE INDEX IF NOT EXISTS "IX_ReportDispatches_PublishedAt_CreatedAt"
                ON "ReportDispatches" ("PublishedAt", "CreatedAt");
              CREATE TABLE IF NOT EXISTS "OfflineCopies" (
                "UserId" text NOT NULL,
                "ReportId" text NOT NULL,
                "DeviceId" character varying(80) NOT NULL,
                "SavedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_OfflineCopies" PRIMARY KEY ("UserId", "ReportId", "DeviceId")
              );
              CREATE INDEX IF NOT EXISTS "IX_OfflineCopies_UserId_SavedAt" ON "OfflineCopies" ("UserId", "SavedAt");
              """
            : """
              CREATE TABLE IF NOT EXISTS "ReportDispatches" (
                "ReportId" TEXT NOT NULL PRIMARY KEY,
                "CreatedAt" TEXT NOT NULL,
                "PublishedAt" TEXT NULL,
                "AttemptCount" INTEGER NOT NULL DEFAULT 0,
                "LastError" TEXT NULL
              );
              CREATE INDEX IF NOT EXISTS "IX_ReportDispatches_PublishedAt_CreatedAt"
                ON "ReportDispatches" ("PublishedAt", "CreatedAt");
              CREATE TABLE IF NOT EXISTS "OfflineCopies" (
                "UserId" TEXT NOT NULL,
                "ReportId" TEXT NOT NULL,
                "DeviceId" TEXT NOT NULL,
                "SavedAt" TEXT NOT NULL,
                CONSTRAINT "PK_OfflineCopies" PRIMARY KEY ("UserId", "ReportId", "DeviceId")
              );
              CREATE INDEX IF NOT EXISTS "IX_OfflineCopies_UserId_SavedAt" ON "OfflineCopies" ("UserId", "SavedAt");
              CREATE TABLE IF NOT EXISTS "ProviderCacheEntries" (
                "Key" TEXT NOT NULL PRIMARY KEY,
                "Provider" TEXT NOT NULL,
                "Content" TEXT NOT NULL,
                "ResponseSha256" TEXT NOT NULL,
                "RetrievedAt" TEXT NOT NULL,
                "ExpiresAt" TEXT NOT NULL,
                "StaleUntil" TEXT NULL
              );
              CREATE INDEX IF NOT EXISTS "IX_ProviderCacheEntries_ExpiresAt" ON "ProviderCacheEntries" ("ExpiresAt");
              CREATE TABLE IF NOT EXISTS "SourceDatasetVersions" (
                "Provider" TEXT NOT NULL,
                "Dataset" TEXT NOT NULL,
                "Version" TEXT NOT NULL,
                "EffectiveDate" TEXT NULL,
                "ResponseSha256" TEXT NOT NULL,
                "BlobUri" TEXT NULL,
                "ImportedAt" TEXT NOT NULL,
                CONSTRAINT "PK_SourceDatasetVersions" PRIMARY KEY ("Provider", "Dataset")
              );
              CREATE TABLE IF NOT EXISTS "ImportedSpatialFeatures" (
                "Id" TEXT NOT NULL PRIMARY KEY,
                "SourceKey" TEXT NOT NULL,
                "DatasetVersion" TEXT NOT NULL,
                "SourceRecordId" TEXT NOT NULL,
                "GeometryJson" TEXT NOT NULL,
                "Latitude" REAL NULL,
                "Longitude" REAL NULL,
                "ApprovedFieldsJson" TEXT NOT NULL,
                "SchemaChecksum" TEXT NOT NULL,
                "ImportedAt" TEXT NOT NULL,
                "IsActive" INTEGER NOT NULL DEFAULT 0
              );
              CREATE INDEX IF NOT EXISTS "IX_ImportedSpatialFeatures_SourceKey_IsActive_DatasetVersion" ON "ImportedSpatialFeatures" ("SourceKey", "IsActive", "DatasetVersion");
              CREATE INDEX IF NOT EXISTS "IX_ImportedSpatialFeatures_Latitude_Longitude" ON "ImportedSpatialFeatures" ("Latitude", "Longitude");
              CREATE TABLE IF NOT EXISTS "SourceContractChecks" (
                "SourceKey" TEXT NOT NULL PRIMARY KEY,
                "Endpoint" TEXT NOT NULL,
                "DatasetVersion" TEXT NULL,
                "SchemaChecksum" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "Message" TEXT NOT NULL,
                "CheckedAt" TEXT NOT NULL
              );
              """;
        await database.Database.ExecuteSqlRawAsync(sql, cancellationToken);
        if (database.Database.IsSqlite())
        {
            await EnsureSqliteColumnAsync(database, "Entitlements", "StripeStatus", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "Entitlements", "LastStripeEventCreatedAt", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "Entitlements", "GraceEndsAt", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "Entitlements", "EntitlementSource", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "Entitlements", "AccessEndsAt", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "Entitlements", "ExternalIdentityObjectId", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "ProviderCacheEntries", "StaleUntil", "TEXT NULL", cancellationToken);
            await EnsureSqliteColumnAsync(database, "WebhookEvents", "Type", "TEXT NOT NULL DEFAULT 'legacy'", cancellationToken);
            await EnsureSqliteColumnAsync(database, "WebhookEvents", "EventCreatedAt", "TEXT NOT NULL DEFAULT '0001-01-01T00:00:00+00:00'", cancellationToken);
            await EnsureSqliteColumnAsync(database, "WebhookEvents", "Outcome", "TEXT NOT NULL DEFAULT 'processed'", cancellationToken);
        }
    }

    private static async Task EnsureSqliteColumnAsync(
        CivilSiteDbContext database,
        string table,
        string column,
        string definition,
        CancellationToken cancellationToken)
    {
        var connection = database.Database.GetDbConnection();
        var openedHere = connection.State != System.Data.ConnectionState.Open;
        if (openedHere) await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{table}\")";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var exists = false;
            while (await reader.ReadAsync(cancellationToken))
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
            await reader.DisposeAsync();
            if (exists) return;

            await using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}";
            await alter.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (openedHere) await connection.CloseAsync();
        }
    }
}

public sealed class ReportEntity
{
    public required string Id { get; set; }
    public required string UserId { get; set; }
    public required string ProjectId { get; set; }
    public required string Status { get; set; }
    public required string Json { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool QuotaCredited { get; set; }
}

public sealed class ProjectEntity
{
    public required string Id { get; set; }
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class EntitlementEntity
{
    public required string UserId { get; set; }
    public string Plan { get; set; } = "free";
    public string? StripeCustomerId { get; set; }
    public string? StripeSubscriptionId { get; set; }
    public DateTimeOffset? CurrentPeriodStart { get; set; }
    public DateTimeOffset? CurrentPeriodEnd { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public string? StripeStatus { get; set; }
    public DateTimeOffset? LastStripeEventCreatedAt { get; set; }
    public DateTimeOffset? GraceEndsAt { get; set; }
    public string? EntitlementSource { get; set; }
    public DateTimeOffset? AccessEndsAt { get; set; }
    public string? ExternalIdentityObjectId { get; set; }
}

public sealed class WebhookEventEntity
{
    public required string Id { get; set; }
    public string Type { get; set; } = "unknown";
    public DateTimeOffset EventCreatedAt { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
    public string Outcome { get; set; } = "processed";
}

public sealed class NbiBridgeEntity
{
    public required string Id { get; set; }
    public required string DatasetYear { get; set; }
    public required string StructureNumber { get; set; }
    public string? FacilityCarried { get; set; }
    public string? FeatureIntersected { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? OwnerState { get; set; }
    public string? DeckCondition { get; set; }
    public string? SuperstructureCondition { get; set; }
    public string? SubstructureCondition { get; set; }
    public string? CulvertCondition { get; set; }
    public required string RawFieldsJson { get; set; }
}

public sealed class ReportDispatchEntity
{
    public required string ReportId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }
}

public sealed class OfflineCopyEntity
{
    public required string UserId { get; set; }
    public required string ReportId { get; set; }
    public required string DeviceId { get; set; }
    public DateTimeOffset SavedAt { get; set; }
}

public sealed class ProviderCacheEntryEntity
{
    public required string Key { get; set; }
    public required string Provider { get; set; }
    public required string Content { get; set; }
    public required string ResponseSha256 { get; set; }
    public DateTimeOffset RetrievedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? StaleUntil { get; set; }
}

public sealed class SourceDatasetVersionEntity
{
    public required string Provider { get; set; }
    public required string Dataset { get; set; }
    public required string Version { get; set; }
    public string? EffectiveDate { get; set; }
    public required string ResponseSha256 { get; set; }
    public string? BlobUri { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
}

public sealed class ImportedSpatialFeatureEntity
{
    public required string Id { get; set; }
    public required string SourceKey { get; set; }
    public required string DatasetVersion { get; set; }
    public required string SourceRecordId { get; set; }
    public required string GeometryJson { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public NetTopologySuite.Geometries.Geometry? SpatialGeometry { get; set; }
    public required string ApprovedFieldsJson { get; set; }
    public required string SchemaChecksum { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public bool IsActive { get; set; }
}

public sealed class SourceContractCheckEntity
{
    public required string SourceKey { get; set; }
    public required string Endpoint { get; set; }
    public string? DatasetVersion { get; set; }
    public required string SchemaChecksum { get; set; }
    public required string Status { get; set; }
    public required string Message { get; set; }
    public DateTimeOffset CheckedAt { get; set; }
}

public sealed class EfReportRepository(CivilSiteDbContext database) : IReportRepository
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task<ReportDocument> CreateReportAsync(ReportDocument report, CancellationToken cancellationToken, bool enqueue = true)
    {
        database.Reports.Add(ToEntity(report));
        if (enqueue)
        {
            database.ReportDispatches.Add(new ReportDispatchEntity
            {
                ReportId = report.Id,
                CreatedAt = report.CreatedAt
            });
        }
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return report;
        }
        catch (DbUpdateException)
        {
            database.ChangeTracker.Clear();
            var existing = await database.Reports.AsNoTracking().SingleOrDefaultAsync(item => item.Id == report.Id, cancellationToken);
            if (existing is null) throw;
            return FromEntity(existing);
        }
    }

    public async Task<ReportDocument?> GetReportAsync(string userId, string reportId, CancellationToken cancellationToken)
    {
        var entity = await database.Reports.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == reportId && item.UserId == userId, cancellationToken);
        return entity is null ? null : FromEntity(entity);
    }

    public async Task<ReportDocument?> GetReportForProcessingAsync(string reportId, CancellationToken cancellationToken)
    {
        var entity = await database.Reports.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == reportId, cancellationToken);
        return entity is null ? null : FromEntity(entity);
    }

    public async Task<IReadOnlyList<ReportDocument>> ListReportsAsync(string userId, CancellationToken cancellationToken)
    {
        var entities = await database.Reports.AsNoTracking()
            .Where(item => item.UserId == userId)
            .ToListAsync(cancellationToken);
        return entities.OrderByDescending(item => item.CreatedAt).Select(FromEntity).ToArray();
    }

    public async Task SaveReportAsync(ReportDocument report, CancellationToken cancellationToken)
    {
        var entity = await database.Reports.SingleAsync(item => item.Id == report.Id, cancellationToken);
        entity.Status = report.Status.ToString();
        entity.Json = JsonSerializer.Serialize(report, JsonOptions);
        entity.UpdatedAt = report.UpdatedAt;
        entity.QuotaCredited = report.QuotaCredited;
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<string?> ClaimNextQueuedReportAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        ReportEntity? entity;
        if (database.Database.IsNpgsql())
        {
            entity = await database.Reports
                .FromSqlInterpolated($"SELECT * FROM \"Reports\" WHERE \"Status\" = {nameof(ReportStatus.Queued)} ORDER BY \"CreatedAt\" LIMIT 1 FOR UPDATE SKIP LOCKED")
                .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            var queued = await database.Reports
                .Where(item => item.Status == nameof(ReportStatus.Queued))
                .ToListAsync(cancellationToken);
            entity = queued.OrderBy(item => item.CreatedAt).FirstOrDefault();
        }
        if (entity is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var report = FromEntity(entity);
        report.Status = ReportStatus.Running;
        report.UpdatedAt = DateTimeOffset.UtcNow;
        entity.Status = nameof(ReportStatus.Running);
        entity.Json = JsonSerializer.Serialize(report, JsonOptions);
        entity.UpdatedAt = report.UpdatedAt;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return entity.Id;
    }

    public async Task<bool> ClaimReportAsync(string reportId, bool allowResume, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var entity = database.Database.IsNpgsql()
            ? await database.Reports
                .FromSqlInterpolated($"SELECT * FROM \"Reports\" WHERE \"Id\" = {reportId} FOR UPDATE SKIP LOCKED")
                .FirstOrDefaultAsync(cancellationToken)
            : await database.Reports.SingleOrDefaultAsync(item => item.Id == reportId, cancellationToken);
        if (entity is null || (entity.Status != nameof(ReportStatus.Queued)
            && !(allowResume && entity.Status == nameof(ReportStatus.Running))))
        {
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        var report = FromEntity(entity);
        report.Status = ReportStatus.Running;
        report.UpdatedAt = DateTimeOffset.UtcNow;
        entity.Status = nameof(ReportStatus.Running);
        entity.Json = JsonSerializer.Serialize(report, JsonOptions);
        entity.UpdatedAt = report.UpdatedAt;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DispatchNextReportAsync(
        Func<string, CancellationToken, Task> dispatch,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        ReportDispatchEntity? message;
        if (database.Database.IsNpgsql())
        {
            message = await database.ReportDispatches
                .FromSqlRaw("SELECT * FROM \"ReportDispatches\" WHERE \"PublishedAt\" IS NULL ORDER BY \"CreatedAt\" LIMIT 1 FOR UPDATE SKIP LOCKED")
                .FirstOrDefaultAsync(cancellationToken);
        }
        else
        {
            var unpublished = await database.ReportDispatches
                .Where(item => item.PublishedAt == null)
                .ToListAsync(cancellationToken);
            message = unpublished.OrderBy(item => item.CreatedAt).FirstOrDefault();
        }

        if (message is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        message.AttemptCount++;
        try
        {
            await dispatch(message.ReportId, cancellationToken);
            message.PublishedAt = DateTimeOffset.UtcNow;
            message.LastError = null;
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            database.ChangeTracker.Clear();
            var failed = await database.ReportDispatches.SingleOrDefaultAsync(item => item.ReportId == message.ReportId, cancellationToken);
            if (failed is not null)
            {
                failed.AttemptCount++;
                failed.LastError = $"Dispatch failed ({exception.GetType().Name}).";
                await database.SaveChangesAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<ProjectDocument> CreateProjectAsync(ProjectDocument project, CancellationToken cancellationToken)
    {
        database.Projects.Add(new ProjectEntity
        {
            Id = project.Id,
            UserId = project.UserId,
            Name = project.Name,
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt
        });
        await database.SaveChangesAsync(cancellationToken);
        return project;
    }

    public async Task<ProjectDocument?> GetProjectAsync(string userId, string projectId, CancellationToken cancellationToken)
    {
        var entity = await database.Projects.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == projectId && item.UserId == userId, cancellationToken);
        return entity is null ? null : ToDocument(entity);
    }

    public async Task<IReadOnlyList<ProjectDocument>> ListProjectsAsync(string userId, CancellationToken cancellationToken)
    {
        var entities = await database.Projects.AsNoTracking()
            .Where(item => item.UserId == userId)
            .ToListAsync(cancellationToken);
        return entities.OrderByDescending(item => item.UpdatedAt).Select(ToDocument).ToArray();
    }

    public async Task<ProjectDocument?> UpdateProjectAsync(string userId, string projectId, string name, DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        var entity = await database.Projects.SingleOrDefaultAsync(item => item.Id == projectId && item.UserId == userId, cancellationToken);
        if (entity is null) return null;
        entity.Name = name;
        entity.UpdatedAt = updatedAt;
        await database.SaveChangesAsync(cancellationToken);
        return ToDocument(entity);
    }

    public async Task DeleteProjectAsync(string userId, string projectId, CancellationToken cancellationToken)
    {
        var project = await database.Projects.SingleOrDefaultAsync(
            item => item.Id == projectId && item.UserId == userId, cancellationToken);
        if (project is null)
        {
            return;
        }

        var reportIds = database.Reports.Where(item => item.ProjectId == projectId && item.UserId == userId).Select(item => item.Id);
        database.OfflineCopies.RemoveRange(database.OfflineCopies.Where(item => item.UserId == userId && reportIds.Contains(item.ReportId)));
        database.ReportDispatches.RemoveRange(database.ReportDispatches.Where(item => reportIds.Contains(item.ReportId)));
        database.Reports.RemoveRange(database.Reports.Where(item => item.ProjectId == projectId && item.UserId == userId));
        database.Projects.Remove(project);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OfflineCopyDocument>> ListOfflineCopiesAsync(string userId, CancellationToken cancellationToken)
    {
        var copies = await database.OfflineCopies.AsNoTracking().Where(item => item.UserId == userId).ToListAsync(cancellationToken);
        return copies.OrderByDescending(item => item.SavedAt).Select(item => new OfflineCopyDocument(item.ReportId, item.DeviceId, item.SavedAt)).ToArray();
    }

    public async Task SaveOfflineCopyAsync(string userId, string reportId, string deviceId, DateTimeOffset savedAt, CancellationToken cancellationToken)
    {
        var entity = await database.OfflineCopies.SingleOrDefaultAsync(item => item.UserId == userId && item.ReportId == reportId && item.DeviceId == deviceId, cancellationToken);
        if (entity is null)
        {
            entity = new OfflineCopyEntity { UserId = userId, ReportId = reportId, DeviceId = deviceId };
            database.OfflineCopies.Add(entity);
        }
        entity.SavedAt = savedAt;
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteOfflineCopyAsync(string userId, string reportId, string deviceId, CancellationToken cancellationToken)
    {
        var entity = await database.OfflineCopies.SingleOrDefaultAsync(item => item.UserId == userId && item.ReportId == reportId && item.DeviceId == deviceId, cancellationToken);
        if (entity is null) return;
        database.OfflineCopies.Remove(entity);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<EntitlementDocument> GetEntitlementAsync(string userId, CancellationToken cancellationToken)
    {
        var entity = await database.Entitlements.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);
        return entity is null ? new EntitlementDocument { UserId = userId } : ToDocument(entity);
    }

    public async Task<EntitlementDocument?> FindEntitlementByCustomerAsync(string customerId, CancellationToken cancellationToken)
    {
        var entity = await database.Entitlements.AsNoTracking()
            .SingleOrDefaultAsync(item => item.StripeCustomerId == customerId, cancellationToken);
        return entity is null ? null : ToDocument(entity);
    }

    public async Task SaveEntitlementAsync(EntitlementDocument entitlement, CancellationToken cancellationToken)
    {
        var entity = await database.Entitlements.SingleOrDefaultAsync(item => item.UserId == entitlement.UserId, cancellationToken);
        if (entity is null)
        {
            entity = new EntitlementEntity { UserId = entitlement.UserId };
            database.Entitlements.Add(entity);
        }

        entity.Plan = entitlement.Plan;
        entity.StripeCustomerId = entitlement.StripeCustomerId;
        entity.StripeSubscriptionId = entitlement.StripeSubscriptionId;
        entity.CurrentPeriodStart = entitlement.CurrentPeriodStart;
        entity.CurrentPeriodEnd = entitlement.CurrentPeriodEnd;
        entity.CancelAtPeriodEnd = entitlement.CancelAtPeriodEnd;
        entity.StripeStatus = entitlement.StripeStatus;
        entity.LastStripeEventCreatedAt = entitlement.LastStripeEventCreatedAt;
        entity.GraceEndsAt = entitlement.GraceEndsAt;
        entity.EntitlementSource = entitlement.EntitlementSource;
        entity.AccessEndsAt = entitlement.AccessEndsAt;
        entity.ExternalIdentityObjectId = entitlement.ExternalIdentityObjectId;
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RecordWebhookEventAsync(string eventId, CancellationToken cancellationToken)
    {
        if (await database.WebhookEvents.AnyAsync(item => item.Id == eventId, cancellationToken))
        {
            return false;
        }

        database.WebhookEvents.Add(new WebhookEventEntity { Id = eventId, ProcessedAt = DateTimeOffset.UtcNow });
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<bool> HasWebhookEventAsync(string eventId, CancellationToken cancellationToken) =>
        database.WebhookEvents.AsNoTracking().AnyAsync(item => item.Id == eventId, cancellationToken);

    public async Task<BillingEventApplyResult> ApplyBillingEventAsync(
        BillingEventUpdate update,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (await database.WebhookEvents.AnyAsync(item => item.Id == update.EventId, cancellationToken))
        {
            await transaction.CommitAsync(cancellationToken);
            return new BillingEventApplyResult(false, true, false);
        }

        EntitlementEntity? entitlement = null;
        if (!string.IsNullOrWhiteSpace(update.UserId))
            entitlement = await database.Entitlements.SingleOrDefaultAsync(item => item.UserId == update.UserId, cancellationToken);
        if (entitlement is null && !string.IsNullOrWhiteSpace(update.CustomerId))
            entitlement = await database.Entitlements.SingleOrDefaultAsync(item => item.StripeCustomerId == update.CustomerId, cancellationToken);
        if (entitlement is null && !string.IsNullOrWhiteSpace(update.UserId))
        {
            entitlement = new EntitlementEntity { UserId = update.UserId };
            database.Entitlements.Add(entitlement);
        }

        var outOfOrder = entitlement?.LastStripeEventCreatedAt > update.EventCreatedAt;
        var outcome = update.Outcome;
        if (entitlement is not null && !outOfOrder)
        {
            entitlement.Plan = update.Plan;
            entitlement.StripeCustomerId = update.CustomerId ?? entitlement.StripeCustomerId;
            entitlement.StripeSubscriptionId = update.SubscriptionId ?? entitlement.StripeSubscriptionId;
            entitlement.CurrentPeriodStart = update.CurrentPeriodStart ?? entitlement.CurrentPeriodStart;
            entitlement.CurrentPeriodEnd = update.CurrentPeriodEnd ?? entitlement.CurrentPeriodEnd;
            entitlement.CancelAtPeriodEnd = update.CancelAtPeriodEnd;
            entitlement.StripeStatus = update.StripeStatus;
            entitlement.LastStripeEventCreatedAt = update.EventCreatedAt;
            entitlement.GraceEndsAt = update.GraceEndsAt;
            entitlement.EntitlementSource = EntitlementSources.Stripe;
            entitlement.AccessEndsAt = null;
            entitlement.ExternalIdentityObjectId = null;
        }
        else if (outOfOrder)
        {
            outcome = "ignored_out_of_order";
        }
        else
        {
            outcome = "ignored_unmatched_customer";
        }

        database.WebhookEvents.Add(new WebhookEventEntity
        {
            Id = update.EventId,
            Type = update.EventType,
            EventCreatedAt = update.EventCreatedAt,
            ProcessedAt = DateTimeOffset.UtcNow,
            Outcome = outcome
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BillingEventApplyResult(!outOfOrder && entitlement is not null, false, outOfOrder);
    }

    public async Task DeleteAccountAsync(string userId, CancellationToken cancellationToken)
    {
        var reportIds = database.Reports.Where(item => item.UserId == userId).Select(item => item.Id);
        database.OfflineCopies.RemoveRange(database.OfflineCopies.Where(item => item.UserId == userId));
        database.ReportDispatches.RemoveRange(database.ReportDispatches.Where(item => reportIds.Contains(item.ReportId)));
        database.Reports.RemoveRange(database.Reports.Where(item => item.UserId == userId));
        database.Projects.RemoveRange(database.Projects.Where(item => item.UserId == userId));
        database.Entitlements.RemoveRange(database.Entitlements.Where(item => item.UserId == userId));
        await database.SaveChangesAsync(cancellationToken);
    }

    private static ReportEntity ToEntity(ReportDocument report) => new()
    {
        Id = report.Id,
        UserId = report.UserId,
        ProjectId = report.ProjectId,
        Status = report.Status.ToString(),
        Json = JsonSerializer.Serialize(report, JsonOptions),
        CreatedAt = report.CreatedAt,
        UpdatedAt = report.UpdatedAt,
        QuotaCredited = report.QuotaCredited
    };

    private static ReportDocument FromEntity(ReportEntity entity) =>
        JsonSerializer.Deserialize<ReportDocument>(entity.Json, JsonOptions)
        ?? throw new InvalidOperationException($"Report {entity.Id} contains invalid JSON.");

    private static ProjectDocument ToDocument(ProjectEntity entity) => new()
    {
        Id = entity.Id,
        UserId = entity.UserId,
        Name = entity.Name,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt
    };

    private static EntitlementDocument ToDocument(EntitlementEntity entity) => new()
    {
        UserId = entity.UserId,
        Plan = entity.Plan,
        StripeCustomerId = entity.StripeCustomerId,
        StripeSubscriptionId = entity.StripeSubscriptionId,
        CurrentPeriodStart = entity.CurrentPeriodStart,
        CurrentPeriodEnd = entity.CurrentPeriodEnd,
        CancelAtPeriodEnd = entity.CancelAtPeriodEnd,
        StripeStatus = entity.StripeStatus,
        LastStripeEventCreatedAt = entity.LastStripeEventCreatedAt,
        GraceEndsAt = entity.GraceEndsAt,
        EntitlementSource = entity.EntitlementSource,
        AccessEndsAt = entity.AccessEndsAt,
        ExternalIdentityObjectId = entity.ExternalIdentityObjectId
    };

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        return options;
    }
}
