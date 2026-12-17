using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace PartyPips;

public enum ScoreMode
{
    Best,
    Median,
}

/// <summary>FFLogs ranking metrics. The order keeps saved settings valid.</summary>
public enum RankMetric
{
    rdps,
    adps, // Sent to FFLogs as "dps". Same position as before, so saved settings stay valid.
    ndps,
    cdps,
}

public static class RankMetrics
{
    /// <summary>The metric value the FFLogs API expects. aDPS is "dps" there.</summary>
    public static string ApiName(this RankMetric m) => m == RankMetric.adps ? "dps" : m.ToString();
}

public enum ScoreScope
{
    /// <summary>Parses on every job. The tooltip shows the current job.</summary>
    AllJobs,

    /// <summary>Parses on the job the player is on now. The tooltip shows all jobs.</summary>
    CurrentJob,
}

public enum ClickTarget
{
    FFLogs,
    Tomestone,
}

public enum BadgeSide
{
    Right,
    Left,
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // FFLogs API client (https://www.fflogs.com/api/clients/). Stored in plain text in the plugin config folder.
    public string FFLogsClientId { get; set; } = string.Empty;
    public string FFLogsClientSecret { get; set; } = string.Empty;

    /// <summary>Master switch for the pips: /pipson, /pipsoff, /pipstoggle.</summary>
    public bool Enabled { get; set; } = true;

    public ScoreMode Mode { get; set; } = ScoreMode.Best;
    public RankMetric Metric { get; set; } = RankMetric.rdps;
    public ScoreScope ScoreBy { get; set; } = ScoreScope.AllJobs;

    /// <summary>The median uses only the most recent N kills. 0 means all time.</summary>
    public int MedianWindow { get; set; } = 0;

    /// <summary>Show the game's duty banner at the top of the badge tooltip.</summary>
    public bool ShowBannerInTooltip { get; set; } = false;

    /// <summary>What a left-click on a badge opens. Shift + left-click opens the other site.</summary>
    public ClickTarget ClickOpens { get; set; } = ClickTarget.FFLogs;

    public bool ShowNumber { get; set; } = true;
    public bool ShowKillCount { get; set; } = false;
    public bool ShowSelf { get; set; } = true;
    public float BadgeScale { get; set; } = 1.0f;
    public BadgeSide Side { get; set; } = BadgeSide.Right;
    public float OffsetX { get; set; } = 4f;
    public float OffsetY { get; set; } = 0f;

    /// <summary>Show the overlay everywhere, not only in high-end duties. For testing the layout.</summary>
    public bool PreviewEverywhere { get; set; } = false;

    public int CacheMinutes { get; set; } = 30;

    /// <summary>Manual duty mapping: TerritoryType row id to FFLogs encounter id.</summary>
    public Dictionary<uint, int> EncounterOverrides { get; set; } = new();

    /// <summary>Fights found by the boss scan, saved so the next visit knows the fight at once.</summary>
    public Dictionary<uint, int> LearnedEncounters { get; set; } = new();

    /// <summary>FFLogs encounter to show in preview mode, outside a duty. 0 means none.</summary>
    public int PreviewEncounterId { get; set; }

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
