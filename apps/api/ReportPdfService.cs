using System.Net.Http.Headers;
using CivilSite.Core;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace CivilSite.Api;

public sealed class ReportPdfService(
    HttpClient client,
    IConfiguration configuration,
    IReportExporter exporter,
    IArtifactStore artifacts,
    AzureMapsStaticImageService maps)
{
    private static readonly Meter Meter = new("CivilSiteIntelligence.Pdf");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("pdf.duration", "s");
    private static readonly Counter<long> Outcomes = Meter.CreateCounter<long>("pdf.outcomes");

    public async Task<byte[]> CreateAsync(string userId, ReportDocument report, bool watermark, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var logo = watermark ? null : await artifacts.GetAsync(userId, "branding/logo", cancellationToken);
        var branding = logo is null ? null : new BrandingAsset(logo.Content, logo.ContentType);
        var evidenceAssets = await LoadEvidenceAssetsAsync(userId, report, cancellationToken);
        var renderer = configuration["PdfRenderer:BaseUrl"];
        byte[] pdf;
        if (string.IsNullOrWhiteSpace(renderer))
        {
            pdf = exporter.ToPdf(report, watermark);
        }
        else
        {
            var storedMap = await maps.GetOrCreateAsync(userId, report, cancellationToken);
            var siteMap = storedMap?.AsBrandingAsset();
            using var content = new ByteArrayContent(exporter.ToPrintableHtml(report, watermark, branding, siteMap, evidenceAssets));
            content.Headers.ContentType = new MediaTypeHeaderValue("text/html") { CharSet = "utf-8" };
            using var response = await client.PostAsync(new Uri(new Uri(renderer.TrimEnd('/') + "/"), "render"), content, cancellationToken);
            response.EnsureSuccessStatusCode();
            pdf = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (pdf.Length < 5 || !pdf.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
                throw new InvalidOperationException("The PDF renderer returned an invalid document.");
        }

        await artifacts.SaveAsync(userId, $"reports/{report.Id}/report.pdf", pdf, "application/pdf", cancellationToken);
        Duration.Record(stopwatch.Elapsed.TotalSeconds);
        Outcomes.Add(1, new KeyValuePair<string, object?>("renderer", string.IsNullOrWhiteSpace(renderer) ? "fallback" : "playwright"));
        return pdf;
    }

    public async Task<IReadOnlyList<ReportArtifactAsset>> LoadEvidenceAssetsAsync(string userId, ReportDocument report, CancellationToken cancellationToken)
    {
        var output = new List<ReportArtifactAsset>();
        foreach (var module in report.Modules.Values)
        foreach (var reference in module.Evidence.SelectMany(item => item.Artifacts ?? []))
        {
            var stored = await artifacts.GetAsync(userId, ArtifactKeys.Evidence(report.Id, reference.Id), cancellationToken);
            if (stored is null) continue;
            var checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stored.Content)).ToLowerInvariant();
            if (!string.Equals(checksum, reference.Sha256, StringComparison.Ordinal))
                throw new InvalidOperationException($"Evidence artifact {reference.Id} failed its SHA-256 integrity check.");
            output.Add(new ReportArtifactAsset(module.ModuleKey, reference, stored.Content, reference.ContentType));
        }
        return output;
    }
}
