using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PartyPips.Data;

/// <summary>
/// Finds a character's Lodestone ID with the official Lodestone character search, for Tomestone links
/// when FFLogs does not give the ID. Runs only when a Tomestone link is opened, and caches each result.
/// </summary>
public sealed partial class LodestoneLookup : IDisposable
{
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly ConcurrentDictionary<string, long> cache = new(StringComparer.OrdinalIgnoreCase);

    public LodestoneLookup()
    {
        this.http.DefaultRequestHeaders.UserAgent.ParseAdd("PartyPips-DalamudPlugin");
    }

    /// <summary>The Lodestone character search page for a name and world, to open in a browser.</summary>
    public static string SearchUrl(CharacterRef c) =>
        $"https://na.finalfantasyxiv.com/lodestone/character/?q={Uri.EscapeDataString(c.Name)}&worldname={Uri.EscapeDataString(c.WorldName)}";

    /// <summary>The Lodestone ID of the character with exactly this name on this world, or null.</summary>
    public async Task<long?> FindAsync(CharacterRef c, CancellationToken ct)
    {
        var key = $"{c.Name}@{c.WorldName}";
        if (this.cache.TryGetValue(key, out var hit))
            return hit;

        var html = await this.http.GetStringAsync(SearchUrl(c), ct).ConfigureAwait(false);
        foreach (Match m in EntryRegex().Matches(html))
        {
            if (string.Equals(WebUtility.HtmlDecode(m.Groups["name"].Value).Trim(), c.Name, StringComparison.OrdinalIgnoreCase) &&
                long.TryParse(m.Groups["id"].Value, out var id))
            {
                this.cache[key] = id;
                return id;
            }
        }

        return null;
    }

    public void Dispose() => this.http.Dispose();

    // One search result: the profile link, then the name inside it.
    [GeneratedRegex("""href="/lodestone/character/(?<id>\d+)/"[^>]*class="entry__link".*?<p class="entry__name">(?<name>[^<]+)</p>""", RegexOptions.Singleline)]
    private static partial Regex EntryRegex();
}
