using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Core;

public sealed class EfProviderResultCache(
    IDbContextFactory<CivilSiteDbContext> contextFactory,
    IClock clock) : IProviderResultCache
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ModuleResult?> GetAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken)
    {
        if (ProviderCachePolicy.For(moduleKey) is null) return null;

        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await database.ProviderCacheEntries.FindAsync([Key(moduleKey, site)], cancellationToken);
        if (entry is null) return null;
        if (entry.ExpiresAt <= clock.UtcNow)
        {
            if (entry.StaleUntil is null || entry.StaleUntil <= clock.UtcNow)
            {
                database.ProviderCacheEntries.Remove(entry);
                await database.SaveChangesAsync(cancellationToken);
            }
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ModuleResult>(entry.Content, JsonOptions);
        }
        catch (JsonException)
        {
            database.ProviderCacheEntries.Remove(entry);
            await database.SaveChangesAsync(cancellationToken);
            return null;
        }
    }

    public async Task<ModuleResult?> GetStaleAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken)
    {
        var policy = ProviderCachePolicy.For(moduleKey);
        if (policy is null || policy.StaleFor <= policy.FreshFor) return null;

        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await database.ProviderCacheEntries.FindAsync([Key(moduleKey, site)], cancellationToken);
        if (entry is null || entry.ExpiresAt > clock.UtcNow) return null;
        if (entry.StaleUntil is null || entry.StaleUntil <= clock.UtcNow)
        {
            if (entry is not null)
            {
                database.ProviderCacheEntries.Remove(entry);
                await database.SaveChangesAsync(cancellationToken);
            }
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ModuleResult>(entry.Content, JsonOptions);
        }
        catch (JsonException)
        {
            database.ProviderCacheEntries.Remove(entry);
            await database.SaveChangesAsync(cancellationToken);
            return null;
        }
    }

    public async Task SetAsync(ModuleResult result, SiteSnapshot site, CancellationToken cancellationToken)
    {
        var policy = ProviderCachePolicy.For(result.ModuleKey);
        if (policy is null || result.Status is not (ModuleStatus.Available or ModuleStatus.NoData or ModuleStatus.OutsideCoverage)) return;

        var content = JsonSerializer.Serialize(result, JsonOptions);
        var now = clock.UtcNow;
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var key = Key(result.ModuleKey, site);
        var entry = await database.ProviderCacheEntries.FindAsync([key], cancellationToken);
        if (entry is null)
        {
            entry = new ProviderCacheEntryEntity { Key = key, Provider = result.ModuleKey, Content = content, ResponseSha256 = Sha256(content), RetrievedAt = now, ExpiresAt = now.Add(policy.FreshFor), StaleUntil = now.Add(policy.StaleFor) };
            database.ProviderCacheEntries.Add(entry);
        }
        else
        {
            entry.Content = content;
            entry.ResponseSha256 = Sha256(content);
            entry.RetrievedAt = now;
            entry.ExpiresAt = now.Add(policy.FreshFor);
            entry.StaleUntil = now.Add(policy.StaleFor);
        }

        foreach (var evidence in result.Evidence)
        {
            var dataset = result.ModuleKey;
            var version = evidence.EffectiveDate ?? evidence.ResponseSha256[..Math.Min(12, evidence.ResponseSha256.Length)];
            var sourceVersion = await database.SourceDatasetVersions.FindAsync([evidence.ProviderId, dataset], cancellationToken);
            if (sourceVersion is null)
            {
                database.SourceDatasetVersions.Add(new SourceDatasetVersionEntity
                {
                    Provider = evidence.ProviderId,
                    Dataset = dataset,
                    Version = version,
                    EffectiveDate = evidence.EffectiveDate,
                    ResponseSha256 = evidence.ResponseSha256,
                    ImportedAt = now
                });
            }
            else
            {
                sourceVersion.Version = version;
                sourceVersion.EffectiveDate = evidence.EffectiveDate;
                sourceVersion.ResponseSha256 = evidence.ResponseSha256;
                sourceVersion.ImportedAt = now;
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private static string Key(string moduleKey, SiteSnapshot site)
    {
        var policy = ProviderCachePolicy.For(moduleKey);
        var cacheSchemaVersion = policy?.CacheSchemaVersion ?? 1;
        var material = string.Join('|', $"v{cacheSchemaVersion}", moduleKey.ToLowerInvariant(),
            site.Latitude.ToString("F5", CultureInfo.InvariantCulture),
            site.Longitude.ToString("F5", CultureInfo.InvariantCulture),
            site.RadiusMiles.ToString("0.##", CultureInfo.InvariantCulture));
        return Sha256(material);
    }

    private static string Sha256(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

public sealed class EfRawProviderCache(
    IDbContextFactory<CivilSiteDbContext> contextFactory,
    IClock clock) : IRawProviderCache
{
    public async Task<RawProviderResponse?> GetAsync(string provider, string key, CancellationToken cancellationToken)
    {
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await database.ProviderCacheEntries.FindAsync([CacheKey(provider, key)], cancellationToken);
        if (entry is null) return null;
        if (entry.ExpiresAt <= clock.UtcNow)
        {
            database.ProviderCacheEntries.Remove(entry);
            await database.SaveChangesAsync(cancellationToken);
            return null;
        }
        return new RawProviderResponse(entry.Content, "application/geo+json", entry.ResponseSha256, entry.RetrievedAt, entry.ExpiresAt);
    }

    public async Task SetAsync(string provider, string key, string content, string contentType, TimeSpan duration, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var id = CacheKey(provider, key);
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await database.ProviderCacheEntries.FindAsync([id], cancellationToken);
        if (entry is null)
        {
            entry = new ProviderCacheEntryEntity
            {
                Key = id,
                Provider = $"raw:{provider}",
                Content = content,
                ResponseSha256 = Sha256(content)
            };
            database.ProviderCacheEntries.Add(entry);
        }
        entry.Content = content;
        entry.ResponseSha256 = Sha256(content);
        entry.RetrievedAt = now;
        entry.ExpiresAt = now.Add(duration);
        await database.SaveChangesAsync(cancellationToken);
    }

    private static string CacheKey(string provider, string key) => Sha256($"raw|v1|{provider}|{key}");
    private static string Sha256(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

public static class ProviderCachePolicy
{
    public sealed record Policy(TimeSpan FreshFor, TimeSpan StaleFor, int CacheSchemaVersion = 1);

    public static Policy? For(string moduleKey) => moduleKey switch
    {
        "flood" => new(TimeSpan.FromHours(24), TimeSpan.FromDays(30)),
        "terrain" => new(TimeSpan.FromDays(30), TimeSpan.FromDays(90)),
        "jurisdiction" => Same(TimeSpan.FromDays(30)),
        // Conditions uses the shortest included source lifetime (active alerts).
        "conditions" => Same(TimeSpan.FromMinutes(2)),
        "climate" => Same(TimeSpan.FromDays(30)),
        "seismicity" => Same(TimeSpan.FromHours(1)),
        "air_quality" => Same(TimeSpan.FromMinutes(15)),
        "solar_resource" => Same(TimeSpan.FromDays(30)),
        // Version 2 invalidates pre-fix NWI results that interpreted ArcGIS error
        // documents as no mapped data. Other provider caches remain reusable.
        "wetlands" => Same(TimeSpan.FromDays(30), cacheSchemaVersion: 2),
        "land_cover" => Same(TimeSpan.FromDays(30)),
        "local_context" => Same(TimeSpan.FromMinutes(10)),
        _ => null
    };

    private static Policy Same(TimeSpan duration, int cacheSchemaVersion = 1) =>
        new(duration, duration, cacheSchemaVersion);
}
