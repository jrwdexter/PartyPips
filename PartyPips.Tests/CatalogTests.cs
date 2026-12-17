using PartyPips.Data;

namespace PartyPips.Tests;

public class CatalogTests
{
    private static readonly string[] Delubrum = { "Trinity Seeker", "Queen's Guard", "Trinity Avowed", "Stygimoloch Lord", "The Queen" };

    [Fact]
    public void Savage_difficulty_makes_a_savage_zone_and_is_sent_with_its_fights()
    {
        var z = Make.Classify(Make.Zone("AAC Heavyweight", "Dawntrail", new[] { 100, 101 }, "Vamp Fatale"))[0];
        Assert.Equal(DutyCategory.Savage, z.Category);
        Assert.Equal(101, z.Encounters[0].Difficulty);
    }

    [Theory]
    [InlineData("Futures Rewritten", DutyCategory.Ultimate)]
    [InlineData("Trials (Extreme)", DutyCategory.Extreme)]
    [InlineData("Unreal", DutyCategory.Unreal)]
    [InlineData("Another Merchant's Tale", DutyCategory.Criterion)]
    [InlineData("Dungeons", DutyCategory.Excluded)]
    public void Zone_names_give_the_category(string zone, DutyCategory expected)
    {
        var z = Make.Classify(Make.Zone(zone, "Dawntrail", new[] { 100 }, zone == "Futures Rewritten" ? "Futures Rewritten" : "Boss"))[0];
        Assert.Equal(expected, z.Category);
    }

    [Fact]
    public void Delubrum_with_savage_is_kept_and_renamed()
    {
        var z = Make.Classify(Make.Zone("Delubrum Reginae", "Shadowbringers", new[] { 100, 101 }, Delubrum))[0];
        Assert.Equal(DutyCategory.FieldOp, z.Category);
        Assert.Equal("Delubrum Reginae (Savage)", z.Name);
        Assert.All(z.Encounters, e => Assert.Equal(101, e.Difficulty));
    }

    [Fact]
    public void Delubrum_without_difficulty_data_is_kept()
    {
        var z = Make.Classify(Make.Zone("Delubrum Reginae", "Shadowbringers", null, Delubrum))[0];
        Assert.Equal(DutyCategory.FieldOp, z.Category);
    }

    [Fact]
    public void Normal_only_Delubrum_is_dropped()
    {
        var z = Make.Classify(Make.Zone("Delubrum Reginae", "Shadowbringers", new[] { 100 }, Delubrum))[0];
        Assert.Equal(DutyCategory.Excluded, z.Category);
    }

    [Fact]
    public void Delubrum_is_found_by_its_bosses_under_another_zone_name()
    {
        var z = Make.Classify(Make.Zone("The Queen's Gambit", "Shadowbringers", new[] { 100, 101 }, Delubrum))[0];
        Assert.Equal(DutyCategory.FieldOp, z.Category);
    }
}
