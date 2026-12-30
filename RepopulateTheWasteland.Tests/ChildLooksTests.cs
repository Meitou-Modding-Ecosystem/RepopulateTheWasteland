using Meitou.Data.Fcs;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A growing child's face and hair (<see cref="ChildLooks"/>): no painted head and no long hair while it grows, picked from what its race offers,
/// and what it inherited given back once it is grown, through a save.
/// </summary>
public sealed class ChildLooksTests
{
    /// <summary>
    /// A painted Greenlander head (Faces+, skull paint) and a plain one (the base game's HumanMale00).
    /// </summary>
    const string Painted = "65094-Faces+.mod", Plain = "5339-chareditor.mod";

    /// <summary>
    /// A short style (the base game's Bald) and one not on the list.
    /// </summary>
    const string Short = "2172-gamedata.base", Long = "9999-long.mod";

    /// <summary>
    /// The lists load from the mod and hold what they should: paint from the base game and the face mods, and the base game's shaves.
    /// </summary>
    [Fact]
    public void TheListsLoad()
    {
        Assert.Equal(368, ChildLooks.PaintedHeads.Count);
        Assert.Equal(63, ChildLooks.ShortHair.Count);
        Assert.Contains("42339-changes_otto.mod", ChildLooks.PaintedHeads);
        Assert.Contains("5391-hair_fix_otto.mod", ChildLooks.ShortHair);
        Assert.DoesNotContain(Plain, ChildLooks.PaintedHeads);
    }

    /// <summary>
    /// A plain head stays; a painted one becomes a plain one the race offers, never a painted one or one that doesn't fit, and stays painted only
    /// when the race offers nothing else.
    /// </summary>
    [Fact]
    public void APaintedHeadBecomesAPlainOne()
    {
        string[] offered = [Painted, "65087-Faces+.mod", Plain, "5341-chareditor.mod", "unfit"];
        bool Fits(string id) => id != "unfit";

        Assert.Equal(Plain, ChildLooks.Head(Plain, offered, Fits, 0.5f));
        for (float roll = 0; roll < 1; roll += 0.1f)
            Assert.Contains(ChildLooks.Head(Painted, offered, Fits, roll), new[] { Plain, "5341-chareditor.mod" });
        Assert.Equal(Painted, ChildLooks.Head(Painted, [Painted, "65087-Faces+.mod"], Fits, 0.5f));
    }

    /// <summary>
    /// Short hair and none stay; long hair becomes a short style the race offers, or none when it offers no short one.
    /// </summary>
    [Fact]
    public void LongHairBecomesShort()
    {
        string[] offered = [Long, Short, "5392-hair_fix_otto.mod"];

        Assert.Equal(Short, ChildLooks.Hair(Short, offered, _ => true, 0.9f));
        Assert.Equal("", ChildLooks.Hair("", offered, _ => true, 0.9f));
        for (float roll = 0; roll < 1; roll += 0.1f)
            Assert.Contains(ChildLooks.Hair(Long, offered, _ => true, roll), new[] { Short, "5392-hair_fix_otto.mod" });
        Assert.Equal("", ChildLooks.Hair(Long, [Long], _ => true, 0.5f));
    }

    /// <summary>
    /// The pick doesn't hang on the order the race lists its heads in.
    /// </summary>
    [Fact]
    public void ThePickIgnoresTheListOrder()
    {
        string[] offered = [Plain, "5341-chareditor.mod", "5347-chareditor.mod"];

        for (float roll = 0; roll < 1; roll += 0.05f)
            Assert.Equal(ChildLooks.Head(Painted, offered, _ => true, roll), ChildLooks.Head(Painted, offered.Reverse(), _ => true, roll));
    }

    /// <summary>
    /// A child keeps what it inherited the first time it is made childlike, not what a later step finds, and gets it back once grown.
    /// </summary>
    [Fact]
    public void AGrownChildGetsItsInheritedLookBack()
    {
        var line = new Lineage(new(5), new(1), new(2), 0);
        var look = Look(Painted, Long);

        Assert.True(ChildLooks.Childlike(look, line, Offered, (_, _) => true, _ => 0));
        Assert.Equal((Plain, Short), (look.Strings[ChildLooks.HeadKey], look.Strings[ChildLooks.HairKey]));
        Assert.False(ChildLooks.Childlike(look, line, Offered, (_, _) => true, _ => 0));
        Assert.Equal((Painted, Long), (line.GrownHead, line.GrownHair));

        ChildLooks.Grown(look, line, (_, _) => true);
        Assert.Equal((Painted, Long), (look.Strings[ChildLooks.HeadKey], look.Strings[ChildLooks.HairKey]));
        Assert.Null(line.GrownHead);
        Assert.Null(line.GrownHair);
    }

    /// <summary>
    /// A grown child keeps its child's head and hair where what it inherited no longer fits it (a mod taken out).
    /// </summary>
    [Fact]
    public void AnInheritedLookThatNoLongerFitsStaysOff()
    {
        var line = new Lineage(new(5), new(1), new(2), 0);
        var look = Look(Painted, Long);
        ChildLooks.Childlike(look, line, Offered, (_, _) => true, _ => 0);

        ChildLooks.Grown(look, line, (_, id) => id is not (Painted or Long));

        Assert.Equal((Plain, Short), (look.Strings[ChildLooks.HeadKey], look.Strings[ChildLooks.HairKey]));
    }

    /// <summary>
    /// The save keeps the head and hair a growing child gets back, none included, and a line that keeps none comes back with none.
    /// </summary>
    [Fact]
    public void TheSaveKeepsTheInheritedLook()
    {
        var book = new FamilyBook();
        var (kept, bald, none) = (new LastingId(5), new LastingId(6), new LastingId(7));
        book.Lineages[kept] = new Lineage(kept, new(1), new(2), 0) { GrownHead = Painted, GrownHair = Long };
        book.Lineages[bald] = new Lineage(bald, new(1), new(2), 0) { GrownHead = Plain, GrownHair = "" };
        book.Lineages[none] = new Lineage(none, new(1), new(2), 0);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);

        Assert.Equal((Painted, Long), (read.Lineages[kept].GrownHead, read.Lineages[kept].GrownHair));
        Assert.Equal((Plain, ""), (read.Lineages[bald].GrownHead, read.Lineages[bald].GrownHair));
        Assert.Null(read.Lineages[none].GrownHead);
        Assert.Null(read.Lineages[none].GrownHair);
    }

    /// <summary>
    /// What the test race offers: two heads, one painted, and a long and a short style.
    /// </summary>
    static IEnumerable<string> Offered(string key) => key == ChildLooks.HeadKey ? [Painted, Plain] : [Long, Short];

    /// <summary>
    /// A look with <paramref name="head"/> and <paramref name="hair"/>.
    /// </summary>
    static FcsRecord Look(string head, string hair)
    {
        var look = new FcsRecord();
        look.Strings[ChildLooks.HeadKey] = head;
        look.Strings[ChildLooks.HairKey] = hair;
        return look;
    }
}
