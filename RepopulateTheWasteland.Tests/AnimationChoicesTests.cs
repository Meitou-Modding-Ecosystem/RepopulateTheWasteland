using System.Numerics;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The player's list of couple animations: each turned on or off or swapped, kept as settings text, and what the couples then play.
/// </summary>
public sealed class AnimationChoicesTests
{
    static readonly CoupleAnimation Spoon = new("rtw.spooning", "Spooning", "big", "little") { Source = "Kenshi Animations" };
    static readonly CoupleAnimation Hug = new("my.hug", "Hug", "hug_a", "hug_b");

    static AnimationBook Book(AnimationChoices choices)
    {
        var book = new AnimationBook { Choices = () => choices };
        book.Register(Spoon);
        book.Register(Hug);
        book.Default = Spoon.Id;
        return book;
    }

    /// <summary>
    /// The text round-trips, sorted; toggling twice gives the first choices back; junk is ignored.
    /// </summary>
    [Fact]
    public void ChoicesRoundTrip()
    {
        var choices = AnimationChoices.None.Toggled("my.hug").Toggled("a.first").SwappedOver("rtw.spooning");
        Assert.Equal("off=a.first,my.hug;swap=rtw.spooning", choices.Format());

        var parsed = AnimationChoices.Parse(choices.Format());
        Assert.Equal(choices.Format(), parsed.Format());
        Assert.Equal("", parsed.Toggled("my.hug").Toggled("a.first").SwappedOver("rtw.spooning").Format());
        Assert.Equal("off=x", AnimationChoices.Parse("junk;off=x;what=y;=").Format());
        Assert.Equal("", AnimationChoices.Parse(null).Format());
    }

    /// <summary>
    /// An animation turned off is skipped by the cycle and not started with; with none off the cycle runs through every one.
    /// </summary>
    [Fact]
    public void OffAnimationsAreSkipped()
    {
        var all = Book(AnimationChoices.None);
        Assert.Equal((Spoon.Id, Hug.Id, (string?)null), (all.Next(null), all.Next(Spoon.Id), all.Next(Hug.Id)));
        Assert.Equal(Spoon.Id, all.StartWith);

        var spoonOff = Book(AnimationChoices.None.Toggled(Spoon.Id));
        Assert.False(spoonOff.IsOn(Spoon.Id));
        Assert.True(spoonOff.IsOn(Hug.Id));
        Assert.Equal(Hug.Id, spoonOff.Next(null));
        Assert.Null(spoonOff.StartWith);
    }

    /// <summary>
    /// A swapped pair gives the sire clip to the one who births, its placement's clips too.
    /// </summary>
    [Fact]
    public void SwappedPairsTradeClips()
    {
        var frame = new BedFrame("1-bed.mod", Vector3.Zero, -Vector3.UnitX, Vector3.UnitY);
        var a = new PlacedPartner(default, default, "r", Vector3.Zero, 0, null, null);
        var placement = new CouplePlacement(frame.Building, frame, a, a, _ => true);

        Assert.Equal(new CouplePlay("little", "big"), CoupleStaging.Resolve(Spoon, placement, swapped: true).Play);
        var sided = Spoon with { Place = _ => new CouplePlay("big_right", "little_left") };
        Assert.Equal(new CouplePlay("little_left", "big_right"), CoupleStaging.Resolve(sided, placement, swapped: true).Play);
        Assert.Equal(new CouplePlay("big", "little"), CoupleStaging.Resolve(Spoon, placement, swapped: false).Play);
    }

    /// <summary>
    /// The list shows every animation with its mod, its clips by part as swapped, a missing clip, and its on/off and swap buttons.
    /// </summary>
    [Fact]
    public void ListShowsEveryAnimation()
    {
        var choices = AnimationChoices.None.Toggled(Hug.Id).SwappedOver(Spoon.Id);
        var rows = BoardWindow.AnimationRows(Book(choices), choices, clip => clip != "hug_b", a => a.Source ?? "My Mod");

        Assert.Equal(2, rows.Count);
        Assert.Equal(["Spooning", "from Kenshi Animations", "Sire: little, birth: big", "On", "Swapped"], rows[0].Cells.Select(c => c.Text));
        Assert.Equal(["Hug (clip missing)", "from My Mod", "Sire: hug_a, birth: hug_b", "Off", "Swap parts"], rows[1].Cells.Select(c => c.Text));
        Assert.Equal(["aoff|my.hug", "aswap|my.hug"], rows[1].Cells.Skip(3).Select(c => c.Argument));
        Assert.Equal(868, rows[0].Cells.Sum(c => c.Width));
    }
}
