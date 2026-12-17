using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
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
    private readonly ScoreTooltip tooltip;
    private readonly ProfileLinks links;
    private readonly List<PartyRow> rows = new();
    private readonly Dictionary<string, double> readySince = new();

    public PartyOverlay(Configuration config, ScoreService scores, DutyDetector duty, DutyArt art)
    {
        this.config = config;
        this.tooltip = new ScoreTooltip(config, duty, art);
        this.links = new ProfileLinks(scores);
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

        if (!this.config.Enabled)
        {
            this.Status = "Hidden: the pips are turned off. Type /pipson to turn them on.";
            return;
        }

        if (Services.GameGui.GameUiHidden)
        {
            this.Status = "Hidden: the game UI is hidden.";
            return;
        }

        if (!this.duty.ShowsOverlay && !this.config.PreviewEverywhere)
        {
            this.Status = this.duty.IsFieldOpHost
                ? "Hidden: field op zone, no boss in view yet."
                : "Hidden: not in a high-end duty. Turn on \"Preview everywhere\" to test.";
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
        var enc = this.duty.ActiveEncounter;
        PlayerScores data;
        BadgeView view;
        if (!this.scores.HasCredentials)
        {
            data = new PlayerScores { State = LoadState.NoCredentials, Message = "Set your FFLogs API client in /pips." };
            view = new BadgeView(LoadState.NoCredentials, null, 0, "!");
        }
        else if (enc == null)
        {
            // Scores are per trial: with no identified trial there is nothing to show yet.
            var identifying = this.duty.IsIdentifying;
            data = new PlayerScores
            {
                State = identifying ? LoadState.Loading : LoadState.NotFound,
                Message = identifying ? "Identifying the fight…"
                    : this.duty.IsHighEndDuty ? "Fight not identified. Pick it in /pips → Current duty."
                    : "Pick a preview fight in /pips → Display.",
            };
            view = identifying ? new BadgeView(LoadState.Loading, null, 0, string.Empty) : new BadgeView(LoadState.NotFound, null, 0, "?");
        }
        else if (row.Character == null)
        {
            data = new PlayerScores { State = LoadState.NotFound, Message = "Could not read this member's home world." };
            view = new BadgeView(LoadState.NotFound, null, 0, "?");
        }
        else
        {
            data = this.scores.Get(row.Character, enc.Id, enc.Difficulty);
            view = this.ToView(data, row);
        }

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
            {
                var target = this.config.ClickOpens;
                var shift = ImGui.GetIO().KeyShift;
                if (shift)
                    target = target == ClickTarget.FFLogs ? ClickTarget.Tomestone : ClickTarget.FFLogs;
                Services.Log.Debug($"Badge click: {row.Name}, shift={shift}, open={target}, lodestone={data.LodestoneId?.ToString() ?? "none"}");
                this.links.Open(row.Character, data, target, enc);
            }
            else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                this.scores.Invalidate(row.Character);
            }
        }

        Badge.Draw(dl, pos, size.Y, this.config.ShowNumber, view, fade, time, hovered);

        if (this.config.ShowKillCount && view.State == LoadState.Ready && view.Kills > 0)
        {
            var fs = size.Y * 0.5f;
            var kp = new Vector2(pos.X + size.X + 3, pos.Y + (size.Y * 0.5f) - (fs * 0.5f));
            dl.AddText(ImGui.GetFont(), fs, kp, Badge.U32(ParseColors.Muted.WithAlpha(fade)), $"×{view.Kills}", 0f);
        }

        if (hovered)
            this.tooltip.Draw(row, data, enc, this.BadgeJobKey(row));
    }

    /// <summary>The job key the badge filters on, or null for all jobs.</summary>
    private string? BadgeJobKey(PartyRow row) =>
        this.config.ScoreBy == ScoreScope.CurrentJob ? Jobs.KeyFor(row.JobId) : null;

    private BadgeView ToView(PlayerScores data, PartyRow row)
    {
        switch (data.State)
        {
            case LoadState.Loading: return new BadgeView(LoadState.Loading, null, 0, string.Empty);
            case LoadState.Hidden: return new BadgeView(LoadState.Hidden, null, 0, "hid");
            case LoadState.NotFound: return new BadgeView(LoadState.NotFound, null, 0, "?");
            case LoadState.Error:
            case LoadState.NoCredentials: return new BadgeView(data.State, null, 0, "!");
        }

        // Only the active trial counts, filtered to the current job if the setting says so.
        var sum = data.Summarize(this.BadgeJobKey(row), this.config.MedianWindow);
        var value = this.config.Mode == ScoreMode.Best ? sum.Best : sum.Median;
        if (value == null)
            return new BadgeView(LoadState.NoLogs, null, sum.Kills, "—");
        return new BadgeView(LoadState.Ready, value, sum.Kills, Math.Floor(value.Value).ToString("0"));
    }

}
