namespace CivilSite.Core;

public sealed record UsSourceContractDefinition(
    string Pack,
    string Key,
    string Name,
    string Kind,
    string Endpoint,
    string? DatasetId = null,
    bool PointOnly = false,
    string? DatasetVersion = null,
    string? SourceRecordId = null)
{
    public IReadOnlyList<string> GeometryFields { get; init; } = [];
    public IReadOnlyList<string> AllowedOutputFields { get; init; } = [];
    public string Attribution { get; init; } = string.Empty;
    public string? ApprovedSchemaChecksum { get; init; }
}

public static class UsSourceContractCatalog
{
    public const string Version = "us-source-contract-v1";

    private sealed record FieldContract(string Attribution, string[] Fields, string[]? Geometry = null, string? ApprovedSchemaChecksum = null);

    private static readonly string[] SocrataGeometry = ["the_geom", "geometry", "location", "point", "geocoded_column"];
    private static readonly Dictionary<string, FieldContract> FieldContracts = new(StringComparer.Ordinal)
    {
        ["nyc_pluto"] = new("NYC Department of City Planning", ["borough", "block", "lot", "bbl", "zonedist1", "zonedist2", "overlay1", "spdist1", "landuse", "lotarea", "bldgarea", "comarea", "resarea", "officearea", "retailarea", "garagearea", "strgearea", "factryarea", "otherarea", "numbldgs", "numfloors", "unitsres", "unitstotal", "lotfront", "lotdepth", "bldgfront", "bldgdepth", "builtfar", "residfar", "commfar", "facilfar", "yearbuilt"], SocrataGeometry),
        ["nyc_zoning"] = new("NYC Department of City Planning", ["bbl", "zoning_district", "zonedist1", "zonedist2", "zonedist3", "zonedist4", "overlay1", "overlay2", "spdist1", "spdist2", "spdist3"], SocrataGeometry),
        ["nyc_dob_permits"] = new("NYC Department of Buildings", ["job__", "doc__", "job_type", "permit_type", "permit_subtype", "permit_status", "filing_status", "issuance_date", "expiration_date", "borough", "house__", "street_name", "zip_code", "bldg_type", "work_type"], SocrataGeometry),
        ["nyc_dob_now"] = new("NYC Department of Buildings", ["job_filing_number", "filing_type", "permit_type", "permit_status", "issued_date", "expired_date", "borough", "house_no", "street_name", "zip_code", "work_type"], SocrataGeometry),
        ["nyc_violations"] = new("NYC Department of Buildings", ["isn_dob_bis_viol", "boro", "bin", "block", "lot", "issue_date", "violation_type", "violation_category", "disposition_date", "disposition_comments", "device_number", "description"], SocrataGeometry),
        ["nyc_traffic"] = new("NYC Department of Transportation", ["requestid", "boro", "yr", "m", "d", "hh", "mm", "vol", "segmentid", "street", "fromst", "tost", "direction"], SocrataGeometry),
        ["nyc_closures"] = new("NYC Department of Transportation", ["segment_id", "borough", "onstreetname", "fromstreetname", "tostreetname", "work_type", "start_date", "end_date", "closure_type", "purpose"], SocrataGeometry),
        ["nyc_capital"] = new("NYC Office of Management and Budget", ["project_id", "project_name", "project_description", "managing_agency", "borough", "community_board", "planned_start_date", "planned_end_date", "project_status", "budget"] , SocrataGeometry),
        ["nyc_catch_basins"] = new("NYC Department of Environmental Protection", ["objectid", "basin_id", "borough", "cb", "feature_type", "status", "install_date", "last_cleaned_date"], SocrataGeometry),
        ["chi_zoning"] = new("City of Chicago", ["zone_class", "zone_type", "ordinance", "pd_num", "zone_status"], SocrataGeometry),
        ["chi_permits"] = new("City of Chicago Department of Buildings", ["id", "permit_", "permit_type", "review_type", "application_start_date", "issue_date", "work_description", "street_number", "street_direction", "street_name", "suffix", "reported_cost", "community_area"], SocrataGeometry),
        ["chi_violations"] = new("City of Chicago Department of Buildings", ["id", "violation_last_modified_date", "violation_date", "violation_code", "violation_status", "violation_description", "inspection_category", "inspection_status", "address", "community_area"], SocrataGeometry),
        ["chi_traffic"] = new("Chicago Department of Transportation", ["id", "traffic_volume_count_location_address", "street", "date_of_count", "total_passing_vehicle_volume", "vehicle_volume_by_each_direction_of_traffic", "latitude", "longitude"], SocrataGeometry),
        ["chi_moratorium"] = new("Chicago Department of Transportation", ["id", "street_name", "from_street", "to_street", "start_date", "end_date", "status", "project_type", "project_description"], SocrataGeometry),
        ["dc_zoning"] = new("District of Columbia Office of Zoning", ["OBJECTID", "ZONE_", "ZONING", "ZONING_LABEL", "WEB_URL", "SHAPEAREA", "SHAPELEN"]),
        ["dc_building_permits"] = new("District of Columbia Department of Buildings", ["OBJECTID", "PERMIT_ID", "PERMIT_TYPE_NAME", "PERMIT_SUBTYPE_NAME", "PERMIT_STATUS_NAME", "ISSUE_DATE", "EXPIRATION_DATE", "WORK_DESCRIPTION", "ADDRESS", "WARD", "SSL"]),
        ["dc_occupancy_permits"] = new("District of Columbia Department of Buildings", ["OBJECTID", "PERMIT_ID", "PERMIT_TYPE_NAME", "PERMIT_STATUS_NAME", "ISSUE_DATE", "EXPIRATION_DATE", "ADDRESS", "USE_CODE", "USE_DESCRIPTION", "WARD", "SSL"]),
        ["dc_traffic"] = new("District Department of Transportation", ["OBJECTID", "AADT", "AADT_YEAR", "STREET_NAME", "FROM_STREET", "TO_STREET", "DIRECTION", "FACILITY_TYPE"]),
        ["dc_projects"] = new("District Department of Transportation", ["OBJECTID", "PROJECT_ID", "PROJECT_NAME", "PROJECT_DESCRIPTION", "PROJECT_STATUS", "PROJECT_TYPE", "START_DATE", "END_DATE", "WARD"]),
        ["dc_ms4"] = new("District of Columbia Department of Energy and Environment", ["OBJECTID", "SHED_NAME", "SHED_CODE", "OUTFALL", "STATUS", "SHAPEAREA", "SHAPELEN"]),
        ["dc_storm_sewer"] = new("District of Columbia Water and Sewer Authority", ["OBJECTID", "FACILITYID", "ASSETTYPE", "DIAMETER", "MATERIAL", "STATUS", "INSTALLDATE"]),
        ["txdot_roadway"] = new("Texas Department of Transportation", ["OBJECTID", "RTE_NM", "RTE_PRFX", "RTE_NBR", "RDBD_ID", "FUNC_SYS", "AADT", "AADT_YEAR", "THROUGH_LANES", "SURFACE_TYPE", "ROADBED_WIDTH", "SPEED_LIMIT"]),
        ["txdot_projects"] = new("Texas Department of Transportation", ["OBJECTID", "PROJECT_ID", "CSJ", "PROJECT_NAME", "PROJECT_DESCRIPTION", "PROJECT_STATUS", "PROJECT_TYPE", "LET_DATE", "ESTIMATED_COST", "DISTRICT"]),
        ["california_zoning_north"] = new("California Department of Housing and Community Development", ["OBJECTID", "JURISDICTION", "COUNTY", "ZONE_CODE", "ZONE_NAME", "ZONE_DESCRIPTION", "GENERAL_PLAN", "MAX_DENSITY", "MIN_LOT_SIZE"]),
        ["california_zoning_south"] = new("California Department of Housing and Community Development", ["OBJECTID", "JURISDICTION", "COUNTY", "ZONE_CODE", "ZONE_NAME", "ZONE_DESCRIPTION", "GENERAL_PLAN", "MAX_DENSITY", "MIN_LOT_SIZE"]),
        ["california_general_plan"] = new("California Department of Conservation", ["OBJECTID", "JURISDICTION", "COUNTY", "LAND_USE", "LAND_USE_CODE", "DESIGNATION", "DESCRIPTION", "DENSITY_MIN", "DENSITY_MAX"]),
        ["caltrans_traffic"] = new("California Department of Transportation", ["OBJECTID", "ROUTE", "COUNTY", "DISTRICT", "POSTMILE", "YEAR", "AADT", "BACK_AADT", "AHEAD_AADT", "PEAK_HOUR", "DIRECTION"]),
        ["fdot_rci_weekly"] = new("Florida Department of Transportation", ["OBJECTID", "ROADWAY", "ROAD_NAME", "LOCAL_NAME", "FUNCLASS", "SECTADT", "AADT_YEAR", "LANES", "SURFACE", "SPEED", "ROAD_TYPE", "ACCESS_CONTROL"]),
        ["fdot_realtime"] = new("Florida Department of Transportation", ["OBJECTID", "STATION_ID", "STATION_NAME", "ROADWAY", "DIRECTION", "VOLUME", "SPEED", "OCCUPANCY", "STATUS", "LAST_UPDATE"])
    };

