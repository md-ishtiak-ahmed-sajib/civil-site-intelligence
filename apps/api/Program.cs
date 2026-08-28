using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Messaging.ServiceBus;
using CivilSite.Api;
using CivilSite.Core;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using System.Diagnostics;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();
ProductionConfigurationValidator.Validate(builder);
builder.Services.AddSingleton(provider => new CommercePolicy(
    provider.GetRequiredService<IConfiguration>()["Billing:Mode"] ?? CommerceModes.Disabled,
    provider.GetRequiredService<IHostEnvironment>().IsDevelopment(),
    provider.GetRequiredService<IConfiguration>()["App:ReleaseChannel"],
    provider.GetRequiredService<IConfiguration>().GetValue("BetaDeveloperAccess:Enabled", false)
        ? provider.GetRequiredService<IConfiguration>()["BetaDeveloperAccess:ObjectId"]
        : null,
    provider.GetRequiredService<IConfiguration>().GetValue("BetaDeveloperAccess:Enabled", false)
        && provider.GetRequiredService<IConfiguration>().GetValue("BetaDeveloperAccess:Unlimited", false)));

if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics
        .AddMeter("CivilSiteIntelligence.Api", "CivilSiteIntelligence.Reporting", "CivilSiteIntelligence.Pdf"))
        .UseAzureMonitor();
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddCheck<DependencyHealthCheck>("required-dependencies", tags: ["ready"]);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = static async (context, token) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            title = "Too many requests",
            status = StatusCodes.Status429TooManyRequests,
            detail = "Wait and retry the request.",
            correlationId = context.HttpContext.TraceIdentifier
        }, token);
    };
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
    options.AddPolicy("report-write", context => Fixed(context, 10, TimeSpan.FromMinutes(1)));
    options.AddPolicy("export", context => Fixed(context, 20, TimeSpan.FromMinutes(1)));
    options.AddPolicy("maps", context => Fixed(context, 60, TimeSpan.FromMinutes(1)));
    options.AddPolicy("billing", context => Fixed(context, 5, TimeSpan.FromMinutes(5)));
    options.AddPolicy("webhook", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

var providerOptions = builder.Configuration.GetSection("Providers").Get<ProviderOptions>() ?? new ProviderOptions();
providerOptions.NbiDatasetPath ??= builder.Configuration["NBI_DATASET_PATH"];
builder.Services.AddSingleton(providerOptions);

var postgres = builder.Configuration.GetConnectionString("Postgres");
builder.Services.AddDbContextFactory<CivilSiteDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(postgres))
    {
        options.UseNpgsql(postgres, npgsql => npgsql.UseNetTopologySuite());
    }
    else
    {
        var configuredPath = builder.Configuration["Database:Path"]
            ?? builder.Configuration["CSI_DATABASE_PATH"]
            ?? Path.Combine(builder.Environment.ContentRootPath, "data", "civil-site.db");
        var databasePath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        options.UseSqlite($"Data Source={databasePath}");
    }
});

