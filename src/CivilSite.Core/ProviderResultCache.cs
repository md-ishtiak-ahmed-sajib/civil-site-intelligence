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
        if (ProviderCachePolicy.Duration(moduleKey) is null) return null;

        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await database.ProviderCacheEntries.FindAsync([Key(moduleKey, site)], cancellationToken);
        if (entry is null) return null;
        if (entry.ExpiresAt <= clock.UtcNow)
        {
            database.ProviderCacheEntries.Remove(entry);
            await database.SaveChangesAsync(cancellationToken);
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
        var duration = ProviderCachePolicy.Duration(result.ModuleKey);
        if (duration is null || result.Status is not (ModuleStatus.Available or ModuleStatus.NoData or ModuleStatus.OutsideCoverage)) return;

        var content = JsonSerializer.Serialize(result, JsonOptions);
        var now = clock.UtcNow;
        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var key = Key(result.ModuleKey, site);
        var entry = await database.ProviderCacheEntries.FindAsync([key], cancellationToken);
        if (entry is null)
        {
            entry = new ProviderCacheEntryEntity { Key = key, Provider = result.ModuleKey, Content = content, ResponseSha256 = Sha256(content), RetrievedAt = now, ExpiresAt = now.Add(duration.Value) };
            database.ProviderCacheEntries.Add(entry);
        }
        else
        {
            entry.Content = content;
            entry.ResponseSha256 = Sha256(content);
            entry.RetrievedAt = now;
            entry.ExpiresAt = now.Add(duration.Value);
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
        var material = string.Join('|', "v1", moduleKey.ToLowerInvariant(),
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
    public static TimeSpan? Duration(string moduleKey) => moduleKey switch
    {
        "jurisdiction" => TimeSpan.FromDays(30),
        // Conditions uses the shortest included source lifetime (active alerts).
        "conditions" => TimeSpan.FromMinutes(2),
        "climate" => TimeSpan.FromDays(30),
        "seismicity" => TimeSpan.FromHours(1),
        "air_quality" => TimeSpan.FromMinutes(15),
        "solar_resource" => TimeSpan.FromDays(30),
        "wetlands" => TimeSpan.FromDays(30),
        "land_cover" => TimeSpan.FromDays(30),
        "local_context" => TimeSpan.FromMinutes(10),
        _ => null
    };
}
