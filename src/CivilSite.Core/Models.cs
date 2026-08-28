using System.Text.Json;
using System.Text.Json.Serialization;

namespace CivilSite.Core;

public enum ModuleStatus
{
    Available,
    NoData,
    OutsideCoverage,
    TemporarilyUnavailable,
    NotEntitled,
    Failed
}

public enum ReportStatus
{
    Queued,
    Running,
    Partial,
    Complete,
    Failed
}

public enum AttentionLevel
{
    Information,
    Review,
    Elevated
}

public enum ModuleGroup
{
    Core,
    Context,
    Local
}

public enum PlanLevel
{
    Free,
    Pro
}

public enum DataFreshness
{
    Live,
    FreshCache,
    StaleCache,
    Imported
}

public enum ProviderReadinessState
{
    Ready,
    PlanRequired,
    ConfigurationRequired,
    DatasetRequired,
    ApprovalRequired,
    NetworkDegraded
}

public sealed record SiteSnapshot(
    double Latitude,
    double Longitude,
    double RadiusMiles,
    string? NormalizedAddress,
    DateTimeOffset CapturedAt,
    CensusGeography? Geography = null);

public sealed record Observation(
    string Key,
    string Label,
    string Value,
    string? Unit = null,
    string ValueType = "string",
    double? Latitude = null,
    double? Longitude = null,
    string? SourceEffectiveDate = null,
    string? PrecisionNote = null,
    JsonElement? Geometry = null,
    double? DistanceMiles = null,
    DateTimeOffset? ObservedAt = null,
    DateTimeOffset? ValidThrough = null,
    string? SourceRecordId = null);

public sealed record Evidence(
    string ProviderId,
    string ProviderName,
    string SourceUrl,
    DateTimeOffset RetrievedAt,
    string ResponseSha256,
    string? EffectiveDate,
    string CoverageNote,
    string Disclaimer,
    string? DatasetVersion = null,
    string? SchemaChecksum = null,
    IReadOnlyList<EvidenceArtifactReference>? Artifacts = null);

public sealed record EvidenceArtifactReference(
    string Id,
    string Kind,
    string ContentType,
    string Sha256,
    IReadOnlyList<double>? Bounds,
    string? DatasetVersion,
    string SourceUrl,
    DateTimeOffset RetrievedAt);

public sealed record PendingEvidenceArtifact(
    string Id,
    string ProviderId,
    string Kind,
    string ContentType,
    byte[] Content,
    IReadOnlyList<double>? Bounds,
    string? DatasetVersion,
    string SourceUrl,
    DateTimeOffset RetrievedAt);

public sealed record AttentionFlag(
    string Code,
    AttentionLevel Level,
    string Title,
    string Explanation,
    string ObservationKey);

public sealed record SubsourceResult(
    string Key,
    string Name,
    ModuleStatus Status,
    string Summary,
    string SourceUrl);

public sealed record ModuleResult(
    string ModuleKey,
    ModuleStatus Status,
    string Summary,
    IReadOnlyList<Observation> Observations,
    IReadOnlyList<Evidence> Evidence,
    IReadOnlyList<AttentionFlag> Flags,
    IReadOnlyList<string> Warnings,
    bool Retryable,
    long UpstreamLatencyMs,
    double? ContextRadiusMiles = null,
    IReadOnlyList<SubsourceResult>? Subsources = null,
    string? DiagnosticCode = null,
    DateTimeOffset? SourceAttemptedAt = null,
    DataFreshness? DataFreshness = null)
{
    [JsonIgnore]
    public IReadOnlyList<PendingEvidenceArtifact> PendingArtifacts { get; init; } = [];

    public static ModuleResult Unavailable(
        string moduleKey,
        ModuleStatus status,
        string summary,
        string warning,
        bool retryable = false) =>
        new(moduleKey, status, summary, [], [], [], [warning], retryable, 0);
}

public sealed class ReportDocument
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string ProjectId { get; init; }
    public required SiteSnapshot Site { get; init; }
    public required ReportStatus Status { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public Dictionary<string, ModuleResult> Modules { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public bool QuotaCredited { get; set; }
    public string? FailureReason { get; set; }
    public string? DerivedFromReportId { get; init; }
    public string? SnapshotReason { get; init; }
}

public sealed class ProjectDocument
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string Name { get; set; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class EntitlementDocument
{
    public required string UserId { get; init; }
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

    public bool HasStripeProAccess(DateTimeOffset now)
    {
        if (!string.Equals(Plan, "pro", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrWhiteSpace(StripeStatus)) return true;
        if (StripeStatus is "active" or "trialing" or "development") return true;
        return string.Equals(StripeStatus, "past_due", StringComparison.OrdinalIgnoreCase)
            && GraceEndsAt > now;
    }

    public bool HasProAccess(DateTimeOffset now) => HasStripeProAccess(now);

    public int ReportLimit(bool hasProAccess) => hasProAccess ? 25 : 2;
    public int ProjectLimit(bool hasProAccess) => hasProAccess ? 100 : 5;
}

public sealed record BillingEventUpdate(
    string EventId,
    string EventType,
    DateTimeOffset EventCreatedAt,
    string? UserId,
    string? CustomerId,
    string? SubscriptionId,
    string Plan,
    string StripeStatus,
    DateTimeOffset? CurrentPeriodStart,
    DateTimeOffset? CurrentPeriodEnd,
    bool CancelAtPeriodEnd,
    DateTimeOffset? GraceEndsAt,
    string Outcome);

public sealed record BillingEventApplyResult(bool Applied, bool Duplicate, bool OutOfOrder);

public sealed record CreateReportRequest(
    string? ProjectId,
    double Latitude,
    double Longitude,
    double RadiusMiles,
    string? NormalizedAddress = null);

public sealed record CreateProjectRequest(string Name);
public sealed record UpdateProjectRequest(string Name);
public sealed record SaveOfflineCopyRequest(string DeviceId);
public sealed record OfflineCopyDocument(string ReportId, string DeviceId, DateTimeOffset SavedAt);

public sealed record UsageSummary(
    string Plan,
    int ReportsUsed,
    int ReportLimit,
    int ProjectsUsed,
    int ProjectLimit,
    DateTimeOffset PeriodStart,
    DateTimeOffset PeriodEnd,
    string? BillingStatus = null,
    DateTimeOffset? GraceEndsAt = null,
    string? CommerceMode = null,
    string? EntitlementSource = null,
    DateTimeOffset? AccessEndsAt = null,
    bool ReportsUnlimited = false,
    bool ProjectsUnlimited = false);

public sealed record ProviderInfo(
    string Module,
    string Title,
    ModuleGroup Group,
    int SortOrder,
    string Provider,
    string SourceUrl,
    PlanLevel RequiredPlan,
    string Coverage,
    string Freshness,
    double? ContextRadiusMiles,
    string Description,
    string Disclaimer);
public sealed record ProviderReadinessInfo(
    string Module,
    string Title,
    ProviderReadinessState State,
    string Summary,
    string? Action = null);
public sealed record BillingLink(string Url);
public sealed record BrandingStatus(bool HasLogo);
public sealed record LocationSearchResult(string Label, double Latitude, double Longitude, string? Confidence);
public sealed record MapAccessToken(string Token, DateTimeOffset ExpiresOn);
