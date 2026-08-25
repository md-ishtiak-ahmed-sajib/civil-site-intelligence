using System.Security.Cryptography;
using System.Text;
using CivilSite.Core;
using Microsoft.EntityFrameworkCore;

if (Environment.GetEnvironmentVariable("App__ReleaseChannel") != "beta"
    || Environment.GetEnvironmentVariable("Billing__Mode") != CommerceModes.BetaGrants)
{
    Console.Error.WriteLine("Release operations are enabled only for the beta channel in beta_grants mode.");
    return 2;
}

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
if (string.IsNullOrWhiteSpace(connection))
{
    Console.Error.WriteLine("ConnectionStrings__Postgres is required.");
    return 2;
}

if (args.Length < 3 || args[1] != "--user-id")
{
    Console.Error.WriteLine("Usage: grant --user-id <Entra subject> --expires-at <ISO-8601 UTC> | revoke --user-id <Entra subject> | show --user-id <Entra subject>");
    return 2;
}

var command = args[0].ToLowerInvariant();
var userId = args[2].Trim();
if (userId.Length is < 3 or > 200)
{
    Console.Error.WriteLine("The Entra subject identifier must contain 3 to 200 characters.");
    return 2;
}

var options = new DbContextOptionsBuilder<CivilSiteDbContext>()
    .UseNpgsql(connection, npgsql => npgsql.UseNetTopologySuite())
    .Options;
await using var database = new CivilSiteDbContext(options);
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
        Console.Error.WriteLine("Command must be grant, revoke, or show.");
        return 2;
}
