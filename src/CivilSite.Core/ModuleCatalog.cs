namespace CivilSite.Core;

public sealed record ModuleDefinition(
    string Key,
    string Title,
    ModuleGroup Group,
    int SortOrder,
    PlanLevel RequiredPlan,
    string Provider,
    string SourceUrl,
    string Coverage,
    string Freshness,
    double? ContextRadiusMiles,
    string Description,
    string Disclaimer);

public static class ModuleCatalog
{
    public const string DefaultDisclaimer =
        "Preliminary screening only. Verify source data and local requirements with qualified professionals and the authority having jurisdiction.";

    public static IReadOnlyList<ModuleDefinition> All { get; } =
    [
        new("flood", "Flood", ModuleGroup.Core, 10, PlanLevel.Free, "FEMA NFHL", "https://hazards.fema.gov/femaportal/wps/portal/NFHLWMS", "United States where FEMA NFHL mapping is published", "Source-defined", null, "Mapped flood hazard zones and effective panel context.", "Not a flood determination; confirm current effective mapping with FEMA and the local floodplain administrator."),
        new("terrain", "Terrain", ModuleGroup.Core, 20, PlanLevel.Free, "USGS EPQS / 3DEP", "https://apps.nationalmap.gov/epqs/", "United States where 3DEP elevation is available", "Source-defined", null, "Point elevation and sampled terrain context.", "Not a survey, grading surface, or cut/fill calculation."),
        new("soils", "Soils", ModuleGroup.Core, 30, PlanLevel.Free, "USDA NRCS Soil Data Access", "https://sdmdataaccess.nrcs.usda.gov/", "Published U.S. soil survey areas", "Source-defined", null, "Mapped soil units and dominant components.", "Not a geotechnical investigation or foundation recommendation."),
        new("water", "Water", ModuleGroup.Core, 40, PlanLevel.Free, "USGS Water Data / National Map", "https://api.waterdata.usgs.gov/", "Provider-specific U.S. monitoring and hydrography coverage", "Live and source-defined", null, "Nearby monitoring locations and mapped hydrography.", "Missing records do not establish absence of water or drainage constraints."),
        new("environment", "Environment", ModuleGroup.Core, 50, PlanLevel.Free, "US EPA ECHO", "https://echo.epa.gov/tools/web-services", "United States regulated-facility records reported to ECHO", "Live", null, "Nearby regulated-facility and enforcement indicators.", "Reported records do not establish current regulatory compliance or site contamination."),
        new("transportation", "Transportation", ModuleGroup.Core, 60, PlanLevel.Free, "FHWA NBI / SNBI", "https://www.fhwa.dot.gov/bridge/nbi.cfm", "United States after annual dataset ingestion", "Annual", null, "Nearby bridge inventory and condition attributes.", DefaultDisclaimer),
        new("jurisdiction", "Jurisdiction", ModuleGroup.Context, 110, PlanLevel.Free, "U.S. Census Bureau", "https://geocoding.geo.census.gov/geocoder/", "United States and supported territories", "Current Census geography vintage", null, "State, county, place, tract, block, and FIPS context.", "Geographic labels do not by themselves identify the authority having jurisdiction."),
        new("conditions", "Conditions", ModuleGroup.Context, 120, PlanLevel.Free, "NOAA National Weather Service", "https://api.weather.gov/", "NWS forecast and alert coverage", "Alerts 2 minutes; observations and forecast 10 minutes", null, "Active alerts, latest official observation, and short forecast.", "Time-sensitive weather context is a snapshot and must not be used as an emergency notification service."),
        new("climate", "Climate", ModuleGroup.Context, 130, PlanLevel.Pro, "NOAA NCEI", "https://www.ncei.noaa.gov/access/services/", "Nearest qualified U.S. 1991–2020 monthly-normal station within 50 miles", "Versioned 1991-2020 normals", 50, "Temperature, precipitation, and snowfall normals when reported.", "Climate normals are not design rainfall, drainage criteria, or a prediction."),
        new("seismicity", "Seismicity", ModuleGroup.Context, 140, PlanLevel.Pro, "USGS Earthquake Hazards Program", "https://earthquake.usgs.gov/fdsnws/event/1/", "U.S. sites; catalog events within 100 miles", "One-hour cache; ten-year lookback", 100, "Catalog count plus significant and recent earthquakes.", "Catalog observations are not seismic design parameters or a site hazard classification."),
        new("air_quality", "Air Quality", ModuleGroup.Context, 150, PlanLevel.Pro, "U.S. EPA AirNow", "https://docs.airnowapi.org/", "U.S. monitoring sources within 25 miles", "15-minute cache", 25, "Current U.S. monitoring observations and forecast context.", "AirNow data are preliminary, non-regulatory, and subject to revision."),
        new("solar_resource", "Solar Resource", ModuleGroup.Context, 160, PlanLevel.Pro, "U.S. DOE NREL PVWatts v8", "https://developer.nrel.gov/docs/solar/pvwatts/v8/", "PVWatts U.S. resource coverage", "30-day cache", null, "Reference plane-of-array solar resource and source metadata.", "Reference resource only; not an energy-production, financial, or system-design estimate."),
        new("wetlands", "Wetlands", ModuleGroup.Context, 170, PlanLevel.Pro, "USFWS National Wetlands Inventory", "https://www.fws.gov/program/national-wetlands-inventory/web-mapping-services", "Published NWI project coverage", "30-day cache; source updated approximately biannually", null, "Mapped wetland and deepwater features within the screening radius.", "NWI uses a biological definition and does not establish regulatory jurisdiction."),
        new("land_cover", "Land Cover", ModuleGroup.Context, 180, PlanLevel.Pro, "USGS / MRLC Annual NLCD", "https://www.mrlc.gov/data-services-page", "Published Annual NLCD regions", "Latest final source collection", null, "Center land-cover and impervious-surface context.", "Land-cover classification is generalized remotely sensed context, not a boundary or site survey."),
        new("local_context", "Local Context", ModuleGroup.Local, 210, PlanLevel.Pro, "Official state and local open-data publishers", "https://data.gov/", "Configured NYC, Chicago, DC, Texas, California, and Florida packs", "Per-source", null, "Official zoning, permits, projects, traffic, and infrastructure where a vetted pack exists.", "Local records are discovery and screening context, not a survey, permit determination, compliance finding, or ownership record.")
    ];

    public static ModuleDefinition Get(string key) =>
        All.First(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));

    public static bool IsPro(string key) => Get(key).RequiredPlan == PlanLevel.Pro;

    public static IReadOnlyList<ProviderInfo> ProviderInfo() => All.Select(item => new ProviderInfo(
        item.Key, item.Title, item.Group, item.SortOrder, item.Provider, item.SourceUrl, item.RequiredPlan,
        item.Coverage, item.Freshness, item.ContextRadiusMiles, item.Description, item.Disclaimer)).ToArray();
}
