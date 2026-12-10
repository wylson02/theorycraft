using Theorycraft.Data;
using Theorycraft.Ingestion;
using Theorycraft.Ingestion.CommunityDragon;
using Theorycraft.Ingestion.DataDragon;

DotEnv.LoadIfPresent();

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddTheorycraftData(PostgresConnection.FromEnvironment());

builder.Services.Configure<IngestionOptions>(builder.Configuration.GetSection(IngestionOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddHttpClient<DataDragonClient>(client =>
    {
        client.BaseAddress = DataDragonClient.DefaultBaseAddress;
        client.Timeout = TimeSpan.FromMinutes(5);
    })
    .AddStandardResilienceHandler(resilience =>
    {
        // championFull.json is several MB: allow more than the 10 s default per attempt.
        resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
        resilience.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
        resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(2);
    });

builder.Services
    .AddHttpClient<CommunityDragonClient>(client =>
    {
        client.BaseAddress = CommunityDragonClient.DefaultBaseAddress;
        client.Timeout = TimeSpan.FromMinutes(2);
    })
    .AddStandardResilienceHandler();

builder.Services.AddScoped<PatchIngestionService>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
