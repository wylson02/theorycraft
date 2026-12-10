using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Theorycraft.Core.Champions;
using Theorycraft.Data;
using Theorycraft.Data.Entities;
using Theorycraft.Ingestion.CommunityDragon;
using Theorycraft.Ingestion.DataDragon;
using Theorycraft.Ingestion.Tests.Fakes;

namespace Theorycraft.Ingestion.Tests;

public sealed class PatchIngestionCommunityDragonTests : IDisposable
{
    private const string EzrealBinPath = "/16.24/game/data/characters/ezreal/ezreal.bin.json";

    /// <summary>Ezreal as in Data Dragon 16.24.1: 0 AD per level.</summary>
    private const string ChampionsJson = """
        { "data": { "Ezreal": { "stats": {
            "hp": 600, "hpperlevel": 102, "hpregen": 4, "hpregenperlevel": 0.65,
            "mp": 375, "mpperlevel": 70, "mpregen": 8.5, "mpregenperlevel": 1,
            "armor": 24, "armorperlevel": 4.2, "spellblock": 33, "spellblockperlevel": 1.1,
            "attackdamage": 60, "attackdamageperlevel": 0, "attackspeed": 0.625, "attackspeedperlevel": 2.5,
            "attackrange": 550, "movespeed": 325 } } } }
        """;

    /// <summary>Ezreal's CharacterRecords/Root as in CommunityDragon 16.24 (32-bit float noise included).</summary>
    private const string EzrealBinJson = """
        { "Characters/Ezreal/CharacterRecords/Root": {
            "baseHPModifiable": { "baseValue": 600 }, "hpPerLevelModifiable": { "baseValue": 102 },
            "baseStaticHPRegenModifiable": { "baseValue": 0.800000011920929 },
            "hpRegenPerLevelModifiable": { "baseValue": 0.12999999523162842 },
            "primaryAbilityResource": {
                "{726ee5cd}": { "baseValue": 375 }, "{6216bf7b}": { "baseValue": 70 },
                "{c4ab3550}": { "baseValue": 1.7000000476837158 }, "{3a509002}": { "baseValue": 0.20000000298023224 } },
            "baseArmorModifiable": { "baseValue": 24 }, "armorPerLevelModifiable": { "baseValue": 4.199999809265137 },
            "baseMR": { "baseValue": 33 }, "mrPerLevel": { "baseValue": 1.100000023841858 },
            "baseDamageModifiable": { "baseValue": 60 }, "damagePerLevelModifiable": { "baseValue": 3.75 },
            "attackSpeedModifiable": { "baseValue": 0.625 }, "attackSpeedRatioModifiable": { "baseValue": 0.625 },
            "attackSpeedPerLevelModifiable": { "baseValue": 2.5 },
            "attackRangeModifiable": { "baseValue": 550 }, "baseMoveSpeedModifiable": { "baseValue": 325 }
        } }
        """;

    private readonly FakeHttpMessageHandler _handler = new FakeHttpMessageHandler()
        .Respond("/api/versions.json", """["16.24.1"]""")
        .Respond("/cdn/16.24.1/data/en_US/championFull.json", ChampionsJson)
        .Respond("/cdn/16.24.1/data/en_US/item.json", """{"data":{}}""")
        .Respond(EzrealBinPath, EzrealBinJson);

    private readonly TheorycraftDbContext _db = new(
        new DbContextOptionsBuilder<TheorycraftDbContext>()
            .UseInMemoryDatabase($"cdragon-{Guid.NewGuid()}")
            .Options);

    private readonly CollectingLogger<PatchIngestionService> _logger = new();

    private Task<PatchIngestionResult> IngestAsync(params string[] champions) =>
        new PatchIngestionService(
            _db,
            new DataDragonClient(_handler.CreateClient()),
            new CommunityDragonClient(_handler.CreateClient()),
            Options.Create(new IngestionOptions { CommunityDragonChampions = [.. champions] }),
            TimeProvider.System,
            _logger).IngestLatestAsync();

    [Fact]
    public async Task ConfiguredChampion_StoresItsBinInTheBundle()
    {
        await IngestAsync("Ezreal");

        Assert.Contains(EzrealBinPath, _handler.RequestedPaths);
        var bundle = await _db.PatchFiles.SingleAsync(f => f.Kind == PatchFileKind.CommunityDragonChampions);

        var stats = CommunityDragonChampionStats.FromBundle(bundle.Content, "Ezreal");
        Assert.Equal(3.75, stats.AttackDamagePerLevel);
        Assert.Equal(0.625, stats.AttackSpeedRatio);
    }

    [Fact]
    public async Task NoConfiguredChampion_StoresNoBundle()
    {
        await IngestAsync();

        Assert.DoesNotContain(EzrealBinPath, _handler.RequestedPaths);
        Assert.False(await _db.PatchFiles.AnyAsync(f => f.Kind == PatchFileKind.CommunityDragonChampions));
    }

    [Fact]
    public async Task SourceDiscrepancy_IsLogged()
    {
        await IngestAsync("Ezreal");

        var discrepancy = Assert.Single(_logger.Entries, e => e.Message.Contains("differs between"));
        Assert.Equal(LogLevel.Information, discrepancy.Level);
        Assert.Equal(
            "Patch 16.24.1: Ezreal.AttackDamagePerLevel differs between Data Dragon (0) and CommunityDragon (3.75).",
            discrepancy.Message);
    }

    [Fact]
    public async Task CommunityDragonFailure_StoresNothing()
    {
        _handler.Respond(EzrealBinPath, "not found", HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<HttpRequestException>(() => IngestAsync("Ezreal"));

        Assert.Equal(0, await _db.Patches.CountAsync());
    }

    public void Dispose() => _db.Dispose();
}

public class CommunityDragonClientTests
{
    [Theory]
    [InlineData("16.24.1", "16.24")]
    [InlineData("15.1.1", "15.1")]
    [InlineData("16.24", "16.24")]
    public void PatchFolder_KeepsMajorAndMinor(string version, string expected)
    {
        Assert.Equal(expected, CommunityDragonClient.PatchFolder(version));
    }

    [Theory]
    [InlineData("16")]
    [InlineData("lolpatch_7.20")]
    [InlineData(".24.1")]
    public void PatchFolder_UnexpectedVersion_Throws(string version)
    {
        Assert.Throws<FormatException>(() => CommunityDragonClient.PatchFolder(version));
    }

    [Fact]
    public async Task GetCharacterBinJson_UsesLowercasePath()
    {
        var handler = new FakeHttpMessageHandler()
            .Respond("/16.24/game/data/characters/monkeyking/monkeyking.bin.json", "{}");

        await new CommunityDragonClient(handler.CreateClient()).GetCharacterBinJsonAsync("16.24.1", "MonkeyKing");

        Assert.Equal(["/16.24/game/data/characters/monkeyking/monkeyking.bin.json"], handler.RequestedPaths);
    }
}