builder.Services.AddScoped<IReportRepository, EfReportRepository>();
builder.Services.AddScoped<QuotaService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ReportProcessor>();
builder.Services.AddScoped<ProviderReadinessService>();
builder.Services.AddSingleton<BetaDeveloperEntitlementProvisioner>();
builder.Services.AddSingleton<IProviderResultCache, EfProviderResultCache>();
builder.Services.AddSingleton<IRawProviderCache, EfRawProviderCache>();
builder.Services.AddSingleton<IClock, CivilSite.Core.SystemClock>();
builder.Services.AddSingleton<IReportExporter, ReportExporter>();
builder.Services.AddHttpClient<TerrainProvider>(client => client.Timeout = TimeSpan.FromSeconds(40)).AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 1;
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(12);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(35);
});
builder.Services.AddHttpClient<SoilProvider>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<FloodProvider>(client => client.Timeout = TimeSpan.FromSeconds(35)).AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 1;
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(12);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddHttpClient<WaterProvider>(client => client.Timeout = TimeSpan.FromSeconds(25)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<EnvironmentProvider>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<CensusLocationResolver>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddTransient<IUnitedStatesLocationResolver>(provider => provider.GetRequiredService<CensusLocationResolver>());
builder.Services.AddHttpClient<NwsConditionsProvider>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<NoaaClimateProvider>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<UsgsSeismicityProvider>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<AirNowProvider>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<NrelSolarResourceProvider>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<NwiWetlandsProvider>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<NlcdLandCoverProvider>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<LocalContextProvider>(client => client.Timeout = TimeSpan.FromSeconds(35)).AddStandardResilienceHandler(options =>
{
    options.Retry.MaxRetryAttempts = 1;
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(12);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<TerrainProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<SoilProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<FloodProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<WaterProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<EnvironmentProvider>());
builder.Services.AddTransient<ISiteDataProvider, TransportationProvider>();
builder.Services.AddTransient<ISiteDataProvider, CensusProvider>();
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<NwsConditionsProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<NoaaClimateProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<UsgsSeismicityProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<AirNowProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<NrelSolarResourceProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<NwiWetlandsProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<NlcdLandCoverProvider>());
builder.Services.AddTransient<ISiteDataProvider>(provider => provider.GetRequiredService<LocalContextProvider>());
builder.Services.AddScoped<BillingService>();
builder.Services.AddSingleton<IStripeBillingGateway, StripeBillingGateway>();
builder.Services.AddHttpClient<AzureMapsGeocodingService>(client => client.Timeout = TimeSpan.FromSeconds(15)).AddStandardResilienceHandler();
builder.Services.AddHttpClient<AzureMapsStaticImageService>(client => client.Timeout = TimeSpan.FromSeconds(20)).AddStandardResilienceHandler();
builder.Services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
builder.Services.AddArtifactStore(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddHttpClient<ReportPdfService>(client => client.Timeout = TimeSpan.FromSeconds(45)).AddStandardResilienceHandler();

var authority = builder.Configuration["Authentication:Authority"];
if (!string.IsNullOrWhiteSpace(authority))
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.Audience = builder.Configuration["Authentication:Audience"];
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
    });
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddAuthentication("Development")
        .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthenticationHandler>("Development", _ => { });
}
else
{
    throw new InvalidOperationException("Development authentication is allowed only in the Development environment.");
}
builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(context => context.User.HasScope(UserContext.AccessAsUserScope))
        .Build();
});
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(builder.Configuration["App:PublicUrl"] ?? "http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

var serviceBusNamespace = builder.Configuration["ServiceBus:FullyQualifiedNamespace"];
var serviceBusQueue = builder.Configuration["ServiceBus:QueueName"] ?? "report-jobs";
if (!string.IsNullOrWhiteSpace(serviceBusNamespace))
{
    builder.Services.AddSingleton(provider => new ServiceBusClient(
        serviceBusNamespace,
        provider.GetRequiredService<TokenCredential>()));
    builder.Services.AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateSender(serviceBusQueue));
    builder.Services.AddHostedService<ReportOutboxDispatcher>();
}
else if (builder.Configuration.GetValue("Worker:RunInApi", true))
{
    builder.Services.AddHostedService<QueuedReportWorker>();
}

var app = builder.Build();
var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1
};
if (System.Net.IPNetwork.TryParse(app.Configuration["Proxy:KnownNetwork"], out var knownProxyNetwork))
    forwardedHeaders.KnownIPNetworks.Add(knownProxyNetwork);
app.UseForwardedHeaders(forwardedHeaders);
if (app.Environment.IsProduction())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    Activity.Current?.SetTag("url.query", null);
    Activity.Current?.SetTag("http.request.header.authorization", null);
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    await next();
    Activity.Current?.SetTag("url.query", null);
    Activity.Current?.SetTag("http.request.header.authorization", null);
});
app.UseCors();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    await context.RequestServices.GetRequiredService<BetaDeveloperEntitlementProvisioner>()
        .EnsureAsync(context.User, context.RequestAborted);
    await next();
});
app.UseAuthorization();
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

if (app.Environment.IsDevelopment() || app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await DatabaseBootstrapper.InitializeAsync(scope.ServiceProvider.GetRequiredService<CivilSiteDbContext>());

    if (app.Environment.IsDevelopment())
    {
        var demoPlan = app.Configuration["Development:DemoPlan"] ?? "pro";
        if (demoPlan is not ("free" or "pro"))
            throw new InvalidOperationException("Development:DemoPlan must be 'free' or 'pro'.");
        var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
        var entitlement = await repository.GetEntitlementAsync("demo-user", CancellationToken.None);
        entitlement.Plan = demoPlan;
        entitlement.StripeStatus = demoPlan == "pro" ? "development" : null;
        entitlement.GraceEndsAt = null;
        entitlement.EntitlementSource = demoPlan == "pro" ? EntitlementSources.Development : null;
        entitlement.AccessEndsAt = null;
        entitlement.ExternalIdentityObjectId = null;
        await repository.SaveEntitlementAsync(entitlement, CancellationToken.None);
    }
}

