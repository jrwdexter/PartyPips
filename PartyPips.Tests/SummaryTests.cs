using PartyPips.Data;

namespace PartyPips.Tests;

public class SummaryTests
{
    private static PlayerScores Scores(params RankEntry[] ranks) => new() { State = LoadState.Ready, Ranks = ranks, TotalKills = ranks.Length };

    [Fact]
    public void Best_and_median_over_all_jobs()
    {
        var s = Scores(new RankEntry(50, "BlackMage"), new RankEntry(90, "Pictomancer"), new RankEntry(70, "BlackMage")).Summarize(null);
        Assert.Equal(90, s.Best);
        Assert.Equal(70, s.Median);
        Assert.Equal(3, s.Kills);
        Assert.Equal("Pictomancer", s.BestSpec);
    }

    [Fact]
    public void Job_filter_matches_spaced_and_joined_names()
    {
        var s = Scores(new RankEntry(50, "BlackMage"), new RankEntry(90, "Pictomancer"), new RankEntry(70, "BlackMage")).Summarize(Jobs.Key("Black Mage"));
        Assert.Equal(70, s.Best);
        Assert.Equal(60, s.Median);
        Assert.Equal(2, s.Kills);
    }

    [Fact]
    public void Median_window_keeps_the_newest_kills()
    {
        // Old kills are low, the two newest are high.
        var s = Scores(new RankEntry(10, "Sage", 1), new RankEntry(20, "Sage", 2), new RankEntry(80, "Sage", 3), new RankEntry(90, "Sage", 4)).Summarize(null, medianWindow: 2);
        Assert.Equal(85, s.Median);
        Assert.Equal(90, s.Best);
    }

    [Fact]
    public void No_kills_on_the_job_gives_no_scores()
    {
        var s = Scores(new RankEntry(50, "BlackMage")).Summarize(Jobs.Key("Sage"));
        Assert.False(s.HasKills);
        Assert.Null(s.Best);
    }
}
