using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CivilSite.Core;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CivilSiteDbContext>
{
    public CivilSiteDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
            .UseNpgsql("Host=localhost;Database=civilsite_design;Username=postgres;Password=design-only")
            .Options;
        return new CivilSiteDbContext(options);
    }
}
