using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The tee-up debug rows: their field, which pairs fire on which trigger, and which arc beats a trigger readies.
/// </summary>
public sealed class BondTeeUpTests
{
    static readonly LastingId Ana = new(1), Bo = new(2), Cy = new(3);

    /// <summary>
    /// The trigger comes first or last, in any case, with its other words; "first aid" may be two words and a name may have spaces.
    /// </summary>
    [Theory]
    [InlineData("fight Ana", BondSource.Fight, "Ana")]
    [InlineData("Ana combat", BondSource.Fight, "Ana")]
    [InlineData("first aid Big Joe", BondSource.FirstAid, "Big Joe")]
    [InlineData("Big Joe First Aid", BondSource.FirstAid, "Big Joe")]
    [InlineData("aid Bo", BondSource.FirstAid, "Bo")]
    [InlineData("SLEEP Bo", BondSource.Rest, "Bo")]
    [InlineData("rest Bo", BondSource.Rest, "Bo")]
    [InlineData("town Bo", BondSource.Town, "Bo")]
    [InlineData("training Bo", BondSource.Training, "Bo")]
    [InlineData("bath Bo", BondSource.Bath, "Bo")]
    [InlineData("meal Bo", BondSource.Meal, "Bo")]
    [InlineData("any Bo", BondSource.None, "Bo")]
    public void ParsesTriggerAndName(string field, BondSource source, string name) =>
        Assert.Equal(((BondSource?)source, name), BondTeeUp.Parse(field));

    /// <summary>
    /// "close" or "remark", first or last, readies the close remark: no bond trigger.
    /// </summary>
    [Theory]
    [InlineData("close Ana", "Ana")]
    [InlineData("Big Joe remark", "Big Joe")]
    [InlineData("CLOSE Bo", "Bo")]
    public void ParsesTheCloseRemark(string field, string name) => Assert.Equal(((BondSource?)null, name), BondTeeUp.Parse(field));

    [Theory]
    [InlineData("")]
    [InlineData("fight")]
    [InlineData("Ana Bo")]
    [InlineData("first aid")]
    [InlineData("close")]
    public void RefusesBadFields(string field) => Assert.Null(BondTeeUp.Parse(field));

    /// <summary>
    /// An armed pair fires once, on its own trigger only, whichever of the two the trigger names first; other pairs never fire.
    /// </summary>
    [Fact]
    public void FiresOnceOnItsTrigger()
    {
        var teeUp = new BondTeeUp();
        teeUp.Arm(Ana, Bo, BondSource.Fight);

        Assert.Empty(teeUp.Fire([(Ana, Bo, BondSource.Rest), (Ana, Cy, BondSource.Fight)]));
        Assert.Equal([(Bo, Ana, BondSource.Fight)], teeUp.Fire([(Bo, Ana, BondSource.Fight), (Ana, Bo, BondSource.Fight)]));
        Assert.Empty(teeUp.Fire([(Ana, Bo, BondSource.Fight)]));
        Assert.Empty(teeUp.Armed);
    }

    /// <summary>
    /// A pair armed for any trigger fires on the first that happens; arming again replaces the trigger, and clearing forgets every pair.
    /// </summary>
    [Fact]
    public void AnyTriggerReplaceAndClear()
    {
        var teeUp = new BondTeeUp();
        teeUp.Arm(Ana, Bo, BondSource.None);
        Assert.Equal([(Ana, Bo, BondSource.Town)], teeUp.Fire([(Ana, Bo, BondSource.Town), (Ana, Bo, BondSource.Fight)]));

        teeUp.Arm(Ana, Bo, BondSource.Fight);
        teeUp.Arm(Bo, Ana, BondSource.Bath);
        Assert.Equal(BondSource.Bath, Assert.Single(teeUp.Armed).Value);

        teeUp.Arm(Ana, Cy, BondSource.Meal);
        teeUp.Clear();
        Assert.Empty(teeUp.Fire([(Ana, Bo, BondSource.Bath), (Ana, Cy, BondSource.Meal)]));
    }

    /// <summary>
    /// A fight, first aid, rest and a town ready the beats of those moments, and each of those beat triggers is one the shipped arcs use, so a
    /// renamed trigger can't leave a tee-up readying nothing.
    /// </summary>
    [Fact]
    public void ReadiesTheMatchingBeats()
    {
        Assert.Equal("Fight", BondTeeUp.BeatTrigger(BondSource.Fight));
        Assert.Equal("Downed", BondTeeUp.BeatTrigger(BondSource.FirstAid));
        Assert.Equal("Bed", BondTeeUp.BeatTrigger(BondSource.Rest));
        Assert.Equal("Town", BondTeeUp.BeatTrigger(BondSource.Town));
        Assert.Null(BondTeeUp.BeatTrigger(BondSource.Bath));

        var lines = BondLines.Embedded();
        var used = Enum.GetValues<Temper>()
            .SelectMany(a => Enum.GetValues<Temper>().SelectMany(b => lines.ArcsFor(a, b)))
            .SelectMany(arc => arc.Beats)
            .Select(beat => beat.Trigger)
            .ToHashSet();
        foreach (var source in Enum.GetValues<BondSource>())
        {
            if (BondTeeUp.BeatTrigger(source) is { } trigger) Assert.Contains(trigger, used);
        }
    }
}
