using System.Text.Json;
using System.Text.Json.Serialization;

namespace Theorycraft.Core.Champions;

/// <summary>
/// One hand-written fix of a champion stat: "the real value of <see cref="Stat"/> is <see cref="Value"/>".
/// </summary>
/// <param name="Champion">Data Dragon champion id (e.g. "Ezreal"). Matched case-insensitively.</param>
/// <param name="Stat">A <see cref="ChampionBaseStats"/> property name (e.g. "AttackDamagePerLevel").</param>
/// <param name="Value">Correct value, in <see cref="ChampionBaseStats"/> units.</param>
/// <param name="VerifiedOnPatch">Patch on which the value was checked (e.g. "16.24.1").</param>
/// <param name="Reason">What is wrong in the sources, in one sentence.</param>
/// <param name="Source">Where the correct value comes from (URL or in-game measurement).</param>
public sealed record StatCorrection(
    string Champion,
    string Stat,
    double Value,
    string VerifiedOnPatch,
    string Reason,
    string Source);

/// <summary>
/// The versioned corrections file (data/corrections/champion-stats.json), validated at load time:
/// a typo in a stat name must fail loudly, not be silently ignored.
/// </summary>
public sealed class ChampionStatCorrections
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private ChampionStatCorrections(IReadOnlyList<StatCorrection> all) => All = all;

    /// <summary>No correction at all.</summary>
    public static ChampionStatCorrections None { get; } = new([]);

    /// <summary>Every correction, in file order.</summary>
    public IReadOnlyList<StatCorrection> All { get; }

    /// <summary>Corrections that apply to <paramref name="championId"/>.</summary>
    public IEnumerable<StatCorrection> For(string championId) =>
        All.Where(c => string.Equals(c.Champion, championId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Parses and validates the corrections file.</summary>
    /// <exception cref="JsonException">Malformed JSON, unknown or missing property.</exception>
    /// <exception cref="InvalidDataException">Unknown stat, non-finite value, empty text field, or duplicate.</exception>
    public static ChampionStatCorrections Parse(string json)
    {
        var file = JsonSerializer.Deserialize<CorrectionsFile>(json, Options)
            ?? throw new InvalidDataException("Corrections file is empty.");

        var seen = new HashSet<(string, string)>();
        foreach (var correction in file.Corrections)
        {
            Validate(correction);

            if (!seen.Add((correction.Champion.ToUpperInvariant(), correction.Stat)))
            {
                throw new InvalidDataException(
                    $"Duplicate correction for {correction.Champion}.{correction.Stat}.");
            }
        }

        return new ChampionStatCorrections(file.Corrections);
    }

    private static void Validate(StatCorrection correction)
    {
        var where = $"{correction.Champion}.{correction.Stat}";

        if (!ChampionStat.IsKnown(correction.Stat))
        {
            throw new InvalidDataException(
                $"Correction {where}: unknown stat. Known stats: {string.Join(", ", ChampionStat.Names)}.");
        }

        if (!double.IsFinite(correction.Value))
        {
            throw new InvalidDataException($"Correction {where}: value must be a finite number.");
        }

        foreach (var (field, text) in new[]
        {
            (nameof(StatCorrection.Champion), correction.Champion),
            (nameof(StatCorrection.VerifiedOnPatch), correction.VerifiedOnPatch),
            (nameof(StatCorrection.Reason), correction.Reason),
            (nameof(StatCorrection.Source), correction.Source),
        })
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidDataException($"Correction {where}: '{field}' must not be empty.");
            }
        }
    }

    private sealed record CorrectionsFile(IReadOnlyList<StatCorrection> Corrections);
}
