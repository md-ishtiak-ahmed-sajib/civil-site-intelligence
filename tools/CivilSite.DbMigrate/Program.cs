using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("ConnectionStrings__Postgres is required.");
    return 2;
}

var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
    .UseNpgsql(connection, npgsql => npgsql.UseNetTopologySuite())
    .Options;
await using var database = new CivilSiteDbContext(options);
await database.Database.MigrateAsync();
Console.WriteLine("Civil Site Intelligence database migrations completed.");
return 0;
