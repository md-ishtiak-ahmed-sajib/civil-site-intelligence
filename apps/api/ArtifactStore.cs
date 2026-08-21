using Azure.Core;
using Azure.Storage.Blobs;
using CivilSite.Core;

namespace CivilSite.Api;

public static class ArtifactStoreRegistration
{
    public static IServiceCollection AddArtifactStore(this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        var serviceUri = configuration["Storage:ServiceUri"];
        if (!string.IsNullOrWhiteSpace(serviceUri))
        {
            services.AddSingleton<IArtifactStore>(provider => new BlobArtifactStore(
                new BlobServiceClient(new Uri(serviceUri), provider.GetRequiredService<TokenCredential>()),
                configuration["Storage:Container"] ?? "reports"));
        }
        else
        {
            var configured = configuration["Storage:LocalPath"] ?? "data/artifacts";
            services.AddSingleton<IArtifactStore>(new LocalArtifactStore(Path.GetFullPath(configured, contentRoot)));
        }
        return services;
    }
}
