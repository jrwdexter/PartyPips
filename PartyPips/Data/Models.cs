using System;
using System.Collections.Generic;
using System.Linq;

namespace PartyPips.Data;

public enum LoadState
{
    Loading,
    Ready,
    NoLogs,
    Hidden,
    NotFound,
    Error,
    NoCredentials,
}

public readonly record struct PlayerKey(string Name, uint WorldId);

public sealed record CharacterRef(string Name, string WorldName, string ServerSlug, string Region)
{
    public string FFLogsUrl =>
        $"https://www.fflogs.com/character/{Region.ToLowerInvariant()}/{ServerSlug}/{Uri.EscapeDataString(Name)}";
}

/// <summary>One ranked kill: its parse percentile and the job (FFLogs spec, for example "BlackMage").</summary>
/// <summary>One ranked kill: its parse percentile, the job (FFLogs spec, for example "BlackMage") and when it started (Unix ms, 0 if unknown).</summary>
public readonly record struct RankEntry(double Percent, string Spec, double StartTime = 0);

/// <summary>Best and median parse over a set of kills.</summary>
public readonly record struct ScoreSummary(double? Best, double? Median, int Kills, string? BestSpec)
{
    public bool HasKills => this.Kills > 0 || this.Best.HasValue;
}

/// <summary>A character's ranked kills on one encounter.</summary>
public sealed class PlayerScores
{
    public LoadState State { get; init; }
    public string? Message { get; init; }
    public CharacterRef? Character { get; init; }

    /// <summary>The character's Lodestone ID, from FFLogs. Needed for the Tomestone link.</summary>
    public long? LodestoneId { get; init; }

    public int EncounterId { get; init; }

    /// <summary>All kills FFLogs counts, ranked or not.</summary>
    public int TotalKills { get; init; }

    public IReadOnlyList<RankEntry> Ranks { get; init; } = Array.Empty<RankEntry>();
    public DateTime FetchedAtUtc { get; init; } = DateTime.UtcNow;

    public static PlayerScores Loading(CharacterRef? c) => new() { State = LoadState.Loading, Character = c };

    /// <summary>Summarizes the kills on all jobs (specKey null) or on one job.</summary>
    /// <param name="specKey">A job key from <see cref="Jobs.Key"/>, or null for all jobs.</param>
    /// <param name="medianWindow">The median uses only the most recent N kills. 0 means all kills.</param>
    public ScoreSummary Summarize(string? specKey, int medianWindow = 0)
    {
        var matching = new List<RankEntry>();
        double? best = null;
        string? bestSpec = null;
        foreach (var r in this.Ranks)
        {
            if (specKey != null && Jobs.Key(r.Spec) != specKey)
                continue;
            matching.Add(r);
            if (best == null || r.Percent > best)
            {
                best = r.Percent;
                bestSpec = r.Spec;
            }
        }

        if (matching.Count == 0)
            return new ScoreSummary(null, null, specKey == null ? this.TotalKills : 0, null);

        // Newest first, so the window keeps the most recent kills. Without start times FFLogs' order is kept.
        IEnumerable<RankEntry> forMedian = matching;
        if (medianWindow > 0 && matching.Count > medianWindow)
            forMedian = matching.OrderByDescending(r => r.StartTime).Take(medianWindow);
        var values = forMedian.Select(r => r.Percent).ToList();
        values.Sort();
        var mid = values.Count / 2;
        var median = values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
        var kills = specKey == null ? Math.Max(this.TotalKills, matching.Count) : matching.Count;
        return new ScoreSummary(best, median, kills, bestSpec);
    }
}

public enum DutyCategory
{
    /// <summary>Dungeons and standard content. Never listed or matched.</summary>
    Excluded,
    Savage,
    Extreme,
    Ultimate,
    Unreal,
    Criterion,
    FieldOp,
    Other,
}

public sealed record EncounterInfo(int Id, string Name, int ZoneId, string ZoneName, bool ZoneFrozen)
{
    public DutyCategory Category { get; init; }

    /// <summary>The FFLogs difficulty to rank on (101 savage), or null for FFLogs' default.</summary>
    public int? Difficulty { get; init; }
    public int ExpansionId { get; init; }
    public string Expansion { get; init; } = "Unknown";
}

public sealed record ZoneInfo(int Id, string Name, bool Frozen, IReadOnlyList<EncounterInfo> Encounters)
{
    public int ExpansionId { get; init; }
    public string Expansion { get; init; } = "Unknown";

    /// <summary>FFLogs difficulty ids (100 normal, 101 savage). Null when FFLogs did not return them.</summary>
    public IReadOnlyList<int>? Difficulties { get; init; }

    /// <summary>The id of the difficulty FFLogs names "Savage" (normally 101), or null.</summary>
    public int? SavageDifficultyId { get; init; }

    public DutyCategory Category { get; init; }
}
