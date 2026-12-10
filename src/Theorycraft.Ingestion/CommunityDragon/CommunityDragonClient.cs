using System.Text.Json;

namespace Theorycraft.Ingestion.CommunityDragon;

/// <summary>
/// Typed HttpClient for CommunityDragon's raw game files (raw.communitydragon.org).
/// Used for champion stats: they are extracted from the game client, unlike Data Dragon's.
/// </summary>
public sealed class CommunityDragonClient(HttpClient httpClient)
{
    public static readonly Uri DefaultBaseAddress = new("https://raw.communitydragon.org/");

    /// <summary>
    /// CommunityDragon folder of a Data Dragon version: "16.24.1" → "16.24".
    /// CommunityDragon only keeps major.minor; the third Data Dragon number is not a game patch.
    /// </summary>
    /// <exception cref="FormatException">The version does not start with "major.minor".</exception>
    public static string PatchFolder(string dataDragonVersion)
    {
        var parts = dataDragonVersion.Split('.');

        if (parts.Length < 2 || !parts[0].All(char.IsAsciiDigit) || !parts[1].All(char.IsAsciiDigit)
            || parts[0].Length == 0 || parts[1].Length == 0)
        {
            throw new FormatException($"Unexpected Data Dragon version '{dataDragonVersion}'.");
        }

        return $"{parts[0]}.{parts[1]}";
    }

    /// <summary>Raw JSON of game/data/characters/{id}/{id}.bin.json for the patch of a Data Dragon version.</summary>
    /// <param name="dataDragonVersion">e.g. "16.24.1".</param>
    /// <param name="championId">Data Dragon champion id (e.g. "Ezreal"); CommunityDragon paths are lowercase.</param>
    public async Task<string> GetCharacterBinJsonAsync(
        string dataDragonVersion, string championId, CancellationToken cancellationToken = default)
    {
        var id = Uri.EscapeDataString(championId.ToLowerInvariant());
        var path = $"{PatchFolder(dataDragonVersion)}/game/data/characters/{id}/{id}.bin.json";

        using var response = await httpClient.GetAsync(path, cancellationToken);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        // Fail fast on malformed payloads rather than at the jsonb insert.
        using (JsonDocument.Parse(content))
        {
        }

        return content;
    }
}
