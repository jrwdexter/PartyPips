using PartyPips.Data;

namespace PartyPips.Tests;

public class LinkAndNameTests
{
    [Fact]
    public void Tomestone_extreme_link_has_the_activity_filter()
    {
        var zone = Make.Classify(Make.Zone("Trials (Extreme)", "Dawntrail", new[] { 100 }, "Zelenia"))[0];
        var url = TomestoneLinks.Build(new CharacterRef("Some Name", "Gilgamesh", "gilgamesh", "NA"), 123, zone.Encounters[0]);
        Assert.Equal("https://tomestone.gg/character/123/some-name/activity?category=trials&encounter=zelenia&expansion=dawntrail&zone=trials-extreme", url);
    }

    [Fact]
    public void Adps_is_sent_to_FFLogs_as_dps()
    {
        Assert.Equal("dps", RankMetric.adps.ApiName());
        Assert.Equal("rdps", RankMetric.rdps.ApiName());
    }

    [Theory]
    [InlineData("Dawntrail", ExpansionKind.Dawntrail)]
    [InlineData("Shadowbringers", ExpansionKind.Shadowbringers)]
    [InlineData(null, ExpansionKind.Unknown)]
    public void Expansion_names_parse(string? name, ExpansionKind expected) => Assert.Equal(expected, Expansions.Parse(name));
}
