namespace Theorycraft.Core.Items;

/// <summary>
/// Shop-related data of an item, as published in Data Dragon's item.json.
/// Stats and effects are not modelled here.
/// </summary>
/// <param name="Id">Data Dragon item id (e.g. "3031" for Infinity Edge).</param>
/// <param name="Name">Display name (en_US).</param>
/// <param name="TotalGold">Full price, recipe components included ("gold.total").</param>
/// <param name="Purchasable">"gold.purchasable": the item can be bought in a shop.</param>
/// <param name="InStore">"inStore": false hides the item from the shop. Absent in the JSON means true.</param>
/// <param name="HiddenFromAll">"hideFromAll": true for item states that are never bought directly
/// (e.g. Shattered Armguard, the used state of Seeker's Armguard). Absent means false.</param>
/// <param name="Maps">Map ids where the item exists ("maps" entries set to true).</param>
/// <param name="RequiredChampion">Only this champion can own the item (e.g. "Kalista"), or null.</param>
/// <param name="RequiredAlly">The item needs this ally to be obtained (Ornn upgrades: "Ornn"), or null.</param>
public sealed record Item(
    string Id,
    string Name,
    int TotalGold,
    bool Purchasable,
    bool InStore,
    bool HiddenFromAll,
    IReadOnlySet<string> Maps,
    string? RequiredChampion,
    string? RequiredAlly)
{
    /// <summary>Data Dragon map id of Summoner's Rift.</summary>
    public const string SummonersRiftMapId = "11";

    /// <summary>Longest id of a regular Summoner's Rift item (see <see cref="IsInSummonersRiftShop"/>).</summary>
    public const int MaxSummonersRiftIdLength = 4;

    /// <summary>
    /// True when the item is sold in the Summoner's Rift shop, whoever the buyer is:
    /// available on the map, purchasable, costs gold, shown in the shop, not an Ornn upgrade.
    /// Items reserved for a champion are included; see <see cref="IsBuyableOnSummonersRiftBy"/>.
    /// </summary>
    /// <remarks>
    /// <b>Heuristic</b>: ids longer than <see cref="MaxSummonersRiftIdLength"/> digits are excluded.
    /// Data Dragon 16.24.1 flags 36 such items as available on map 11 although they are copies of
    /// regular items ("323004" Manamune) or items from other modes ("663056" Demon King's Crown, Arena).
    /// This is an observation on the data, not a documented Riot rule: re-check it when the
    /// ingestion warns that the number of shop items changed by more than 10%.
    /// </remarks>
    public bool IsInSummonersRiftShop =>
        Id.Length <= MaxSummonersRiftIdLength
        && Maps.Contains(SummonersRiftMapId)
        && Purchasable
        && TotalGold > 0
        && InStore
        && !HiddenFromAll
        && RequiredAlly is null;

    /// <summary>
    /// True when <paramref name="championId"/> can buy this item on Summoner's Rift:
    /// <see cref="IsInSummonersRiftShop"/>, and either unrestricted or reserved for this very champion.
    /// </summary>
    /// <param name="championId">Data Dragon champion id. Compared case-insensitively, because
    /// item.json and championFull.json do not always agree on casing ("FiddleSticks" vs "Fiddlesticks").</param>
    public bool IsBuyableOnSummonersRiftBy(string championId) =>
        IsInSummonersRiftShop
        && (RequiredChampion is null
            || string.Equals(RequiredChampion, championId, StringComparison.OrdinalIgnoreCase));
}
