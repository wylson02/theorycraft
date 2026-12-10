using System.Text.Json;

namespace Theorycraft.Core.Items;

/// <summary>Reads Data Dragon's item.json and selects the items a champion can buy.</summary>
public static class ItemCatalog
{
    /// <summary>Parses every item of an item.json document, in document order.</summary>
    public static IReadOnlyList<Item> FromItemJson(string itemJson)
    {
        using var document = JsonDocument.Parse(itemJson);

        var items = new List<Item>();
        foreach (var entry in document.RootElement.GetProperty("data").EnumerateObject())
        {
            items.Add(ParseItem(entry.Name, entry.Value));
        }

        return items;
    }

    /// <summary>Number of items sold in the Summoner's Rift shop, all champions included.</summary>
    /// <seealso cref="Item.IsInSummonersRiftShop"/>
    public static int CountSummonersRiftShop(IEnumerable<Item> items) =>
        items.Count(item => item.IsInSummonersRiftShop);

    /// <summary>Items of <paramref name="items"/> that <paramref name="championId"/> can buy on Summoner's Rift.</summary>
    /// <seealso cref="Item.IsBuyableOnSummonersRiftBy"/>
    public static IReadOnlyList<Item> SummonersRiftShop(IEnumerable<Item> items, string championId) =>
        items.Where(item => item.IsBuyableOnSummonersRiftBy(championId)).ToList();

    private static Item ParseItem(string id, JsonElement json)
    {
        var gold = json.GetProperty("gold");

        var maps = json.TryGetProperty("maps", out var mapsJson)
            ? mapsJson.EnumerateObject().Where(map => map.Value.GetBoolean()).Select(map => map.Name).ToHashSet()
            : [];

        return new Item(
            Id: id,
            Name: json.GetProperty("name").GetString() ?? id,
            TotalGold: gold.GetProperty("total").GetInt32(),
            Purchasable: gold.GetProperty("purchasable").GetBoolean(),
            InStore: !json.TryGetProperty("inStore", out var inStore) || inStore.GetBoolean(),
            HiddenFromAll: json.TryGetProperty("hideFromAll", out var hidden) && hidden.GetBoolean(),
            Maps: maps,
            RequiredChampion: OptionalString(json, "requiredChampion"),
            RequiredAlly: OptionalString(json, "requiredAlly"));
    }

    private static string? OptionalString(JsonElement json, string property) =>
        json.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
