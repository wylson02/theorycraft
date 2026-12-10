using Microsoft.Extensions.Options;

namespace Theorycraft.Ingestion;

/// <summary>Runs the patch ingestion at startup, then every <see cref="IngestionOptions.Interval"/>.</summary>
public sealed partial class Worker(
    IServiceScopeFactory scopeFactory,
    IOptions<IngestionOptions> options,
    ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval);

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var ingestion = scope.ServiceProvider.GetRequiredService<PatchIngestionService>();
            await ingestion.IngestLatestAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Keep the worker alive: the next tick will retry.
            LogIngestionFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Patch ingestion failed.")]
    private partial void LogIngestionFailed(Exception exception);
}
