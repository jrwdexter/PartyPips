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

public sealed class ConfigWindow : Window
{
    private static readonly string[] ModeNames = { "Best parse", "Median parse" };
    private static readonly string[] ScopeNames = { "All jobs (hover shows current job)", "Current job (hover shows all jobs)" };
    private static readonly string[] ClickNames = { "FFLogs", "Tomestone" };
    private static readonly string[] SideNames = { "Right of the party list", "Left of the party list" };

    private readonly Configuration config;
    private readonly ScoreService scores;
    private readonly DutyDetector duty;
    private readonly PartyOverlay overlay;
    private readonly DutyArt art;
    private readonly Dictionary<string, EncounterPicker> pickers = new();
    private string testStatus = string.Empty;
    private string exportStatus = string.Empty;
    private bool testing;

    public ConfigWindow(Configuration config, ScoreService scores, DutyDetector duty, PartyOverlay overlay, DutyArt art)
        : base("Party Pips###PartyPipsConfig")
    {
        this.art = art;
        this.config = config;
        this.scores = scores;
        this.duty = duty;
        this.overlay = overlay;
        this.SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 360), MaximumSize = new Vector2(900, 1200) };
        this.Size = new Vector2(480, 560);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        // Status and the main switch stay at the top, outside the sections.
        ImGui.TextColored(this.overlay.IsShowing ? ParseColors.Green : ParseColors.Orange, "Overlay:");
        ImGui.SameLine();
        ImGui.TextWrapped(this.overlay.Status);
        this.Toggle("Show the pips  (/pipson, /pipsoff, /pipstoggle)", () => this.config.Enabled, v => this.config.Enabled = v);
        ImGui.Separator();

        // The connection section starts closed once it works.
        Section("FFLogs connection", !this.scores.HasCredentials, this.DrawApi);
        Section("Scores & data", true, this.DrawScores);
        Section("Badge", true, this.DrawBadge);
        Section("Tooltip & links", true, this.DrawTooltip);
        Section("Preview", this.config.PreviewEverywhere, this.DrawPreview);
        Section("Current duty", true, this.DrawDuty);
    }

    private static void Section(string title, bool openByDefault, Action draw)
    {
        if (!ImGui.CollapsingHeader(title, openByDefault ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None))
            return;
        ImGui.Indent();
        draw();
        ImGui.Unindent();
        ImGui.Spacing();
    }

    private void DrawApi()
    {
        ImGui.TextWrapped("Create a client at fflogs.com/api/clients (any name, any redirect URL, leave 'Public client' unchecked). Paste its ID and secret here.");
        if (ImGui.Button("Open FFLogs API clients page"))
            Util.OpenLink("https://www.fflogs.com/api/clients/");

        var id = this.config.FFLogsClientId;
        var secret = this.config.FFLogsClientSecret;
        var changed = ImGui.InputText("Client ID", ref id, 128);
        changed |= ImGui.InputText("Client secret", ref secret, 128, ImGuiInputTextFlags.Password);
        if (changed)
        {
            this.config.FFLogsClientId = id.Trim();
            this.config.FFLogsClientSecret = secret.Trim();
            this.config.Save();
            this.scores.CredentialsChanged();
        }

        ImGui.BeginDisabled(this.testing || !this.scores.HasCredentials);
        if (ImGui.Button("Test connection"))
        {
            this.testing = true;
            this.testStatus = "Testing…";
            Task.Run(async () =>
            {
                this.testStatus = await this.scores.TestConnectionAsync().ConfigureAwait(false);
                this.testing = false;
            });
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Clear cache"))
            this.scores.ClearCache();
        if (this.testStatus.Length > 0)
            ImGui.TextWrapped(this.testStatus);
        ImGui.TextDisabled("The secret is saved in plain text in the Dalamud plugin config folder.");
    }

    private void DrawScores()
    {
        var mode = (int)this.config.Mode;
        if (ImGui.Combo("Score", ref mode, ModeNames, ModeNames.Length))
        {
            this.config.Mode = (ScoreMode)mode;
            this.config.Save();
        }

        if (this.config.Mode == ScoreMode.Median)
        {
            // One slider: drag to the right end for all time.
            const int AllTime = 51;
            var window = this.config.MedianWindow <= 0 ? AllTime : Math.Min(this.config.MedianWindow, AllTime - 1);
            ImGui.Indent();
            if (ImGui.SliderInt("Median over", ref window, 3, AllTime, window >= AllTime ? "All time" : "Last %d kills", ImGuiSliderFlags.AlwaysClamp))
            {
                this.config.MedianWindow = window >= AllTime ? 0 : window;
                this.config.Save();
            }

            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("The median of the most recent kills on this fight.\nDrag to the right end for all time.");
            ImGui.Unindent();
        }

        var scope = (int)this.config.ScoreBy;
        if (ImGui.Combo("Badge shows", ref scope, ScopeNames, ScopeNames.Length))
        {
            this.config.ScoreBy = (ScoreScope)scope;
            this.config.Save();
        }

        // Metric, with an explanation of each one on hover.
        if (ImGui.BeginCombo("Metric", GlyphUi.MetricName(this.config.Metric)))
        {
            foreach (var m in Enum.GetValues<RankMetric>())
            {
                if (ImGui.Selectable(GlyphUi.MetricName(m), m == this.config.Metric))
                {
                    this.config.Metric = m;
                    this.config.Save();
                }

                if (ImGui.IsItemHovered())
                    MetricTooltip(m);
            }

            ImGui.EndCombo();
        }
        else if (ImGui.IsItemHovered())
        {
            MetricTooltip(this.config.Metric);
        }


        var minutes = this.config.CacheMinutes;
        if (ImGui.SliderInt("Cache (minutes)", ref minutes, 1, 240, "%d", ImGuiSliderFlags.None))
        {
            this.config.CacheMinutes = minutes;
            this.config.Save();
        }

        ImGui.TextDisabled("Scores are kept this long before FFLogs is asked again.");
    }

    private void DrawBadge()
    {
        var side = (int)this.config.Side;
        if (ImGui.Combo("Position", ref side, SideNames, SideNames.Length))
        {
            this.config.Side = (BadgeSide)side;
            this.config.Save();
        }

        var scale = this.config.BadgeScale;
        if (ImGui.SliderFloat("Size", ref scale, 0.5f, 2.5f, "%.2fx", ImGuiSliderFlags.None))
        {
            this.config.BadgeScale = scale;
            this.config.Save();
        }

        var ox = this.config.OffsetX;
        if (ImGui.SliderFloat("Offset X", ref ox, -200f, 400f, "%.0f px", ImGuiSliderFlags.None))
        {
            this.config.OffsetX = ox;
            this.config.Save();
        }

        var oy = this.config.OffsetY;
        if (ImGui.SliderFloat("Offset Y", ref oy, -40f, 40f, "%.0f px", ImGuiSliderFlags.None))
        {
            this.config.OffsetY = oy;
            this.config.Save();
        }


        this.Toggle("Show the number", () => this.config.ShowNumber, v => this.config.ShowNumber = v);
        this.Toggle("Show the kill count", () => this.config.ShowKillCount, v => this.config.ShowKillCount = v);
        this.Toggle("Show my own score", () => this.config.ShowSelf, v => this.config.ShowSelf = v);

        ImGui.Spacing();
        ImGui.TextDisabled("Pips:");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Gray, "1 gray");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Green, "2 green");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Blue, "3 blue");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Purple, "4 purple");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Orange, "5 orange");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Pink, "pink");
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Gold, "gold");
    }

    private void DrawTooltip()
    {
        this.Toggle("Show the duty banner in the tooltip", () => this.config.ShowBannerInTooltip, v => this.config.ShowBannerInTooltip = v);

        var click = (int)this.config.ClickOpens;
        if (ImGui.Combo("Click opens", ref click, ClickNames, ClickNames.Length))
        {
            this.config.ClickOpens = (ClickTarget)click;
            this.config.Save();
        }

        ImGui.SameLine();
        ImGui.TextDisabled("(Shift-click opens the other)");

    }

    private void DrawPreview()
    {
        this.Toggle("Preview everywhere (not only in high-end duties)", () => this.config.PreviewEverywhere, v => this.config.PreviewEverywhere = v);
        if (this.config.PreviewEverywhere)
        {
            this.EncounterCombo("Preview fight", this.config.PreviewEncounterId, "None", id =>
            {
                this.config.PreviewEncounterId = id;
                this.config.Save();
            });
        }

    }

    private void DrawDuty()
    {
        if ((this.duty.IsHighEndDuty || this.duty.IsFieldOpHost) && GlyphUi.Banner(this.duty.DutyImage, 300f * ImGuiHelpers.GlobalScale))
            ImGui.Spacing();
        ImGui.Text($"Territory: {this.duty.TerritoryId}");
        ImGui.Text($"Duty: {(this.duty.DutyName.Length > 0 ? this.duty.DutyName : "(none)")}");
        ImGui.Text($"High-end duty: {(this.duty.IsHighEndDuty ? "yes" : "no")}");
        if (this.duty.IsHighEndDuty)
        {
            ImGui.Text(this.duty.Encounter is { } e
                ? $"FFLogs fight: {e.Name} ({e.ZoneName}), matched by {this.duty.MatchSource}"
                : this.duty.IsIdentifying ? "FFLogs fight: identifying…" : "FFLogs fight: not identified. Pick it below.");
        }

        if (this.scores.ZoneError != null)
            ImGui.TextColored(ParseColors.Error, $"Zone list: {this.scores.ZoneError}");

        if (this.scores.Zones.Count > 0 && ImGui.SmallButton("Export fight list"))
            this.exportStatus = FightExport.Write(this.scores, this.art);
        if (this.exportStatus.Length > 0)
            ImGui.TextWrapped(this.exportStatus);

        if (!this.duty.IsHighEndDuty)
            return;

        this.config.EncounterOverrides.TryGetValue(this.duty.TerritoryId, out var current);
        this.EncounterCombo("Fight for this duty", current, "Automatic", id =>
        {
            if (id == 0)
            {
                // Automatic: forget both the manual choice and the remembered match, and detect again.
                this.config.EncounterOverrides.Remove(this.duty.TerritoryId);
                this.config.LearnedEncounters.Remove(this.duty.TerritoryId);
            }
            else
            {
                this.config.EncounterOverrides[this.duty.TerritoryId] = id;
            }

            this.config.Save();
        });
    }

    private void EncounterCombo(string label, int current, string noneLabel, Action<int> onSelect)
    {
        var all = this.duty.AllEncounters().ToList();
        if (all.Count == 0)
        {
            ImGui.TextDisabled($"{label}: the FFLogs fight list is not loaded yet.");
            return;
        }

        if (!this.pickers.TryGetValue(label, out var picker))
            this.pickers[label] = picker = new EncounterPicker(label, this.art);
        if (picker.Draw(all, current, noneLabel, out var selected))
            onSelect(selected);
    }

    /// <summary>Three linked selectors: expansion, then duty type, then fight. Every row draws its own icon and text.</summary>
    private sealed class EncounterPicker(string label, DutyArt art)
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

    private static void MetricTooltip(RankMetric m)
    {
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 22f);
        ImGui.Text(GlyphUi.MetricName(m));
        ImGui.TextDisabled(GlyphUi.MetricDescription(m));
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    private void Toggle(string label, Func<bool> get, Action<bool> set)
    {
        var v = get();
        if (ImGui.Checkbox(label, ref v))
        {
            set(v);
            this.config.Save();
        }
    }
}
