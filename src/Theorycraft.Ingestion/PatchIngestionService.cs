using Microsoft.EntityFrameworkCore;
using Theorycraft.Data;
using Theorycraft.Data.Entities;
using Theorycraft.Ingestion.DataDragon;

namespace Theorycraft.Ingestion;

public enum PatchIngestionOutcome
{
    Ingested,
    AlreadyIngested,
}

public sealed record PatchIngestionResult(string Version, PatchIngestionOutcome Outcome);

/// <summary>Downloads the latest Data Dragon patch and stores its raw files.</summary>
public sealed partial class PatchIngestionService(
    TheorycraftDbContext db,
    DataDragonClient dataDragon,
    TimeProvider timeProvider,
    ILogger<PatchIngestionService> logger)
{
    public async Task<PatchIngestionResult> IngestLatestAsync(CancellationToken cancellationToken = default)
    {
        var version = await dataDragon.GetLatestVersionAsync(cancellationToken);

        if (await db.Patches.AnyAsync(p => p.Version == version, cancellationToken))
        {
            LogAlreadyIngested(version);
            return new PatchIngestionResult(version, PatchIngestionOutcome.AlreadyIngested);
        }

        LogDownloading(version);
        var champions = await dataDragon.GetChampionsJsonAsync(version, cancellationToken);
        var items = await dataDragon.GetItemsJsonAsync(version, cancellationToken);

        db.Patches.Add(new Patch
        {
            Version = version,
            IngestedAt = timeProvider.GetUtcNow(),
            Files =
            [
                new PatchFile { Kind = PatchFileKind.Champions, Content = champions },
                new PatchFile { Kind = PatchFileKind.Items, Content = items },
            ],
        });

        // Single SaveChanges: the patch and its files are stored atomically.
        await db.SaveChangesAsync(cancellationToken);

        LogIngested(version);
        return new PatchIngestionResult(version, PatchIngestionOutcome.Ingested);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Patch {Version} already ingested; nothing to download.")]
    private partial void LogAlreadyIngested(string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "New patch {Version} found; downloading champions and items.")]
    private partial void LogDownloading(string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Patch {Version} ingested.")]
    private partial void LogIngested(string version);
}
