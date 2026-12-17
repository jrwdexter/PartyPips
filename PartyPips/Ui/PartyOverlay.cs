using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Utility;
using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Ui;

/// <summary>Draws one badge beside each party list row, with a detail tooltip on hover.</summary>
public sealed class PartyOverlay
{
    private const ImGuiWindowFlags OverlayFlags =
        ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav |
        ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;

    private readonly Configuration config;
    private readonly ScoreService scores;
    private readonly DutyDetector duty;
    private readonly List<PartyRow> rows = new();
    private readonly Dictionary<string, double> readySince = new();

    public PartyOverlay(Configuration config, ScoreService scores, DutyDetector duty)
    {
        this.config = config;
        this.scores = scores;
        this.duty = duty;
    }

    /// <summary>Why the overlay shows or does not show, for the settings window.</summary>
    public string Status { get; private set; } = "Not drawn yet.";

    public bool IsShowing { get; private set; }

    public void Draw()
    {
        this.IsShowing = false;
        if (!Services.ClientState.IsLoggedIn)
        {
            this.Status = "Hidden: not logged in.";
            return;
        }

        if (Services.GameGui.GameUiHidden)
        {
            this.Status = "Hidden: the game UI is hidden.";
            return;
        }

        if (!this.duty.IsHighEndDuty && !this.config.PreviewEverywhere)
        {
            this.Status = "Hidden: not in a high-end duty. Turn on \"Preview everywhere\" to test.";
            return;
        }

        if (!PartyListReader.TryRead(this.rows, out var reason))
        {
            this.Status = $"Hidden: {reason}";
            return;
        }

        var visible = this.rows.Where(r => this.config.ShowSelf || !r.IsSelf).ToList();
        if (visible.Count == 0)
        {
            this.Status = "Hidden: you are the only row and \"Show my own score\" is off.";
            return;
        }

        var rowHeight = visible[0].RowMax.Y - visible[0].RowMin.Y;
        var height = Math.Clamp(rowHeight * 0.48f, 12f, 44f) * Math.Clamp(this.config.BadgeScale, 0.5f, 2.5f);
        var size = Badge.Measure(height, this.config.ShowNumber);

        var placed = new List<(PartyRow Row, Vector2 Pos)>(visible.Count);
        foreach (var row in visible)
        {
            var y = ((row.RowMin.Y + row.RowMax.Y) * 0.5f) - (size.Y * 0.5f) + this.config.OffsetY;
            var x = this.config.Side == BadgeSide.Right
                ? row.RowMax.X + this.config.OffsetX
                : row.RowMin.X - this.config.OffsetX - size.X;
            placed.Add((row, new Vector2(x, y)));
        }

        var min = new Vector2(placed.Min(p => p.Pos.X), placed.Min(p => p.Pos.Y)) - new Vector2(4, 4);
        var max = new Vector2(placed.Max(p => p.Pos.X), placed.Max(p => p.Pos.Y)) + size + new Vector2(4, 4);

        ImGuiHelpers.ForceNextWindowMainViewport();
        ImGui.SetNextWindowPos(min);
        ImGui.SetNextWindowSize(max - min);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
        try
        {
            if (!ImGui.Begin("##PartyPipsOverlay", OverlayFlags))
                return;

            this.IsShowing = true;
            this.Status = $"Showing {placed.Count} badge(s) at ({min.X:0}, {min.Y:0}).";
            var dl = ImGui.GetWindowDrawList();
            var time = ImGui.GetTime();
            foreach (var (row, pos) in placed)
                this.DrawRow(dl, row, pos, size, time);
        }
        finally
        {
            ImGui.End();
            ImGui.PopStyleVar(2);
        }
    }

