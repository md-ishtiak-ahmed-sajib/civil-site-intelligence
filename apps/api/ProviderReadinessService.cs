using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Api;

public sealed class ProviderReadinessService(
    IConfiguration configuration,
    ProviderOptions providerOptions,
    IDbContextFactory<CivilSiteDbContext> contextFactory,
    IReportRepository repository,
    IClock clock,
    CommercePolicy commercePolicy)
{
    public async Task<IReadOnlyList<ProviderReadinessInfo>> GetAsync(string userId, CancellationToken cancellationToken)
    {
        var entitlement = await repository.GetEntitlementAsync(userId, cancellationToken);
        var reports = await repository.ListReportsAsync(userId, cancellationToken);
        var latestModules = reports.OrderByDescending(report => report.CreatedAt).FirstOrDefault()?.Modules;

        await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
        var nbiLoaded = await database.NbiBridges.AsNoTracking().AnyAsync(cancellationToken);
        var localSourceKeys = UsSourceContractCatalog.All(providerOptions).Select(item => item.Key).ToArray();
        var approvedLocalContracts = await database.SourceContractChecks.AsNoTracking()
            .CountAsync(item => item.Status == "approved" && localSourceKeys.Contains(item.SourceKey), cancellationToken);

        var readiness = new List<ProviderReadinessInfo>();
        foreach (var provider in ModuleCatalog.ProviderInfo().OrderBy(item => item.SortOrder))
        {
            if (provider.RequiredPlan == PlanLevel.Pro && !commercePolicy.HasProAccess(entitlement, clock.UtcNow))
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.PlanRequired,
                    "This source is not called on the Free plan.", "Upgrade to Pro to run this source."));
                continue;
            }

            if (provider.Module == "air_quality" && string.IsNullOrWhiteSpace(configuration["Providers:AirNowApiKey"]))
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.ConfigurationRequired,
                    "An EPA AirNow API key is not configured.", "Add Providers__AirNowApiKey, then restart the API."));
                continue;
            }
            if (provider.Module == "solar_resource" && string.IsNullOrWhiteSpace(configuration["Providers:NrelApiKey"]))
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.ConfigurationRequired,
                    "An NLR Developer Network API key is not configured.", "Add Providers__NrelApiKey, then restart the API."));
                continue;
            }
            if (provider.Module == "conditions" && string.IsNullOrWhiteSpace(configuration["Providers:NwsUserAgent"]))
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.ConfigurationRequired,
                    "The required NWS contact User-Agent is not configured.", "Set Providers__NwsUserAgent to the documented product/contact value."));
                continue;
            }
            if (provider.Module == "transportation" && !nbiLoaded)
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.DatasetRequired,
                    "The official annual FHWA NBI/SNBI snapshot has not been imported.", "Download the current official file and run CivilSite.NbiIngest with schema approval."));
                continue;
            }
            if (provider.Module == "local_context" && approvedLocalContracts == 0)
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.ApprovalRequired,
                    "No local source schema has been approved on this installation.", "Run a pilot report, review the observed schema, and approve it with CivilSite.SourceContracts."));
                continue;
            }

            if (latestModules?.GetValueOrDefault(provider.Module) is { Status: ModuleStatus.TemporarilyUnavailable or ModuleStatus.Failed } latest)
            {
                readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.NetworkDegraded,
                    "The most recent report could not obtain a current response from this source.", latest.Retryable ? "Retry this module from the report." : "Review the source contract and server logs using the correlation ID."));
                continue;
            }

            readiness.Add(new(provider.Module, provider.Title, ProviderReadinessState.Ready,
                "The source is entitled and its required local configuration is present."));
        }

        readiness.Add(string.IsNullOrWhiteSpace(configuration["AzureMaps:ClientId"])
            ? new ProviderReadinessInfo("azure_maps", "Interactive map", ProviderReadinessState.ConfigurationRequired,
                "Azure Maps browser access is not configured.", "Set AzureMaps__ClientId and sign in with an Azure identity that can request Maps tokens.")
            : new ProviderReadinessInfo("azure_maps", "Interactive map", ProviderReadinessState.Ready,
                "Azure Maps browser configuration is present."));

        return readiness;
    }
}
