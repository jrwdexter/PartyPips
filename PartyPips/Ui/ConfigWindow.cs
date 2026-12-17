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
    private static readonly string[] MetricNames = { "rDPS", "aDPS", "nDPS" };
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
        ImGui.TextColored(this.overlay.IsShowing ? ParseColors.Green : ParseColors.Orange, "Overlay:");
        ImGui.SameLine();
        ImGui.TextWrapped(this.overlay.Status);
        ImGui.Separator();

        if (ImGui.CollapsingHeader("FFLogs API", ImGuiTreeNodeFlags.DefaultOpen))
            this.DrawApi();
        if (ImGui.CollapsingHeader("Display", ImGuiTreeNodeFlags.DefaultOpen))
            this.DrawDisplay();
        if (ImGui.CollapsingHeader("Current duty", ImGuiTreeNodeFlags.DefaultOpen))
            this.DrawDuty();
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

    private void DrawDisplay()
    {
        this.Toggle("Show the pips  (/pipson, /pipsoff, /pipstoggle)", () => this.config.Enabled, v => this.config.Enabled = v);

        var mode = (int)this.config.Mode;
        if (ImGui.Combo("Score", ref mode, ModeNames, ModeNames.Length))
        {
            this.config.Mode = (ScoreMode)mode;
            this.config.Save();
        }

        var scope = (int)this.config.ScoreBy;
        if (ImGui.Combo("Badge shows", ref scope, ScopeNames, ScopeNames.Length))
        {
            this.config.ScoreBy = (ScoreScope)scope;
            this.config.Save();
        }

        var metric = (int)this.config.Metric;
        if (ImGui.Combo("Metric", ref metric, MetricNames, MetricNames.Length))
        {
            this.config.Metric = (RankMetric)metric;
            this.config.Save();
        }

        var click = (int)this.config.ClickOpens;
        if (ImGui.Combo("Click opens", ref click, ClickNames, ClickNames.Length))
        {
            this.config.ClickOpens = (ClickTarget)click;
            this.config.Save();
        }

        ImGui.SameLine();
        ImGui.TextDisabled("(Shift-click opens the other)");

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
        this.Toggle("Preview everywhere (not only in high-end duties)", () => this.config.PreviewEverywhere, v => this.config.PreviewEverywhere = v);
        if (this.config.PreviewEverywhere)
        {
            this.EncounterCombo("Preview fight", this.config.PreviewEncounterId, "None", id =>
            {
                this.config.PreviewEncounterId = id;
                this.config.Save();
            });
        }

        var minutes = this.config.CacheMinutes;
        if (ImGui.SliderInt("Cache (minutes)", ref minutes, 1, 240, "%d", ImGuiSliderFlags.None))
        {
            this.config.CacheMinutes = minutes;
            this.config.Save();
        }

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

    private void DrawDuty()
    {
        if (this.duty.IsHighEndDuty && GlyphUi.Banner(this.duty.DutyImage, 300f * ImGuiHelpers.GlobalScale))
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

    /// <summary>Three linked selectors: expansion, then duty type, then fight.</summary>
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

            // Newest expansion at the top. FFLogs expansion ids rise with each release.
            var expansions = all
                .GroupBy(e => e.ExpansionId)
                .OrderByDescending(g => g.Key)
                .Select(g => (Id: g.Key, Name: g.First().Expansion))
                .ToList();
            if (!expansions.Any(x => x.Id == this.expansionId))
                this.expansionId = expansions[0].Id;

            ImGui.TextDisabled(label);
            ImGui.Indent();

            var expName = expansions.First(x => x.Id == this.expansionId).Name;
            if (ImGui.BeginCombo($"Expansion##{label}", expName))
            {
                foreach (var x in expansions)
                {
                    if (ImGui.Selectable($"{x.Name}##{label}exp{x.Id}", x.Id == this.expansionId))
                        this.expansionId = x.Id;
                }

                ImGui.EndCombo();
            }

            var types = DutyCatalog.PickerOrder
                .Where(t => all.Any(e => e.ExpansionId == this.expansionId && e.Category == t))
                .ToList();
            if (!types.Contains(this.type))
                this.type = types[0];

            // Each type has its glyph: in the closed combo and on every row of the list.
            var glyph = MathF.Round(ImGui.GetFontSize() * 1.15f);
            var gap = glyph + (ImGui.GetStyle().ItemInnerSpacing.X * 2);
            var parentDl = ImGui.GetWindowDrawList();
            var framePos = ImGui.GetCursorScreenPos();
            var frameH = ImGui.GetFrameHeight();
            var open = ImGui.BeginCombo($"Type##{label}", GlyphUi.Pad(gap) + DutyCatalog.DisplayName(this.type));
            if (open)
            {
                ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, new Vector2(0, 0.5f));
                foreach (var t in types)
                {
                    var p = ImGui.GetCursorScreenPos();
                    if (ImGui.Selectable($"{GlyphUi.Pad(gap)}{DutyCatalog.DisplayName(t)}##{label}type{t}", t == this.type, ImGuiSelectableFlags.None, new Vector2(0, glyph + 2)))
                        this.type = t;
                    DutyGlyphs.Draw(new ImGuiCanvas(ImGui.GetWindowDrawList()), t, p + new Vector2(0, 1), glyph);
                }

                ImGui.PopStyleVar();
                ImGui.EndCombo();
            }

            DutyGlyphs.Draw(new ImGuiCanvas(parentDl), this.type,
                framePos + new Vector2(ImGui.GetStyle().FramePadding.X * 0.6f, (frameH - glyph) * 0.5f), glyph);

            // Release order, newest at the top. FFLogs gives encounters rising ids as content
            // releases (M1 < M4, and each tier after the last), so sort by encounter id, newest
            // first. A fight listed in two zones (for example a legacy ultimates zone) shows once,
            // under its current zone.
            var fights = all
                .Where(e => e.ExpansionId == this.expansionId && e.Category == this.type)
                .OrderByDescending(e => e.Id)
                .ThenBy(e => e.ZoneFrozen)
                .ThenByDescending(e => e.ZoneId)
                .DistinctBy(e => e.Id)
                .ToList();
            var manyZones = fights.Select(e => e.ZoneId).Distinct().Count() > 1;
            string Label(EncounterInfo e) => manyZones ? $"{e.Name}  ·  {e.ZoneName}" : e.Name;

            var currentEnc = all.FirstOrDefault(e => e.Id == current);
            var changed = false;
            if (ImGui.BeginCombo($"Fight##{label}", currentEnc != null ? currentEnc.Name : noneLabel))
            {
                if (ImGui.Selectable($"{noneLabel}##{label}none", current == 0))
                {
                    selected = 0;
                    changed = true;
                }

                var thumbH = MathF.Round(ImGui.GetFontSize() * 1.9f);
                var thumbW = MathF.Round(thumbH * DutyArt.Aspect);
                var pad = GlyphUi.Pad(thumbW + (ImGui.GetStyle().ItemInnerSpacing.X * 2));
                ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, new Vector2(0, 0.5f));
                foreach (var e in fights)
                {
                    var p = ImGui.GetCursorScreenPos() + new Vector2(0, 1);
                    if (ImGui.Selectable($"{pad}{Label(e)}##{label}fight{e.Id}", e.Id == current, ImGuiSelectableFlags.None, new Vector2(0, thumbH + 2)))
                    {
                        selected = e.Id;
                        changed = true;
                    }

                    var dl = ImGui.GetWindowDrawList();
                    if (DutyArt.Texture(art.ImageFor(e)) is { } tex)
                    {
                        dl.AddImageRounded(tex.Handle, p, p + new Vector2(thumbW, thumbH), Vector2.Zero, Vector2.One, 0xFFFFFFFF, thumbH * 0.12f);
                    }
                    else
                    {
                        // No known duty: a quiet placeholder with the type glyph in the middle.
                        dl.AddRectFilled(p, p + new Vector2(thumbW, thumbH), ImGui.GetColorU32(DutyGlyphs.ColorOf(e.Category).WithAlpha(0.08f)), thumbH * 0.12f);
                        var g = MathF.Round(thumbH * 0.72f);
                        DutyGlyphs.Draw(new ImGuiCanvas(dl), e.Category, p + new Vector2((thumbW - g) * 0.5f, (thumbH - g) * 0.5f), g);
                    }
                }

                ImGui.PopStyleVar();

                ImGui.EndCombo();
            }

            ImGui.Unindent();
            return changed;
        }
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
