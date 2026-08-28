using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Core;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using CivilSite.Core;
using CivilSite.Worker;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;

var builder = Host.CreateApplicationBuilder(args);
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
        .AddMeter("CivilSiteIntelligence.Reporting", "CivilSiteIntelligence.SourceContracts"))
        .UseAzureMonitor();
}
var providers = builder.Configuration.GetSection("Providers").Get<ProviderOptions>() ?? new ProviderOptions();
providers.NbiDatasetPath ??= builder.Configuration["NBI_DATASET_PATH"];
builder.Services.AddSingleton(providers);

var postgres = builder.Configuration.GetConnectionString("Postgres");
builder.Services.AddDbContextFactory<CivilSiteDbContext>(options =>
{
    if (!string.IsNullOrWhiteSpace(postgres))
    {
        options.UseNpgsql(postgres, npgsql => npgsql.UseNetTopologySuite());
    }
    else
    {
        var configuredPath = builder.Configuration["Database:Path"] ?? "../api/data/civil-site.db";
        var path = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        options.UseSqlite($"Data Source={path}");
    }
});

builder.Services.AddScoped<IReportRepository, EfReportRepository>();
builder.Services.AddScoped<ReportProcessor>();
builder.Services.AddSingleton<IProviderResultCache, EfProviderResultCache>();
builder.Services.AddSingleton<IRawProviderCache, EfRawProviderCache>();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
var artifactServiceUri = builder.Configuration["Storage:ServiceUri"];
if (!string.IsNullOrWhiteSpace(artifactServiceUri))
{
    builder.Services.AddSingleton<IArtifactStore>(provider => new BlobArtifactStore(
        new BlobServiceClient(new Uri(artifactServiceUri), provider.GetRequiredService<TokenCredential>()),
        builder.Configuration["Storage:Container"] ?? "reports"));
}
else
{
    var artifactPath = builder.Configuration["Storage:LocalPath"] ?? "../api/data/artifacts";
    builder.Services.AddSingleton<IArtifactStore>(new LocalArtifactStore(Path.GetFullPath(artifactPath, builder.Environment.ContentRootPath)));
}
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
builder.Services.AddHttpClient<SourceContractMonitor>(client => client.Timeout = TimeSpan.FromSeconds(30)).AddStandardResilienceHandler();
builder.Services.AddHostedService(provider => provider.GetRequiredService<SourceContractMonitor>());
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
var serviceBusNamespace = builder.Configuration["ServiceBus:FullyQualifiedNamespace"];
var serviceBusQueue = builder.Configuration["ServiceBus:QueueName"] ?? "report-jobs";
if (!string.IsNullOrWhiteSpace(serviceBusNamespace))
{
    builder.Services.AddSingleton(provider => new ServiceBusClient(
        serviceBusNamespace,
        provider.GetRequiredService<TokenCredential>()));
    builder.Services.AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateProcessor(
        serviceBusQueue,
        new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 4,
            MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5),
            PrefetchCount = 4
        }));
    builder.Services.AddHostedService<ServiceBusReportWorker>();
}
else
{
    builder.Services.AddHostedService<ReportWorker>();
}

var host = builder.Build();
if (builder.Environment.IsDevelopment() || builder.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = host.Services.CreateScope();
    await DatabaseBootstrapper.InitializeAsync(scope.ServiceProvider.GetRequiredService<CivilSiteDbContext>());
}
await host.RunAsync();
