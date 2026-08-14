using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class ModuleCatalogTests
{
    [Fact]
    public void Registry_IsVersionedByUniqueOrderedKeysAndPreservesCoreModules()
    {
        Assert.Equal(15, ModuleCatalog.All.Count);
        Assert.Equal(ModuleCatalog.All.Count, ModuleCatalog.All.Select(item => item.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(ModuleCatalog.All.OrderBy(item => item.SortOrder).Select(item => item.Key), ModuleCatalog.All.Select(item => item.Key));
        Assert.All(["flood", "terrain", "soils", "water", "environment", "transportation"],
            key => Assert.Equal(PlanLevel.Free, ModuleCatalog.Get(key).RequiredPlan));
        Assert.All(["climate", "seismicity", "air_quality", "solar_resource", "wetlands", "land_cover", "local_context"],
            key => Assert.Equal(PlanLevel.Pro, ModuleCatalog.Get(key).RequiredPlan));
    }
}
