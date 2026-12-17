using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using PartyPips.Data;

namespace PartyPips.Game;

public sealed record PartyRow(
    int Index,
    string Name,
    uint WorldId,
    uint JobId,
    bool IsSelf,
    CharacterRef? Character,
    Vector2 RowMin,
    Vector2 RowMax);

/// <summary>Reads the party list addon and maps each visible row to a character.</summary>
public static unsafe class PartyListReader
{
    private static readonly Dictionary<string, string> DataCenterRegions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Elemental"] = "JP", ["Gaia"] = "JP", ["Mana"] = "JP", ["Meteor"] = "JP",
        ["Aether"] = "NA", ["Primal"] = "NA", ["Crystal"] = "NA", ["Dynamis"] = "NA",
        ["Chaos"] = "EU", ["Light"] = "EU", ["Shadow"] = "EU",
        ["Materia"] = "OC",
    };

    public static bool TryRead(List<PartyRow> rows, out string reason)
    {
        rows.Clear();
        reason = string.Empty;

        var addon = Services.GameGui.GetAddonByName<AddonPartyList>("_PartyList");
        if (addon == null)
        {
            reason = "The party list addon is not loaded.";
            return false;
        }

        if (!addon->AtkUnitBase.IsVisible)
        {
            reason = "The party list is hidden. The game hides it when you are solo: join a party, or show it when solo in Character Configuration.";
            return false;
        }

        var hud = AgentHUD.Instance();
        if (hud == null)
        {
            reason = "The HUD agent is not available.";
            return false;
        }

        var count = Math.Min(addon->MemberCount, hud->PartyMemberCount);
        count = Math.Min(count, Math.Min(addon->PartyMembers.Length, hud->PartyMembers.Length));
        var addonScale = addon->AtkUnitBase.Scale;
        var selfId = Services.ObjectTable.LocalPlayer?.EntityId ?? 0;

        for (var i = 0; i < count; i++)
        {
            ref var ui = ref addon->PartyMembers[i];
            if (ui.PartyMemberComponent == null || ui.PartyMemberComponent->OwnerNode == null)
                continue;

            var node = &ui.PartyMemberComponent->OwnerNode->AtkResNode;
            if (!node->IsVisible())
                continue;

            var scale = addonScale * node->ScaleX;
            var min = new Vector2(node->ScreenX, node->ScreenY);
            var max = min + new Vector2(node->Width * scale, node->Height * scale);

            ref var hm = ref hud->PartyMembers[i];
            var name = hm.Name.HasValue ? hm.Name.ToString() : string.Empty;
            if (string.IsNullOrEmpty(name))
                continue;

            uint worldId = 0, jobId = 0;
            if (hm.Object != null)
            {
                var chara = (Character*)hm.Object;
                worldId = chara->HomeWorld;
                jobId = chara->ClassJob;
            }

            if (worldId == 0 && hm.ContentId != 0)
            {
                foreach (var pm in Services.PartyList)
                {
                    if (pm.ContentId == hm.ContentId)
                    {
                        worldId = pm.World.RowId;
                        jobId = pm.ClassJob.RowId;
                        break;
                    }
                }
            }

            rows.Add(new PartyRow(i, name, worldId, jobId, hm.EntityId == selfId && selfId != 0, ToCharacter(name, worldId), min, max));
        }

        if (rows.Count == 0)
            reason = $"No party rows read (addon rows: {addon->MemberCount}, HUD members: {hud->PartyMemberCount}).";
        return rows.Count > 0;
    }

    private static CharacterRef? ToCharacter(string name, uint worldId)
    {
        if (worldId == 0)
            return null;

        var world = Services.DataManager.GetExcelSheet<World>().GetRowOrDefault(worldId);
        if (world == null)
            return null;

        var worldName = world.Value.Name.ExtractText();
        string? region = null;
        if (world.Value.DataCenter.IsValid)
        {
            var dc = world.Value.DataCenter.Value;
            if (!DataCenterRegions.TryGetValue(dc.Name.ExtractText(), out region))
            {
                region = dc.Region.RowId switch
                {
                    1 => "JP",
                    2 => "NA",
                    3 => "EU",
                    4 => "OC",
                    _ => null,
                };
            }
        }

        if (region == null || string.IsNullOrEmpty(worldName))
            return null;

        return new CharacterRef(name, worldName, worldName.ToLowerInvariant().Replace(' ', '-').Replace("'", string.Empty), region);
    }
}
