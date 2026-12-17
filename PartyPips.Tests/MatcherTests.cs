using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Tests;

public class MatcherTests
{
    private const ExpansionKind Dt = ExpansionKind.Dawntrail;

    [Fact]
    public void Words_splits_possessives()
    {
        Assert.Equal(" zelenia s garden ", DutyArt.Words("Zelenia's garden"));
        Assert.Equal(" vamp fatale s stage ", DutyArt.Words("Vamp Fatale’s stage!"));
    }

    [Fact]
    public void Ultimate_matches_by_duty_name()
    {
        var zones = Make.Classify(Make.Zone("Futures Rewritten", "Dawntrail", new[] { 100 }, "Futures Rewritten"));
        var duties = new[] { Make.Duty(1, "Futures Rewritten (Ultimate)", DutyCategory.Ultimate, Dt) };
        var m = DutyArt.Match(zones, duties);
        Assert.Equal("Futures Rewritten (Ultimate)", m[zones[0].Encounters[0].Id].Duty.Name);
    }

    [Fact]
    public void Boss_in_duty_text_then_release_order_fills_the_gap()
    {
        var zones = Make.Classify(Make.Zone("AAC Light-heavyweight", "Dawntrail", new[] { 100, 101 },
            "Black Cat", "Honey B. Lovely", "Brute Bomber", "Wicked Thunder"));
        var duties = new[]
        {
            Make.Duty(10, "AAC Light-heavyweight M1 (Savage)", DutyCategory.Savage, Dt, "Face the Black Cat in the ring."),
            Make.Duty(11, "AAC Light-heavyweight M2 (Savage)", DutyCategory.Savage, Dt, "Honey B. Lovely takes the stage."),
            Make.Duty(12, "AAC Light-heavyweight M3 (Savage)", DutyCategory.Savage, Dt, "A loud challenger appears."),
            Make.Duty(13, "AAC Light-heavyweight M4 (Savage)", DutyCategory.Savage, Dt, "Wicked Thunder waits."),
        };

        var m = DutyArt.Match(zones, duties);
        var e = zones[0].Encounters;
        Assert.Equal(("AAC Light-heavyweight M1 (Savage)", "boss in duty text"), (m[e[0].Id].Duty.Name, m[e[0].Id].How));
        Assert.Equal(("AAC Light-heavyweight M3 (Savage)", "release order"), (m[e[2].Id].Duty.Name, m[e[2].Id].How));
        Assert.Equal("AAC Light-heavyweight M4 (Savage)", m[e[3].Id].Duty.Name);
    }

    [Fact]
    public void Second_part_of_a_fight_shares_the_banner()
    {
        var zones = Make.Classify(Make.Zone("AAC Heavyweight", "Dawntrail", new[] { 100, 101 }, "Lindwurm", "Lindwurm II"));
        var duties = new[] { Make.Duty(20, "AAC Heavyweight M4 (Savage)", DutyCategory.Savage, Dt, "Lindwurm rises.") };
        var m = DutyArt.Match(zones, duties);
        Assert.Equal(m[zones[0].Encounters[0].Id].Duty, m[zones[0].Encounters[1].Id].Duty);
    }

    [Fact]
    public void Old_unreal_uses_its_original_extreme()
    {
        var zones = Make.Classify(Make.Zone("Unreal", "Dawntrail", new[] { 100 }, "Tsukuyomi", "King Thordan"));
        var duties = new[]
        {
            Make.Duty(30, "The Minstrel's Ballad: Tsukuyomi's Pain", DutyCategory.Extreme, ExpansionKind.Stormblood),
            Make.Duty(31, "The Minstrel's Ballad: Thordan's Reign", DutyCategory.Extreme, ExpansionKind.Heavensward),
        };
        var m = DutyArt.Match(zones, duties);
        Assert.Equal("The Minstrel's Ballad: Tsukuyomi's Pain", m[zones[0].Encounters[0].Id].Duty.Name);
        Assert.Equal("The Minstrel's Ballad: Thordan's Reign", m[zones[0].Encounters[1].Id].Duty.Name);
    }

    [Fact]
    public void Field_op_without_own_duty_uses_its_host_zone()
    {
        var zones = Make.Classify(Make.Zone("The Baldesion Arsenal", "Stormblood", null, "Art", "Owain"));
        var duties = new[] { Make.Duty(40, "the Forbidden Land, Eureka Hydatos", DutyCategory.FieldOp, ExpansionKind.Stormblood) };
        var m = DutyArt.Match(zones, duties);
        Assert.Equal(("the Forbidden Land, Eureka Hydatos", "field op zone"), (m[zones[0].Encounters[0].Id].Duty.Name, m[zones[0].Encounters[0].Id].How));
    }
}
