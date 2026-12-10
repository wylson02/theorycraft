namespace Theorycraft.Data.Entities;

/// <summary>
/// A raw Data Dragon file for a patch. V1 stores the JSON as-is (jsonb);
/// parsing into domain types belongs to Theorycraft.Core.
/// </summary>
public class PatchFile
{
    public int Id { get; set; }

    public int PatchId { get; set; }

    public Patch? Patch { get; set; }

    public PatchFileKind Kind { get; set; }

    public required string Content { get; set; }
}
