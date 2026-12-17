using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Ui;

/// <summary>
/// Linked selectors: duty type, then expansion (savage, extreme and unreal only), then fight.
/// Every row draws its own icon and text, so art never overlaps a label.
/// </summary>
internal sealed class EncounterPicker(string label, DutyArt art)
{
    private int expansionId = int.MinValue;
    private DutyCategory type = DutyCategory.Excluded;
    private int syncedTo = -1;

    public bool Draw(List<EncounterInfo> all, int current, string noneLabel, out int selected)
    {
        selected = current;

        // Follow the saved choice when it changes (also on first draw).
        if (current != this.syncedTo)
        {
            this.syncedTo = current;
            if (all.FirstOrDefault(e => e.Id == current) is { } cur)
            {
                this.expansionId = cur.ExpansionId;
                this.type = cur.Category;
            }
        }

        ImGui.TextDisabled(label);
        ImGui.Indent();

        // 1. Type, over all expansions.
        var types = DutyCatalog.PickerOrder.Where(t => all.Any(e => e.Category == t)).ToList();
        if (!types.Contains(this.type))
            this.type = types[0];
        if (IconCombo($"Type##{label}", this.type, types, DutyCatalog.DisplayName,
                (dl, t, pos, size) => GlyphUi.DrawTypeIcon(dl, t, ExpansionKind.Unknown, pos, size), out var pickedType))
            this.type = pickedType;

        // 2. Expansion, only for types with many fights in each expansion.
        var pool = all.Where(e => e.Category == this.type);
        if (this.type is DutyCategory.Savage or DutyCategory.Extreme or DutyCategory.Unreal)
        {
            // Newest expansion at the top. FFLogs expansion ids rise with each release.
            var expansions = pool
                .GroupBy(e => e.ExpansionId)
                .OrderByDescending(g => g.Key)
                .Select(g => (Id: g.Key, Name: g.First().Expansion))
                .ToList();
            if (!expansions.Any(x => x.Id == this.expansionId))
                this.expansionId = expansions[0].Id;
            if (ExpansionCombo($"Expansion##{label}", expansions.First(x => x.Id == this.expansionId), expansions, out var pickedExp))
                this.expansionId = pickedExp.Id;
            var exp = this.expansionId;
            pool = pool.Where(e => e.ExpansionId == exp);
        }

        // 3. Fight, newest release at the top. FFLogs lists an old fight again in later zones
        //    (legacy ultimates get a new encounter in each expansion), so each name shows once:
        //    the copy in the current zone, sorted by the fight's first release.
        var fights = pool
            .GroupBy(e => DutyDetector.Normalize(e.Name))
            .Select(g => (
                Pick: g.OrderBy(e => e.ZoneFrozen).ThenByDescending(e => e.ZoneId).ThenByDescending(e => e.Id).First(),
                FirstRelease: g.Min(e => e.Id)))
            .OrderByDescending(x => x.FirstRelease)
            .Select(x => x.Pick)
            .ToList();

        var currentEnc = all.FirstOrDefault(e => e.Id == current);
        var changed = this.FightCombo(fights, currentEnc, current, noneLabel, ref selected);

        ImGui.Unindent();
        return changed;
    }

    /// <summary>Fight list: a banner on the left, the fight and its duty on the right.</summary>
    private bool FightCombo(List<EncounterInfo> fights, EncounterInfo? currentEnc, int current, string noneLabel, ref int selected)
    {
        var style = ImGui.GetStyle();
        var font = ImGui.GetFontSize();
        var rowH = MathF.Round(font * 2.9f);
        var thumbH = rowH - 4;
        var thumbW = MathF.Round(thumbH * DutyArt.Aspect);
        var textX = thumbW + (style.ItemInnerSpacing.X * 3);

        var lines = fights.Select(e =>
        {
            var duty = art.MatchFor(e)?.Duty.Name;
            var sub = duty != null && !duty.Equals(e.Name, StringComparison.OrdinalIgnoreCase) ? duty : e.ZoneName;
            return (Fight: e, Title: e.Name, Sub: sub);
        }).ToList();

        // The popup is wide enough for the longest text, and about seven rows tall.
        var textW = lines.Count == 0 ? 0 : lines.Max(l => Math.Max(ImGui.CalcTextSize(l.Title).X, ImGui.CalcTextSize(l.Sub).X));
        var popupW = Math.Max(ImGui.CalcItemWidth(), textX + textW + (style.WindowPadding.X * 2) + style.ScrollbarSize + 8);
        ImGui.SetNextWindowSizeConstraints(new Vector2(popupW, 0), new Vector2(popupW, (rowH + style.ItemSpacing.Y) * 7.5f));

        var changed = false;
        if (ImGui.BeginCombo($"Fight##{label}", currentEnc?.Name ?? noneLabel, ImGuiComboFlags.HeightLargest))
        {
            if (ImGui.Selectable($"{noneLabel}##{label}none", current == 0))
            {
                selected = 0;
                changed = true;
            }

            var text = ImGui.GetColorU32(ImGuiCol.Text);
            var dim = ImGui.GetColorU32(ImGuiCol.TextDisabled);
            foreach (var l in lines)
            {
                var e = l.Fight;
                var isCurrent = e.Id == current ||
                                (currentEnc != null && currentEnc.Category == e.Category && DutyDetector.Normalize(currentEnc.Name) == DutyDetector.Normalize(e.Name));
                if (ImGui.Selectable($"##{label}fight{e.Id}", isCurrent, ImGuiSelectableFlags.None, new Vector2(0, rowH)))
                {
                    selected = e.Id;
                    changed = true;
                }

                var min = ImGui.GetItemRectMin();
                var dl = ImGui.GetWindowDrawList();
                var p = min + new Vector2(2, 2);
                if (DutyArt.Texture(art.ImageFor(e)) is { } tex)
                {
                    dl.AddImageRounded(tex.Handle, p, p + new Vector2(thumbW, thumbH), Vector2.Zero, Vector2.One, 0xFFFFFFFF, thumbH * 0.12f);
                }
                else
                {
                    // No known duty: a quiet tile with the type icon in the middle.
                    dl.AddRectFilled(p, p + new Vector2(thumbW, thumbH), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.05f)), thumbH * 0.12f);
                    var g = MathF.Round(thumbH * 0.7f);
                    GlyphUi.DrawTypeIcon(dl, e.Category, Expansions.Parse(e.Expansion), p + new Vector2((thumbW - g) * 0.5f, (thumbH - g) * 0.5f), g);
                }

                var top = min.Y + ((rowH - (font * 2) - 2) * 0.5f);
                dl.AddText(new Vector2(min.X + textX, top), text, l.Title);
                dl.AddText(new Vector2(min.X + textX, top + font + 2), dim, l.Sub);
            }

