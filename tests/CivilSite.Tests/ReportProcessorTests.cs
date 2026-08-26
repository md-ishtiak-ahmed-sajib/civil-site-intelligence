using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ReportProcessorTests
{
    private static readonly CommercePolicy TestCommerce = new(CommerceModes.Disabled);

    [Fact]
    public async Task ProcessAsync_PreservesUsablePartialReport()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var providers = new ISiteDataProvider[]
        {
            new StubProvider("terrain", new ModuleResult("terrain", ModuleStatus.Available, "Elevation available", [], [], [], [], false, 10)),
            new StubProvider("flood", ModuleResult.Unavailable("flood", ModuleStatus.TemporarilyUnavailable, "FEMA unavailable", "timeout", true))
        };

        await new ReportProcessor(repository, providers, new SystemClock(), TestCommerce).ProcessAsync(report.Id, default);

        var saved = await repository.GetReportForProcessingAsync(report.Id, default);
        Assert.NotNull(saved);
        Assert.Equal(ReportStatus.Partial, saved.Status);
        Assert.True(saved.QuotaCredited);
        Assert.Equal(ModuleStatus.TemporarilyUnavailable, saved.Modules["flood"].Status);
    }

    [Fact]
    public async Task ProcessAsync_DoesNotCreditRunWhenNoProviderHasUsableData()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var providers = new[]
        {
            new StubProvider("soils", ModuleResult.Unavailable("soils", ModuleStatus.NoData, "No mapped data", "No result"))
        };

        await new ReportProcessor(repository, providers, new SystemClock(), TestCommerce).ProcessAsync(report.Id, default);

        var saved = await repository.GetReportForProcessingAsync(report.Id, default);
        Assert.NotNull(saved);
        Assert.Equal(ReportStatus.Failed, saved.Status);
        Assert.False(saved.QuotaCredited);
    }

    [Fact]
    public async Task RetryModuleAsync_CreatesDerivedSnapshotWithoutChangingOriginalOrChargingQuota()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        var artifactBytes = new byte[] { 9, 8, 7, 6 };
        var artifactSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(artifactBytes)).ToLowerInvariant();
        var artifact = new EvidenceArtifactReference("terrain-map", "map", "image/png", artifactSha,
            [-96, 29, -95, 30], "v1", "https://example.test/map", DateTimeOffset.UnixEpoch);
        var evidence = new Evidence("terrain", "Terrain", "https://example.test", DateTimeOffset.UnixEpoch,
            new string('a', 64), null, "Test", "Test", Artifacts: [artifact]);
        report.Modules["terrain"] = new ModuleResult("terrain", ModuleStatus.Available, "Existing terrain", [], [evidence], [], [], false, 1);
        report.Modules["flood"] = ModuleResult.Unavailable("flood", ModuleStatus.TemporarilyUnavailable, "Unavailable", "timeout", true);
        report.Status = ReportStatus.Partial;
        report.QuotaCredited = true;
        await repository.CreateReportAsync(report, default);
        var flood = new StubProvider("flood", new ModuleResult("flood", ModuleStatus.Available, "Flood source recovered", [], [], [], [], true, 5));
        var artifacts = new MemoryArtifactStore();
        await artifacts.SaveAsync(report.UserId, ArtifactKeys.Evidence(report.Id, artifact.Id), artifactBytes, artifact.ContentType, default);

        var updated = await new ReportProcessor(repository, [flood], new SystemClock(), TestCommerce, artifactStore: artifacts).RetryModuleAsync(report.Id, "flood", "retry-1", default);

        Assert.NotEqual(report.Id, updated.Id);
        Assert.Equal(report.Id, updated.DerivedFromReportId);
        Assert.Equal("module_retry:flood", updated.SnapshotReason);
        Assert.Equal(ModuleStatus.Available, updated.Modules["flood"].Status);
        Assert.Equal("Existing terrain", updated.Modules["terrain"].Summary);
        Assert.False(updated.QuotaCredited);
        Assert.Equal(ReportStatus.Complete, updated.Status);
        Assert.Equal(artifactBytes, (await artifacts.GetAsync(report.UserId, ArtifactKeys.Evidence(updated.Id, artifact.Id), default))?.Content);
        var original = await repository.GetReportForProcessingAsync(report.Id, default);
        Assert.Equal(ModuleStatus.TemporarilyUnavailable, original!.Modules["flood"].Status);
        Assert.Equal(ReportStatus.Partial, original.Status);

        var replay = await new ReportProcessor(repository, [flood], new SystemClock(), TestCommerce, artifactStore: artifacts).RetryModuleAsync(report.Id, "flood", "retry-1", default);
        Assert.Equal(updated.Id, replay.Id);
    }

    [Fact]
    public async Task ProcessAsync_DoesNotInvokeProProviderForFreeAccount()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var climate = new CountingProvider("climate", new ModuleResult("climate", ModuleStatus.Available, "Should not run", [], [], [], [], false, 1));

        await new ReportProcessor(repository, [climate], new SystemClock(), TestCommerce).ProcessAsync(report.Id, default);

        var saved = await repository.GetReportForProcessingAsync(report.Id, default);
        Assert.Equal(0, climate.InvocationCount);
        Assert.Equal(ModuleStatus.NotEntitled, saved?.Modules["climate"].Status);
        Assert.False(saved?.QuotaCredited);
    }

    [Fact]
    public async Task ProcessAsync_UsesFreshProviderCacheWithoutUpstreamCall()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var conditions = new CountingProvider("conditions", new ModuleResult("conditions", ModuleStatus.Failed, "Should not run", [], [], [], [], false, 1));
        var cached = new ModuleResult("conditions", ModuleStatus.Available, "Cached official conditions", [], [], [], [], false, 0);

        await new ReportProcessor(repository, [conditions], new SystemClock(), TestCommerce, new StubCache(cached)).ProcessAsync(report.Id, default);

        var saved = await repository.GetReportForProcessingAsync(report.Id, default);
        Assert.Equal(0, conditions.InvocationCount);
        Assert.Equal("Cached official conditions", saved?.Modules["conditions"].Summary);
        Assert.True(saved?.QuotaCredited);
        Assert.Equal(DataFreshness.FreshCache, saved?.Modules["conditions"].DataFreshness);
    }

    [Fact]
    public async Task ProcessAsync_UsesStaleEvidenceOnlyWhenLiveSourceIsTemporarilyUnavailable()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var live = new StubProvider("terrain", ModuleResult.Unavailable("terrain", ModuleStatus.TemporarilyUnavailable,
            "Timed out", "temporary timeout", true));
        var evidence = new Evidence("usgs-epqs", "USGS EPQS", "https://epqs.nationalmap.gov/v1/json",
            DateTimeOffset.UtcNow.AddDays(-2), new string('a', 64), null, "United States", "Screening only");
        var stale = new ModuleResult("terrain", ModuleStatus.Available, "Earlier terrain", [new("center", "Center", "10", "m")], [evidence], [], [], true, 1);

        await new ReportProcessor(repository, [live], new SystemClock(), TestCommerce, new StubCache(null, stale)).ProcessAsync(report.Id, default);

        var result = (await repository.GetReportForProcessingAsync(report.Id, default))!.Modules["terrain"];
        Assert.Equal(ModuleStatus.TemporarilyUnavailable, result.Status);
        Assert.Equal(DataFreshness.StaleCache, result.DataFreshness);
        Assert.NotEmpty(result.Observations);
        Assert.Contains(result.Warnings, warning => warning.Contains("historical evidence", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProcessAsync_ClassifiesTimeoutExceptionAsRetryableSourceOutage()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);

        await new ReportProcessor(repository, [new ThrowingProvider("terrain", new TimeoutException("test timeout"))], new SystemClock(), TestCommerce)
            .ProcessAsync(report.Id, default);

        var result = (await repository.GetReportForProcessingAsync(report.Id, default))!.Modules["terrain"];
        Assert.Equal(ModuleStatus.TemporarilyUnavailable, result.Status);
        Assert.Equal("provider_timeout", result.DiagnosticCode);
        Assert.True(result.Retryable);
    }

    [Fact]
    public async Task ProcessAsync_PersistsProviderEvidenceArtifactAndReference()
    {
        var repository = new MemoryRepository();
        var report = CreateReport();
        await repository.CreateReportAsync(report, default);
        var bytes = new byte[] { 1, 2, 3, 4 };
        var evidence = new Evidence("test", "Test", "https://example.test", DateTimeOffset.UnixEpoch,
            new string('a', 64), null, "Test coverage", "Test disclaimer", DatasetVersion: "v1");
        var result = new ModuleResult("terrain", ModuleStatus.Available, "Artifact available", [], [evidence], [], [], false, 1)
        {
            PendingArtifacts = [new PendingEvidenceArtifact("map", "test", "map", "image/png", bytes, [-1, -1, 1, 1], "v1", "https://example.test/map", DateTimeOffset.UnixEpoch)]
        };
        var artifacts = new MemoryArtifactStore();

        await new ReportProcessor(repository, [new StubProvider("terrain", result)], new SystemClock(), TestCommerce, null, artifacts)
            .ProcessAsync(report.Id, default);

        var saved = await repository.GetReportForProcessingAsync(report.Id, default);
        var reference = Assert.Single(Assert.Single(saved!.Modules["terrain"].Evidence).Artifacts!);
        Assert.Equal("terrain-map", reference.Id);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(), reference.Sha256);
        Assert.Equal(bytes, (await artifacts.GetAsync("user", ArtifactKeys.Evidence(report.Id, "terrain-map"), default))?.Content);
    }

    private static ReportDocument CreateReport() => new()
    {
        Id = Guid.NewGuid().ToString("n"), UserId = "user", ProjectId = "project",
        Site = new SiteSnapshot(29.7604, -95.3698, 1, null, DateTimeOffset.UtcNow),
        Status = ReportStatus.Queued, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };

    private sealed class StubProvider(string moduleKey, ModuleResult result) : ISiteDataProvider
    {
        public string ModuleKey => moduleKey;
        public Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken) => Task.FromResult(result);
    }

    private sealed class CountingProvider(string moduleKey, ModuleResult result) : ISiteDataProvider
    {
        public string ModuleKey => moduleKey;
        public int InvocationCount { get; private set; }
        public Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
        {
            InvocationCount++;
            return Task.FromResult(result);
        }
    }

    private sealed class StubCache(ModuleResult? result, ModuleResult? stale = null) : IProviderResultCache
    {
        public Task<ModuleResult?> GetAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken) => Task.FromResult(result);
        public Task<ModuleResult?> GetStaleAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken) => Task.FromResult(stale);
        public Task SetAsync(ModuleResult moduleResult, SiteSnapshot site, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class ThrowingProvider(string moduleKey, Exception exception) : ISiteDataProvider
    {
        public string ModuleKey => moduleKey;
        public Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken) => Task.FromException<ModuleResult>(exception);
    }

    private sealed class MemoryRepository : IReportRepository
    {
        private readonly Dictionary<string, ReportDocument> _reports = [];
        public Task<ReportDocument> CreateReportAsync(ReportDocument report, CancellationToken cancellationToken, bool enqueue = true) { _reports[report.Id] = report; return Task.FromResult(report); }
        public Task<ReportDocument?> GetReportAsync(string userId, string reportId, CancellationToken cancellationToken) => Task.FromResult(_reports.GetValueOrDefault(reportId));
        public Task<ReportDocument?> GetReportForProcessingAsync(string reportId, CancellationToken cancellationToken) => Task.FromResult(_reports.GetValueOrDefault(reportId));
        public Task<IReadOnlyList<ReportDocument>> ListReportsAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ReportDocument>>(_reports.Values.ToArray());
        public Task SaveReportAsync(ReportDocument report, CancellationToken cancellationToken) { _reports[report.Id] = report; return Task.CompletedTask; }
        public Task<string?> ClaimNextQueuedReportAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
        public Task<bool> ClaimReportAsync(string reportId, bool allowResume, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> DispatchNextReportAsync(Func<string, CancellationToken, Task> dispatch, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<ProjectDocument> CreateProjectAsync(ProjectDocument project, CancellationToken cancellationToken) => Task.FromResult(project);
        public Task<ProjectDocument?> GetProjectAsync(string userId, string projectId, CancellationToken cancellationToken) => Task.FromResult<ProjectDocument?>(null);
        public Task<IReadOnlyList<ProjectDocument>> ListProjectsAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ProjectDocument>>([]);
        public Task<ProjectDocument?> UpdateProjectAsync(string userId, string projectId, string name, DateTimeOffset updatedAt, CancellationToken cancellationToken) => Task.FromResult<ProjectDocument?>(null);
        public Task DeleteProjectAsync(string userId, string projectId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<OfflineCopyDocument>> ListOfflineCopiesAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OfflineCopyDocument>>([]);
        public Task SaveOfflineCopyAsync(string userId, string reportId, string deviceId, DateTimeOffset savedAt, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task DeleteOfflineCopyAsync(string userId, string reportId, string deviceId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<EntitlementDocument> GetEntitlementAsync(string userId, CancellationToken cancellationToken) => Task.FromResult(new EntitlementDocument { UserId = userId });
        public Task<EntitlementDocument?> FindEntitlementByCustomerAsync(string customerId, CancellationToken cancellationToken) => Task.FromResult<EntitlementDocument?>(null);
        public Task SaveEntitlementAsync(EntitlementDocument entitlement, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<bool> HasWebhookEventAsync(string eventId, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> RecordWebhookEventAsync(string eventId, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<BillingEventApplyResult> ApplyBillingEventAsync(BillingEventUpdate update, CancellationToken cancellationToken) =>
            Task.FromResult(new BillingEventApplyResult(true, false, false));
        public Task DeleteAccountAsync(string userId, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class MemoryArtifactStore : IArtifactStore
    {
        private readonly Dictionary<string, StoredArtifact> _items = [];
        public Task SaveAsync(string userId, string key, byte[] content, string contentType, CancellationToken cancellationToken) { _items[$"{userId}:{key}"] = new StoredArtifact(content, contentType); return Task.CompletedTask; }
        public Task<StoredArtifact?> GetAsync(string userId, string key, CancellationToken cancellationToken) => Task.FromResult(_items.GetValueOrDefault($"{userId}:{key}"));
        public Task DeleteAsync(string userId, string key, CancellationToken cancellationToken) { _items.Remove($"{userId}:{key}"); return Task.CompletedTask; }
        public Task DeleteReportAsync(string userId, string reportId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task DeleteUserAsync(string userId, CancellationToken cancellationToken) { foreach (var key in _items.Keys.Where(key => key.StartsWith(userId + ":", StringComparison.Ordinal)).ToArray()) _items.Remove(key); return Task.CompletedTask; }
    }
}
