namespace Theorycraft.Core.Champions;

/// <summary>Where the stats of a <see cref="ResolvedChampionStats"/> come from, before corrections.</summary>
public enum ChampionStatsSource
{
    /// <summary>CommunityDragon character bin: game client values, main source.</summary>
    CommunityDragon,

    /// <summary>Data Dragon championFull.json: fallback, known to contain errors.</summary>
    DataDragon,
}

/// <summary>A correction that was applied, with the value it replaced.</summary>
public sealed record AppliedCorrection(StatCorrection Correction, double? PreviousValue)
{
    /// <summary>
    /// True when the source already had the corrected value: the correction changed nothing
    /// and can probably be deleted (the source was fixed upstream).
    /// </summary>
    public bool IsRedundant => PreviousValue == Correction.Value;
}

/// <summary>A stat on which the two sources disagree.</summary>
public sealed record SourceDiscrepancy(string Stat, double? DataDragon, double? CommunityDragon);

/// <summary>Final stats of a champion, with their provenance.</summary>
public sealed record ResolvedChampionStats(
    ChampionBaseStats Stats,
    ChampionStatsSource Source,
    IReadOnlyList<AppliedCorrection> Corrections,
    IReadOnlyList<SourceDiscrepancy> Discrepancies)
{
    /// <summary>Attack speed ratio, guaranteed known after resolution.</summary>
    public double AttackSpeedRatio => Stats.AttackSpeedRatio!.Value;
}

/// <summary>
/// Combines the stat sources: CommunityDragon first, Data Dragon as fallback, then the versioned
/// corrections on top. Order of trust: corrections &gt; CommunityDragon &gt; Data Dragon.
/// </summary>
public static class ChampionStatsResolver
{
    /// <exception cref="ArgumentException">Neither source is given.</exception>
    /// <exception cref="InvalidOperationException">The attack speed ratio is still unknown after corrections.</exception>
    public static ResolvedChampionStats Resolve(
        string championId,
        ChampionBaseStats? communityDragon,
        ChampionBaseStats? dataDragon,
        ChampionStatCorrections corrections)
    {
        var (stats, source) = (communityDragon, dataDragon) switch
        {
            ({ } cd, _) => (cd, ChampionStatsSource.CommunityDragon),
            (null, { } dd) => (dd, ChampionStatsSource.DataDragon),
            _ => throw new ArgumentException($"No stat source for champion '{championId}'."),
        };

        var applied = new List<AppliedCorrection>();
        foreach (var correction in corrections.For(championId))
        {
            applied.Add(new AppliedCorrection(correction, ChampionStat.Get(stats, correction.Stat)));
            stats = ChampionStat.With(stats, correction.Stat, correction.Value);
        }

        if (stats.AttackSpeedRatio is null)
        {
            throw new InvalidOperationException(
                $"Attack speed ratio unknown for '{championId}' (source: {source}). "
                + $"Add a '{nameof(ChampionBaseStats.AttackSpeedRatio)}' correction.");
        }

        var discrepancies = communityDragon is not null && dataDragon is not null
            ? Compare(dataDragon, communityDragon)
            : [];

        return new ResolvedChampionStats(stats, source, applied, discrepancies);
    }

    /// <summary>
    /// Stats on which Data Dragon and CommunityDragon disagree. The attack speed ratio is skipped
    /// when Data Dragon does not publish it (always, today): that is a gap, not a disagreement.
    /// </summary>
    public static IReadOnlyList<SourceDiscrepancy> Compare(ChampionBaseStats dataDragon, ChampionBaseStats communityDragon) =>
        ChampionStat.Names
            .Select(name => new SourceDiscrepancy(
                name, ChampionStat.Get(dataDragon, name), ChampionStat.Get(communityDragon, name)))
            .Where(d => d.DataDragon is not null && d.DataDragon != d.CommunityDragon)
            .ToList();
}
