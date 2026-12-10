using System.Net.Http.Json;
using System.Text.Json;

namespace Theorycraft.Ingestion.DataDragon;

/// <summary>Typed HttpClient for Riot's Data Dragon static data CDN.</summary>
public sealed class DataDragonClient(HttpClient httpClient)
{
    public static readonly Uri DefaultBaseAddress = new("https://ddragon.leagueoflegends.com/");

    private const string Locale = "en_US";

    /// <summary>Returns the latest patch version (first entry of versions.json).</summary>
    public async Task<string> GetLatestVersionAsync(CancellationToken cancellationToken = default)
    {
        var versions = await httpClient.GetFromJsonAsync<string[]>("api/versions.json", cancellationToken);

        if (versions is not { Length: > 0 } || string.IsNullOrWhiteSpace(versions[0]))
        {
            throw new InvalidOperationException("Data Dragon versions.json returned no version.");
        }

        return versions[0];
    }

    /// <summary>Raw JSON of championFull.json for the given version.</summary>
    public Task<string> GetChampionsJsonAsync(string version, CancellationToken cancellationToken = default) =>
        GetRawJsonAsync(DataPath(version, "championFull.json"), cancellationToken);

    /// <summary>Raw JSON of item.json for the given version.</summary>
    public Task<string> GetItemsJsonAsync(string version, CancellationToken cancellationToken = default) =>
        GetRawJsonAsync(DataPath(version, "item.json"), cancellationToken);

    private static string DataPath(string version, string file) =>
        $"cdn/{Uri.EscapeDataString(version)}/data/{Locale}/{file}";

    private async Task<string> GetRawJsonAsync(string path, CancellationToken cancellationToken)
    {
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
