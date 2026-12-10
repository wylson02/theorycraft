namespace Theorycraft.Ingestion;

public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>Delay between two ingestion runs. The first run happens at startup.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);

    /// <summary>
    /// Champions whose CommunityDragon character bin is downloaded with each patch
    /// (Data Dragon ids), set in appsettings.json. Empty by default: the configuration binder
    /// appends to a non-empty default list instead of replacing it.
    /// </summary>
    public List<string> CommunityDragonChampions { get; set; } = [];
}
