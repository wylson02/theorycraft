using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Theorycraft.Core.Items;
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

        // Read before adding the new patch, so that "previous" cannot be the patch being ingested.
        var previous = await db.PatchFiles
            .Where(f => f.Kind == PatchFileKind.Items)
            .OrderByDescending(f => f.Patch!.IngestedAt)
            .Select(f => new { f.Patch!.Version, f.Content })
            .FirstOrDefaultAsync(cancellationToken);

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
        CheckShopItemCount(version, items, previous?.Version, previous?.Content);

        return new PatchIngestionResult(version, PatchIngestionOutcome.Ingested);
    }

    /// <summary>
    /// Logs the number of Summoner's Rift shop items and warns on a suspicious variation.
    /// Never throws on bad item data: the raw files are already stored, and the guard rail
    /// must not prevent ingestion.
    /// </summary>
    private void CheckShopItemCount(string version, string itemsJson, string? previousVersion, string? previousItemsJson)
    {
        var count = TryCountShopItems(version, itemsJson);
        if (count is null)
        {
            return;
        }

        if (previousVersion is null || previousItemsJson is null)
        {
            LogShopItemCount(version, count.Value);
            return;
        }

        var previousCount = TryCountShopItems(previousVersion, previousItemsJson);
        if (previousCount is null)
        {
            LogShopItemCount(version, count.Value);
            return;
        }

        LogShopItemCountComparedTo(version, count.Value, previousVersion, previousCount.Value);

        if (ShopItemCountCheck.IsSuspicious(previousCount.Value, count.Value))
        {
            LogSuspiciousShopItemCount(
                version, count.Value, previousVersion, previousCount.Value, ShopItemCountCheck.MaxVariationPercent);
        }
    }

    private int? TryCountShopItems(string version, string itemsJson)
    {
        try
        {
            return ItemCatalog.CountSummonersRiftShop(ItemCatalog.FromItemJson(itemsJson));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            LogUnreadableItems(version, ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Patch {Version} already ingested; nothing to download.")]
    private partial void LogAlreadyIngested(string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "New patch {Version} found; downloading champions and items.")]
    private partial void LogDownloading(string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Patch {Version} ingested.")]
    private partial void LogIngested(string version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Patch {Version}: {Count} items in the Summoner's Rift shop.")]
    private partial void LogShopItemCount(string version, int count);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Patch {Version}: {Count} items in the Summoner's Rift shop (patch {PreviousVersion}: {PreviousCount}).")]
    private partial void LogShopItemCountComparedTo(string version, int count, string previousVersion, int previousCount);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Patch {Version}: {Count} shop items vs {PreviousCount} in patch {PreviousVersion}, more than "
            + "{MaxVariationPercent}% of variation. Riot may have changed item.json: re-check the item filter heuristics.")]
    private partial void LogSuspiciousShopItemCount(
        string version, int count, string previousVersion, int previousCount, int maxVariationPercent);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Patch {Version}: item.json could not be read by the item filter; shop item count unavailable.")]
    private partial void LogUnreadableItems(string version, Exception exception);
}
