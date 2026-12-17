using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Tests;

internal static class Make
{
    private static int nextId = 1000;

    public static ZoneInfo Zone(string name, string expansion, int[]? difficulties, params string[] fights)
    {
        var zoneId = Interlocked.Increment(ref nextId);
        var encounters = fights.Select(f => new EncounterInfo(Interlocked.Increment(ref nextId), f, zoneId, name, false)).ToList();
        return new ZoneInfo(zoneId, name, false, encounters)
        {
            ExpansionId = expansion switch { "Dawntrail" => 7, "Endwalker" => 6, "Shadowbringers" => 5, "Stormblood" => 4, _ => 0 },
            Expansion = expansion,
            Difficulties = difficulties,
            SavageDifficultyId = difficulties?.Contains(101) == true ? 101 : null,
        };
    }

    public static GameDuty Duty(uint cfc, string name, DutyCategory category, ExpansionKind expansion, string description = "") =>
        new(cfc, name, DutyDetector.Normalize(name), category, expansion, 100000 + cfc, DutyArt.Words(description));

    public static IReadOnlyList<ZoneInfo> Classify(params ZoneInfo[] zones) =>
        DutyCatalog.Classify(zones, new HashSet<string> { DutyDetector.Normalize("Futures Rewritten") });
}
