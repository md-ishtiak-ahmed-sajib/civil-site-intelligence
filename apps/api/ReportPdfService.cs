using System.Net.Http.Headers;
using CivilSite.Core;

namespace CivilSite.Api;

public sealed class ReportPdfService(
    HttpClient client,
    IConfiguration configuration,
    IReportExporter exporter,
    IArtifactStore artifacts,
    AzureMapsStaticImageService maps)
{
    public async Task<byte[]> CreateAsync(string userId, ReportDocument report, bool watermark, CancellationToken cancellationToken)
    {
        var logo = watermark ? null : await artifacts.GetAsync(userId, "branding/logo", cancellationToken);
        var branding = logo is null ? null : new BrandingAsset(logo.Content, logo.ContentType);
        var renderer = configuration["PdfRenderer:BaseUrl"];
        byte[] pdf;
        if (string.IsNullOrWhiteSpace(renderer))
        {
            pdf = exporter.ToPdf(report, watermark);
        }
        else
        {
            var siteMap = await maps.GetAsync(report.Site, cancellationToken);
            using var content = new ByteArrayContent(exporter.ToPrintableHtml(report, watermark, branding, siteMap));
            content.Headers.ContentType = new MediaTypeHeaderValue("text/html") { CharSet = "utf-8" };
            using var response = await client.PostAsync(new Uri(new Uri(renderer.TrimEnd('/') + "/"), "render"), content, cancellationToken);
            response.EnsureSuccessStatusCode();
            pdf = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (pdf.Length < 5 || !pdf.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
                throw new InvalidOperationException("The PDF renderer returned an invalid document.");
        }

        await artifacts.SaveAsync(userId, $"reports/{report.Id}/report.pdf", pdf, "application/pdf", cancellationToken);
        return pdf;
    }
}