var api = app.MapGroup("/api/v1").RequireAuthorization();

api.MapGet("/projects", async (HttpContext context, IReportRepository repository, CancellationToken token) =>
    Results.Ok(await repository.ListProjectsAsync(context.User.GetUserId(), token)))
    .Produces<IReadOnlyList<ProjectDocument>>();

api.MapPost("/projects", async (CreateProjectRequest request, HttpContext context, ReportService service, CancellationToken token) =>
    Results.Created("/api/v1/projects", await service.CreateProjectAsync(context.User.GetUserId(), request.Name, token)))
    .Produces<ProjectDocument>(StatusCodes.Status201Created);

api.MapPut("/projects/{projectId}", async (string projectId, UpdateProjectRequest request, HttpContext context, ReportService service, CancellationToken token) =>
{
    var project = await service.UpdateProjectAsync(context.User.GetUserId(), projectId, request.Name, token);
    return project is null ? Results.NotFound() : Results.Ok(project);
}).Produces<ProjectDocument>().Produces(StatusCodes.Status404NotFound);

api.MapDelete("/projects/{projectId}", async (string projectId, HttpContext context, IReportRepository repository, IArtifactStore artifacts, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var reports = await repository.ListReportsAsync(userId, token);
    foreach (var report in reports.Where(item => item.ProjectId == projectId))
        await artifacts.DeleteReportAsync(userId, report.Id, token);
    await repository.DeleteProjectAsync(userId, projectId, token);
    return Results.NoContent();
});

api.MapGet("/reports", async (HttpContext context, IReportRepository repository, CancellationToken token) =>
    Results.Ok(await repository.ListReportsAsync(context.User.GetUserId(), token)))
    .Produces<IReadOnlyList<ReportDocument>>();

api.MapPost("/reports", async (CreateReportRequest request, HttpContext context, ReportService service, CancellationToken token) =>
{
    var report = await service.CreateAsync(context.User.GetUserId(), request, token, context.Request.Headers["Idempotency-Key"].FirstOrDefault(), "create-report");
    return Results.Accepted($"/api/v1/reports/{report.Id}", report);
}).Produces<ReportDocument>(StatusCodes.Status202Accepted).RequireRateLimiting("report-write");

api.MapGet("/reports/{reportId}", async (string reportId, HttpContext context, IReportRepository repository, CancellationToken token) =>
{
    var report = await repository.GetReportAsync(context.User.GetUserId(), reportId, token);
    return report is null ? Results.NotFound() : Results.Ok(report);
}).Produces<ReportDocument>().Produces(StatusCodes.Status404NotFound);

api.MapGet("/reports/{reportId}/artifacts/{artifactId}", async (string reportId, string artifactId, HttpContext context, IReportRepository repository, IArtifactStore artifacts, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null) return Results.NotFound();
    var reference = report.Modules.Values.SelectMany(module => module.Evidence)
        .SelectMany(evidence => evidence.Artifacts ?? [])
        .SingleOrDefault(item => string.Equals(item.Id, artifactId, StringComparison.Ordinal));
    if (reference is null) return Results.NotFound();
    var artifact = await artifacts.GetAsync(userId, ArtifactKeys.Evidence(reportId, reference.Id), token);
    if (artifact is null) return Results.NotFound();
    var checksum = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(artifact.Content)).ToLowerInvariant();
    return !string.Equals(checksum, reference.Sha256, StringComparison.Ordinal)
        ? Results.Problem("The stored evidence artifact failed its integrity check.", statusCode: StatusCodes.Status500InternalServerError)
        : Results.File(artifact.Content, reference.ContentType);
}).Produces(StatusCodes.Status404NotFound);

