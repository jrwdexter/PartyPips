using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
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
    private readonly DutyArt art;
    private readonly List<PartyRow> rows = new();
    private readonly Dictionary<string, double> readySince = new();

    public PartyOverlay(Configuration config, ScoreService scores, DutyDetector duty, DutyArt art)
    {
        this.art = art;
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
                this.OpenProfile(row.Character, data, target, enc);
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
            this.DrawTooltip(row, data, enc);
    }

    /// <summary>
    /// Opens the profile for a click. A Tomestone link needs the Lodestone ID: from FFLogs if it gave one,
    /// else from the Lodestone character search. If neither finds it, the Lodestone search page opens.
    /// </summary>
    private void OpenProfile(CharacterRef c, PlayerScores data, ClickTarget target, EncounterInfo? enc)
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

        Task.Run(async () =>
        {
            long? id = null;
            try
            {
                id = await this.scores.Lodestone.FindAsync(c, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Services.Log.Warning($"Lodestone search failed for {c.Name}@{c.WorldName}: {ex.Message}");
            }

            if (id is { } found)
            {
                Util.OpenLink(TomestoneLinks.Build(c, found, enc));
                return;
            }

            Util.OpenLink(LodestoneLookup.SearchUrl(c));
            await Services.Framework.RunOnFrameworkThread(() =>
                Services.Chat.Print($"Could not find {c.Name}@{c.WorldName} on the Lodestone, so Tomestone cannot open. Opened the Lodestone search.", "Party Pips"));
        });
    }

    private static string ClickHint(ClickTarget main)
    {
        var other = main == ClickTarget.FFLogs ? ClickTarget.Tomestone : ClickTarget.FFLogs;
        return $"Click: open {main}  ·  Shift-click: {other}  ·  Right-click: refresh";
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

    /// <summary>
    /// Tooltip layout: duty, then active job performance, then all-job performance, then footer notes.
    /// </summary>
    private void DrawTooltip(PartyRow row, PlayerScores data, EncounterInfo? enc)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 8f * ImGuiHelpers.GlobalScale);
        ImGui.BeginTooltip();
        try
        {
            // 1. Duty: the banner (if turned on), then the type icon and the duty name.
            var metric = GlyphUi.MetricName(this.config.Metric);
            var inDuty = this.duty.ShowsOverlay;
            if (this.config.ShowBannerInTooltip)
            {
                var image = inDuty ? this.duty.DutyImage : enc != null ? this.art.ImageFor(enc) : 0;
                if (GlyphUi.Banner(image, 260f * ImGuiHelpers.GlobalScale))
                    ImGui.Spacing();
            }

            if (enc != null)
            {
                GlyphUi.InlineType(enc.Category, Expansions.Parse(enc.Expansion));
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
            }

            ImGui.Text(inDuty && this.duty.DutyName.Length > 0
                ? this.duty.DutyName
                : enc != null ? $"Preview: {enc.Name}" : "Preview");
            if (enc != null)
                ImGui.TextDisabled($"{enc.Name}  ·  {DutyCatalog.DisplayName(enc.Category)}  ·  {enc.Expansion}  ·  {metric}");
            ImGui.TextDisabled(row.Character != null ? $"{row.Name} @ {row.Character.WorldName}" : row.Name);

            Divider();

            var badgeOnJob = this.BadgeJobKey(row) != null;
            if (data.State is LoadState.Ready or LoadState.NoLogs)
            {
                // 2. Active job performance
                this.DrawJobIcon(row.JobId);
                var jobKey = Jobs.KeyFor(row.JobId);
                ImGui.Text(jobKey != null ? Jobs.DisplayName(row.JobId) : "Current job unknown");
                if (badgeOnJob)
                    BadgeMarker();
                if (jobKey != null)
                    DrawSummary(data.Summarize(jobKey, this.config.MedianWindow), $"No ranked kills as {Jobs.DisplayName(row.JobId)}.", false);

                Divider();

                // 3. All job performance
                ImGui.Text("All jobs");
                if (!badgeOnJob)
                    BadgeMarker();
                DrawSummary(data.Summarize(null, this.config.MedianWindow), "No kills logged for this trial.", true);
            }
            else
            {
                var message = data.State switch
                {
                    LoadState.Loading => data.Message ?? "Loading from FFLogs…",
                    LoadState.Hidden => "This character's logs are hidden on FFLogs.",
                    LoadState.NotFound => data.Message ?? "Not found on FFLogs.",
                    _ => data.Message ?? "Error.",
                };
                if (data.State is LoadState.Error or LoadState.NoCredentials)
                    ImGui.TextColored(ParseColors.Error, message);
                else
                    ImGui.Text(message);
            }

            Divider();

            // 4. Footer notes
            var mode = this.config.Mode == ScoreMode.Best ? "best" : "median";
            ImGui.TextDisabled($"Badge: {mode} parse, {(badgeOnJob ? "current job" : "all jobs")}");
            if (row.Character != null)
            {
                ImGui.TextDisabled(ClickHint(this.config.ClickOpens));
            }
        }
        finally
        {
            ImGui.EndTooltip();
            ImGui.PopStyleVar(2);
        }
    }

    private void DrawJobIcon(uint jobId)
    {
        if (jobId == 0)
            return;
        var size = new Vector2(ImGui.GetFontSize() * 1.25f);
        if (Services.TextureProvider.GetFromGameIcon(new GameIconLookup(62100 + jobId)).TryGetWrap(out var tex, out _) && tex != null)
        {
            ImGui.Image(tex.Handle, size);
            ImGui.SameLine();
        }
    }

    /// <summary>A divider with a little space above and below it.</summary>
    private static void Divider()
    {
        var pad = new Vector2(0, 3f * ImGuiHelpers.GlobalScale);
        ImGui.Dummy(pad);
        ImGui.Separator();
        ImGui.Dummy(pad);
    }

    private static void BadgeMarker()
    {
        ImGui.SameLine();
        ImGui.TextColored(ParseColors.Muted, "(badge)");
    }

    private void DrawSummary(ScoreSummary sum, string emptyText, bool showBestJob)
    {
        if (!sum.HasKills)
        {
            ImGui.TextDisabled(emptyText);
            return;
        }

        ScoreLine("Best", sum.Best);
        ScoreLine(this.config.MedianWindow > 0 ? $"Median (last {this.config.MedianWindow})" : "Median", sum.Median);
        var kills = $"Kills: {sum.Kills}";
        if (showBestJob && sum.BestSpec is { Length: > 0 } spec)
            kills += $"   ·   Best job: {Jobs.SpecDisplay(spec)}";
        ImGui.Text(kills);
    }

    private static void ScoreLine(string label, double? value)
    {
        ImGui.Text($"{label}:");
        ImGui.SameLine();
        if (value is { } v)
            ImGui.TextColored(ParseColors.For(v), $"{v:0.0}");
        else
            ImGui.TextDisabled("—");
    }
}
