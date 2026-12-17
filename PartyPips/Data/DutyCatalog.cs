using System;
using System.Collections.Generic;
using System.Linq;
using PartyPips.Game;

namespace PartyPips.Data;

/// <summary>Sorts FFLogs zones into end-game duty types. Dungeons and standard content are excluded.</summary>
public static class DutyCatalog
{

    private static readonly string[] FieldOpWords =
        { "delubrum", "baldesion", "forked tower", "occult crescent", "eureka", "bozja", "dalriada", "zadnor", "castrum lacus" };

    public static string DisplayName(DutyCategory c) => c switch
    {
        DutyCategory.FieldOp => "Field Op",
        _ => c.ToString(),
    };

    /// <summary>The types in the order the picker lists them.</summary>
    public static readonly DutyCategory[] PickerOrder =
    {
        DutyCategory.Savage, DutyCategory.Extreme, DutyCategory.Ultimate, DutyCategory.Unreal,
        DutyCategory.Criterion, DutyCategory.FieldOp, DutyCategory.Other,
    };

    public static IReadOnlyList<ZoneInfo> Classify(IReadOnlyList<ZoneInfo> zones, ISet<string> ultimateNames)
    {
        var result = new List<ZoneInfo>(zones.Count);
        foreach (var z in zones)
        {
            var category = CategoryOf(z, ultimateNames);
            var name = z.Name;

            // A zone that has a savage difficulty ranks on it. A field op zone that holds both
            // difficulties (Delubrum Reginae) gets "(Savage)" in its name, so the list shows that.
            var savageId = z.SavageDifficultyId;
            var savage = savageId != null;
            if (savage && category == DutyCategory.FieldOp && !name.Contains("savage", StringComparison.OrdinalIgnoreCase))
                name += " (Savage)";

            var encounters = z.Encounters
                .Select(e => e with
                {
                    ZoneName = name,
                    Category = category,
                    ExpansionId = z.ExpansionId,
                    Expansion = z.Expansion,
                    Difficulty = savageId,
                })
                .ToList();
            result.Add(z with { Name = name, Category = category, Encounters = encounters });
        }

        return result;
    }

    private static readonly string[] DelubrumBosses = { "trinity seeker", "queen's guard", "trinity avowed", "stygimoloch lord" };

    /// <summary>Delubrum Reginae by zone name, or by its bosses if FFLogs names the zone in another way.</summary>
    private static bool IsDelubrum(ZoneInfo z) =>
        z.Name.Contains("delubrum", StringComparison.OrdinalIgnoreCase) ||
        z.Encounters.Count(e => DelubrumBosses.Contains(e.Name.ToLowerInvariant())) >= 2;

    public static DutyCategory CategoryOf(ZoneInfo z, ISet<string> ultimateNames)
    {
        var name = z.Name.ToLowerInvariant();
        bool Has(string w) => name.Contains(w, StringComparison.Ordinal);

        if (Has("criterion") || name.StartsWith("another ", StringComparison.Ordinal))
            return DutyCategory.Criterion;
        if (Has("dungeon") || Has("variant"))
            return DutyCategory.Excluded;
        if (Has("ultimate") || z.Encounters.Any(e => ultimateNames.Contains(DutyDetector.Normalize(e.Name))))
            return DutyCategory.Ultimate;
        if (Has("extreme") || Has("minstrel"))
            return DutyCategory.Extreme;
        if (Has("unreal"))
            return DutyCategory.Unreal;
        if (FieldOpWords.Any(Has) || IsDelubrum(z))
        {
            // Only the savage Delubrum Reginae is end-game content. Drop a Delubrum zone only when
            // FFLogs lists its difficulties and none is savage (a normal-only zone).
            if (IsDelubrum(z) && !Has("savage") && z.SavageDifficultyId == null && z.Difficulties is { Count: > 0 })
                return DutyCategory.Excluded;
            return DutyCategory.FieldOp;
        }
        if (Has("savage") || z.SavageDifficultyId != null)
            return DutyCategory.Savage;
        if (Has("chaotic"))
            return DutyCategory.Other;

        // Without difficulty data a savage tier cannot be told from a normal raid, so keep
        // unknown zones (except obvious standard content) rather than lose the savage tiers.
        if (z.Difficulties == null && !Has("normal") && !Has("alliance") && !Has("trial"))
            return DutyCategory.Other;

        return DutyCategory.Excluded;
    }
}
