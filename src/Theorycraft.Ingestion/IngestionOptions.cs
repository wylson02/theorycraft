namespace Theorycraft.Ingestion;

public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    /// <summary>Delay between two ingestion runs. The first run happens at startup.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);
}
