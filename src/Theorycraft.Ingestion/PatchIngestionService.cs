using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Theorycraft.Core.Champions;
using Theorycraft.Core.Items;
using Theorycraft.Data;
using Theorycraft.Data.Entities;
using Theorycraft.Ingestion.CommunityDragon;
using Theorycraft.Ingestion.DataDragon;

namespace Theorycraft.Ingestion;

public enum PatchIngestionOutcome
{
    Ingested,
    AlreadyIngested,
}

public sealed record PatchIngestionResult(string Version, PatchIngestionOutcome Outcome);

/// <summary>
/// Downloads the latest Data Dragon patch, plus the CommunityDragon character bins of the
/// configured champions, and stores the raw files. All downloads succeed or nothing is stored.
/// </summary>
public sealed partial class PatchIngestionService(
    TheorycraftDbContext db,
    DataDragonClient dataDragon,
    CommunityDragonClient communityDragon,
    IOptions<IngestionOptions> options,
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
        var characterBins = await DownloadCharacterBinsAsync(version, cancellationToken);

        // Read before adding the new patch, so that "previous" cannot be the patch being ingested.
        var previous = await db.PatchFiles
            .Where(f => f.Kind == PatchFileKind.Items)
            .OrderByDescending(f => f.Patch!.IngestedAt)
            .Select(f => new { f.Patch!.Version, f.Content })
            .FirstOrDefaultAsync(cancellationToken);

        var patch = new Patch
        {
            Version = version,
            IngestedAt = timeProvider.GetUtcNow(),
            Files =
            [
                new PatchFile { Kind = PatchFileKind.Champions, Content = champions },
                new PatchFile { Kind = PatchFileKind.Items, Content = items },
            ],
        };

        if (characterBins.Count > 0)
        {
            patch.Files.Add(new PatchFile { Kind = PatchFileKind.CommunityDragonChampions, Content = Bundle(characterBins) });
        }

        db.Patches.Add(patch);

        // Single SaveChanges: the patch and its files are stored atomically.
        await db.SaveChangesAsync(cancellationToken);

        LogIngested(version);
        CheckShopItemCount(version, items, previous?.Version, previous?.Content);
        ReportSourceDiscrepancies(version, champions, characterBins);

        return new PatchIngestionResult(version, PatchIngestionOutcome.Ingested);
    }

    private async Task<Dictionary<string, string>> DownloadCharacterBinsAsync(string version, CancellationToken cancellationToken)
    {
        var bins = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var championId in options.Value.CommunityDragonChampions.Distinct(StringComparer.Ordinal))
        {
            bins[championId] = await communityDragon.GetCharacterBinJsonAsync(version, championId, cancellationToken);
        }

        if (bins.Count > 0)
        {
            LogCommunityDragonDownloaded(version, CommunityDragonClient.PatchFolder(version), bins.Count);
        }

        return bins;
    }

    /// <summary>{ "Ezreal": &lt;ezreal.bin.json&gt;, ... }, written without re-parsing each bin into objects.</summary>
    private static string Bundle(Dictionary<string, string> characterBins)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (championId, bin) in characterBins)
            {
                writer.WritePropertyName(championId);
                writer.WriteRawValue(bin);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Logs every stat on which Data Dragon and CommunityDragon disagree: the list of known
    /// Data Dragon errors, and candidates for data/corrections/champion-stats.json.
    /// Never throws: this is a report, not a validation.
    /// </summary>
    private void ReportSourceDiscrepancies(string version, string championsJson, Dictionary<string, string> characterBins)
    {
        foreach (var (championId, bin) in characterBins)
        {
            try
            {
                var discrepancies = ChampionStatsResolver.Compare(
                    ChampionBaseStats.FromChampionFull(championsJson, championId),
                    CommunityDragonChampionStats.FromCharacterBin(bin, championId));

                foreach (var d in discrepancies)
                {
                    LogSourceDiscrepancy(version, championId, d.Stat, d.DataDragon, d.CommunityDragon);
                }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                LogUnreadableChampion(version, championId, ex);
            }
        }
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

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Patch {Version}: {Count} CommunityDragon character bin(s) downloaded (folder {Folder}).")]
    private partial void LogCommunityDragonDownloaded(string version, string folder, int count);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Patch {Version}: {Champion}.{Stat} differs between Data Dragon ({DataDragon}) and CommunityDragon ({CommunityDragon}).")]
    private partial void LogSourceDiscrepancy(
        string version, string champion, string stat, double? dataDragon, double? communityDragon);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Patch {Version}: stats of {Champion} could not be compared between Data Dragon and CommunityDragon.")]
    private partial void LogUnreadableChampion(string version, string champion, Exception exception);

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
