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
        Assert.All(rows, r => Assert.Equal(868, r.Cells.Sum(c => c.Width)));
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
        Assert.All(rows.Skip(1), r => Assert.Equal(868, r.Cells.Sum(c => c.Width)));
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
}
