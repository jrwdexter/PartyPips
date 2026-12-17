using System;
using System.Collections.Generic;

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

    /// <summary>Tomestone profile URL. Tomestone keys characters by their Lodestone ID.</summary>
    public string TomestoneUrl(long lodestoneId) =>
        $"https://tomestone.gg/character/{lodestoneId}/{Uri.EscapeDataString(Name.ToLowerInvariant().Replace(' ', '-'))}";
}

public sealed class EncounterScore
{
    public int EncounterId { get; init; }
    public string Name { get; init; } = string.Empty;
    public double? Best { get; init; }
    public double? Median { get; init; }
    public int Kills { get; init; }
    public string? Spec { get; init; }
}

public sealed class PlayerScores
{
    public LoadState State { get; init; }
    public string? Message { get; init; }
    public CharacterRef? Character { get; init; }

    /// <summary>The character's Lodestone ID, from FFLogs. Needed for the Tomestone link.</summary>
    public long? LodestoneId { get; init; }

    public int? ZoneId { get; init; }
    public double? ZoneBestAverage { get; init; }
    public double? ZoneMedianAverage { get; init; }
    public IReadOnlyList<EncounterScore> Encounters { get; init; } = Array.Empty<EncounterScore>();
    public DateTime FetchedAtUtc { get; init; } = DateTime.UtcNow;

    public static PlayerScores Loading(CharacterRef? c) => new() { State = LoadState.Loading, Character = c };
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
    public int ExpansionId { get; init; }
    public string Expansion { get; init; } = "Unknown";
}

public sealed record ZoneInfo(int Id, string Name, bool Frozen, IReadOnlyList<EncounterInfo> Encounters)
{
    public int ExpansionId { get; init; }
    public string Expansion { get; init; } = "Unknown";

    /// <summary>FFLogs difficulty ids (100 normal, 101 savage). Null when FFLogs did not return them.</summary>
    public IReadOnlyList<int>? Difficulties { get; init; }

    public DutyCategory Category { get; init; }
}
