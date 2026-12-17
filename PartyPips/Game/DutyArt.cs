using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Lumina.Excel.Sheets;
using PartyPips.Data;

namespace PartyPips.Game;

/// <summary>A game duty that can have FFLogs fights: its banner, type, expansion and Duty Finder text.</summary>
public sealed record GameDuty(uint CfcId, string Name, string Key, DutyCategory Category, ExpansionKind Expansion, uint Image, string Description);

/// <summary>How a fight was matched to a duty, for the export and for checks.</summary>
public readonly record struct DutyMatch(GameDuty Duty, string How);

/// <summary>
/// Finds the game's Duty Finder banner (ContentFinderCondition.Image, 376x120) for each FFLogs fight.
/// The game data does not link a fight to a duty, so the matcher tries, in order:
/// the fight in the current duty and saved matches; the duty name; the FFLogs zone name;
/// a boss name in the duty's Duty Finder description; and release order between known matches.
/// </summary>
public sealed class DutyArt
{
    public const float Aspect = 376f / 120f;

    private const uint EurekaType = 26, SaveTheQueenType = 29, OccultCrescentType = 38, UltimateType = 28;

    /// <summary>Field ops that run inside a larger zone, and the duty whose banner they use.</summary>
    private static readonly (string FFLogsWord, string DutyWord)[] HostedFieldOps =
    {
        ("baldesion", "eureka hydatos"),
        ("dalriada", "zadnor"),
        ("castrum lacus", "bozjan southern front"),
        ("forked tower: blood", "south horn"),
        ("forked tower", "occult crescent"),
    };

    private readonly Configuration config;
    private readonly DutyDetector duty;
    private readonly ScoreService scores;
    private List<GameDuty>? duties;
    private object? builtFor;
    private Dictionary<int, DutyMatch> matches = new();

    public DutyArt(Configuration config, DutyDetector duty, ScoreService scores)
    {
        this.config = config;
        this.duty = duty;
        this.scores = scores;
    }

    /// <summary>The banner image id for a fight, or 0 if no duty is known for it.</summary>
    public uint ImageFor(EncounterInfo enc) => this.MatchFor(enc)?.Duty.Image ?? 0;

    public DutyMatch? MatchFor(EncounterInfo enc)
    {
        if (this.duty.Encounter?.Id == enc.Id && this.duty.DutyImage != 0 && !this.duty.IsFieldOpHost)
            return new DutyMatch(this.CurrentDuty(), "current duty");

        foreach (var (map, how) in new[] { (this.config.EncounterOverrides, "manual"), (this.config.LearnedEncounters, "remembered") })
        {
            foreach (var (territory, id) in map)
            {
                if (id == enc.Id && this.DutyForTerritory(territory) is { } d)
                    return new DutyMatch(d, how);
            }
        }

        this.EnsureBuilt();
        return this.matches.TryGetValue(enc.Id, out var m) ? m : null;
    }

    /// <summary>The loaded texture for an image id, or null while it loads or if there is none.</summary>
    public static IDalamudTextureWrap? Texture(uint image) =>
        image != 0 && Services.TextureProvider.GetFromGameIcon(new GameIconLookup(image)).TryGetWrap(out var tex, out _) ? tex : null;

    private GameDuty CurrentDuty() =>
        this.DutyForTerritory(this.duty.TerritoryId) ??
        new GameDuty(0, this.duty.EnglishDutyName, string.Empty, DutyCategory.Other, ExpansionKind.Unknown, this.duty.DutyImage, string.Empty);