    private void DrawRow(ImDrawListPtr dl, PartyRow row, Vector2 pos, Vector2 size, double time)
    {
        PlayerScores data;
        if (row.Character == null)
            data = new PlayerScores { State = LoadState.NotFound, Message = "Could not read this member's home world." };
        else
            data = this.scores.Get(row.Character, this.duty.ZoneId);

        var view = this.ToView(data);

        var key = $"{row.Name}@{row.WorldId}";
        float fade = 1f;
        if (view.State != LoadState.Loading)
        {
            if (!this.readySince.TryGetValue(key, out var since))
                this.readySince[key] = since = time;
            fade = (float)Math.Clamp((time - since) / 0.25, 0.0, 1.0);
            fade = 0.35f + (0.65f * fade);
        }
        else
        {
            this.readySince.Remove(key);
        }

        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton($"##pip{row.Index}", size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
        var hovered = ImGui.IsItemHovered();
        if (row.Character != null)
        {
            if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                Util.OpenLink(row.Character.ProfileUrl);
            else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
                this.scores.Invalidate(row.Character);
        }

        Badge.Draw(dl, pos, size.Y, this.config.ShowNumber, view, fade, time, hovered);

        if (this.config.ShowKillCount && view.State == LoadState.Ready && view.Kills > 0)
        {
            var fs = size.Y * 0.5f;
            var kp = new Vector2(pos.X + size.X + 3, pos.Y + (size.Y * 0.5f) - (fs * 0.5f));
            dl.AddText(ImGui.GetFont(), fs, kp, Badge.U32(ParseColors.Muted.WithAlpha(fade)), $"×{view.Kills}", 0f);
        }

        if (hovered)
            this.DrawTooltip(row, data, view);
    }

    private BadgeView ToView(PlayerScores data)
    {
        switch (data.State)
        {
            case LoadState.Loading: return new BadgeView(LoadState.Loading, null, 0, string.Empty);
            case LoadState.NoLogs: return new BadgeView(LoadState.NoLogs, null, 0, "—");
            case LoadState.Hidden: return new BadgeView(LoadState.Hidden, null, 0, "hid");
            case LoadState.NotFound: return new BadgeView(LoadState.NotFound, null, 0, "?");
            case LoadState.Error:
            case LoadState.NoCredentials: return new BadgeView(data.State, null, 0, "!");
        }

        var best = this.config.Mode == ScoreMode.Best;
        if (this.duty.Encounter is { } enc)
        {
            var e = data.Encounters.FirstOrDefault(x => x.EncounterId == enc.Id);
            var value = best ? e?.Best : e?.Median;
            if (e == null || value == null)
                return new BadgeView(LoadState.NoLogs, null, e?.Kills ?? 0, "—");
            return new BadgeView(LoadState.Ready, value, e.Kills, Math.Floor(value.Value).ToString("0"));
        }

        // No encounter is known yet: use the tier average.
        var avg = best ? data.ZoneBestAverage : data.ZoneMedianAverage;
        if (avg == null)
            return new BadgeView(LoadState.NoLogs, null, 0, "—");
        return new BadgeView(LoadState.Ready, avg, data.Encounters.Sum(x => x.Kills), Math.Floor(avg.Value).ToString("0"));
    }

    private void DrawTooltip(PartyRow row, PlayerScores data, BadgeView view)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 8f * ImGuiHelpers.GlobalScale);
        ImGui.BeginTooltip();
        try
        {
            var iconSize = new Vector2(ImGui.GetFontSize() * 1.6f);
            if (row.JobId != 0 &&
                Services.TextureProvider.GetFromGameIcon(new GameIconLookup(62100 + row.JobId)).TryGetWrap(out var tex, out _) && tex != null)
            {
                ImGui.Image(tex.Handle, iconSize);
                ImGui.SameLine();
            }

            ImGui.Text(row.Name);
            if (row.Character != null)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"@ {row.Character.WorldName}");
            }

            ImGui.Separator();
            var metric = this.config.Metric.ToString().ToUpperInvariant().Replace("DPS", "DPS");
            if (this.duty.Encounter is { } enc)
                ImGui.TextDisabled($"{enc.Name} · {enc.ZoneName} · {metric}");
            else if (this.duty.IsHighEndDuty)
                ImGui.TextDisabled($"{this.duty.DutyName} · encounter not matched, showing tier average · {metric}");
            else
                ImGui.TextDisabled($"Preview · latest tier average · {metric}");

            switch (data.State)
            {
                case LoadState.Loading:
                    ImGui.Text("Loading from FFLogs…");
                    break;
                case LoadState.Ready:
                case LoadState.NoLogs:
                    this.DrawScoreDetails(data);
                    break;
                case LoadState.Hidden:
                    ImGui.Text("This character's logs are hidden on FFLogs.");
                    break;
                case LoadState.NotFound:
                    ImGui.Text(data.Message ?? "Not found on FFLogs.");
                    break;
                default:
                    ImGui.TextColored(ParseColors.Error, data.Message ?? "Error.");
                    break;
            }

            ImGui.Spacing();
            ImGui.TextDisabled("Left-click: open FFLogs  ·  Right-click: refresh");
        }
        finally
        {
            ImGui.EndTooltip();
            ImGui.PopStyleVar(2);
        }
    }

    private void DrawScoreDetails(PlayerScores data)
    {
        if (this.duty.Encounter is { } enc)
        {
            var e = data.Encounters.FirstOrDefault(x => x.EncounterId == enc.Id);
            if (e == null || (e.Kills == 0 && e.Best == null))
            {
                ImGui.Text("No kills logged for this encounter.");
            }
            else
            {
                ScoreLine("Best", e.Best);
                ScoreLine("Median", e.Median);
                ImGui.Text($"Kills: {e.Kills}" + (e.Spec != null ? $"   ·   Best job: {e.Spec}" : string.Empty));
            }
        }

        if (data.Encounters.Count == 0)
            return;

        ImGui.Spacing();
        ImGui.TextDisabled($"Tier average: best {Fmt(data.ZoneBestAverage)}  ·  median {Fmt(data.ZoneMedianAverage)}");
        foreach (var e in data.Encounters)
        {
            var v = this.config.Mode == ScoreMode.Best ? e.Best : e.Median;
            var col = v is { } x ? ParseColors.For(x) : ParseColors.Muted;
            ImGui.TextColored(col, "●");
            ImGui.SameLine();
            var mark = this.duty.Encounter?.Id == e.EncounterId ? "▶ " : string.Empty;
            ImGui.Text($"{mark}{e.Name}");
            ImGui.SameLine();
            ImGui.TextColored(col, v is { } y ? Math.Floor(y).ToString("0") : "—");
            ImGui.SameLine();
            ImGui.TextDisabled($"({e.Kills} kills)");
        }
    }

    private static void ScoreLine(string label, double? value)
    {
        ImGui.Text($"{label}:");
        ImGui.SameLine();
        if (value is { } v)
            ImGui.TextColored(ParseColors.For(v), $"{v:0.0}  ({ParseColors.TierName(v)})");
        else
            ImGui.TextDisabled("—");
    }

    private static string Fmt(double? v) => v is { } x ? x.ToString("0.0") : "—";
}
