using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

if (Environment.GetEnvironmentVariable("App__ReleaseChannel") != "beta"
    || Environment.GetEnvironmentVariable("Billing__Mode") != CommerceModes.BetaGrants)
{
    Console.Error.WriteLine("Release operations are enabled only for the beta channel in beta_grants mode.");
    return 2;
}

var command = args.FirstOrDefault()?.ToLowerInvariant();
if (command == "database-manifest")
    return await WriteDatabaseManifestAsync();
if (command == "blob-recovery-canary")
    return await RunBlobRecoveryCanaryAsync();

if (command is not ("grant" or "revoke" or "show") || args.Length < 3 || args[1] != "--user-id")
{
    Console.Error.WriteLine("Usage: grant --user-id <Entra subject> --expires-at <ISO-8601 UTC> | revoke --user-id <Entra subject> | show --user-id <Entra subject> | database-manifest | blob-recovery-canary");
    return 2;
}

var connection = RequirePostgresConnection();
if (connection is null) return 2;

var userId = args[2].Trim();
if (userId.Length is < 3 or > 200)
{
    Console.Error.WriteLine("The Entra subject identifier must contain 3 to 200 characters.");
    return 2;
}

await using var database = CreateDatabase(connection);
var repository = new EfReportRepository(database);
var entitlement = await repository.GetEntitlementAsync(userId, default);
var subjectReference = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId))).ToLowerInvariant()[..12];

switch (command)
{
    case "grant":
    {
        var expiresIndex = Array.IndexOf(args, "--expires-at");
        if (expiresIndex < 0 || expiresIndex + 1 >= args.Length
            || !DateTimeOffset.TryParse(args[expiresIndex + 1], out var expiresAt))
        {
            Console.Error.WriteLine("A valid --expires-at ISO-8601 value is required.");
            return 2;
        }

        var now = DateTimeOffset.UtcNow;
        expiresAt = expiresAt.ToUniversalTime();
        if (expiresAt <= now || expiresAt > now.AddDays(30))
        {
            Console.Error.WriteLine("Beta access must expire in the future and within 30 days.");
            return 2;
        }
        if (!string.IsNullOrWhiteSpace(entitlement.StripeCustomerId)
            || !string.IsNullOrWhiteSpace(entitlement.StripeSubscriptionId))
        {
            Console.Error.WriteLine("A Stripe-linked entitlement cannot be replaced by a beta grant.");
            return 3;
        }

        entitlement.Plan = "pro";
        entitlement.EntitlementSource = EntitlementSources.BetaGrant;
        entitlement.AccessEndsAt = expiresAt;
        entitlement.ExternalIdentityObjectId = null;
        entitlement.CurrentPeriodStart = now;
        entitlement.CurrentPeriodEnd = expiresAt;
        entitlement.StripeStatus = null;
        entitlement.GraceEndsAt = null;
        entitlement.CancelAtPeriodEnd = false;
        await repository.SaveEntitlementAsync(entitlement, default);
        Console.WriteLine($"Granted Beta Pro to subject {subjectReference} through {expiresAt:O}.");
        return 0;
    }
    case "revoke":
        entitlement.Plan = "free";
        entitlement.EntitlementSource = null;
        entitlement.AccessEndsAt = null;
        entitlement.ExternalIdentityObjectId = null;
        entitlement.CurrentPeriodStart = null;
        entitlement.CurrentPeriodEnd = null;
        entitlement.GraceEndsAt = null;
        await repository.SaveEntitlementAsync(entitlement, default);
        Console.WriteLine($"Revoked Beta Pro for subject {subjectReference}.");
        return 0;
    case "show":
        Console.WriteLine($"Subject {subjectReference}: plan={entitlement.Plan}, source={entitlement.EntitlementSource ?? "none"}, accessEndsAt={entitlement.AccessEndsAt:O}.");
        return 0;
    default:
        return 2;
}

static async Task<int> WriteDatabaseManifestAsync()
{
    var connection = RequirePostgresConnection();
    if (connection is null) return 2;

    await using var database = CreateDatabase(connection);
    var manifest = await ReleaseValidation.CreateDatabaseManifestAsync(database, default);
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        manifestSha256 = ReleaseValidation.Sha256(manifest),
        manifest
    }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return 0;
}

static async Task<int> RunBlobRecoveryCanaryAsync()
{
    var serviceUri = Environment.GetEnvironmentVariable("Storage__ServiceUri");
    var containerName = Environment.GetEnvironmentVariable("Storage__Container") ?? "reports";
    if (!Uri.TryCreate(serviceUri, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps)
    {
        Console.Error.WriteLine("Storage__ServiceUri must be a private HTTPS Blob service endpoint.");
        return 2;
    }
    if (string.IsNullOrWhiteSpace(containerName))
    {
        Console.Error.WriteLine("Storage__Container is required.");
        return 2;
    }

    var container = new BlobServiceClient(endpoint, new DefaultAzureCredential())
        .GetBlobContainerClient(containerName);
    var bytes = RandomNumberGenerator.GetBytes(32);
    var expectedSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    var blob = container.GetBlobClient($"release-validation/recovery-canary-{Guid.NewGuid():n}.bin");
    var upload = await blob.UploadAsync(BinaryData.FromBytes(bytes), new BlobUploadOptions
    {
        HttpHeaders = new BlobHttpHeaders { ContentType = "application/octet-stream" },
        Metadata = new Dictionary<string, string> { ["purpose"] = "recovery-canary" }
    });
    var versionId = upload.Value.VersionId;
    if (string.IsNullOrWhiteSpace(versionId))
        throw new InvalidOperationException("Blob versioning did not return a version ID for the recovery canary.");

    await blob.DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots);
    var version = blob.WithVersion(versionId);
    var recoveredVersion = (await version.DownloadContentAsync()).Value.Content.ToArray();
    if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(recoveredVersion), SHA256.HashData(bytes)))
        throw new InvalidDataException("The retained Blob version failed its recovery checksum.");

    await blob.UploadAsync(BinaryData.FromBytes(recoveredVersion), overwrite: true);
    var restored = (await blob.DownloadContentAsync()).Value.Content.ToArray();
    if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(restored), SHA256.HashData(bytes)))
        throw new InvalidDataException("The restored Blob canary failed its checksum.");

    await blob.DeleteAsync(DeleteSnapshotsOption.IncludeSnapshots);
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        status = "recovered",
        sha256 = expectedSha256,
        bytes = bytes.Length
    }));
    return 0;
}

static string? RequirePostgresConnection()
{
    var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
    if (!string.IsNullOrWhiteSpace(connection)) return connection;
    Console.Error.WriteLine("ConnectionStrings__Postgres is required.");
    return null;
}

static CivilSiteDbContext CreateDatabase(string connection)
{
    var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
        .UseNpgsql(connection, npgsql => npgsql.UseNetTopologySuite())
        .Options;
    return new CivilSiteDbContext(options);
}
