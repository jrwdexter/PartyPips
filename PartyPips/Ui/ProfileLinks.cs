using System;
using System.Threading.Tasks;
using Dalamud.Utility;
using PartyPips.Data;

namespace PartyPips.Ui;

/// <summary>Opens a party member's FFLogs or Tomestone page for a badge click.</summary>
internal sealed class ProfileLinks(ScoreService scores)
{
    private readonly ScoreService scores = scores;

    /// <summary>
    /// Opens the profile for a click. A Tomestone link needs the Lodestone ID: from FFLogs if it gave one,
    /// else from the Lodestone character search. If neither finds it, the Lodestone search page opens.
    /// </summary>
    public void Open(CharacterRef c, PlayerScores data, ClickTarget target, EncounterInfo? enc)
    {
        if (target == ClickTarget.FFLogs)
        {
            Util.OpenLink(c.FFLogsUrl);
            return;
        }

        if (data.LodestoneId is { } known)
        {
            Util.OpenLink(TomestoneLinks.Build(c, known, enc));
            return;
        }

        _ = this.LookUpAndOpenAsync(c, enc);
    }

    private async Task LookUpAndOpenAsync(CharacterRef c, EncounterInfo? enc)
    {
        long? id = null;
        try
        {
            id = await this.scores.Lodestone.FindAsync(c, this.scores.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return; // The plugin is unloading.
        }
        catch (Exception ex)
        {
            Services.Log.Warning($"Lodestone search failed for {c.Name}@{c.WorldName}: {ex.Message}");
        }

        // Back on the framework thread for the browser and the chat line.
        await Services.Framework.RunOnFrameworkThread(() =>
        {
            if (id is { } found)
            {
                Util.OpenLink(TomestoneLinks.Build(c, found, enc));
                return;
            }

            Util.OpenLink(LodestoneLookup.SearchUrl(c));
            Services.Chat.Print($"Could not find {c.Name}@{c.WorldName} on the Lodestone, so Tomestone cannot open. Opened the Lodestone search.", "Party Pips");
        }).ConfigureAwait(false);
    }
}
