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
            services.AddSingleton(provider => new BlobServiceClient(
                new Uri(serviceUri), provider.GetRequiredService<TokenCredential>()));
            services.AddSingleton(provider => provider.GetRequiredService<BlobServiceClient>()
                .GetBlobContainerClient(configuration["Storage:Container"] ?? "reports"));
            services.AddSingleton<IArtifactStore>(provider => new BlobArtifactStore(
                provider.GetRequiredService<BlobServiceClient>(), configuration["Storage:Container"] ?? "reports"));
        }
        else
        {
            var configured = configuration["Storage:LocalPath"] ?? "data/artifacts";
            services.AddSingleton<IArtifactStore>(new LocalArtifactStore(Path.GetFullPath(configured, contentRoot)));
        }
        return services;
    }
}
