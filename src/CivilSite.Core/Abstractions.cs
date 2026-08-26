namespace CivilSite.Core;

public interface ISiteDataProvider
{
    string ModuleKey { get; }
    PlanLevel RequiredPlan => ModuleCatalog.Get(ModuleKey).RequiredPlan;
    Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken);
}

public interface IUnitedStatesLocationResolver
{
    Task<CensusGeography?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken);
}

public interface IProviderResultCache
{
    Task<ModuleResult?> GetAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken);
    Task<ModuleResult?> GetStaleAsync(string moduleKey, SiteSnapshot site, CancellationToken cancellationToken);
    Task SetAsync(ModuleResult result, SiteSnapshot site, CancellationToken cancellationToken);
}

public sealed record RawProviderResponse(
    string Content,
    string ContentType,
    string ResponseSha256,
    DateTimeOffset RetrievedAt,
    DateTimeOffset ExpiresAt);

public interface IRawProviderCache
{
    Task<RawProviderResponse?> GetAsync(string provider, string key, CancellationToken cancellationToken);
    Task SetAsync(string provider, string key, string content, string contentType, TimeSpan duration, CancellationToken cancellationToken);
}

public sealed record StoredArtifact(byte[] Content, string ContentType);

public interface IArtifactStore
{
    Task SaveAsync(string userId, string key, byte[] content, string contentType, CancellationToken cancellationToken);
    Task<StoredArtifact?> GetAsync(string userId, string key, CancellationToken cancellationToken);
    Task DeleteAsync(string userId, string key, CancellationToken cancellationToken);
    Task DeleteReportAsync(string userId, string reportId, CancellationToken cancellationToken);
    Task DeleteUserAsync(string userId, CancellationToken cancellationToken);
}

public sealed record CensusGeography(
    string? StateName,
    string? StateFips,
    string? CountyName,
    string? CountyFips,
    string? PlaceName,
    string? PlaceFips,
    string? Tract,
    string? Block,
    string SourceUrl,
    string RawResponse);

public interface IReportRepository
{
    Task<ReportDocument> CreateReportAsync(ReportDocument report, CancellationToken cancellationToken, bool enqueue = true);
    Task<ReportDocument?> GetReportAsync(string userId, string reportId, CancellationToken cancellationToken);
    Task<ReportDocument?> GetReportForProcessingAsync(string reportId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReportDocument>> ListReportsAsync(string userId, CancellationToken cancellationToken);
    Task SaveReportAsync(ReportDocument report, CancellationToken cancellationToken);
    Task<string?> ClaimNextQueuedReportAsync(CancellationToken cancellationToken);
    Task<bool> ClaimReportAsync(string reportId, bool allowResume, CancellationToken cancellationToken);
    Task<bool> DispatchNextReportAsync(Func<string, CancellationToken, Task> dispatch, CancellationToken cancellationToken);

    Task<ProjectDocument> CreateProjectAsync(ProjectDocument project, CancellationToken cancellationToken);
    Task<ProjectDocument?> GetProjectAsync(string userId, string projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectDocument>> ListProjectsAsync(string userId, CancellationToken cancellationToken);
    Task<ProjectDocument?> UpdateProjectAsync(string userId, string projectId, string name, DateTimeOffset updatedAt, CancellationToken cancellationToken);
    Task DeleteProjectAsync(string userId, string projectId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OfflineCopyDocument>> ListOfflineCopiesAsync(string userId, CancellationToken cancellationToken);
    Task SaveOfflineCopyAsync(string userId, string reportId, string deviceId, DateTimeOffset savedAt, CancellationToken cancellationToken);
    Task DeleteOfflineCopyAsync(string userId, string reportId, string deviceId, CancellationToken cancellationToken);

    Task<EntitlementDocument> GetEntitlementAsync(string userId, CancellationToken cancellationToken);
    Task<EntitlementDocument?> FindEntitlementByCustomerAsync(string customerId, CancellationToken cancellationToken);
    Task SaveEntitlementAsync(EntitlementDocument entitlement, CancellationToken cancellationToken);
    Task<bool> HasWebhookEventAsync(string eventId, CancellationToken cancellationToken);
    Task<bool> RecordWebhookEventAsync(string eventId, CancellationToken cancellationToken);
    Task<BillingEventApplyResult> ApplyBillingEventAsync(BillingEventUpdate update, CancellationToken cancellationToken);
    Task DeleteAccountAsync(string userId, CancellationToken cancellationToken);
}

public interface IReportExporter
{
    byte[] ToCsv(ReportDocument report);
    byte[] ToGeoJson(ReportDocument report);
    byte[] ToPrintableHtml(ReportDocument report, bool watermark, BrandingAsset? branding = null, BrandingAsset? siteMap = null,
        IReadOnlyList<ReportArtifactAsset>? evidenceArtifacts = null);
    byte[] ToPdf(ReportDocument report, bool watermark);
}

public sealed record BrandingAsset(byte[] Content, string ContentType);
public sealed record ReportArtifactAsset(string ModuleKey, EvidenceArtifactReference Reference, byte[] Content, string ContentType);

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class QuotaExceededException(string message) : InvalidOperationException(message);
public sealed class ProjectLimitExceededException(string message) : InvalidOperationException(message);
public sealed class OutsideUnitedStatesException(string message) : Exception(message);