            ImGui.EndCombo();
        }

        return changed;
    }

    /// <summary>Expansions shown as their title logo word; emblem and name if the logo is not available.</summary>
    private static bool ExpansionCombo(string id, (int Id, string Name) current, IReadOnlyList<(int Id, string Name)> items, out (int Id, string Name) chosen)
    {
        chosen = current;
        var changed = false;
        var style = ImGui.GetStyle();
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        var frameH = ImGui.GetFrameHeight();
        var rowH = MathF.Round(ImGui.GetFontSize() * 1.7f);
        var text = ImGui.GetColorU32(ImGuiCol.Text);

        // Draws one entry: the logo word, or the emblem and the name.
        void Entry(ImDrawListPtr target, (int Id, string Name) x, Vector2 at, float h)
        {
            var kind = Expansions.Parse(x.Name);
            if (GlyphUi.DrawWordmark(target, kind, at, h))
                return;
            GlyphUi.DrawExpansionIcon(target, kind, at, h);
            target.AddText(at + new Vector2(h + style.ItemInnerSpacing.X, (h - ImGui.GetFontSize()) * 0.5f), text, x.Name);
        }

        var widest = items.Max(x => Math.Max(GlyphUi.WordmarkWidth(Expansions.Parse(x.Name), rowH - 6), rowH + ImGui.CalcTextSize(x.Name).X));
        var popupW = Math.Max(ImGui.CalcItemWidth(), widest + (style.WindowPadding.X * 2) + 12);
        ImGui.SetNextWindowSizeConstraints(new Vector2(popupW, 0), new Vector2(popupW, float.MaxValue));
        if (ImGui.BeginCombo(id, string.Empty, ImGuiComboFlags.HeightLargest))
        {
            for (var i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (ImGui.Selectable($"##{id}row{i}", it.Id == current.Id, ImGuiSelectableFlags.None, new Vector2(0, rowH)))
                {
                    chosen = it;
                    changed = true;
                }

                Entry(ImGui.GetWindowDrawList(), it, ImGui.GetItemRectMin() + new Vector2(4, 3), rowH - 6);
            }

            ImGui.EndCombo();
        }

        Entry(dl, current, pos + new Vector2(4, 3), frameH - 6);
        return changed;
    }

    /// <summary>A combo whose closed box and rows show an icon before the text.</summary>
    private static bool IconCombo<T>(string id, T current, IReadOnlyList<T> items, Func<T, string> name, Action<ImDrawListPtr, T, Vector2, float> icon, out T chosen)
    {
        chosen = current;
        var changed = false;
        var style = ImGui.GetStyle();
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        var frameH = ImGui.GetFrameHeight();
        var boxIcon = MathF.Round(frameH - 4);
        var rowIcon = MathF.Round(ImGui.GetFontSize() * 1.45f);

        if (ImGui.BeginCombo(id, string.Empty))
        {
            var text = ImGui.GetColorU32(ImGuiCol.Text);
            for (var i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (ImGui.Selectable($"##{id}row{i}", EqualityComparer<T>.Default.Equals(it, current), ImGuiSelectableFlags.None, new Vector2(0, rowIcon + 4)))
                {
                    chosen = it;
                    changed = true;
                }

                var min = ImGui.GetItemRectMin();
                var rowDl = ImGui.GetWindowDrawList();
                icon(rowDl, it, min + new Vector2(2, 2), rowIcon);
                rowDl.AddText(min + new Vector2(rowIcon + (style.ItemInnerSpacing.X * 2), (rowIcon + 4 - ImGui.GetFontSize()) * 0.5f), text, name(it));
            }

            ImGui.EndCombo();
        }

        // The closed box: icon and name drawn over the empty preview.
        var x = pos.X + 2;
        icon(dl, current, new Vector2(x, pos.Y + ((frameH - boxIcon) * 0.5f)), boxIcon);
        dl.AddText(new Vector2(x + boxIcon + style.ItemInnerSpacing.X, pos.Y + style.FramePadding.Y), ImGui.GetColorU32(ImGuiCol.Text), name(current));
        return changed;
    }
}
