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

    [Fact]
    public void FixedRolesIgnoreSavedSwapsAndDisableBothButtons()
    {
        var choices = AnimationChoices.None.SwappedOver(Spoon.Id);
        var book = Book(choices);
        var locked = Spoon with { AllowSwap = false };
        book.Register(locked);
        var couple = new Couple(new(1), new(2));
        Assert.False(book.IsSwapped(couple, locked.Id));
        couple.Swapped.Add(locked.Id);
        book.Choices = () => AnimationChoices.None;
        Assert.False(book.IsSwapped(couple, locked.Id));

        var person = new PersonView(null, false, null, null, null, null, null, [], [], default, null, Name: "Ana",
            AnimationsSwapped: new HashSet<string> { locked.Id });
        var global = BoardWindow.AnimationRows(book, choices, _ => true, _ => "Pack");
        var local = BoardWindow.CoupleAnimationRows(book, AnimationChoices.None, _ => true, _ => "Pack", default, person, "Bo");
        foreach (var row in new[] { global[0], local[1] })
        {
            Assert.Equal(Spoon.Name, row.Cells[0].Text);
            Assert.True(row.Cells[2].Enabled);
            Assert.False(row.Cells[3].Enabled);
            Assert.Null(row.Cells[3].Argument);
        }
        Assert.True(global[1].Cells[3].Enabled);
        Assert.True(local[2].Cells[3].Enabled);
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
        Assert.Equal(["Spooning, swapped", "from Kenshi Animations", "On", "Swapped"], rows[0].Cells.Select(c => c.Text));
        Assert.Equal(["Hug (clip missing)", "from My Mod", "Off", "Swap parts"], rows[1].Cells.Select(c => c.Text));
        Assert.Equal(["aoff|my.hug", "aswap|my.hug"], rows[1].Cells.Skip(2).Select(c => c.Argument));
        Assert.Contains("The one who sires plays little", rows[0].Cells[0].Tooltip);
        Assert.Contains("hug_b (missing from the game)", rows[1].Cells[1].Tooltip);
        Assert.All(rows, r => Assert.Equal(BoardWindow.ListWidth, r.Cells.Sum(c => c.Width)));
        Assert.All(rows.SelectMany(r => r.Cells), c => Assert.Equal(c.Text, BoardWindow.Fitted(c).Text));
    }

    /// <summary>
    /// A couple lies together with one of the animations on in the settings and for them, by the night's roll; none left: they sleep.
    /// </summary>
    [Fact]
    public void CouplePicksFromItsOwnAnimations()
    {
        var couple = new Couple(new(1), new(2));
        var all = Book(AnimationChoices.None);
        Assert.Equal([Spoon, Hug], all.ForCouple(couple));
        Assert.Equal((Spoon, Hug), (all.Tonight(couple, 4), all.Tonight(couple, 7)));

        couple.Off.Add(Spoon.Id);
        Assert.Equal([Hug], all.ForCouple(couple));
        Assert.Same(Hug, all.Tonight(couple, 4));

        var hugOff = Book(AnimationChoices.None.Toggled(Hug.Id));
        Assert.Null(hugOff.Tonight(couple, 4));
        couple.Off.Clear();
        Assert.Equal([Spoon], hugOff.ForCouple(couple));
    }

    /// <summary>
    /// A couple's swap and the settings' swap each trade the parts; both together trade them back.
    /// </summary>
    [Fact]
    public void CoupleSwapStacksWithTheSettings()
    {
        var couple = new Couple(new(1), new(2));
        couple.Swapped.Add(Spoon.Id);
        Assert.True(Book(AnimationChoices.None).IsSwapped(couple, Spoon.Id));
        Assert.False(Book(AnimationChoices.None.SwappedOver(Spoon.Id)).IsSwapped(couple, Spoon.Id));
        Assert.True(Book(AnimationChoices.None.SwappedOver(Hug.Id)).IsSwapped(new Couple(new(1), new(2)), Hug.Id));
    }

    /// <summary>
    /// One couple's list: a header with Back, each animation with this couple's on/off and swap, one off in the settings shown so and locked.
    /// </summary>
    [Fact]
    public void CoupleListShowsTheirChoices()
    {
        var choices = AnimationChoices.None.Toggled(Hug.Id);
        var who = new Meitou.Simulation.CharacterId(3, 1);
        var person = new PersonView(null, false, null, null, null, null, null, [], [], default, null, Name: "Ana",
            AnimationsOff: new HashSet<string>(), AnimationsSwapped: new HashSet<string> { Spoon.Id });
        var rows = BoardWindow.CoupleAnimationRows(Book(choices), choices, _ => true, a => a.Source ?? "My Mod", who, person, "Bo");

        Assert.Equal(3, rows.Count);
        Assert.Equal("back", rows[0].Cells[1].Argument);
        Assert.Equal(["Spooning, swapped", "from Kenshi Animations", "On", "Swapped"], rows[1].Cells.Select(c => c.Text));
        Assert.Equal(["canim|3.1|rtw.spooning|0", "canim|3.1|rtw.spooning|1"], rows[1].Cells.Skip(2).Select(c => c.Argument));
        Assert.Equal(("Off in settings", false), (rows[2].Cells[2].Text, rows[2].Cells[2].Enabled));
        Assert.All(rows.Skip(1), r => Assert.Equal(BoardWindow.ListWidth, r.Cells.Sum(c => c.Width)));
    }

    /// <summary>
    /// A text too long for its cell is cut with "..." and shown whole first in its tooltip; one that fits is left alone.
    /// </summary>
    [Fact]
    public void LongTextIsCutWithItsWholeInTheTooltip()
    {
        var cut = BoardWindow.Fitted(new BoardWindow.Cell("Spooning (RTW Extensions) with a very long name", 180, Tooltip: "more"));
        Assert.EndsWith("...", cut.Text);
        Assert.True(cut.Text.Length <= (180 - 16) / 8);
        Assert.Equal("Spooning (RTW Extensions) with a very long name\nmore", cut.Tooltip);
        Assert.Equal(("On", "tip"), BoardWindow.Fitted(new BoardWindow.Cell("On", 150, Tooltip: "tip")));
    }

    /// <summary>
    /// A code mod's assembly names its mod, spaced at word starts.
    /// </summary>
    [Fact]
    public void ModSourceReadsTheAssembly()
    {
        Assert.Equal("RTW Extensions", ModSource.Spaced("RTWExtensions"));
        Assert.Equal("Kenshi Races Inkol", ModSource.Spaced("KenshiRacesInkol"));
        Assert.Equal("Repopulate The Wasteland", ModSource.Of(typeof(CoupleAnimation).Assembly));
        Assert.Null(ModSource.Of(null));
        Assert.Null(ModSource.Of(typeof(object).Assembly));
    }

    [Fact]
    public void Nightly_selection_respects_the_surface_and_both_switches()
    {
        var couple = new Couple(new(1), new(2));
        var all = Book(AnimationChoices.None);
        var couch = new CoupleAnimation("pack.couch", "Couch", "s", "b") { Surface = "couch" };
        all.Register(couch);
        for (ulong i = 0; i < 9; i++)
        {
            Assert.Same(i % 2 == 0 ? Spoon : Hug, all.Tonight(couple, i, "mattress"));
            Assert.Same(couch, all.Tonight(couple, i, "couch"));
            Assert.Null(all.Tonight(couple, i, "hammock"));
        }

        couple.Off.Add(couch.Id);
        Assert.Null(all.Tonight(couple, 0, "couch"));
        couple.Off.Clear();
        all.Choices = () => AnimationChoices.None.Toggled(couch.Id);
        Assert.Null(all.Tonight(couple, 0, "couch"));
        var portable = Hug with { Surface = null };
        all.Register(portable);
        Assert.Same(portable, all.Tonight(couple, 0, "couch"));
        Assert.Same(portable, all.Tonight(couple, 0, "hammock"));
    }
    /// <summary>
    /// The player's furniture picks round-trip as text beside the other choices, set back to the surface's rule with null, and junk is ignored.
    /// </summary>
    [Fact]
    public void FurniturePicksRoundTrip()
    {
        var choices = AnimationChoices.None.Toggled("my.hug")
            .WithFurniture("rtw.spooning", "9-couch.mod", true)
            .WithFurniture("my.hug", "1-bed.mod", false);
        Assert.Equal("off=my.hug;fon=rtw.spooning>9-couch.mod;foff=my.hug>1-bed.mod", choices.Format());

        var parsed = AnimationChoices.Parse(choices.Format());
        Assert.Equal(choices.Format(), parsed.Format());
        Assert.True(parsed.Furniture("rtw.spooning", "9-couch.mod"));
        Assert.False(parsed.Furniture("my.hug", "1-bed.mod"));
        Assert.Null(parsed.Furniture("my.hug", "9-couch.mod"));
        Assert.Null(parsed.Furniture("my.hug", null));
        Assert.Equal("off=my.hug", parsed.WithFurniture("rtw.spooning", "9-couch.mod", null).WithFurniture("my.hug", "1-bed.mod", null).Format());
        Assert.Equal("", AnimationChoices.Parse("fon=nopair,>x,y>;foff=").Format());
    }

    /// <summary>
    /// A furniture pick decides the nightly roll on that building alone: an animation turned on for a couch it is not made for plays there and
    /// counts as forced, one kept off a bed it is made for never plays there, and other furniture keeps the surface's rule.
    /// </summary>
    [Fact]
    public void FurniturePicksDecideTheNightlyRoll()
    {
        var couple = new Couple(new(1), new(2));
        var choices = AnimationChoices.None
            .WithFurniture(Spoon.Id, "9-couch.mod", true)
            .WithFurniture(Hug.Id, "1-bed.mod", false);
        var book = Book(choices);

        Assert.Same(Spoon, book.Tonight(couple, 1, "couch", "9-couch.mod"));
        Assert.Null(book.Tonight(couple, 1, "couch", "8-other-couch.mod"));
        Assert.True(book.Forced(Spoon, "9-couch.mod", "couch"));
        Assert.False(book.Forced(Spoon, "1-bed.mod", "mattress"));

        for (ulong roll = 0; roll < 4; roll++) Assert.Same(Spoon, book.Tonight(couple, roll, "mattress", "1-bed.mod"));
        Assert.Same(Hug, book.Tonight(couple, 1, "mattress", "2-bed.mod"));
        Assert.Same(Hug, book.Tonight(couple, 1, null, "2-bed.mod"));
        Assert.Same(Spoon, book.Tonight(couple, 1, null, "1-bed.mod"));
    }

    /// <summary>
    /// The furniture panel lists each piece with what the animation does there: works where it is made for, not where it is not, and the
    /// player's pick marked as theirs; a piece the game did not load can't be picked.
    /// </summary>
    [Fact]
    public void FurniturePanelShowsEachPiece()
    {
        BoardWindow.Furniture bed = new("1-bed.mod", "Double Bed", "mattress", true), couch = new("9-couch.mod", "Couch", "rtw.extensions.couch", true),
            gone = new("7-gone.mod", "7-gone.mod", "mattress", false);
        var choices = AnimationChoices.None.WithFurniture(Spoon.Id, couch.Building, true);

        var rows = BoardWindow.FurnitureRows(Spoon, [bed, couch, gone], choices, clipsLoaded: true);
        Assert.Equal("Furniture for Spooning", rows[0].Cells[0].Text);
        Assert.Equal("Made for: mattress", rows[1].Cells[0].Text);
        Assert.Equal(("Works", "On (your pick)"), (rows[2].Cells[1].Text, rows[3].Cells[1].Text));
        Assert.Equal("fpick|rtw.spooning|9-couch.mod", rows[3].Cells[1].Argument);
        Assert.Equal("7-gone.mod (not loaded)", rows[4].Cells[0].Text);
        Assert.False(rows[4].Cells[1].Enabled);

        var couchOnly = Hug with { Surface = "rtw.extensions.couch" };
        var picks = AnimationChoices.None.WithFurniture(couchOnly.Id, couch.Building, false);
        var hug = BoardWindow.FurnitureRows(couchOnly, [bed, couch], picks, clipsLoaded: false);
        Assert.Equal("Made for: couch", hug[1].Cells[0].Text);
        Assert.Equal("Its clips are missing, so it plays nowhere.", hug[2].Cells[0].Text);
        Assert.Equal(("Not made for it", "Off (your pick)"), (hug[3].Cells[1].Text, hug[4].Cells[1].Text));
        Assert.Equal("Made for: any furniture", BoardWindow.FurnitureRows(Hug with { Surface = null }, [], picks, true)[1].Cells[0].Text);
    }
}