api.MapGet("/reports/{reportId}/map", async (string reportId, HttpContext context, IReportRepository repository, AzureMapsStaticImageService maps, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null) return Results.NotFound();
    var map = await maps.GetOrCreateAsync(userId, report, token);
    if (map is null) return Results.Problem("A static map is not available for this report.", statusCode: StatusCodes.Status503ServiceUnavailable);
    context.Response.Headers.ETag = $"\"{map.Sha256}\"";
    context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    context.Response.Headers["X-Artifact-Sha256"] = map.Sha256;
    context.Response.Headers["X-Snapshot-Id"] = report.Id;
    return Results.File(map.Content, map.ContentType);
}).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status503ServiceUnavailable).RequireRateLimiting("maps");

api.MapPost("/reports/{reportId}/refresh", async (string reportId, HttpContext context, IReportRepository repository, ReportService service, CancellationToken token) =>
{
    var existing = await repository.GetReportAsync(context.User.GetUserId(), reportId, token);
    if (existing is null)
    {
        return Results.NotFound();
    }
    var refreshed = await service.CreateAsync(existing.UserId, new CreateReportRequest(
        existing.ProjectId, existing.Site.Latitude, existing.Site.Longitude, existing.Site.RadiusMiles, existing.Site.NormalizedAddress), token,
        context.Request.Headers["Idempotency-Key"].FirstOrDefault(), $"refresh:{reportId}");
    return Results.Accepted($"/api/v1/reports/{refreshed.Id}", refreshed);
}).Produces<ReportDocument>(StatusCodes.Status202Accepted).Produces(StatusCodes.Status404NotFound).RequireRateLimiting("report-write");

api.MapPost("/reports/{reportId}/modules/{moduleKey}/retry", async (string reportId, string moduleKey, HttpContext context, IReportRepository repository, ReportProcessor processor, CancellationToken token) =>
{
    if (await repository.GetReportAsync(context.User.GetUserId(), reportId, token) is null)
    {
        return Results.NotFound();
    }
    return Results.Ok(await processor.RetryModuleAsync(
        reportId, moduleKey, context.Request.Headers["Idempotency-Key"].FirstOrDefault(), token));
}).Produces<ReportDocument>().Produces(StatusCodes.Status404NotFound).RequireRateLimiting("report-write");

api.MapGet("/reports/{reportId}/pdf", async (string reportId, HttpContext context, IReportRepository repository, ReportPdfService pdfs, IClock clock, CommercePolicy commerce, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null)
    {
        return Results.NotFound();
    }
    var entitlement = await repository.GetEntitlementAsync(userId, token);
    return Results.File(await pdfs.CreateAsync(userId, report, !commerce.HasProAccess(entitlement, clock.UtcNow), token), "application/pdf", $"civil-site-{report.Id[..8]}.pdf");
}).RequireRateLimiting("export");

api.MapGet("/reports/{reportId}/print", async (string reportId, HttpContext context, IReportRepository repository, IReportExporter exporter, IArtifactStore artifacts, AzureMapsStaticImageService maps, ReportPdfService pdfs, IClock clock, CommercePolicy commerce, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null)
    {
        return Results.NotFound();
    }
    var entitlement = await repository.GetEntitlementAsync(userId, token);
    var isPro = commerce.HasProAccess(entitlement, clock.UtcNow);
    var storedLogo = isPro ? await artifacts.GetAsync(userId, "branding/logo", token) : null;
    var logo = storedLogo is null ? null : new BrandingAsset(storedLogo.Content, storedLogo.ContentType);
    var storedMap = await maps.GetOrCreateAsync(userId, report, token);
    return Results.File(exporter.ToPrintableHtml(report, !isPro, logo, storedMap?.AsBrandingAsset(),
        await pdfs.LoadEvidenceAssetsAsync(userId, report, token)), "text/html; charset=utf-8");
}).RequireRateLimiting("export");

api.MapGet("/reports/{reportId}/exports/{format}", async (string reportId, string format, HttpContext context, IReportRepository repository, IReportExporter exporter, IArtifactStore artifacts, IClock clock, CommercePolicy commerce, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var entitlement = await repository.GetEntitlementAsync(userId, token);
    if (!commerce.HasProAccess(entitlement, clock.UtcNow))
    {
        return Results.Problem("CSV and GeoJSON exports require the Pro plan.", statusCode: StatusCodes.Status403Forbidden);
    }
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null)
    {
        return Results.NotFound();
    }
    var normalizedFormat = format.ToLowerInvariant();
    if (normalizedFormat is not ("csv" or "geojson"))
        return Results.BadRequest(new { error = "Format must be csv or geojson." });
    var content = normalizedFormat == "csv" ? exporter.ToCsv(report) : exporter.ToGeoJson(report);
    var contentType = normalizedFormat == "csv" ? "text/csv" : "application/geo+json";
    await artifacts.SaveAsync(userId, $"reports/{report.Id}/report.{normalizedFormat}", content, contentType, token);
    return Results.File(content, contentType, $"civil-site-{report.Id[..8]}.{normalizedFormat}");
}).RequireRateLimiting("export");

