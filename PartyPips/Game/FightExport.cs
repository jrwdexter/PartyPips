using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using PartyPips.Data;

namespace PartyPips.Game;

/// <summary>Writes the FFLogs zone list, how each zone is sorted, and each fight's banner match to a JSON file.</summary>
public static class FightExport
{
    public static string Write(ScoreService scores, DutyArt art)
    {
        if (scores.Zones.Count == 0)
            return "The FFLogs fight list is not loaded yet.";

        try
        {
            var data = scores.Zones.Select(z => new
            {
                z.Id,
                z.Name,
                z.Frozen,
                z.Expansion,
                Category = z.Category.ToString(),
                z.Difficulties,
                Encounters = z.Encounters.Select(e =>
                {
                    var m = z.Category == DutyCategory.Excluded ? null : art.MatchFor(e);
                    return new { e.Id, e.Name, Banner = m?.Duty.Name, Match = m?.How };
                }),
            });

            var dir = Services.PluginInterface.ConfigDirectory;
            dir.Create();
            var path = Path.Combine(dir.FullName, "fflogs-fights.json");
            File.WriteAllText(path, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));

            var fights = scores.Zones.Where(z => z.Category != DutyCategory.Excluded).SelectMany(z => z.Encounters).DistinctBy(e => e.Id).ToList();
            var withBanner = fights.Count(e => art.MatchFor(e) != null);
            return $"Wrote {path}. {withBanner} of {fights.Count} end-game fights have a banner.";
        }
        catch (Exception ex)
        {
            return $"Export failed: {ex.Message}";
        }
    }
}