    public static IReadOnlyList<UsSourceContractDefinition> All(ProviderOptions options) => AttachContracts(
    [
        new("nyc", "nyc_pluto", "NYC PLUTO planning-lot context", "socrata", options.NycSocrataUrl, "64uk-42ks", true),
        new("nyc", "nyc_zoning", "NYC Zoning Tax Lot", "socrata", options.NycSocrataUrl, "fdkv-4t4z", true),
        new("nyc", "nyc_dob_permits", "NYC DOB Permit Issuance", "socrata", options.NycSocrataUrl, "ipu4-2q9a"),
        new("nyc", "nyc_dob_now", "NYC DOB NOW approved permits", "socrata", options.NycSocrataUrl, "rbx6-tga4"),
        new("nyc", "nyc_violations", "NYC DOB violations", "socrata", options.NycSocrataUrl, "3h2n-5cm9"),
        new("nyc", "nyc_traffic", "NYC automated traffic counts", "socrata", options.NycSocrataUrl, "7ym2-wayt"),
        new("nyc", "nyc_closures", "NYC construction street closures", "socrata", options.NycSocrataUrl, "i6b5-j7bu"),
        new("nyc", "nyc_capital", "NYC capital projects", "socrata", options.NycSocrataUrl, "n7gv-k5yt"),
        new("nyc", "nyc_catch_basins", "NYC DEP catch basins", "socrata", options.NycSocrataUrl, "2w2g-fk3i"),
        new("chicago", "chi_zoning", "Chicago zoning districts", "socrata", options.ChicagoSocrataUrl, "dj47-wfun", true),
        new("chicago", "chi_permits", "Chicago building permits", "socrata", options.ChicagoSocrataUrl, "ydr8-5enu"),
        new("chicago", "chi_violations", "Chicago building violations", "socrata", options.ChicagoSocrataUrl, "22u3-xenr"),
        new("chicago", "chi_traffic", "Chicago average daily traffic", "socrata", options.ChicagoSocrataUrl, "gc7y-n4xa"),
        new("chicago", "chi_moratorium", "Chicago roadway construction moratoriums", "socrata", options.ChicagoSocrataUrl, "ndbz-vy4e"),
        new("dc", "dc_zoning", "DC zoning lookup", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/DCOZ/Zone_Mapservice/MapServer/56/query", PointOnly: true, DatasetVersion: "pinned-2026", SourceRecordId: "e5f571df6394497d86c1c183ca9f913e"),
        new("dc", "dc_building_permits", "DC building permits 2026", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/FEEDS/DCRA/FeatureServer/18/query", DatasetVersion: "2026", SourceRecordId: "7296e6392349498bb6ba6ba3db836644"),
        new("dc", "dc_occupancy_permits", "DC occupancy permits 2026", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/FEEDS/DDOT/FeatureServer/49/query", DatasetVersion: "2026", SourceRecordId: "7439e86589a94a19907ac8fc0b5f9e56"),
        new("dc", "dc_traffic", "DC traffic volume", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/DCGIS_DATA/Transportation_TrafficVolume_WebMercator/MapServer/5/query", DatasetVersion: "2024", SourceRecordId: "948099175f3a44cca2d6a633cf3ec35a"),
        new("dc", "dc_projects", "DC ProTrack projects", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/DCGIS_DATA/Transportation_Plans_Projects_Study_WebMercator/MapServer/138/query", SourceRecordId: "4d1eab3beb4b4353b0f729307d05bf1c"),
        new("dc", "dc_ms4", "DC MS4 sewer shed", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/DCGIS_DATA/Environment_Stormwater_Management_WebMercator/MapServer/30/query", SourceRecordId: "1e2a08c8f04f48b7a4bc843067a6e6c3"),
        new("dc", "dc_storm_sewer", "DC storm sewer system", "arcgis", "https://maps2.dcgis.dc.gov/dcgis/rest/services/DCGIS_DATA/Environment_Stormwater_Management_WebMercator/MapServer/19/query", SourceRecordId: "d17165adac694dce9cc2469cea415dac"),
        new("texas", "txdot_roadway", "TxDOT roadway inventory", "arcgis", options.TxdotRoadwayUrl),
        new("texas", "txdot_projects", "TxDOT planned projects", "arcgis", options.TxdotProjectsUrl),
        new("california", "california_zoning_north", "California statewide zoning · north", "arcgis", options.CaliforniaZoningNorthUrl, PointOnly: true),
        new("california", "california_zoning_south", "California statewide zoning · south", "arcgis", options.CaliforniaZoningSouthUrl, PointOnly: true),
        new("california", "california_general_plan", "California General Plan Land Use", "arcgis", options.CaliforniaGeneralPlanUrl, PointOnly: true),
        new("california", "caltrans_traffic", "Caltrans Traffic AADT", "arcgis", options.CaltransTrafficUrl),
        new("florida", "fdot_rci_weekly", "FDOT weekly roadway inventory and AADT", "imported", "https://gis.fdot.gov/arcgis/rest/services/RCI_Layers/FeatureServer/29", DatasetVersion: "weekly-import"),
        new("florida", "fdot_realtime", "FDOT active traffic monitoring", "arcgis", options.FdotRealtimeTrafficUrl)
    ]);

    private static IReadOnlyList<UsSourceContractDefinition> AttachContracts(IReadOnlyList<UsSourceContractDefinition> definitions) =>
        definitions.Select(definition =>
        {
            if (!FieldContracts.TryGetValue(definition.Key, out var contract))
                throw new InvalidOperationException($"Source {definition.Key} has no explicit field contract in {Version}.");
            return definition with
            {
                GeometryFields = contract.Geometry ?? ["Shape", "SHAPE"],
                AllowedOutputFields = contract.Fields,
                Attribution = contract.Attribution,
                ApprovedSchemaChecksum = contract.ApprovedSchemaChecksum
            };
        }).ToArray();

    public static IReadOnlyList<UsSourceContractDefinition> ForGeography(ProviderOptions options, CensusGeography geography)
    {
        var place = geography.PlaceName ?? string.Empty;
        var pack = geography.StateFips switch
        {
            "36" when place.Contains("New York", StringComparison.OrdinalIgnoreCase) => "nyc",
            "17" when place.Contains("Chicago", StringComparison.OrdinalIgnoreCase) => "chicago",
            "11" => "dc",
            "48" => "texas",
            "06" => "california",
            "12" => "florida",
            _ => null
        };
        return pack is null ? [] : All(options).Where(source => source.Pack == pack).ToArray();
    }
}
