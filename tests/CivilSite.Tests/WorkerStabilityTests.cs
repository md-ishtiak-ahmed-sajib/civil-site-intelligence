using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Tests;

public sealed class WorkerStabilityTests
{
    [Fact]
    public void SourceContractChecksum_MaterializesJsonSchemaBeforeDocumentDisposal()
    {
        var checksum = SourceContractSchema.Checksum(
            """{"fields":[{"name":"OBJECTID","type":"esriFieldTypeOID"}]}""");

        Assert.Equal(64, checksum.Length);
        Assert.All(checksum, character => Assert.True(char.IsAsciiHexDigitLower(character) || char.IsDigit(character)));
    }

    [Fact]
    public async Task TransportationProvider_UsesAnIndependentContext()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-transportation-{Guid.NewGuid():n}.db");
        try
        {
            var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
                .UseSqlite($"Data Source={databasePath};Pooling=False")
                .Options;
            await using (var database = new CivilSiteDbContext(options))
            {
                await database.Database.EnsureCreatedAsync();
            }

            var factory = new CountingContextFactory(options);
            var provider = new TransportationProvider(factory);
            var result = await provider.GetAsync(new SiteSnapshot(
                29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow), default);

            Assert.Equal(1, factory.CreatedContexts);
            Assert.Equal(ModuleStatus.TemporarilyUnavailable, result.Status);
            Assert.Equal("dataset_required", result.DiagnosticCode);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    private sealed class CountingContextFactory(DbContextOptions<CivilSiteDbContext> options)
        : IDbContextFactory<CivilSiteDbContext>
    {
        public int CreatedContexts { get; private set; }

        public CivilSiteDbContext CreateDbContext()
        {
            CreatedContexts++;
            return new CivilSiteDbContext(options);
        }

        public Task<CivilSiteDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
