using System.Text;
using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ReportExporterTests
{
    private static readonly ReportDocument Report = new()
    {
        Id = "1234567890abcdef",
        UserId = "user",
        ProjectId = "project",
        Site = new SiteSnapshot(29.7604, -95.3698, 1, "Houston test site", DateTimeOffset.UnixEpoch),
        Status = ReportStatus.Complete,
        CreatedAt = DateTimeOffset.UnixEpoch,
        UpdatedAt = DateTimeOffset.UnixEpoch,
        QuotaCredited = true,
        Modules = new Dictionary<string, ModuleResult>
        {
            ["terrain"] = new(
                "terrain", ModuleStatus.Available, "Terrain available.",
                [new Observation("center_elevation", "Center elevation", "14.3", "m", "number", 29.7604, -95.3698)],
                [new Evidence("usgs", "USGS", "https://example.test", DateTimeOffset.UnixEpoch, new string('a', 64), null, "US", "Screening only")],
                [], [], false, 25, DiagnosticCode: "live_ok", SourceAttemptedAt: DateTimeOffset.UnixEpoch, DataFreshness: DataFreshness.Live)
        }
    };

    [Fact]
    public void ToPdf_ReturnsPdfDocument()
    {
        var bytes = new ReportExporter().ToPdf(Report, true);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(bytes));
        Assert.Contains("FREE PLAN", Encoding.ASCII.GetString(bytes));
    }

    [Fact]
    public void ToCsv_IncludesObservationAndSource()
    {
        var csv = Encoding.UTF8.GetString(new ReportExporter().ToCsv(Report));
        Assert.Contains("center_elevation", csv);
        Assert.Contains("USGS", csv);
        Assert.Contains("diagnostic_code,source_attempted_at,data_freshness", csv);
        Assert.Contains("live_ok", csv);
    }

    [Fact]
    public void ToGeoJson_IncludesSiteAndLocatedObservation()
    {
        var geoJson = Encoding.UTF8.GetString(new ReportExporter().ToGeoJson(Report));
        Assert.Contains("FeatureCollection", geoJson);
        Assert.Contains("center_elevation", geoJson);
    }

    [Fact]
    public void ToPrintableHtml_EmbedsProCompanyLogo()
    {
        var html = Encoding.UTF8.GetString(new ReportExporter().ToPrintableHtml(
            Report,
            false,
            new BrandingAsset(new byte[] { 0x89, 0x50, 0x4e, 0x47 }, "image/png"),
            new BrandingAsset(new byte[] { 0x89, 0x50, 0x4e, 0x47 }, "image/png"),
            [new ReportArtifactAsset("terrain", new EvidenceArtifactReference("map", "land-cover-map", "image/png", new string('b', 64), null, "v1", "https://example.test/map", DateTimeOffset.UnixEpoch), new byte[] { 0x89, 0x50, 0x4e, 0x47 }, "image/png")]));
        Assert.Contains("class=\"company-logo\"", html);
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains("class=\"site-map\"", html);
        Assert.Contains("class=\"evidence-image\"", html);
        Assert.DoesNotContain("FREE SCREENING REPORT", html);
    }
}
