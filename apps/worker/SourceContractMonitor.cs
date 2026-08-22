using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Worker;

public sealed class SourceContractMonitor(
    HttpClient client,
    ProviderOptions options,
    IDbContextFactory<CivilSiteDbContext> contextFactory,
    IConfiguration configuration,
    ILogger<SourceContractMonitor> logger) : BackgroundService
{
    private static readonly Meter Meter = new("CivilSiteIntelligence.SourceContracts");
    private static readonly Counter<long> SchemaChanges = Meter.CreateCounter<long>("source.schema_changes");
    private static readonly Counter<long> CheckFailures = Meter.CreateCounter<long>("source.contract_failures");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("SourceMonitoring:Enabled", false)) return;
        var interval = TimeSpan.FromHours(Math.Max(1, configuration.GetValue("SourceMonitoring:IntervalHours", 168)));
        while (!stoppingToken.IsCancellationRequested)
        {
            await CheckAllAsync(stoppingToken);
            await Task.Delay(interval, stoppingToken);
        }
    }

    internal async Task CheckAllAsync(CancellationToken cancellationToken)
    {
        var definitions = UsSourceContractCatalog.All(options)
            .Where(source => source.Kind != "imported")
            .Select(source => (source.Key, Endpoint: MetadataEndpoint(source), source.DatasetVersion))
            .Append((Key: "annual_nlcd", Endpoint: $"{options.AnnualNlcdLandCoverWmsUrl}?service=WMS&request=GetCapabilities", DatasetVersion: "Annual NLCD CU C1.2"))
            .Append((Key: "noaa_ncei_normals", Endpoint: $"{options.NceiApiUrl.TrimEnd('/')}/search/v1/data?dataset=normals-monthly-1991-2020&bbox=30,-96,29,-95&dataTypes=MLY-PRCP-NORMAL&limit=1&offset=0", DatasetVersion: "1991-2020"))
            .DistinctBy(item => item.Key)
            .ToArray();
        using var concurrency = new SemaphoreSlim(4, 4);
        await Task.WhenAll(definitions.Select(async definition =>
        {
            await concurrency.WaitAsync(cancellationToken);
            try { await CheckAsync(definition.Key, definition.Endpoint, definition.DatasetVersion, cancellationToken); }
            finally { concurrency.Release(); }
        }));
    }

    private async Task CheckAsync(string sourceKey, string endpoint, string? datasetVersion, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence-SourceMonitor/1.0");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            response.EnsureSuccessStatusCode();
            var observed = SchemaChecksum(content);
            await using var database = await contextFactory.CreateDbContextAsync(cancellationToken);
            var check = await database.SourceContractChecks.FindAsync([sourceKey], cancellationToken);
            if (check is null)
            {
                database.SourceContractChecks.Add(new SourceContractCheckEntity
                {
                    SourceKey = sourceKey, Endpoint = endpoint, DatasetVersion = datasetVersion,
                    SchemaChecksum = observed, Status = "pending_approval", Message = $"Observed baseline from {UsSourceContractCatalog.Version}; manual approval is required.",
                    CheckedAt = DateTimeOffset.UtcNow
                });
            }
            else if (!string.Equals(check.SchemaChecksum, observed, StringComparison.Ordinal))
            {
                check.Status = "schema_changed";
                check.Message = $"Observed schema {observed} differs from approved schema {check.SchemaChecksum}. Manual review is required.";
                check.CheckedAt = DateTimeOffset.UtcNow;
                SchemaChanges.Add(1, new KeyValuePair<string, object?>("source", sourceKey));
                logger.LogError("Source schema changed for {SourceKey}. Approved {Approved}; observed {Observed}.", sourceKey, check.SchemaChecksum, observed);
            }
            else if (!string.Equals(check.Status, "pending_approval", StringComparison.OrdinalIgnoreCase))
            {
                check.Endpoint = endpoint; check.DatasetVersion = datasetVersion; check.Status = "approved";
                check.Message = "Schema matches the approved source contract."; check.CheckedAt = DateTimeOffset.UtcNow;
            }
            else
            {
                check.Endpoint = endpoint; check.DatasetVersion = datasetVersion;
                check.Message = "Observed schema is stable but still requires manual source-contract approval.";
                check.CheckedAt = DateTimeOffset.UtcNow;
            }
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            CheckFailures.Add(1, new KeyValuePair<string, object?>("source", sourceKey));
            logger.LogError(exception, "Source contract check failed for {SourceKey} at {Endpoint}.", sourceKey, endpoint);
        }
    }

    private static string MetadataEndpoint(UsSourceContractDefinition source) => source.Kind switch
    {
        "socrata" => $"{source.Endpoint.TrimEnd('/')}/api/views/{source.DatasetId}.json",
        _ when source.Endpoint.EndsWith("/query", StringComparison.OrdinalIgnoreCase) => source.Endpoint[..^6] + "?f=json",
        _ => source.Endpoint.TrimEnd('/') + "?f=json"
    };

    private static string SchemaChecksum(string content)
    {
        IEnumerable<string> fields;
        if (content.TrimStart().StartsWith('<'))
        {
            var xml = XDocument.Parse(content);
            fields = xml.Descendants().Where(element => element.Name.LocalName is "Name" or "Dimension")
                .Select(element => $"{element.Name.LocalName}:{element.Value.Trim()}");
        }
        else
        {
            using var document = JsonDocument.Parse(content);
            fields = JsonSchema(document.RootElement);
        }
        var material = string.Join('|', fields.Order(StringComparer.OrdinalIgnoreCase));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }

    private static IEnumerable<string> JsonSchema(JsonElement root)
    {
        var collection = root.TryGetProperty("fields", out var arcFields) ? arcFields
            : root.TryGetProperty("columns", out var socrataFields) ? socrataFields
            : default;
        if (collection.ValueKind == JsonValueKind.Array)
        {
            foreach (var field in collection.EnumerateArray())
                yield return $"{Text(field, "name") ?? Text(field, "fieldName")}:{Text(field, "type") ?? Text(field, "dataTypeName")}";
            yield break;
        }
        foreach (var property in root.EnumerateObject()) yield return $"root:{property.Name}:{property.Value.ValueKind}";
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) ? value.ToString() : null;
}
