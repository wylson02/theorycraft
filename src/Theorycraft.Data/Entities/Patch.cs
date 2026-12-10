namespace Theorycraft.Data.Entities;

/// <summary>A game patch ingested from Data Dragon (e.g. "15.24.1").</summary>
public class Patch
{
    public int Id { get; set; }

    public required string Version { get; set; }

    public DateTimeOffset IngestedAt { get; set; }

    public List<PatchFile> Files { get; set; } = [];
}