api.MapGet("/usage", async (HttpContext context, QuotaService quota, CancellationToken token) =>
    Results.Ok(await quota.GetUsageAsync(context.User.GetUserId(), token)))
    .Produces<UsageSummary>();

api.MapGet("/offline-copies", async (HttpContext context, IReportRepository repository, CancellationToken token) =>
    Results.Ok(await repository.ListOfflineCopiesAsync(context.User.GetUserId(), token)))
    .Produces<IReadOnlyList<OfflineCopyDocument>>();

api.MapPut("/offline-copies/{reportId}", async (string reportId, SaveOfflineCopyRequest request, HttpContext context, IReportRepository repository, IClock clock, CancellationToken token) =>
{
    if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 80)
        return Results.BadRequest(new { error = "DeviceId must contain 1 to 80 characters." });
    var userId = context.User.GetUserId();
    var report = await repository.GetReportAsync(userId, reportId, token);
    if (report is null) return Results.NotFound();
    if (report.Status is not (ReportStatus.Complete or ReportStatus.Partial))
        return Results.BadRequest(new { error = "Only completed report snapshots can be saved offline." });
    var savedAt = clock.UtcNow;
    await repository.SaveOfflineCopyAsync(userId, reportId, request.DeviceId, savedAt, token);
    return Results.Ok(new OfflineCopyDocument(reportId, request.DeviceId, savedAt));
}).Produces<OfflineCopyDocument>().Produces(StatusCodes.Status404NotFound);

api.MapDelete("/offline-copies/{reportId}", async (string reportId, string deviceId, HttpContext context, IReportRepository repository, CancellationToken token) =>
{
    await repository.DeleteOfflineCopyAsync(context.User.GetUserId(), reportId, deviceId, token);
    return Results.NoContent();
});

api.MapGet("/account/export", async (HttpContext context, IReportRepository repository, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    var projects = await repository.ListProjectsAsync(userId, token);
    var reports = await repository.ListReportsAsync(userId, token);
    var offlineCopies = await repository.ListOfflineCopiesAsync(userId, token);
    var entitlement = await repository.GetEntitlementAsync(userId, token);
    return Results.Ok(new
    {
        exportedAt = DateTimeOffset.UtcNow,
        projects,
        reports,
        offlineCopies,
        entitlement = new
        {
            entitlement.Plan,
            entitlement.CurrentPeriodStart,
            entitlement.CurrentPeriodEnd,
            entitlement.CancelAtPeriodEnd,
            entitlement.EntitlementSource,
            entitlement.AccessEndsAt
        }
    });
});

api.MapGet("/account/branding", async (HttpContext context, IArtifactStore artifacts, CancellationToken token) =>
    Results.Ok(new BrandingStatus(await artifacts.GetAsync(context.User.GetUserId(), "branding/logo", token) is not null)))
    .Produces<BrandingStatus>();

api.MapGet("/account/branding/logo", async (HttpContext context, IArtifactStore artifacts, CancellationToken token) =>
{
    var logo = await artifacts.GetAsync(context.User.GetUserId(), "branding/logo", token);
    return logo is null ? Results.NotFound() : Results.File(logo.Content, logo.ContentType);
});

api.MapPut("/account/branding/logo", async (HttpRequest request, HttpContext context, IReportRepository repository, IArtifactStore artifacts, IClock clock, CommercePolicy commerce, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    if (!commerce.HasProAccess(await repository.GetEntitlementAsync(userId, token), clock.UtcNow))
        return Results.Problem("Company branding requires the Pro plan.", statusCode: StatusCodes.Status403Forbidden);
    if (!request.HasFormContentType)
        return Results.BadRequest(new { error = "Send a multipart form containing a logo file." });
    var form = await request.ReadFormAsync(token);
    var file = form.Files.GetFile("logo");
    if (file is null || file.Length == 0 || file.Length > LogoValidation.MaximumBytes)
        return Results.BadRequest(new { error = "Choose a PNG or JPEG logo no larger than 2 MB." });
    await using var stream = file.OpenReadStream();
    using var buffer = new MemoryStream();
    await stream.CopyToAsync(buffer, token);
    var content = buffer.ToArray();
    var contentType = LogoValidation.Validate(content);
    await artifacts.SaveAsync(userId, "branding/logo", content, contentType, token);
    return Results.Ok(new BrandingStatus(true));
}).DisableAntiforgery().Produces<BrandingStatus>().Produces(StatusCodes.Status403Forbidden);

