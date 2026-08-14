using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CivilSite.ContractExporter;

internal static class ContractExportProgram
{
    public static async Task Main(string[] args)
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var outputPath = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.Combine(repositoryRoot, "apps", "web", "openapi.json");
        var databasePath = Path.Combine(Path.GetTempPath(), $"civil-site-contract-{Guid.NewGuid():n}.db");

        await using var factory = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseContentRoot(Path.Combine(repositoryRoot, "apps", "api"));
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Path"] = databasePath,
                    ["Worker:RunInApi"] = "false"
                }));
        });

        using var client = factory.CreateClient();
        var document = await client.GetStringAsync("/openapi/v1.json");
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllTextAsync(outputPath, document + Environment.NewLine);
        Console.WriteLine($"Exported OpenAPI contract to {outputPath}");
    }
}
