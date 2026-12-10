namespace Theorycraft.Data.Entities;

public enum PatchFileKind
{
    /// <summary>Data Dragon championFull.json.</summary>
    Champions,

    /// <summary>Data Dragon item.json.</summary>
    Items,

    /// <summary>
    /// CommunityDragon character bins of the configured champions, bundled in one document:
    /// <c>{ "Ezreal": { ...ezreal.bin.json... } }</c>.
    /// </summary>
    CommunityDragonChampions,
}