api.MapDelete("/account/branding/logo", async (HttpContext context, IArtifactStore artifacts, CancellationToken token) =>
{
    await artifacts.DeleteAsync(context.User.GetUserId(), "branding/logo", token);
    return Results.NoContent();
});

api.MapDelete("/account", async (HttpContext context, IReportRepository repository, IArtifactStore artifacts, BillingService billing, CancellationToken token) =>
{
    var userId = context.User.GetUserId();
    await billing.CancelForAccountDeletionAsync(userId, token);
    await artifacts.DeleteUserAsync(userId, token);
    await repository.DeleteAccountAsync(userId, token);
    return Results.NoContent();
}).RequireRateLimiting("billing");

api.MapPost("/billing/checkout", async (HttpContext context, BillingService billing, CancellationToken token) =>
    Results.Ok(new BillingLink(await billing.CreateCheckoutAsync(context.User.GetUserId(), token))))
    .Produces<BillingLink>().ProducesProblem(StatusCodes.Status503ServiceUnavailable).RequireRateLimiting("billing");

api.MapPost("/billing/portal", async (HttpContext context, BillingService billing, CancellationToken token) =>
    Results.Ok(new BillingLink(await billing.CreatePortalAsync(context.User.GetUserId(), token))))
    .Produces<BillingLink>().ProducesProblem(StatusCodes.Status503ServiceUnavailable).RequireRateLimiting("billing");

api.MapGet("/providers", () => Results.Ok(ModuleCatalog.ProviderInfo()))
    .Produces<IReadOnlyList<ProviderInfo>>();

api.MapGet("/providers/readiness", async (HttpContext context, ProviderReadinessService readiness, CancellationToken token) =>
    Results.Ok(await readiness.GetAsync(context.User.GetUserId(), token)))
    .Produces<IReadOnlyList<ProviderReadinessInfo>>();

api.MapGet("/maps/token", async (TokenCredential credential, IConfiguration configuration, CancellationToken token) =>
{
    if (string.IsNullOrWhiteSpace(configuration["AzureMaps:ClientId"]))
    {
        return Results.Problem("Azure Maps is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    var accessToken = await credential.GetTokenAsync(new TokenRequestContext(["https://atlas.microsoft.com/.default"]), token);
    return Results.Ok(new MapAccessToken(accessToken.Token, accessToken.ExpiresOn));
}).Produces<MapAccessToken>().Produces(StatusCodes.Status503ServiceUnavailable).RequireRateLimiting("maps");

api.MapGet("/maps/search", async (string query, AzureMapsGeocodingService maps, CancellationToken token) =>
    Results.Ok(await maps.SearchAsync(query, token)))
    .Produces<IReadOnlyList<LocationSearchResult>>().RequireRateLimiting("maps");

api.MapGet("/maps/reverse", async (double latitude, double longitude, AzureMapsGeocodingService maps, CancellationToken token) =>
{
    var result = await maps.ReverseAsync(latitude, longitude, token);
    return result is null ? Results.NotFound() : Results.Ok(result);
}).Produces<LocationSearchResult>().Produces(StatusCodes.Status404NotFound).RequireRateLimiting("maps");

app.MapPost("/api/v1/webhooks/stripe", async (HttpRequest request, BillingService billing, CancellationToken token) =>
{
    using var reader = new StreamReader(request.Body);
    var payload = await reader.ReadToEndAsync(token);
    await billing.ProcessWebhookAsync(payload, request.Headers["Stripe-Signature"].ToString(), token);
    return Results.Ok();
}).RequireRateLimiting("webhook");

app.Run();

static RateLimitPartition<string> Fixed(HttpContext context, int permitLimit, TimeSpan window) =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 });

public partial class Program;
