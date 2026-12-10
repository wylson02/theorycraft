using Theorycraft.Core.Items;
using Theorycraft.Core.Tests.Fixtures;

namespace Theorycraft.Core.Tests.Items;

/// <summary>
/// Fixture: 11 raw items copied from Data Dragon 16.24.1 item.json
/// (Fixtures/DataDragon/item.16.24.1.json). Each one covers a filter case.
/// On the full 16.24.1 item.json (863 items), the Summoner's Rift shop holds 211 items.
/// </summary>
public class ItemCatalogTests
{
    private static readonly IReadOnlyList<Item> Items =
        ItemCatalog.FromItemJson(Fixture.Read("DataDragon", "item.16.24.1.json"));

    private static Item ById(string id) => Items.Single(item => item.Id == id);

    [Fact]
    public void FromItemJson_ReadsEveryItem()
    {
        Assert.Equal(11, Items.Count);
    }

    [Fact]
    public void FromItemJson_InfinityEdge_ReadsShopFields()
    {
        var infinityEdge = ById("3031");

        Assert.Equal("Infinity Edge", infinityEdge.Name);
        Assert.Equal(3500, infinityEdge.TotalGold);
        Assert.True(infinityEdge.Purchasable);
        Assert.True(infinityEdge.InStore);          // "inStore" absent in the JSON
        Assert.Contains(Item.SummonersRiftMapId, infinityEdge.Maps);
        Assert.Null(infinityEdge.RequiredChampion);
        Assert.Null(infinityEdge.RequiredAlly);
    }

    [Fact]
    public void FromItemJson_ReadsRequiredChampionAndHiddenFlag()
    {
        Assert.Equal("Kalista", ById("3599").RequiredChampion);
        Assert.False(ById("3042").InStore);         // Muramana: obtained by transforming Manamune
        Assert.True(ById("2421").HiddenFromAll);
        Assert.False(ById("3031").HiddenFromAll);   // "hideFromAll" absent in the JSON
    }

    [Theory]
    [InlineData("3031")]    // Infinity Edge, legendary
    [InlineData("1055")]    // Doran's Blade, starter
    [InlineData("3006")]    // Berserker's Greaves, boots
    public void SummonersRiftShop_KeepsRegularItems(string id)
    {
        Assert.True(ById(id).IsBuyableOnSummonersRiftBy("Ezreal"));
    }

    [Theory]
    [InlineData("223031")]  // Infinity Edge (Arena copy): not on map 11
    [InlineData("3042")]    // Muramana: not purchasable, hidden from the shop
    [InlineData("3340")]    // Stealth Ward (trinket): 0 gold
    [InlineData("3599")]    // Kalista's Black Spear: reserved for Kalista (and 0 gold)
    [InlineData("3600")]    // Black Spear copy reserved for Sylas
    [InlineData("2421")]    // Shattered Armguard: hideFromAll (used state of Seeker's Armguard)
    public void SummonersRiftShop_RejectsItemsEzrealCannotBuy(string id)
    {
        Assert.False(ById(id).IsBuyableOnSummonersRiftBy("Ezreal"));
    }

    [Theory]
    [InlineData("323004")]  // Manamune copy, same price as 3004, flagged on map 11
    [InlineData("663039")]  // Atma's Reckoning, Arena item, flagged on map 11
    public void SummonersRiftShop_RejectsIdsLongerThanFourDigits_Heuristic(string id)
    {
        var item = ById(id);

        // Data Dragon says these items are on Summoner's Rift, purchasable and cost gold...
        Assert.True(item.Maps.Contains(Item.SummonersRiftMapId) && item.Purchasable && item.TotalGold > 0);
        // ...but the id-length heuristic rejects them.
        Assert.False(item.IsInSummonersRiftShop);
    }

    [Fact]
    public void SummonersRiftShop_Ezreal_ExactSelection()
    {
        var shop = ItemCatalog.SummonersRiftShop(Items, "Ezreal").Select(item => item.Id);

        Assert.Equal(["1055", "3006", "3031"], shop.Order());
    }

    [Fact]
    public void CountSummonersRiftShop_Fixture()
    {
        Assert.Equal(3, ItemCatalog.CountSummonersRiftShop(Items));
    }

    [Fact]
    public void CountSummonersRiftShop_IncludesItemsReservedForAChampion()
    {
        Assert.Equal(1, ItemCatalog.CountSummonersRiftShop([Regular(requiredChampion: "Kalista")]));
    }

    private static Item Regular(string? requiredChampion = null, string? requiredAlly = null, bool inStore = true) =>
        new(
            Id: "9999",
            Name: "Test item",
            TotalGold: 3000,
            Purchasable: true,
            InStore: inStore,
            HiddenFromAll: false,
            Maps: new HashSet<string> { Item.SummonersRiftMapId },
            RequiredChampion: requiredChampion,
            RequiredAlly: requiredAlly);

    // Data Dragon 16.24.1 has no item that is reserved for a champion AND costs gold,
    // nor any Ornn upgrade, nor a purchasable hidden item: these cases are built by hand.

    [Fact]
    public void ReservedItem_IsKeptOnlyForItsChampion()
    {
        var item = Regular(requiredChampion: "Kalista");

        Assert.True(item.IsBuyableOnSummonersRiftBy("Kalista"));
        Assert.False(item.IsBuyableOnSummonersRiftBy("Ezreal"));
    }

    [Fact]
    public void ReservedItem_ChampionIdComparisonIgnoresCase()
    {
        // item.json writes "FiddleSticks", championFull.json writes "Fiddlesticks".
        Assert.True(Regular(requiredChampion: "FiddleSticks").IsBuyableOnSummonersRiftBy("Fiddlesticks"));
    }

    [Fact]
    public void OrnnUpgrade_IsRejected()
    {
        Assert.False(Regular(requiredAlly: "Ornn").IsBuyableOnSummonersRiftBy("Ezreal"));
    }

    [Fact]
    public void HiddenItem_IsRejected()
    {
        Assert.False(Regular(inStore: false).IsBuyableOnSummonersRiftBy("Ezreal"));
    }

    [Fact]
    public void FromItemJson_ReadsRequiredAlly()
    {
        const string json = """
            { "data": { "7000": {
                "name": "Sandshrike's Claw",
                "gold": { "total": 3000, "purchasable": false },
                "maps": { "11": true },
                "requiredAlly": "Ornn"
            } } }
            """;

        Assert.Equal("Ornn", ItemCatalog.FromItemJson(json).Single().RequiredAlly);
    }
}
