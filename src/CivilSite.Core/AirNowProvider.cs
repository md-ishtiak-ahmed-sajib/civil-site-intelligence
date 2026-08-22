using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class AirNowProvider(HttpClient client, ProviderOptions options) : ISiteDataProvider
{
    private static readonly HashSet<string> UnitedStatesCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "AL","AK","AZ","AR","CA","CO","CT","DE","DC","FL","GA","HI","ID","IL","IN","IA","KS","KY","LA","ME","MD","MA","MI","MN","MS","MO","MT","NE","NV","NH","NJ","NM","NY","NC","ND","OH","OK","OR","PA","RI","SC","SD","TN","TX","UT","VT","VA","WA","WV","WI","WY","PR","VI","GU","AS","MP"
    };

    public string ModuleKey => "air_quality";
    public PlanLevel RequiredPlan => PlanLevel.Pro;

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        const double radiusMiles = 25;
        if (string.IsNullOrWhiteSpace(options.AirNowApiKey))
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.TemporarilyUnavailable,
                "EPA AirNow is not configured.",
                "A production AirNow API key must be stored server-side before this module can run.", true) with
            {
                DiagnosticCode = "configuration_required"
            };
        }

        var common = new Dictionary<string, string>
        {
            ["format"] = "application/json",
            ["latitude"] = site.Latitude.ToString("F6", CultureInfo.InvariantCulture),
            ["longitude"] = site.Longitude.ToString("F6", CultureInfo.InvariantCulture),
            ["distance"] = radiusMiles.ToString(CultureInfo.InvariantCulture)
        };
        var observationPublicUrl = $"{options.AirNowApiUrl.TrimEnd('/')}/observation/latLong/current/?{ProviderSupport.Query(common)}";
        var forecastPublicUrl = $"{options.AirNowApiUrl.TrimEnd('/')}/forecast/latLong/?{ProviderSupport.Query(common)}";
        var observationTask = GetWithKeyAsync(observationPublicUrl, cancellationToken);
        var forecastTask = GetWithKeyAsync(forecastPublicUrl, cancellationToken);
        await Task.WhenAll(observationTask, forecastTask);
        var observationResponse = await observationTask;
        var forecastResponse = await forecastTask;

        var observations = new List<Observation>();
        var flags = new List<AttentionFlag>();
        var foreignRejected = 0;
        using (var document = JsonDocument.Parse(observationResponse.Content))
        {
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var (record, index) in document.RootElement.EnumerateArray().Select((value, index) => (value, index)))
                {
                    var stateCode = ProviderSupport.String(record, "StateCode");
                    var countryCode = ProviderSupport.String(record, "CountryCode");
                    if (!string.IsNullOrWhiteSpace(countryCode) && !countryCode.Equals("US", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrWhiteSpace(stateCode) || !UnitedStatesCodes.Contains(stateCode))
                    {
                        foreignRejected++;
                        continue;
                    }
                    var parameter = ProviderSupport.String(record, "ParameterName") ?? "AQI";
                    var reportingArea = ProviderSupport.String(record, "ReportingArea") ?? stateCode;
                    var aqi = record.TryGetProperty("AQI", out var aqiValue) && aqiValue.TryGetInt32(out var parsedAqi) ? parsedAqi : (int?)null;
                    var category = record.TryGetProperty("Category", out var categoryValue)
                        ? ProviderSupport.String(categoryValue, "Name")
                        : null;
                    var categoryNumber = record.TryGetProperty("Category", out categoryValue)
                        && categoryValue.TryGetProperty("Number", out var numberValue)
                        && numberValue.TryGetInt32(out var parsedNumber) ? parsedNumber : 0;
                    var latitude = Number(record, "Latitude");
                    var longitude = Number(record, "Longitude");
                    var distance = latitude.HasValue && longitude.HasValue
                        ? GeoMath.DistanceMeters(site.Latitude, site.Longitude, latitude.Value, longitude.Value) / 1609.344
                        : (double?)null;
                    var sourceDate = $"{ProviderSupport.String(record, "DateObserved")} {ProviderSupport.String(record, "HourObserved")}:00 {ProviderSupport.String(record, "LocalTimeZone")}".Trim();
                    var key = $"current_{parameter.ToLowerInvariant().Replace('.', '_')}_{index + 1}";
                    observations.Add(new Observation(key, $"Current {parameter} AQI",
                        aqi.HasValue ? $"{aqi.Value} · {category ?? "category not reported"}" : category ?? "Not reported",
                        "AQI", "number", latitude, longitude, sourceDate,
                        "AirNow reporting-area observation; preliminary and non-regulatory.",
                        DistanceMiles: distance, SourceRecordId: $"{stateCode}:{reportingArea}:{parameter}"));
                    if (categoryNumber >= 3)
                    {
                        flags.Add(new AttentionFlag($"airnow-{parameter}-{index + 1}",
                            categoryNumber >= 4 ? AttentionLevel.Elevated : AttentionLevel.Review,
                            $"AirNow {parameter}: {category ?? "elevated category"}",
                            $"AirNow reports AQI {aqi?.ToString(CultureInfo.InvariantCulture) ?? "not reported"} for {reportingArea}. This preliminary public-health category is not a regulatory compliance finding.", key));
                    }
                }
            }
        }

        using (var document = JsonDocument.Parse(forecastResponse.Content))
        {
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var (record, index) in document.RootElement.EnumerateArray().Take(6).Select((value, index) => (value, index)))
                {
                    var stateCode = ProviderSupport.String(record, "StateCode");
                    var countryCode = ProviderSupport.String(record, "CountryCode");
                    if (!string.IsNullOrWhiteSpace(countryCode) && !countryCode.Equals("US", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrWhiteSpace(stateCode) || !UnitedStatesCodes.Contains(stateCode))
                    {
                        foreignRejected++;
                        continue;
                    }
                    var parameter = ProviderSupport.String(record, "ParameterName") ?? "AQI";
                    var aqi = ProviderSupport.String(record, "AQI") ?? "Not reported";
                    var category = record.TryGetProperty("Category", out var categoryValue) ? ProviderSupport.String(categoryValue, "Name") : null;
                    observations.Add(new Observation($"forecast_{parameter.ToLowerInvariant().Replace('.', '_')}_{index + 1}",
                        $"AirNow {parameter} forecast", $"{aqi} · {category ?? "category not reported"}", "AQI",
                        SourceEffectiveDate: ProviderSupport.String(record, "DateForecast"),
                        SourceRecordId: $"{stateCode}:{ProviderSupport.String(record, "ReportingArea")}:{parameter}"));
                }
            }
        }

        if (observations.Count == 0)
        {
            return new ModuleResult(ModuleKey, ModuleStatus.NoData,
                "AirNow returned no U.S. observation or forecast within 25 miles.", [],
                [ProviderSupport.EvidenceFor("epa-airnow", "U.S. EPA AirNow", observationPublicUrl,
                    observationResponse.Content + "\n" + forecastResponse.Content,
                    "U.S. reporting areas within 25 miles", disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
                [], ["No reported record is not evidence of clean air or regulatory attainment."], true,
                observationResponse.ElapsedMs + forecastResponse.ElapsedMs, radiusMiles);
        }

        var warnings = new List<string>
        {
            "AirNow observations are preliminary and are not the certified EPA Air Quality System record."
        };
        if (foreignRejected > 0)
        {
            warnings.Add($"{foreignRejected} non-U.S. or unidentified AirNow record{(foreignRejected == 1 ? " was" : "s were")} excluded.");
        }
        return new ModuleResult(ModuleKey, ModuleStatus.Available,
            $"AirNow returned {observations.Count} U.S. observation/forecast item{(observations.Count == 1 ? string.Empty : "s")} within the 25-mile context.",
            observations,
            [ProviderSupport.EvidenceFor("epa-airnow", "U.S. EPA AirNow", observationPublicUrl,
                observationResponse.Content + "\n" + forecastResponse.Content,
                "U.S. reporting areas within 25 miles", disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
            flags, warnings, true, observationResponse.ElapsedMs + forecastResponse.ElapsedMs, radiusMiles);
    }

    private async Task<(string Content, long ElapsedMs)> GetWithKeyAsync(string publicUrl, CancellationToken cancellationToken)
    {
        var separator = publicUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        var requestUrl = $"{publicUrl}{separator}API_KEY={Uri.EscapeDataString(options.AirNowApiKey!)}";
        var stopwatch = Stopwatch.StartNew();
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        request.Headers.UserAgent.ParseAdd("CivilSiteIntelligence/0.2");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"EPA AirNow returned HTTP {(int)response.StatusCode}.");
        }
        return (content, stopwatch.ElapsedMilliseconds);
    }

    private static double? Number(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetDouble(out var parsed) ? parsed : null;
}
