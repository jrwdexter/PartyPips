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
    private volatile string testStatus = string.Empty; // Written by the test task, read by Draw.
    private string exportStatus = string.Empty;
    private volatile bool testing;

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
