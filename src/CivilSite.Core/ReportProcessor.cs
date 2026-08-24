using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace CivilSite.Core;

public sealed class ReportProcessor(
    IReportRepository repository,
    IEnumerable<ISiteDataProvider> providers,
    IClock clock,
    CommercePolicy commercePolicy,
    IProviderResultCache? resultCache = null,
    IArtifactStore? artifactStore = null)
{
    private readonly IReadOnlyList<ISiteDataProvider> _providers = providers.ToArray();
    private const int MaximumProviderConcurrency = 6;
    private static readonly Meter Meter = new("CivilSiteIntelligence.Reporting");
    private static readonly Histogram<double> ReportDuration = Meter.CreateHistogram<double>("report.duration", "s");
    private static readonly Counter<long> ReportOutcomes = Meter.CreateCounter<long>("report.outcomes");
    private static readonly Counter<long> ProviderOutcomes = Meter.CreateCounter<long>("provider.outcomes");

    public async Task ProcessAsync(string reportId, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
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
            var result = await PersistArtifactsAsync(report, await finished, cancellationToken);
            report.Modules[result.ModuleKey] = result;
            ProviderOutcomes.Add(1,
                new KeyValuePair<string, object?>("module", result.ModuleKey),
                new KeyValuePair<string, object?>("status", result.Status.ToString()));
            report.UpdatedAt = clock.UtcNow;
            await repository.SaveReportAsync(report, cancellationToken);
        }

        FinalizeReport(report);
        report.UpdatedAt = clock.UtcNow;
        await repository.SaveReportAsync(report, cancellationToken);
        ReportDuration.Record(stopwatch.Elapsed.TotalSeconds, new KeyValuePair<string, object?>("status", report.Status.ToString()));
        ReportOutcomes.Add(1, new KeyValuePair<string, object?>("status", report.Status.ToString()));
    }

    public async Task<ReportDocument> RetryModuleAsync(string reportId, string moduleKey, CancellationToken cancellationToken)
    {
        var report = await repository.GetReportForProcessingAsync(reportId, cancellationToken)
            ?? throw new KeyNotFoundException("Report not found.");
        var provider = _providers.SingleOrDefault(item => string.Equals(item.ModuleKey, moduleKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException("Report module not found.");
        var entitlement = await repository.GetEntitlementAsync(report.UserId, cancellationToken);
        using var retryConcurrency = new SemaphoreSlim(1, 1);
        report.Modules[provider.ModuleKey] = await PersistArtifactsAsync(report, await RunProviderAsync(
            provider, report.Site, entitlement, retryConcurrency, cancellationToken, cancellationToken), cancellationToken);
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
        CancellationToken cancellationToken,
        DateTimeOffset attemptedAt)
    {
        try
        {
            var result = await provider.GetAsync(site, cancellationToken);
            return result with
            {
                SourceAttemptedAt = result.SourceAttemptedAt ?? attemptedAt,
                DataFreshness = result.DataFreshness ?? (result.Status is ModuleStatus.Available or ModuleStatus.NoData
                    ? CivilSite.Core.DataFreshness.Live
                    : null)
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The source timed out.", "The upstream data source did not respond before the timeout.", true) with
            {
                DiagnosticCode = "provider_timeout",
                SourceAttemptedAt = attemptedAt
            };
        }
        catch (HttpRequestException exception)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The source is temporarily unavailable.",
                $"The provider request failed ({exception.GetType().Name}). Retry this source later.", true) with
            {
                DiagnosticCode = "provider_network_error",
                SourceAttemptedAt = attemptedAt
            };
        }
        catch (Exception exception) when (IsTransient(exception))
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The source timed out.", "The upstream data source did not respond before the timeout. Retry this source later.", true) with
            {
                DiagnosticCode = "provider_timeout",
                SourceAttemptedAt = attemptedAt
            };
        }
        catch (Exception exception)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.Failed,
                "The source response could not be processed.",
                $"The provider response failed validation ({exception.GetType().Name}).", false) with
            {
                DiagnosticCode = "provider_response_invalid",
                SourceAttemptedAt = attemptedAt
            };
        }
    }

    private static bool IsTransient(Exception exception) =>
        exception is TimeoutException
        || string.Equals(exception.GetType().FullName, "Polly.Timeout.TimeoutRejectedException", StringComparison.Ordinal)
        || (exception.InnerException is not null && IsTransient(exception.InnerException));

    private async Task<ModuleResult> RunProviderAsync(
        ISiteDataProvider provider,
        SiteSnapshot site,
        EntitlementDocument entitlement,
        SemaphoreSlim concurrency,
        CancellationToken providerToken,
        CancellationToken requestToken)
    {
        if (provider.RequiredPlan == PlanLevel.Pro && !commercePolicy.HasProAccess(entitlement, clock.UtcNow))
        {
            var definition = ModuleCatalog.Get(provider.ModuleKey);
            return new ModuleResult(provider.ModuleKey, ModuleStatus.NotEntitled,
                $"{definition.Title} is available on the Pro plan.", [], [], [],
                ["The provider was not called and no upstream quota was consumed."], false, 0,
                definition.ContextRadiusMiles, DiagnosticCode: "plan_required");
        }

        if (resultCache is not null)
        {
            try
            {
                var cached = await resultCache.GetAsync(provider.ModuleKey, site, providerToken);
                if (cached is not null)
                    return SanitizeLinks(cached with { DataFreshness = CivilSite.Core.DataFreshness.FreshCache });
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
            var attemptedAt = clock.UtcNow;
            var result = SanitizeLinks(await SafeGetAsync(provider, site, providerToken, attemptedAt));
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

                if (result.Status == ModuleStatus.TemporarilyUnavailable)
                {
                    try
                    {
                        var stale = await resultCache.GetStaleAsync(provider.ModuleKey, site, requestToken);
                        if (stale is not null)
                        {
                            var retrievedAt = stale.Evidence.Select(item => item.RetrievedAt).DefaultIfEmpty().Min();
                            var age = retrievedAt == default ? "an earlier retrieval" : $"{Math.Max(0, (clock.UtcNow - retrievedAt).TotalDays):0.#} days old";
                            return SanitizeLinks(stale with
                            {
                                Status = ModuleStatus.TemporarilyUnavailable,
                                Summary = $"The live source is unavailable; showing cached observations from {age}.",
                                Warnings = [.. stale.Warnings, .. result.Warnings, "Cached observations are historical evidence and must be verified against the current official source."],
                                Retryable = true,
                                DiagnosticCode = result.DiagnosticCode ?? "stale_cache_fallback",
                                SourceAttemptedAt = attemptedAt,
                                DataFreshness = CivilSite.Core.DataFreshness.StaleCache
                            });
                        }
                    }
                    catch when (!requestToken.IsCancellationRequested)
                    {
                        // A stale-cache lookup is optional and cannot hide the live failure.
                    }
                }
            }
            return result;
        }
        catch (OperationCanceledException) when (!requestToken.IsCancellationRequested)
        {
            return ModuleResult.Unavailable(provider.ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "The report time budget expired before this source completed.",
                "Retry this source from the completed partial report.", true) with
            {
                DiagnosticCode = "report_budget_expired",
                SourceAttemptedAt = clock.UtcNow
            };
        }
        finally
        {
            if (acquired)
            {
                concurrency.Release();
            }
        }
    }

    private async Task<ModuleResult> PersistArtifactsAsync(
        ReportDocument report,
        ModuleResult result,
        CancellationToken cancellationToken)
    {
        if (result.PendingArtifacts.Count == 0) return result;
        if (artifactStore is null)
            return result with { Warnings = [.. result.Warnings, "Evidence files could not be stored because artifact storage is unavailable."] };

        var references = new Dictionary<string, List<EvidenceArtifactReference>>(StringComparer.OrdinalIgnoreCase);
        var warnings = result.Warnings.ToList();
        foreach (var artifact in result.PendingArtifacts)
        {
            try
            {
                var artifactId = $"{result.ModuleKey}-{artifact.Id}";
                await artifactStore.SaveAsync(report.UserId, ArtifactKeys.Evidence(report.Id, artifactId),
                    artifact.Content, artifact.ContentType, cancellationToken);
                var reference = new EvidenceArtifactReference(
                    artifactId, artifact.Kind, artifact.ContentType,
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(artifact.Content)).ToLowerInvariant(),
                    artifact.Bounds, artifact.DatasetVersion, artifact.SourceUrl, artifact.RetrievedAt);
                if (!references.TryGetValue(artifact.ProviderId, out var providerReferences))
                    references[artifact.ProviderId] = providerReferences = [];
                providerReferences.Add(reference);
            }
            catch (Exception exception) when (exception is IOException or Azure.RequestFailedException)
            {
                warnings.Add($"Evidence artifact {result.ModuleKey}-{artifact.Id} could not be stored ({exception.GetType().Name}); normalized observations remain available.");
            }
        }

        var evidence = result.Evidence.Select(item => references.TryGetValue(item.ProviderId, out var additions)
            ? item with { Artifacts = [.. item.Artifacts ?? [], .. additions] }
            : item).ToArray();
        return result with { Evidence = evidence, Warnings = warnings, PendingArtifacts = [] };
    }

    private static ModuleResult SanitizeLinks(ModuleResult result)
    {
        var observations = result.Observations.Select(observation =>
            string.Equals(observation.ValueType, "link", StringComparison.OrdinalIgnoreCase)
                && !SourceLinkPolicy.IsApproved(observation.SourceRecordId)
                    ? observation with { SourceRecordId = null }
                    : observation).ToArray();
        var evidence = result.Evidence.Select(item => item with
        {
            SourceUrl = SourceLinkPolicy.IsApproved(item.SourceUrl) ? item.SourceUrl : string.Empty,
            Artifacts = item.Artifacts?.Select(artifact => artifact with
            {
                SourceUrl = SourceLinkPolicy.IsApproved(artifact.SourceUrl) ? artifact.SourceUrl : string.Empty
            }).ToArray()
        }).ToArray();
        var pendingArtifacts = result.PendingArtifacts.Select(artifact => artifact with
        {
            SourceUrl = SourceLinkPolicy.IsApproved(artifact.SourceUrl) ? artifact.SourceUrl : string.Empty
        }).ToArray();
        var subsources = result.Subsources?.Select(subsource => subsource with
        {
            SourceUrl = SourceLinkPolicy.IsApproved(subsource.SourceUrl) ? subsource.SourceUrl : string.Empty
        }).ToArray();
        return result with
        {
            Observations = observations,
            Evidence = evidence,
            PendingArtifacts = pendingArtifacts,
            Subsources = subsources
        };
    }
}