    private GameDuty? DutyForTerritory(uint territory)
    {
        var cfcId = Services.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory)?.ContentFinderCondition.RowId ?? 0;
        return cfcId == 0 ? null : this.Duties().FirstOrDefault(d => d.CfcId == cfcId);
    }

    private void EnsureBuilt()
    {
        var zones = this.scores.Zones;
        if (ReferenceEquals(zones, this.builtFor))
            return;
        this.builtFor = zones;
        this.matches = Match(zones, this.Duties());
    }

    private List<GameDuty> Duties() => this.duties ??= LoadDuties();

    /// <summary>High-end duties and field op zones, from the English sheets, in row (release) order.</summary>
    private static List<GameDuty> LoadDuties()
    {
        var list = new List<GameDuty>();
        var transient = Services.DataManager.GetExcelSheet<ContentFinderConditionTransient>(ClientLanguage.English);
        foreach (var row in Services.DataManager.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English))
        {
            var name = row.Name.ExtractText();
            if (name.Length == 0 || row.Image == 0 || row.PvP)
                continue;

            var type = row.ContentType.RowId;
            var fieldOp = type is EurekaType or SaveTheQueenType or OccultCrescentType;
            if (!fieldOp && !DutyDetector.IsHighEnd(row))
                continue;

            var lower = name.ToLowerInvariant();
            if (fieldOp && lower == "delubrum reginae")
                continue; // Only the savage version is end-game content.

            // Field ops first: "The Forked Tower: Magic (Extreme)" is a field op, not an extreme trial.
            var category =
                type == UltimateType ? DutyCategory.Ultimate
                : fieldOp ? DutyCategory.FieldOp
                : lower.EndsWith("(unreal)") ? DutyCategory.Unreal
                : lower.EndsWith("(extreme)") || lower.StartsWith("the minstrel's ballad") ? DutyCategory.Extreme
                : lower.EndsWith("(chaotic)") ? DutyCategory.Other
                : lower.StartsWith("another ") ? DutyCategory.Criterion
                : lower.EndsWith("(savage)") ? DutyCategory.Savage
                : DutyCategory.Other;

            var expansion = Expansions.Parse(row.TerritoryType.ValueNullable?.ExVersion.ValueNullable?.Name.ExtractText());
            var description = Words(transient.GetRowOrDefault(row.RowId)?.Description.ExtractText() ?? string.Empty);
            list.Add(new GameDuty(row.RowId, name, DutyDetector.Normalize(name), category, expansion, row.Image, description));
        }

        return list;
    }

    /// <summary>Matches every end-game FFLogs fight to a game duty where the evidence allows it.</summary>
    public static Dictionary<int, DutyMatch> Match(IReadOnlyList<ZoneInfo> zones, IReadOnlyList<GameDuty> duties)
    {
        var result = new Dictionary<int, DutyMatch>();
        var fights = zones
            .Where(z => z.Category != DutyCategory.Excluded)
            .SelectMany(z => z.Encounters)
            .OrderBy(e => e.ZoneFrozen)
            .DistinctBy(e => e.Id)
            .ToList();

        // Later rows win, so a name used twice gives the newer duty.
        var byKey = new Dictionary<string, GameDuty>();
        foreach (var d in duties)
            byKey[d.Key] = d;

        foreach (var e in fights)
        {
            // 1. The duty has the fight's name (ultimates).
            if (byKey.TryGetValue(DutyDetector.Normalize(e.Name), out var d))
                result[e.Id] = new DutyMatch(d, "duty name");

            // 2. The duty has the zone's name (criterion, Delubrum Reginae), or hosts the field op.
            else if (byKey.TryGetValue(DutyDetector.Normalize(e.ZoneName), out d))
                result[e.Id] = new DutyMatch(d, "zone name");
            else if (e.Category == DutyCategory.FieldOp && Hosted(e.ZoneName, duties) is { } host)
                result[e.Id] = new DutyMatch(host, "field op zone");
        }

        // 3. Exactly one duty of the same type names the boss in its Duty Finder text.
        foreach (var e in fights.Where(e => !result.ContainsKey(e.Id)))
        {
            var name = Words(e.Name);
            var bare = name.StartsWith(" the ", StringComparison.Ordinal) ? name[4..] : name;
            if (bare.Trim().Length < 3)
                continue;

            var hits = duties.Where(d => d.Category == e.Category && d.Description.Contains(bare, StringComparison.Ordinal)).ToList();
            var exp = Expansions.Parse(e.Expansion);
            if (hits.Count > 1)
                hits = hits.Where(d => d.Expansion == exp).ToList();
            if (hits.Count == 1)
                result[e.Id] = new DutyMatch(hits[0], "boss in duty text");
        }

        // 3b. Old unreals have no duty of their own: the game keeps only the current unreal.
        //     Use the original extreme fight, found by the boss name in its text or its duty name.
        foreach (var e in fights.Where(e => e.Category == DutyCategory.Unreal && !result.ContainsKey(e.Id)))
        {
            if (OriginalExtreme(e.Name, duties) is { } original)
                result[e.Id] = new DutyMatch(original, "original extreme");
        }

        // 4. Release order: inside one expansion and type, fights and duties come in the same order.
        //    Known matches are anchors; between two anchors, equal counts pair up one to one.
        foreach (var category in new[] { DutyCategory.Savage, DutyCategory.Extreme })
        {
            foreach (var group in fights.Where(e => e.Category == category).GroupBy(e => Expansions.Parse(e.Expansion)))
            {
                if (group.Key == ExpansionKind.Unknown)
                    continue;
                var slots = Slots(group.OrderBy(e => e.ZoneId).ThenBy(e => e.Id));
                var pool = duties.Where(d => d.Category == category && d.Expansion == group.Key).ToList();
                AlignByOrder(slots, pool, result);
            }
        }

        return result;
    }

    /// <summary>
    /// Groups fights into duties: a fight whose name contains the previous fight's name
    /// ("Hesperos II" after "Hesperos") is a second part of the same duty.
    /// </summary>
    private static List<List<EncounterInfo>> Slots(IEnumerable<EncounterInfo> ordered)
    {
        var slots = new List<List<EncounterInfo>>();
        foreach (var e in ordered)
        {
            var prev = slots.Count > 0 ? slots[^1][0] : null;
            var key = DutyDetector.Normalize(e.Name);
            var prevKey = prev == null ? null : DutyDetector.Normalize(prev.Name);
            if (prev != null && prev.ZoneId == e.ZoneId && prevKey!.Length >= 4 && key.Contains(prevKey, StringComparison.Ordinal))
                slots[^1].Add(e);
            else
                slots.Add(new List<EncounterInfo> { e });
        }

        return slots;
    }

    private static void AlignByOrder(List<List<EncounterInfo>> slots, List<GameDuty> pool, Dictionary<int, DutyMatch> result)
    {
        // Anchors: slots already matched to a duty in this pool, kept only while both orders rise.
        var anchors = new List<(int Slot, int Duty)> { (-1, -1) };
        for (var i = 0; i < slots.Count; i++)
        {
            var known = slots[i].Select(e => result.TryGetValue(e.Id, out var m) ? pool.IndexOf(m.Duty) : -1).FirstOrDefault(x => x >= 0, -1);
            if (known > anchors[^1].Duty)
                anchors.Add((i, known));
        }

        anchors.Add((slots.Count, pool.Count));
        for (var a = 0; a + 1 < anchors.Count; a++)
        {
            var (s0, d0) = anchors[a];
            var (s1, d1) = anchors[a + 1];
            if (s1 - s0 != d1 - d0)
                continue;
            for (var k = 1; s0 + k < s1; k++)
            {
                foreach (var e in slots[s0 + k])
                    result.TryAdd(e.Id, new DutyMatch(pool[d0 + k], "release order"));
            }
        }

        // Parts of a matched duty share its banner.
        foreach (var slot in slots)
        {
            var first = slot.FirstOrDefault(e => result.ContainsKey(e.Id));
            if (first != null)
            {
                foreach (var e in slot)
                    result.TryAdd(e.Id, result[first.Id]);
            }
        }
    }

    /// <summary>The one extreme duty that names this boss: the full name first, then its last and first word.</summary>
    private static GameDuty? OriginalExtreme(string boss, IReadOnlyList<GameDuty> duties)
    {
        var extremes = duties.Where(d => d.Category == DutyCategory.Extreme).ToList();
        var words = Words(boss).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var tries = new List<string> { Words(boss) };
        if (words.Length > 1)
        {
            tries.Add($" {words[^1]} ");
            tries.Add($" {words[0]} ");
        }

        foreach (var w in tries.Where(t => t.Trim().Length >= 4 && t.Trim() != "the"))
        {
            foreach (var hits in new[]
                     {
                         extremes.Where(d => d.Description.Contains(w, StringComparison.Ordinal)).ToList(),
                         extremes.Where(d => Words(d.Name).Contains(w, StringComparison.Ordinal)).ToList(),
                     })
            {
                if (hits.Count == 1)
                    return hits[0];
            }
        }

        return null;
    }

    private static GameDuty? Hosted(string zoneName, IReadOnlyList<GameDuty> duties)
    {
        var z = zoneName.ToLowerInvariant();
        foreach (var (word, host) in HostedFieldOps)
        {
            if (!z.Contains(word, StringComparison.Ordinal))
                continue;

            // "The Forked Tower: Magic" has its own duty; other field ops use their host zone.
            var own = duties.LastOrDefault(d => d.Name.ToLowerInvariant().Contains(z.Replace("the ", string.Empty), StringComparison.Ordinal));
            return own ?? duties.LastOrDefault(d => d.Category == DutyCategory.FieldOp && d.Name.ToLowerInvariant().Contains(host, StringComparison.Ordinal));
        }

        return null;
    }

    /// <summary>Lowercase words separated by single spaces, with a space at each end, for whole-word search.</summary>
    public static string Words(string text)
    {
        var sb = new StringBuilder(text.Length + 2).Append(' ');
        var space = true;
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
                space = false;
            }
            else if (!space)
            {
                sb.Append(' ');
                space = true;
            }
        }

        if (!space)
            sb.Append(' ');
        return sb.ToString();
    }
}
