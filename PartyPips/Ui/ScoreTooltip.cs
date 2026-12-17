using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Ui;

/// <summary>The detail tooltip for one badge.</summary>
internal sealed class ScoreTooltip(Configuration config, DutyDetector duty, DutyArt art)
{
    private readonly Configuration config = config;
    private readonly DutyDetector duty = duty;
    private readonly DutyArt art = art;

    private static string ClickHint(ClickTarget main)
    {
        var other = main == ClickTarget.FFLogs ? ClickTarget.Tomestone : ClickTarget.FFLogs;
        return $"Click: open {main}  ·  Shift-click: {other}  ·  Right-click: refresh";
    }

    /// <summary>
    /// Tooltip layout: duty, then active job performance, then all-job performance, then footer notes.
    /// </summary>
    public void Draw(PartyRow row, PlayerScores data, EncounterInfo? enc, string? badgeJobKey)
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

            var badgeOnJob = badgeJobKey != null;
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
