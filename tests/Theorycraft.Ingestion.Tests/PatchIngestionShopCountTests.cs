using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Theorycraft.Data;
using Theorycraft.Data.Entities;
using Microsoft.Extensions.Options;
using Theorycraft.Ingestion.CommunityDragon;
using Theorycraft.Ingestion.DataDragon;
using Theorycraft.Ingestion.Tests.Fakes;

namespace Theorycraft.Ingestion.Tests;

/// <summary>Guard rail: shop item count logged on every ingestion, warning above 10% of variation.</summary>
public sealed class PatchIngestionShopCountTests : IDisposable
{
    private const string VersionsPath = "/api/versions.json";
    private const string ChampionsPath = "/cdn/15.24.1/data/en_US/championFull.json";
    private const string ItemsPath = "/cdn/15.24.1/data/en_US/item.json";

    private readonly FakeHttpMessageHandler _handler = new FakeHttpMessageHandler()
        .Respond(VersionsPath, """["15.24.1", "15.23.1"]""")
        .Respond(ChampionsPath, """{"data":{}}""");

    private readonly TheorycraftDbContext _db = new(
        new DbContextOptionsBuilder<TheorycraftDbContext>()
            .UseInMemoryDatabase($"shop-count-{Guid.NewGuid()}")
            .Options);

    private readonly CollectingLogger<PatchIngestionService> _logger = new();

    /// <summary>item.json with <paramref name="count"/> regular Summoner's Rift items (ids 1000, 1001...).</summary>
    private static string ShopItemsJson(int count)
    {
        var json = new StringBuilder("""{"data":{""");
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                json.Append(',');
            }

            json.Append($$$"""
                "{{{1000 + i}}}":{"name":"Item {{{i}}}","gold":{"total":500,"purchasable":true},"maps":{"11":true}}
                """);
        }

        return json.Append("}}").ToString();
    }

    private async Task SeedPreviousPatchAsync(string itemsJson)
    {
        _db.Patches.Add(new Patch
        {
            Version = "15.23.1",
            IngestedAt = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero),
            Files = [new PatchFile { Kind = PatchFileKind.Items, Content = itemsJson }],
        });
        await _db.SaveChangesAsync();
    }

    private Task IngestAsync(string itemsJson)
    {
        _handler.Respond(ItemsPath, itemsJson);
        var service = new PatchIngestionService(
            _db, new DataDragonClient(_handler.CreateClient()),
        new CommunityDragonClient(_handler.CreateClient()),
        Options.Create(new IngestionOptions()), TimeProvider.System, _logger);
        return service.IngestLatestAsync();
    }

    private IEnumerable<string> Warnings => _logger.Entries.Where(e => e.Level == LogLevel.Warning).Select(e => e.Message);

    [Fact]
    public async Task FirstPatch_LogsCountWithoutWarning()
    {
        await IngestAsync(ShopItemsJson(20));

        Assert.Contains(_logger.Entries, e =>
            e.Level == LogLevel.Information && e.Message == "Patch 15.24.1: 20 items in the Summoner's Rift shop.");
        Assert.Empty(Warnings);
    }

    [Fact]
    public async Task VariationOfTenPercent_LogsBothCountsWithoutWarning()
    {
        await SeedPreviousPatchAsync(ShopItemsJson(20));

        await IngestAsync(ShopItemsJson(22));

        Assert.Contains(_logger.Entries, e =>
            e.Message == "Patch 15.24.1: 22 items in the Summoner's Rift shop (patch 15.23.1: 20).");
        Assert.Empty(Warnings);
    }

    [Fact]
    public async Task VariationAboveTenPercent_Warns()
    {
        await SeedPreviousPatchAsync(ShopItemsJson(20));

        await IngestAsync(ShopItemsJson(23));

        var warning = Assert.Single(Warnings);
        Assert.StartsWith("Patch 15.24.1: 23 shop items vs 20 in patch 15.23.1, more than 10% of variation.", warning);
    }

    [Fact]
    public async Task UnreadableItems_StillIngestedAndWarns()
    {
        await IngestAsync("""{"data":{"1001":{}}}""");

        Assert.Equal(1, await _db.Patches.CountAsync());
        var warning = Assert.Single(Warnings);
        Assert.Contains("could not be read", warning);
    }

    public void Dispose() => _db.Dispose();
}
