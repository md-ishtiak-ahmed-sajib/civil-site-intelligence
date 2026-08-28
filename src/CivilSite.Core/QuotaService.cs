namespace CivilSite.Core;

public sealed class QuotaService(IReportRepository repository, IClock clock, CommercePolicy commercePolicy)
{
    public async Task<UsageSummary> GetUsageAsync(string userId, CancellationToken cancellationToken)
    {
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        var now = clock.UtcNow;
        var isPro = commercePolicy.HasProAccess(entitlement, now);
        var isUnlimitedBetaDeveloper = commercePolicy.HasUnlimitedBetaDeveloperAccess(entitlement, now);
        var periodStart = isPro && entitlement.CurrentPeriodStart.HasValue
            ? entitlement.CurrentPeriodStart.Value
            : new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var periodEnd = isPro && entitlement.CurrentPeriodEnd.HasValue
            ? entitlement.CurrentPeriodEnd.Value
            : periodStart.AddMonths(1);

        var reports = await repository.ListReportsAsync(userId, cancellationToken);
        var projects = await repository.ListProjectsAsync(userId, cancellationToken);
        var reportsUsed = reports.Count(report => report.QuotaCredited && report.CreatedAt >= periodStart && report.CreatedAt < periodEnd);

        return new UsageSummary(
            isPro ? "pro" : "free",
            reportsUsed,
            entitlement.ReportLimit(isPro),
            projects.Count,
            entitlement.ProjectLimit(isPro),
            periodStart,
            periodEnd,
            entitlement.StripeStatus,
            entitlement.GraceEndsAt,
            commercePolicy.Mode,
            entitlement.EntitlementSource,
            entitlement.EntitlementSource == EntitlementSources.BetaGrant
                ? entitlement.AccessEndsAt
                : entitlement.GraceEndsAt ?? entitlement.CurrentPeriodEnd,
            isUnlimitedBetaDeveloper,
            isUnlimitedBetaDeveloper);
    }

    public async Task EnsureReportAllowanceAsync(string userId, CancellationToken cancellationToken)
    {
        var usage = await GetUsageAsync(userId, cancellationToken);
        if (!usage.ReportsUnlimited && usage.ReportsUsed >= usage.ReportLimit)
        {
            throw new QuotaExceededException($"The {usage.Plan} plan includes {usage.ReportLimit} report runs in this period.");
        }
    }

    public async Task EnsureProjectAllowanceAsync(string userId, CancellationToken cancellationToken)
    {
        var usage = await GetUsageAsync(userId, cancellationToken);
        if (!usage.ProjectsUnlimited && usage.ProjectsUsed >= usage.ProjectLimit)
        {
            throw new ProjectLimitExceededException($"The {usage.Plan} plan includes {usage.ProjectLimit} saved projects.");
        }
    }
}
