using System.Collections.Generic;
using System.Linq;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Lumina.Excel.Sheets;
using PartyPips.Data;

namespace PartyPips.Game;

/// <summary>
/// Finds the game's Duty Finder banner (ContentFinderCondition.Image, 376x120) for a fight.
/// The game data does not link an FFLogs fight to a duty, so a fight has a banner when:
/// it is the fight in the current duty, it was matched to a duty before (manual or remembered),
/// or its name is the duty's name (ultimates, for example).
/// </summary>
public sealed class DutyArt
{
    public const float Aspect = 376f / 120f;

    private readonly Configuration config;
    private readonly DutyDetector duty;
    private Dictionary<string, uint>? byName;

    public DutyArt(Configuration config, DutyDetector duty)
    {
        this.config = config;
        this.duty = duty;
    }

    /// <summary>The banner image id for a fight, or 0 if no duty is known for it.</summary>
    public uint ImageFor(EncounterInfo enc)
    {
        if (this.duty.IsHighEndDuty && this.duty.Encounter?.Id == enc.Id && this.duty.DutyImage != 0)
            return this.duty.DutyImage;

        foreach (var map in new[] { this.config.EncounterOverrides, this.config.LearnedEncounters })
        {
            foreach (var (territory, id) in map)
            {
                if (id == enc.Id && ImageForTerritory(territory) is var img and not 0)
                    return img;
            }
        }

        this.byName ??= BuildNameIndex();
        if (this.byName.TryGetValue(DutyDetector.Normalize(enc.Name), out var byEncounter))
            return byEncounter;
        return this.byName.TryGetValue(DutyDetector.Normalize(enc.ZoneName), out var byZone) ? byZone : 0;
    }

    /// <summary>The loaded texture for an image id, or null while it loads or if there is none.</summary>
    public static IDalamudTextureWrap? Texture(uint image) =>
        image != 0 && Services.TextureProvider.GetFromGameIcon(new GameIconLookup(image)).TryGetWrap(out var tex, out _) ? tex : null;

    public static uint ImageForTerritory(uint territory)
    {
        var cfcId = Services.DataManager.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory)?.ContentFinderCondition.RowId ?? 0;
        return cfcId == 0 ? 0 : Services.DataManager.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(cfcId)?.Image ?? 0;
    }

    /// <summary>Normalized English names of high-end duties, mapped to their banner. Later rows win.</summary>
    private static Dictionary<string, uint> BuildNameIndex()
    {
        var index = new Dictionary<string, uint>();
        foreach (var row in Services.DataManager.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English).Where(r => r.Image != 0))
        {
            if (!DutyDetector.IsHighEnd(row))
                continue;
            var key = DutyDetector.Normalize(row.Name.ExtractText());
            if (key.Length > 0)
                index[key] = row.Image;
        }

        return index;
    }
}
