using System.Security.Cryptography;
using System.Text;
using Azure.Core;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace CivilSite.Api;

public sealed record StoredArtifact(byte[] Content, string ContentType);

public interface IArtifactStore
{
    Task SaveAsync(string userId, string key, byte[] content, string contentType, CancellationToken cancellationToken);
    Task<StoredArtifact?> GetAsync(string userId, string key, CancellationToken cancellationToken);
    Task DeleteAsync(string userId, string key, CancellationToken cancellationToken);
    Task DeleteReportAsync(string userId, string reportId, CancellationToken cancellationToken);
    Task DeleteUserAsync(string userId, CancellationToken cancellationToken);
}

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
            var root = Path.GetFullPath(configured, contentRoot);
            services.AddSingleton<IArtifactStore>(new LocalArtifactStore(root));
        }
        return services;
    }
}

public sealed class BlobArtifactStore(BlobServiceClient service, string containerName) : IArtifactStore
{
    private readonly BlobContainerClient _container = service.GetBlobContainerClient(containerName);

    public async Task SaveAsync(string userId, string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var blob = _container.GetBlobClient(PathFor(userId, key));
        await blob.UploadAsync(BinaryData.FromBytes(content), new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, cancellationToken);
    }

    public async Task<StoredArtifact?> GetAsync(string userId, string key, CancellationToken cancellationToken)
    {
        var blob = _container.GetBlobClient(PathFor(userId, key));
        if (!await blob.ExistsAsync(cancellationToken))
        {
            return null;
        }
        var download = await blob.DownloadContentAsync(cancellationToken);
        return new StoredArtifact(download.Value.Content.ToArray(), download.Value.Details.ContentType ?? "application/octet-stream");
    }

    public Task DeleteReportAsync(string userId, string reportId, CancellationToken cancellationToken) =>
        DeletePrefixAsync($"{UserPrefix(userId)}/reports/{SafeSegment(reportId)}/", cancellationToken);

    public async Task DeleteAsync(string userId, string key, CancellationToken cancellationToken) =>
        await _container.DeleteBlobIfExistsAsync(PathFor(userId, key), DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);

    public Task DeleteUserAsync(string userId, CancellationToken cancellationToken) =>
        DeletePrefixAsync($"{UserPrefix(userId)}/", cancellationToken);

    private async Task DeletePrefixAsync(string prefix, CancellationToken cancellationToken)
    {
        await foreach (var item in _container.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, cancellationToken))
        {
            await _container.DeleteBlobIfExistsAsync(item.Name, DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
        }
    }

    private static string PathFor(string userId, string key) => $"{UserPrefix(userId)}/{SafeKey(key)}";
    private static string UserPrefix(string userId) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))).ToLowerInvariant()[..32];
    private static string SafeKey(string key) => string.Join('/', key.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(SafeSegment));
    private static string SafeSegment(string value) => new(value.Where(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.').ToArray());
}

public sealed class LocalArtifactStore(string root) : IArtifactStore
{
    public async Task SaveAsync(string userId, string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        var path = PathFor(userId, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content, cancellationToken);
        await File.WriteAllTextAsync(path + ".content-type", contentType, cancellationToken);
    }

    public async Task<StoredArtifact?> GetAsync(string userId, string key, CancellationToken cancellationToken)
    {
        var path = PathFor(userId, key);
        if (!File.Exists(path))
        {
            return null;
        }
        var contentType = File.Exists(path + ".content-type")
            ? await File.ReadAllTextAsync(path + ".content-type", cancellationToken)
            : "application/octet-stream";
        return new StoredArtifact(await File.ReadAllBytesAsync(path, cancellationToken), contentType);
    }

    public Task DeleteReportAsync(string userId, string reportId, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(UserRoot(userId), "reports", BlobArtifactStoreSafe(reportId));
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string userId, string key, CancellationToken cancellationToken)
    {
        var path = PathFor(userId, key);
        if (File.Exists(path)) File.Delete(path);
        if (File.Exists(path + ".content-type")) File.Delete(path + ".content-type");
        return Task.CompletedTask;
    }

    public Task DeleteUserAsync(string userId, CancellationToken cancellationToken)
    {
        var directory = UserRoot(userId);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        return Task.CompletedTask;
    }

    private string PathFor(string userId, string key)
    {
        var userRoot = UserRoot(userId);
        var segments = key.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(BlobArtifactStoreSafe).ToArray();
        var path = Path.GetFullPath(Path.Combine([userRoot, .. segments]));
        if (!path.StartsWith(userRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid artifact path.");
        return path;
    }

    private string UserRoot(string userId) => Path.Combine(root, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))).ToLowerInvariant()[..32]);
    private static string BlobArtifactStoreSafe(string value) => new(value.Where(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.').ToArray());
}
