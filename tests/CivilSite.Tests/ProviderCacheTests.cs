using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Tests;

public sealed class ProviderCacheTests
{
    [Fact]
    public void WetlandsCache_UsesAProviderSpecificSchemaRevision()
    {
        Assert.Equal(2, ProviderCachePolicy.For("wetlands")?.CacheSchemaVersion);
        Assert.Equal(1, ProviderCachePolicy.For("land_cover")?.CacheSchemaVersion);
    }

    [Fact]
    public async Task FloodCache_ExpiresFreshDataButKeepsLabeledStaleFallbackWindow()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-cache-{Guid.NewGuid():n}.db");
        try
        {
            var options = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite($"Data Source={databasePath};Pooling=False").Options;
            await using (var database = new CivilSiteDbContext(options)) await database.Database.EnsureCreatedAsync();
            var clock = new AdjustableClock(new DateTimeOffset(2026, 8, 22, 0, 0, 0, TimeSpan.Zero));
            var cache = new EfProviderResultCache(new TestContextFactory(options), clock);
            var site = new SiteSnapshot(29.7604, -95.3698, 1, null, clock.UtcNow);
            var result = new ModuleResult("flood", ModuleStatus.Available, "Official FEMA result", [], [], [], [], true, 10);

            await cache.SetAsync(result, site, default);
            Assert.NotNull(await cache.GetAsync("flood", site, default));

            clock.UtcNow = clock.UtcNow.AddHours(25);
            Assert.Null(await cache.GetAsync("flood", site, default));
            Assert.NotNull(await cache.GetStaleAsync("flood", site, default));

            clock.UtcNow = clock.UtcNow.AddDays(30);
            Assert.Null(await cache.GetStaleAsync("flood", site, default));
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    private sealed class AdjustableClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class TestContextFactory(DbContextOptions<CivilSiteDbContext> options) : IDbContextFactory<CivilSiteDbContext>
    {
        public CivilSiteDbContext CreateDbContext() => new(options);
        public Task<CivilSiteDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
}
