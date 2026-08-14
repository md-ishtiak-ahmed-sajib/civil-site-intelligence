using System.Globalization;
using System.Text.Json;

namespace CivilSite.Core;

public sealed class CensusLocationResolver(HttpClient client, ProviderOptions options) : IUnitedStatesLocationResolver
{
    public async Task<CensusGeography?> ResolveAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        SiteValidation.ValidateCoordinates(latitude, longitude);
        var query = ProviderSupport.Query(new Dictionary<string, string>
        {
            ["x"] = longitude.ToString("F7", CultureInfo.InvariantCulture),
            ["y"] = latitude.ToString("F7", CultureInfo.InvariantCulture),
            ["benchmark"] = "Public_AR_Current",
            ["vintage"] = "Current_Current",
            ["format"] = "json"
        });
        var sourceUrl = $"{options.CensusGeographiesUrl}?{query}";
        var response = await ProviderSupport.GetAsync(client, sourceUrl, cancellationToken);
        using var document = JsonDocument.Parse(response.Content);
        if (!document.RootElement.TryGetProperty("result", out var result)
            || !result.TryGetProperty("geographies", out var geographies))
        {
            return null;
        }

        var state = FirstFeature(geographies, "States");
        if (state is null)
        {
            return null;
        }

        var county = FirstFeature(geographies, "Counties");
        var place = FirstFeature(geographies, "Incorporated Places")
            ?? FirstFeature(geographies, "Census Designated Places");
        var tract = FirstFeature(geographies, "Census Tracts");
        var block = FirstFeature(geographies, "2020 Census Blocks")
            ?? FirstFeature(geographies, "Census Blocks");

        return new CensusGeography(
            Text(state.Value, "NAME"),
            Text(state.Value, "STATE"),
            county is null ? null : Text(county.Value, "NAME"),
            county is null ? null : Text(county.Value, "GEOID"),
            place is null ? null : Text(place.Value, "NAME"),
            place is null ? null : Text(place.Value, "GEOID"),
            tract is null ? null : Text(tract.Value, "GEOID") ?? Text(tract.Value, "TRACT"),
            block is null ? null : Text(block.Value, "GEOID") ?? Text(block.Value, "BLOCK"),
            sourceUrl,
            response.Content);
    }

    private static JsonElement? FirstFeature(JsonElement geographies, string name)
    {
        if (!geographies.TryGetProperty(name, out var collection)
            || collection.ValueKind != JsonValueKind.Array
            || collection.GetArrayLength() == 0)
        {
            return null;
        }

        return collection[0].Clone();
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString()
            : null;
}

public sealed class CensusProvider(IUnitedStatesLocationResolver resolver) : ISiteDataProvider
{
    public string ModuleKey => "jurisdiction";

    public async Task<ModuleResult> GetAsync(SiteSnapshot site, CancellationToken cancellationToken)
    {
        var geography = site.Geography
            ?? await resolver.ResolveAsync(site.Latitude, site.Longitude, cancellationToken);
        if (geography is null)
        {
            return ModuleResult.Unavailable(ModuleKey, ModuleStatus.OutsideCoverage,
                "The point is outside supported U.S. Census geography coverage.",
                "No U.S. state or territory geography was returned.");
        }

        var observations = new List<Observation>();
        Add("state", "State or territory", geography.StateName, geography.StateFips);
        Add("county", "County or equivalent", geography.CountyName, geography.CountyFips);
        Add("place", "Incorporated or census place", geography.PlaceName, geography.PlaceFips);
        Add("tract", "Census tract", geography.Tract, geography.Tract);
        Add("block", "Census block", geography.Block, geography.Block);

        return new ModuleResult(
            ModuleKey,
            ModuleStatus.Available,
            $"Census geography resolved to {geography.CountyName ?? geography.PlaceName ?? geography.StateName ?? "a U.S. area"}.",
            observations,
            [ProviderSupport.EvidenceFor("census-geocoder", "U.S. Census Bureau Geocoder", geography.SourceUrl,
                geography.RawResponse, "United States coordinate geography lookup",
                disclaimer: ModuleCatalog.Get(ModuleKey).Disclaimer)],
            [],
            ["Geographic labels do not by themselves identify the permitting or code authority for the site."],
            true,
            0);

        void Add(string key, string label, string? value, string? identifier)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                observations.Add(new Observation(key, label, value, SourceRecordId: identifier));
            }
        }
    }
}
