using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CivilSite.Core;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CivilSiteDbContext>
{
    public CivilSiteDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=civilsite_design;Username=postgres;Password=design-only";
        var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseNetTopologySuite())
            .Options;
        return new CivilSiteDbContext(options);
    }
}
