namespace CivilSite.Core;

public static class SourceLinkPolicy
{
    private static readonly Lazy<HashSet<string>> ApprovedHosts = new(() =>
    {
        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "catalog.data.gov", "data.gov", "data.cityofnewyork.us",
            "data.cityofchicago.org", "opendata.dc.gov", "www.mrlc.gov"
        };
        foreach (var source in ModuleCatalog.All) AddHost(hosts, source.SourceUrl);
        var options = new ProviderOptions();
        foreach (var property in typeof(ProviderOptions).GetProperties()
            .Where(property => property.PropertyType == typeof(string)
                && property.Name.EndsWith("Url", StringComparison.Ordinal)))
            AddHost(hosts, property.GetValue(options) as string);
        foreach (var source in UsSourceContractCatalog.All(options)) AddHost(hosts, source.Endpoint);
        return hosts;
    });

    public static bool IsApproved(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return false;
        return ApprovedHosts.Value.Contains(uri.Host);
    }

    private static void AddHost(ISet<string> hosts, string? value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri)) hosts.Add(uri.Host);
    }
}
