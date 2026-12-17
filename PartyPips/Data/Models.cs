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
    public string ProfileUrl =>
        $"https://www.fflogs.com/character/{Region.ToLowerInvariant()}/{ServerSlug}/{Uri.EscapeDataString(Name)}";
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
    public int? ZoneId { get; init; }
    public double? ZoneBestAverage { get; init; }
    public double? ZoneMedianAverage { get; init; }
    public IReadOnlyList<EncounterScore> Encounters { get; init; } = Array.Empty<EncounterScore>();
    public DateTime FetchedAtUtc { get; init; } = DateTime.UtcNow;

    public static PlayerScores Loading(CharacterRef? c) => new() { State = LoadState.Loading, Character = c };
}

public sealed record EncounterInfo(int Id, string Name, int ZoneId, string ZoneName, bool ZoneFrozen);

public sealed record ZoneInfo(int Id, string Name, bool Frozen, IReadOnlyList<EncounterInfo> Encounters);
