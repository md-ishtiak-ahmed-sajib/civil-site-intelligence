namespace CivilSite.Core;

public sealed class ReportProcessor(
    IReportRepository repository,
    IEnumerable<ISiteDataProvider> providers,
    IClock clock,
    IProviderResultCache? resultCache = null)
{
    private readonly IReadOnlyList<ISiteDataProvider> _providers = providers.ToArray();
    private const int MaximumProviderConcurrency = 6;

    public async Task ProcessAsync(string reportId, CancellationToken cancellationToken)
    {
        var report = await repository.GetReportForProcessingAsync(reportId, cancellationToken);
        if (report is null || report.Status is ReportStatus.Complete or ReportStatus.Partial)
        {
            return;
        }

        report.Status = ReportStatus.Running;
        report.UpdatedAt = clock.UtcNow;
        await repository.SaveReportAsync(report, cancellationToken);

        var entitlement = await repository.GetEntitlementAsync(report.UserId, cancellationToken);
        using var reportBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        reportBudget.CancelAfter(TimeSpan.FromSeconds(85));
        using var concurrency = new SemaphoreSlim(MaximumProviderConcurrency, MaximumProviderConcurrency);
        var pending = _providers.Select(provider => RunProviderAsync(
            provider, report.Site, entitlement, concurrency, reportBudget.Token, cancellationToken)).ToList();
        while (pending.Count > 0)
        {
            var finished = await Task.WhenAny(pending);
            pending.Remove(finished);
            var result = await finished;
            report.Modules[result.ModuleKey] = result;
            report.UpdatedAt = clock.UtcNow;
            await repository.SaveReportAsync(report, cancellationToken);
        }

        FinalizeReport(report);
        report.UpdatedAt = clock.UtcNow;
        await repository.SaveReportAsync(report, cancellationToken);
    }

    public async Task<ReportDocument> RetryModuleAsync(string reportId, string moduleKey, CancellationToken cancellationToken)
    {
        var report = await repository.GetReportForProcessingAsync(reportId, cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");
        var provider = _providers.SingleOrDefault(item => string.Equals(item.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Report module not found.");
        var entitlement = await repository.GetEntitlementAsync(report.UserId, cancellationToken);
        using var retryConcurrency = new SemaphoreSlim(1, 1);
        report.Modules[provider.ModuleKey] = await RunProviderAsync(
            provider, report.Site, entitlement, retryConcurrency, cancellationToken, cancellationToken);
        FinalizeReport(report);
        report.UpdatedAt = clock.UtcNow;
        await repository.SaveReportAsync(report, cancellationToken);
        return report;
    }

    private static void FinalizeReport(ReportDocument report)
    {
        var availableCount = report.Modules.Values.Count(module => module.Status == ModuleStatus.Available);
        var degradedCount = report.Modules.Values.Count(module => module.Status is ModuleStatus.Failed or ModuleStatus.TemporarilyUnavailable);

        if (availableCount == 0)
        {
            report.Status = ReportStatus.Failed;
            report.FailureReason = "No provider returned usable data. Retry after checking provider status.";
        }
        else
        {
            report.Status = degradedCount > 0 ? ReportStatus.Partial : ReportStatus.Complete;
            report.QuotaCredited = true;
            report.FailureReason = null;
        }
    }

    private static async Task<ModuleResult> SafeGetAsync(
        ISiteDataProvider provider,
        SiteSnapshot site,
        CancellationToken cancellationToken)
    {
        try
        {
            return await provider.GetAsync(site, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The source timed out.", "The upstream data source did not respond before the timeout.", true);
        }
        catch (HttpRequestException exception)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The source is temporarily unavailable.", exception.Message, true);
        }
        catch (Exception exception)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.Failed,
                "The source response could not be processed.", exception.Message, false);
        }
    }

    private async Task<ModuleResult> RunProviderAsync(
        ISiteDataProvider provider,
        SiteSnapshot site,
        EntitlementDocument entitlement,
        SemaphoreSlim concurrency,
        CancellationToken providerToken,
        CancellationToken requestToken)
    {
        if (provider.RequiredPlan == PlanLevel.Pro && !entitlement.IsPro)
        {
            var definition = ModuleCatalog.Get(provider.ModuleKey);
            return new ModuleResult(provider.ModuleKey, ModuleStatus.NotEntitled,
                $"{definition.Title} is available on the Pro plan.", [], [], [],
                ["The provider was not called and no upstream quota was consumed."], false, 0,
                definition.ContextRadiusMiles);
        }

        if (resultCache is not null)
        {
            try
            {
                var cached = await resultCache.GetAsync(provider.ModuleKey, site, providerToken);
                if (cached is not null) return cached;
            }
            catch when (!providerToken.IsCancellationRequested)
            {
                // Cache degradation must never prevent a source from running.
            }
        }

        var acquired = false;
        try
        {
            await concurrency.WaitAsync(providerToken);
            acquired = true;
            var result = await SafeGetAsync(provider, site, providerToken);
            if (resultCache is not null)
            {
                try
                {
                    await resultCache.SetAsync(result, site, providerToken);
                }
                catch when (!providerToken.IsCancellationRequested)
                {
                    // Preserve usable provider results if the cache store is degraded.
                }
            }
            return result;
        }
        catch (OperationCanceledException) when (!requestToken.IsCancellationRequested)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The report time budget expired before this source completed.",
                "Retry this source from the completed partial report.", true);
        }
        finally
        {
            if (acquired)
            {
                concurrency.Release();
            }
        }
    }
}
