using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class NrelSolarResourceProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    private static readonly string[] MonthNames =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    public string ModuleKey => "solar_resource";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.NrelApiKey))
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "NLR solar resource is not configured.",
                "A production NLR Developer Network API key must be stored server-side before this module can run.", true) with
            {
                DiagnosticCode = "configuration_required"
            };
        }

        var tilt = Math.Clamp(Math.Abs(site.Latitude), 0, 90);
        var publicParameters = new Dictionary<string, string>
        {
            ["azimuth"] = "180",
            ["system_capacity"] = "1",
            ["losses"] = "0",
            ["array_type"] = "0",
            ["module_type"] = "0",
            ["tilt"] = tilt.ToString("F2", CultureInfo.InvariantCulture),
            ["lat"] = site.Latitude.ToString("F6", CultureInfo.InvariantCulture),
            ["lon"] = site.Longitude.ToString("F6", CultureInfo.InvariantCulture)
        };
        var publicUrl = $"{options.NrelPvWattsUrl}?{ProviderSupport.Query(publicParameters)}";
        var requestParameters = new Dictionary<string, string>(publicParameters) { ["api_key"] = options.NrelApiKey };
        var requestUrl = $"{options.NrelPvWattsUrl}?{ProviderSupport.Query(requestParameters)}";
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence/0.2");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"NLR PVWatts returned HTTP {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(content);
        if (!document.RootElement.TryGetProperty("outputs", out var outputs)
            || !outputs.TryGetProperty("solrad_monthly", out var monthly)
            || monthly.ValueKind != JsonValueKind.Array)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.NoData,
                "NLR returned no solar-resource series for this point.",
                "The absence of modeled resource output is not a solar-suitability conclusion.");
        }

        var observations = new List<Observation>
        {
            new("reference_geometry", "Reference plane", $"Fixed open rack · {tilt:F1}° tilt · 180° azimuth", PrecisionNote: "Standardized lookup geometry; not a proposed system."),
        };
        var values = monthly.EnumerateArray().Where(item => item.TryGetDouble(out _)).Select(item => item.GetDouble()).ToArray();
        for (var index = 0; index < Math.Min(values.Length, 12); index++)
        {
            observations.Add(new Observation($"solar_radiation_{index + 1:00}", $"{MonthNames[index]} plane-of-array solar radiation",
                values[index].ToString("F2", CultureInfo.InvariantCulture), "kWh/m²/day", "number"));
        }
        if (outputs.TryGetProperty("solrad_annual", out var annual) && annual.TryGetDouble(out var annualValue))
        {
            observations.Insert(1, new Observation("annual_solar_radiation", "Annual average plane-of-array solar radiation",
                annualValue.ToString("F2", CultureInfo.InvariantCulture), "kWh/m²/day", "number"));
        }

        if (document.RootElement.TryGetProperty("station_info", out var station))
        {
            var stationLatitude = Number(station, "lat");
            var stationLongitude = Number(station, "lon");
            var distance = Number(station, "distance");
            observations.Add(new Observation("resource_source", "Weather resource source",
                ProviderSupport.String(station, "weather_data_source") ?? "NLR model source",
                Latitude: stationLatitude, Longitude: stationLongitude,
                DistanceMiles: distance.HasValue ? distance.Value / 1609.344 : null,
                SourceRecordId: ProviderSupport.String(station, "location")));
        }

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            "NLR returned reference plane-of-array solar resource for the selected point.",
            observations,
            [ProviderSupport.EvidenceFor("nrel-pvwatts-v8", "U.S. DOE NLR PVWatts v8", publicUrl, content,
                "PVWatts resource model at the site coordinate using the documented reference geometry",
                disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
            [],
            ["Energy-production and financial outputs returned by PVWatts are intentionally excluded."],
            true,
            stopwatch.ElapsedMilliseconds);
    }

    private static double? Number(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetDouble(out var parsed) ? parsed : null;
}
