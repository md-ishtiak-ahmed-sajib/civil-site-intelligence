using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class ReportExporter : IReportExporter
{
    public byte[] ToCsv(ReportDocument report)
    {
        var output = new StringBuilder("module,status,key,label,value,unit,distance_miles,observed_at,valid_through,source_effective_date,source_record_id,provider,retrieved_at,source_url,context_radius_miles,coverage,response_sha256,dataset_version,schema_checksum,artifact_ids,artifact_sha256,disclaimer,diagnostic_code,source_attempted_at,data_freshness\r\n");
        foreach (var module in report.Modules.Values.OrderBy(value => value.ModuleKey))
        {
            var evidence = module.Evidence.FirstOrDefault();
            var observations = module.Observations.Count == 0
                ? [new Observation("", "Module status", module.Summary)]
                : module.Observations;
            foreach (var observation in observations)
            {
                output.AppendLine(string.Join(',', new[]
                {
                    Csv(module.ModuleKey), Csv(module.Status.ToString()), Csv(observation.Key), Csv(observation.Label),
                    Csv(observation.Value), Csv(observation.Unit), Csv(observation.DistanceMiles?.ToString("F3", CultureInfo.InvariantCulture)),
                    Csv(observation.ObservedAt?.ToString("O", CultureInfo.InvariantCulture)), Csv(observation.ValidThrough?.ToString("O", CultureInfo.InvariantCulture)),
                    Csv(observation.SourceEffectiveDate), Csv(observation.SourceRecordId), Csv(evidence?.ProviderName),
                    Csv(evidence?.RetrievedAt.ToString("O", CultureInfo.InvariantCulture)), Csv(evidence?.SourceUrl),
                    Csv(module.ContextRadiusMiles?.ToString("G", CultureInfo.InvariantCulture)), Csv(evidence?.CoverageNote),
                    Csv(evidence?.ResponseSha256), Csv(evidence?.DatasetVersion), Csv(evidence?.SchemaChecksum),
                    Csv(evidence?.Artifacts is null ? null : string.Join(';', evidence.Artifacts.Select(item => item.Id))),
                    Csv(evidence?.Artifacts is null ? null : string.Join(';', evidence.Artifacts.Select(item => item.Sha256))),
                    Csv(evidence?.Disclaimer ?? ModuleCatalog.Get(module.ModuleKey).Disclaimer), Csv(module.DiagnosticCode),
                    Csv(module.SourceAttemptedAt?.ToString("O", CultureInfo.InvariantCulture)), Csv(module.DataFreshness?.ToString())
                }));
            }
            foreach (var additionalEvidence in module.Evidence.Skip(1))
            {
                output.AppendLine(string.Join(',', new[]
                {
                    Csv(module.ModuleKey), Csv(module.Status.ToString()), Csv("__evidence__"), Csv(additionalEvidence.ProviderName),
                    Csv(module.Summary), Csv(null), Csv(null), Csv(null), Csv(null), Csv(additionalEvidence.EffectiveDate), Csv(null),
                    Csv(additionalEvidence.ProviderName), Csv(additionalEvidence.RetrievedAt.ToString("O", CultureInfo.InvariantCulture)),
                    Csv(additionalEvidence.SourceUrl), Csv(module.ContextRadiusMiles?.ToString("G", CultureInfo.InvariantCulture)),
                    Csv(additionalEvidence.CoverageNote), Csv(additionalEvidence.ResponseSha256), Csv(additionalEvidence.DatasetVersion),
                    Csv(additionalEvidence.SchemaChecksum),
                    Csv(additionalEvidence.Artifacts is null ? null : string.Join(';', additionalEvidence.Artifacts.Select(item => item.Id))),
                    Csv(additionalEvidence.Artifacts is null ? null : string.Join(';', additionalEvidence.Artifacts.Select(item => item.Sha256))),
                    Csv(additionalEvidence.Disclaimer), Csv(module.DiagnosticCode),
                    Csv(module.SourceAttemptedAt?.ToString("O", CultureInfo.InvariantCulture)), Csv(module.DataFreshness?.ToString())
                }));
            }
        }

        return Encoding.UTF8.GetBytes(output.ToString());
    }

    public byte[] ToGeoJson(ReportDocument report)
    {
        var features = new List<object>
        {
            new
            {
                type = "Feature",
                geometry = new { type = "Point", coordinates = new[] { report.Site.Longitude, report.Site.Latitude } },
                properties = new
                {
                    kind = "site",
                    reportId = report.Id,
                    address = report.Site.NormalizedAddress,
                    radiusMiles = report.Site.RadiusMiles,
                    generatedAt = report.CreatedAt
                }
            }
        };

        foreach (var module in report.Modules.Values)
        {
            features.Add(new
            {
                type = "Feature",
                geometry = (object?)null,
                properties = new
                {
                    kind = "module_status",
                    module = module.ModuleKey,
                    status = module.Status.ToString(),
                    module.Summary,
                    module.ContextRadiusMiles,
                    module.DiagnosticCode,
                    module.SourceAttemptedAt,
                    module.DataFreshness,
                    disclaimer = ModuleCatalog.Get(module.ModuleKey).Disclaimer,
                    sources = module.Evidence.Select(item => new { item.ProviderId, item.ProviderName, item.SourceUrl, item.RetrievedAt, item.EffectiveDate, item.CoverageNote, item.ResponseSha256, item.DatasetVersion, item.SchemaChecksum, item.Artifacts })
                }
            });
            foreach (var observation in module.Observations.Where(value => value.Geometry.HasValue || value.Latitude.HasValue && value.Longitude.HasValue))
            {
                object geometry = observation.Geometry.HasValue
                    ? observation.Geometry.Value
                    : new { type = "Point", coordinates = new[] { observation.Longitude!.Value, observation.Latitude!.Value } };
                features.Add(new
                {
                    type = "Feature",
                    geometry,
                    properties = new
                    {
                        kind = "observation",
                        module = module.ModuleKey,
                        status = module.Status.ToString(),
                        observation.Key,
                        observation.Label,
                        observation.Value,
                        observation.Unit,
                        observation.DistanceMiles,
                        observation.ObservedAt,
                        observation.ValidThrough,
                        observation.SourceEffectiveDate,
                        observation.SourceRecordId
                    }
                });
            }
        }

        return JsonSerializer.SerializeToUtf8Bytes(new { type = "FeatureCollection", features }, new JsonSerializerOptions { WriteIndented = true });
    }

    public byte[] ToPrintableHtml(ReportDocument report, bool watermark, BrandingAsset? branding = null, BrandingAsset? siteMap = null,
        IReadOnlyList<ReportArtifactAsset>? evidenceArtifacts = null)
    {
        var output = new StringBuilder();
        output.Append("<!doctype html><html><head><meta charset=\"utf-8\"><style>");
        output.Append("@page{size:Letter;margin:.65in}body{font:10pt 'Segoe UI',sans-serif;color:#18342b}.report-brand{display:flex;align-items:center;justify-content:space-between;gap:24px}.company-logo{display:block;max-width:170px;max-height:58px;object-fit:contain}.site-map,.evidence-image{width:100%;max-height:285px;display:block;object-fit:contain;border:1px solid #cddbd5;border-radius:5px}.map-frame,.evidence-figure{position:relative;margin:14px 0;break-inside:avoid}.map-pin{position:absolute;left:50%;top:50%;width:16px;height:16px;transform:translate(-50%,-50%);border:4px solid white;border-radius:50%;background:#145b43;box-shadow:0 2px 6px #0008}.map-frame figcaption,.evidence-figure figcaption{margin-top:4px;color:#5b6f68;font-size:8pt}h1{font-size:24pt;margin:0}h2{font-size:15pt;border-bottom:2px solid #d6f36b;padding-bottom:5px}table{width:100%;border-collapse:collapse}td{padding:5px;border-bottom:1px solid #d9e2de;vertical-align:top}.meta{color:#5b6f68}.status{font-weight:700}.warning{background:#fff8df;padding:10px;border-left:4px solid #c39100}.evidence{font-size:8pt;word-break:break-all}.watermark{position:fixed;inset:42% 0;text-align:center;transform:rotate(-30deg);font-size:52pt;color:#12473418;z-index:-1}section{break-inside:avoid;margin-top:20px}</style></head><body>");
        if (watermark)
        {
            output.Append("<div class=\"watermark\">FREE SCREENING REPORT</div>");
        }
        output.Append("<div class=\"report-brand\"><div><h1>Civil Site Intelligence</h1>");
        output.Append($"<p class=\"meta\">Preliminary site screening report · {Html(report.CreatedAt.ToString("MMMM d, yyyy HH:mm 'UTC'", CultureInfo.InvariantCulture))}</p></div>");
        if (branding is not null && branding.Content.Length > 0 && branding.ContentType is "image/png" or "image/jpeg")
        {
            output.Append($"<img class=\"company-logo\" alt=\"Company logo\" src=\"data:{branding.ContentType};base64,{Convert.ToBase64String(branding.Content)}\">");
        }
        output.Append("</div>");
        output.Append($"<p><strong>{Html(report.Site.NormalizedAddress ?? "Selected coordinates")}</strong><br>{report.Site.Latitude:F6}, {report.Site.Longitude:F6} · {report.Site.RadiusMiles:G} mile radius</p>");
        if (siteMap is not null && siteMap.Content.Length > 0 && siteMap.ContentType.StartsWith("image/", StringComparison.Ordinal))
        {
            output.Append($"<figure class=\"map-frame\"><img class=\"site-map\" alt=\"Static map centered on the selected site\" src=\"data:{Html(siteMap.ContentType)};base64,{Convert.ToBase64String(siteMap.Content)}\"><span class=\"map-pin\"></span><figcaption>Azure Maps · map centered on the selected site · screening radius {report.Site.RadiusMiles:G} mile(s)</figcaption></figure>");
        }
        output.Append("<div class=\"warning\"><strong>Important limitation:</strong> Preliminary screening only. This report is not a survey, design, environmental due diligence, flood determination, or professional advice.</div>");
        foreach (var module in report.Modules.Values.OrderBy(value => value.ModuleKey))
        {
            var definition = ModuleCatalog.Get(module.ModuleKey);
            output.Append($"<section><h2>{Html(ToTitle(module.ModuleKey))}</h2><p><span class=\"status\">{Html(module.Status.ToString())}</span> — {Html(module.Summary)}</p>");
            if (module.ContextRadiusMiles.HasValue) output.Append($"<p class=\"meta\">Context radius: {module.ContextRadiusMiles.Value:G} miles</p>");
            if (module.SourceAttemptedAt.HasValue || module.DataFreshness.HasValue || !string.IsNullOrWhiteSpace(module.DiagnosticCode))
                output.Append($"<p class=\"meta\">Source attempt: {Html(module.SourceAttemptedAt?.ToString("O", CultureInfo.InvariantCulture))} · data: {Html(module.DataFreshness?.ToString())} · diagnostic: {Html(module.DiagnosticCode)}</p>");
            output.Append($"<p class=\"meta\"><strong>Module limitation:</strong> {Html(definition.Disclaimer)}</p>");
            output.Append("<table>");
            foreach (var observation in module.Observations)
            {
                var timing = observation.ObservedAt.HasValue ? $"<br><small>Observed {Html(observation.ObservedAt.Value.ToString("O", CultureInfo.InvariantCulture))}</small>" : string.Empty;
                output.Append($"<tr><td>{Html(observation.Label)}</td><td><strong>{Html(observation.Value)}</strong> {Html(observation.Unit)}{timing}</td></tr>");
            }
            output.Append("</table>");
            foreach (var flag in module.Flags)
            {
                output.Append($"<p class=\"warning\"><strong>{Html(flag.Title)}:</strong> {Html(flag.Explanation)}</p>");
            }
            foreach (var artifact in evidenceArtifacts?.Where(item => item.ModuleKey == module.ModuleKey) ?? [])
            {
                if (!artifact.ContentType.StartsWith("image/", StringComparison.Ordinal)) continue;
                output.Append($"<figure class=\"evidence-figure\"><img class=\"evidence-image\" alt=\"{Html(artifact.Reference.Kind)} evidence\" src=\"data:{Html(artifact.ContentType)};base64,{Convert.ToBase64String(artifact.Content)}\"><figcaption>{Html(artifact.Reference.Kind)} · dataset {Html(artifact.Reference.DatasetVersion)} · SHA-256 {Html(artifact.Reference.Sha256)}</figcaption></figure>");
            }
            if (module.Subsources is { Count: > 0 })
            {
                foreach (var source in module.Subsources) output.Append($"<p class=\"meta\"><strong>{Html(source.Name)}</strong> — {Html(source.Status.ToString())}: {Html(source.Summary)}</p>");
            }
            foreach (var evidence in module.Evidence)
            {
                output.Append($"<p class=\"evidence\"><strong>{Html(evidence.ProviderName)}</strong><br>Retrieved {Html(evidence.RetrievedAt.ToString("O", CultureInfo.InvariantCulture))}<br>{Html(evidence.SourceUrl)}<br>SHA-256: {Html(evidence.ResponseSha256)}<br>{Html(evidence.Disclaimer)}</p>");
            }
            output.Append("</section>");
        }
        output.Append("</body></html>");
        return Encoding.UTF8.GetBytes(output.ToString());
    }

    public byte[] ToPdf(ReportDocument report, bool watermark)
    {
        var lines = BuildTextLines(report, watermark).SelectMany(Wrap).ToArray();
        var pages = lines.Chunk(48).ToArray();
        var objects = new List<string>();
        var pageObjectNumbers = new List<int>();

        objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objects.Add(string.Empty);
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>");

        foreach (var pageLines in pages)
        {
            var pageNumber = objects.Count + 1;
            var contentNumber = pageNumber + 1;
            pageObjectNumbers.Add(pageNumber);
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentNumber} 0 R >>");
            var stream = new StringBuilder("BT\n/F1 9 Tf\n50 742 Td\n12 TL\n");
            foreach (var line in pageLines)
            {
                stream.Append('(').Append(PdfEscape(line)).Append(") Tj\nT*\n");
            }
            stream.Append("ET");
            var content = stream.ToString();
            objects.Add($"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream");
        }

        objects[1] = $"<< /Type /Pages /Kids [{string.Join(' ', pageObjectNumbers.Select(number => $"{number} 0 R"))}] /Count {pageObjectNumbers.Count} >>";
        return BuildPdf(objects);
    }

    private static IEnumerable<string> BuildTextLines(ReportDocument report, bool watermark)
    {
        yield return "CIVIL SITE INTELLIGENCE — PRELIMINARY SITE SCREENING";
        if (watermark)
        {
            yield return "FREE PLAN — WATERMARKED REPORT";
        }
        yield return $"Report: {report.Id}";
        yield return $"Site: {report.Site.NormalizedAddress ?? "Selected coordinates"}";
        yield return $"Coordinates: {report.Site.Latitude:F6}, {report.Site.Longitude:F6}";
        yield return $"Radius: {report.Site.RadiusMiles:G} mile(s)";
        yield return $"Generated: {report.CreatedAt:O}";
        yield return string.Empty;
        yield return "LIMITATION: Preliminary screening only. Not a survey, design, environmental due diligence, flood determination, or professional advice.";
        foreach (var module in report.Modules.Values.OrderBy(value => value.ModuleKey))
        {
            var definition = ModuleCatalog.Get(module.ModuleKey);
            yield return string.Empty;
            yield return $"{ToTitle(module.ModuleKey).ToUpperInvariant()} — {module.Status}";
            yield return module.Summary;
            if (module.ContextRadiusMiles.HasValue) yield return $"Context radius: {module.ContextRadiusMiles.Value:G} miles";
            if (module.SourceAttemptedAt.HasValue) yield return $"Source attempted: {module.SourceAttemptedAt.Value:O}";
            if (module.DataFreshness.HasValue) yield return $"Data freshness: {module.DataFreshness}";
            if (!string.IsNullOrWhiteSpace(module.DiagnosticCode)) yield return $"Diagnostic: {module.DiagnosticCode}";
            yield return $"Module limitation: {definition.Disclaimer}";
            foreach (var observation in module.Observations)
            {
                yield return $"• {observation.Label}: {observation.Value}{(string.IsNullOrWhiteSpace(observation.Unit) ? string.Empty : $" {observation.Unit}")}";
                if (observation.ObservedAt.HasValue) yield return $"  Observed: {observation.ObservedAt.Value:O}";
            }
            foreach (var flag in module.Flags)
            {
                yield return $"ATTENTION — {flag.Title}: {flag.Explanation}";
            }
            foreach (var evidence in module.Evidence)
            {
                yield return $"Source: {evidence.ProviderName} | Retrieved: {evidence.RetrievedAt:O}";
                yield return evidence.SourceUrl;
                yield return $"SHA-256: {evidence.ResponseSha256}";
                if (!string.IsNullOrWhiteSpace(evidence.DatasetVersion)) yield return $"Dataset version: {evidence.DatasetVersion}";
                foreach (var artifact in evidence.Artifacts ?? []) yield return $"Evidence artifact: {artifact.Id} | SHA-256: {artifact.Sha256}";
            }
        }
    }

    private static IEnumerable<string> Wrap(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            yield return string.Empty;
            yield break;
        }
        for (var index = 0; index < value.Length; index += 92)
        {
            yield return value.Substring(index, Math.Min(92, value.Length - index));
        }
    }

    private static byte[] BuildPdf(IReadOnlyList<string> objects)
    {
        using var stream = new MemoryStream();
        using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, true) { NewLine = "\n" };
        writer.WriteLine("%PDF-1.4");
        writer.Flush();
        var offsets = new List<long> { 0 };
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(stream.Position);
            writer.WriteLine($"{index + 1} 0 obj");
            writer.WriteLine(objects[index]);
            writer.WriteLine("endobj");
            writer.Flush();
        }
        var xref = stream.Position;
        writer.WriteLine($"xref\n0 {objects.Count + 1}\n0000000000 65535 f ");
        foreach (var offset in offsets.Skip(1))
        {
            writer.WriteLine($"{offset:0000000000} 00000 n ");
        }
        writer.WriteLine($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        writer.Flush();
        return stream.ToArray();
    }

    private static string PdfEscape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
    private static string Csv(string? value) => $"\"{(value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    private static string Html(string? value) => System.Net.WebUtility.HtmlEncode(value ?? string.Empty);
    private static string ToTitle(string value) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(value.Replace('_', ' '));
}
