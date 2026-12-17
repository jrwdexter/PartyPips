using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Dalamud.Game;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Lumina.Excel.Sheets;
using PartyPips.Data;

namespace PartyPips.Game;

/// <summary>
/// Finds out if the player is in a high-end duty (savage, extreme, ultimate, unreal, criterion savage),
/// and which FFLogs encounter that duty is.
/// </summary>
public sealed class DutyDetector
{
    private readonly Configuration config;
    private readonly ScoreService scores;
    private uint lastTerritory = uint.MaxValue;
    private DateTime nextBossScan = DateTime.MinValue;

    public DutyDetector(Configuration config, ScoreService scores)
    {
        this.config = config;
        this.scores = scores;
    }

    public uint TerritoryId { get; private set; }
    public string DutyName { get; private set; } = string.Empty;

    /// <summary>The English duty name. FFLogs uses English names, so matching uses this.</summary>
    public string EnglishDutyName { get; private set; } = string.Empty;
    public bool IsHighEndDuty { get; private set; }
    public EncounterInfo? Encounter { get; private set; }
    public string MatchSource { get; private set; } = "none";

    /// <summary>The FFLogs zone to query. Null means the FFLogs default (latest raid tier).</summary>
    public int? ZoneId => this.Encounter?.ZoneId;

    public void Update()
    {
        var territory = Services.ClientState.TerritoryType;
        if (territory != this.lastTerritory)
        {
            this.lastTerritory = territory;
            this.OnTerritoryChanged(territory);
        }

        if (!this.IsHighEndDuty)
            return;

        this.scores.EnsureZones();

        if (this.config.EncounterOverrides.TryGetValue(this.TerritoryId, out var forcedId))
        {
            if (this.Encounter?.Id != forcedId || this.MatchSource != "manual")
            {
                var forced = this.AllEncounters().FirstOrDefault(e => e.Id == forcedId);
                if (forced != null)
                {
                    this.Encounter = forced;
                    this.MatchSource = "manual";
                }
            }

            return;
        }

        if (this.MatchSource == "manual")
        {
            this.Encounter = null;
            this.MatchSource = "none";
        }

        if (this.Encounter != null || this.scores.Zones.Count == 0)
            return;

        this.Encounter = this.MatchByDutyName();
        if (this.Encounter != null)
        {
            this.MatchSource = "duty name";
            return;
        }

        // Savage and extreme duty names do not match the FFLogs encounter (the boss name),
        // so look for the boss in the object table. Do it at most once a second.
        if (DateTime.UtcNow >= this.nextBossScan)
        {
            this.nextBossScan = DateTime.UtcNow.AddSeconds(1);
            this.Encounter = this.MatchByBoss();
            if (this.Encounter != null)
                this.MatchSource = "boss name";
        }
    }

    private void OnTerritoryChanged(uint territory)
    {
        this.TerritoryId = territory;
        this.Encounter = null;
        this.MatchSource = "none";
        this.IsHighEndDuty = false;
        this.DutyName = string.Empty;
        this.EnglishDutyName = string.Empty;

        var tt = Services.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory);
        if (tt == null)
            return;

        var cfcId = tt.Value.ContentFinderCondition.RowId;
        if (cfcId == 0)
            return;

        var cfc = Services.DataManager.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(cfcId);
        var cfcEn = Services.DataManager.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English).GetRowOrDefault(cfcId);
        if (cfc == null || cfcEn == null)
            return;

        this.DutyName = cfc.Value.Name.ExtractText();
        this.EnglishDutyName = cfcEn.Value.Name.ExtractText();
        this.IsHighEndDuty = IsHighEnd(cfcEn.Value);
        Services.Log.Debug($"Territory {territory}: '{this.EnglishDutyName}' high-end={this.IsHighEndDuty}");
    }

    private static readonly string[] HighEndTags = { "(savage)", "(extreme)", "(unreal)", "(ultimate)", "(chaotic)" };

    /// <summary>
    /// The game's HighEndDuty flag marks only current content (it is false for every extreme and for
    /// older savage tiers), so this also checks the content type and the Duty Finder category.
    /// The row must come from the English sheet.
    /// </summary>
    public static bool IsHighEnd(ContentFinderCondition cfcEnglish)
    {
        if (cfcEnglish.PvP)
            return false;
        if (cfcEnglish.HighEndDuty)
            return true;

        const uint Trials = 4, Raids = 5, UltimateRaids = 28;
        var type = cfcEnglish.ContentType.RowId;
        if (type == UltimateRaids)
            return true;

        var name = cfcEnglish.Name.ExtractText().ToLowerInvariant();
        if (name.EndsWith("(savage)"))
            return true; // Includes criterion savage and Delubrum Reginae (Savage).

        if (type != Trials && type != Raids)
            return false;

        var category = Services.DataManager.GetExcelSheet<ContentUICategory>(ClientLanguage.English)
            .GetRowOrDefault(cfcEnglish.ContentUICategory.RowId)?.Name.ExtractText() ?? string.Empty;
        return category.Contains("High-end", StringComparison.OrdinalIgnoreCase) ||
               category.Contains("Savage", StringComparison.OrdinalIgnoreCase) ||
               HighEndTags.Any(name.EndsWith);
    }

    public IEnumerable<EncounterInfo> AllEncounters() => this.scores.Zones.SelectMany(z => z.Encounters);

    private EncounterInfo? MatchByDutyName()
    {
        var duty = Normalize(this.EnglishDutyName);
        if (duty.Length == 0)
            return null;

        // Ultimates and some trials use the duty name as the encounter name.
        var byEncounter = Prefer(this.AllEncounters().Where(e => Normalize(e.Name) == duty));
        if (byEncounter != null)
            return byEncounter;

        // A zone with the duty's name and one encounter (for example an ultimate zone).
        var zone = this.scores.Zones
            .Where(z => Normalize(z.Name) == duty && z.Encounters.Count == 1)
            .OrderBy(z => z.Frozen)
            .FirstOrDefault();
        return zone?.Encounters[0];
    }

    private EncounterInfo? MatchByBoss()
    {
        var byName = this.AllEncounters()
            .GroupBy(e => Normalize(e.Name))
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var obj in Services.ObjectTable)
        {
            if (obj.ObjectKind != ObjectKind.BattleNpc || obj.SubKind != (byte)BattleNpcSubKind.Combatant)
                continue;

            var name = Normalize(EnglishName(obj));
            if (name.Length > 0 && byName.TryGetValue(name, out var list))
                return Prefer(list);
        }

        return null;
    }

    private static string EnglishName(IGameObject obj)
    {
        if (obj is ICharacter c && c.NameId != 0)
        {
            var row = Services.DataManager.GetExcelSheet<BNpcName>(ClientLanguage.English).GetRowOrDefault(c.NameId);
            var en = row?.Singular.ExtractText();
            if (!string.IsNullOrEmpty(en))
                return en;
        }

        return obj.Name.TextValue;
    }

    /// <summary>Prefers the current (not frozen) zone and the newest zone id.</summary>
    private static EncounterInfo? Prefer(IEnumerable<EncounterInfo> candidates) =>
        candidates.OrderBy(e => e.ZoneFrozen).ThenByDescending(e => e.ZoneId).FirstOrDefault();

    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s))
            return string.Empty;

        s = s.ToLowerInvariant();
        foreach (var tag in new[] { "(savage)", "(extreme)", "(ultimate)", "(unreal)", "(chaotic)", "(hard)" })
            s = s.Replace(tag, string.Empty);
        if (s.StartsWith("the "))
            s = s[4..];

        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(ch);
        }

        return sb.ToString();
    }
}
