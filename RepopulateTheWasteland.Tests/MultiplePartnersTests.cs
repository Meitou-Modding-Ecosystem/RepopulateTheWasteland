using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Several partners at once: siring and carrying with more than one partner, the close remark's rules and its save, and what other mods add.
/// </summary>
public sealed class MultiplePartnersTests
{
    static readonly LastingId Ana = new(1), Bo = new(2), Cy = new(3), Di = new(4), Ed = new(5);

    static RaceBook Races()
    {
        var races = new RaceBook();
        races.Register(new RaceOffspring("human", OffspringRole.Sire, OffspringRole.Birth));
        return races;
    }

    static Couple Trying(FamilyBook book, LastingId a, LastingId b)
    {
        Assert.True(book.Pair(a, b));
        var couple = book.CoupleOf(a, b)!;
        couple.Trying = true;
        return couple;
    }

    #region Siring and carrying

    /// <summary>
    /// One who sires may have a child on the way with each partner at once; one who births carries one pregnancy at a time, whoever the other
    /// partner is.
    /// </summary>
    [Fact]
    public void ASireHasSeveralPregnanciesACarrierOne()
    {
        var book = new FamilyBook();
        var races = Races();
        Partner bo = new(Bo, "human", false), ana = new(Ana, "human", true), cy = new(Cy, "human", true), ed = new(Ed, "human", false);
        var withAna = Trying(book, Bo, Ana);
        var withCy = Trying(book, Bo, Cy);
        var cyWithEd = Trying(book, Cy, Ed);

        var first = Conception.Check(book, races, withAna, bo, ana, 0, 0.5, true);
        Assert.Equal(Refusal.None, first.Refusal);
        Assert.True(book.Conceive(new Expecting(first.Carrier.Id, first.Other.Id, 0)));

        var second = Conception.Check(book, races, withCy, bo, cy, 1, 0.5, true);
        Assert.Equal((Refusal.None, Cy), (second.Refusal, second.Carrier.Id));
        Assert.True(book.Conceive(new Expecting(Cy, Bo, 1)));
        Assert.Equal(2, book.Pregnancies.Values.Count(p => p.Other == Bo));

        Assert.Equal(Refusal.Pregnant, Conception.Check(book, races, cyWithEd, ed, cy, 2, 0.5, true).Refusal);
        Assert.False(book.Conceive(new Expecting(Cy, Ed, 2)));
    }

    /// <summary>
    /// Registering one as a child ends every couple they are in, and leaves their partners' other couples.
    /// </summary>
    [Fact]
    public void UnpairAllEndsOnlyThatOnesCouples()
    {
        var book = new FamilyBook();
        Assert.True(book.Pair(Ana, Bo));
        Assert.True(book.Pair(Ana, Cy));
        Assert.True(book.Pair(Bo, Di));

        book.UnpairAll(Ana);

        Assert.Empty(book.CouplesOf(Ana));
        Assert.Equal([Di], book.PartnersOf(Bo));
    }

    #endregion

    #region Close remarks

    /// <summary>
    /// The third is the one the partner is encouraged with, else the partner's strongest Courting bond that is no couple; never the noticer,
    /// the partner's other partners, a child or someone not in the world; no one below Courting.
    /// </summary>
    [Fact]
    public void ThirdIsWhomThePartnerCourts()
    {
        var bonds = new BondBook();
        var families = new FamilyBook();
        Assert.True(families.Pair(Ana, Bo));
        bool All(LastingId _) => true;

        bonds.Get(Bo, Cy).Days = 4;
        Assert.Null(CloseRemarks.Third(bonds, families, Ana, Bo, 10, All));

        bonds.Get(Bo, Cy).Days = 10;
        bonds.Get(Bo, Di).Days = 12;
        bonds.Get(Bo, Ana).Days = 30;
        Assert.Equal(Di, CloseRemarks.Third(bonds, families, Ana, Bo, 10, All));
        Assert.Equal(Cy, CloseRemarks.Third(bonds, families, Ana, Bo, 10, who => who != Di));

        Assert.True(families.Pair(Bo, Di));
        Assert.Equal(Cy, CloseRemarks.Third(bonds, families, Ana, Bo, 10, All));

        bonds.Encourage(Bo, Ed, true);
        Assert.Equal(Ed, CloseRemarks.Third(bonds, families, Ana, Bo, 10, All));

        families.Outside.Add(Ed);
        families.Outside.Add(Cy);
        Assert.Null(CloseRemarks.Third(bonds, families, Ana, Bo, 10, All));
    }

    /// <summary>
    /// The daily chance is one in two, fixed per world, direction and day.
    /// </summary>
    [Fact]
    public void RemarkRollsAboutHalfTheDays()
    {
        int hits = 0;
        for (ulong who = 1; who <= 100; who++)
        {
            for (long day = 0; day < 30; day++)
            {
                if (CloseRemarks.Rolls(42, new(who), new(who + 1000), day, RngPurpose.Test)) hits++;
            }
        }

        Assert.Equal(0.5, CloseRemarks.DailyChance);
        Assert.InRange(hits, 1350, 1650);
        Assert.Equal(CloseRemarks.Rolls(42, Ana, Bo, 7, RngPurpose.Test), CloseRemarks.Rolls(42, Ana, Bo, 7, RngPurpose.Test));
    }

    /// <summary>
    /// A line is translated by its remark, takes its Hive form for a Hive speaker and gets the names filled in; this mod's own line is the one
    /// decided.
    /// </summary>
    [Fact]
    public void LinesFillInTheNames()
    {
        var own = RemarkBook.Own.Lines[0];
        Assert.True(own.ByNoticer);
        Assert.Equal("I see you and Rei have gotten close.", CloseRemarks.Said(RemarkBook.Own, own, false, "Rei", "Bo", "Ana"));
        Assert.Equal("This one sees you and Rei have gotten close.", CloseRemarks.Said(RemarkBook.Own, own, true, "Rei", "Bo", "Ana"));

        var theirs = new CloseRemark("x", [new RemarkLine(false, "{3}, {2} likes {1}.")]) { Translate = t => t.ToUpperInvariant() };
        Assert.Equal("ANA, BO LIKES REI.", CloseRemarks.Said(theirs, theirs.Lines[0], true, "Rei", "Bo", "Ana").ToUpperInvariant());
        Assert.Equal("Ana, Bo likes Rei.", CloseRemarks.Said(theirs with { Translate = null }, theirs.Lines[0], false, "Rei", "Bo", "Ana"));
    }

    /// <summary>
    /// Another mod's remark joins this mod's own, one with the same id replaces it, and one with no id, no lines or a blank line is refused.
    /// </summary>
    [Fact]
    public void RemarksRegisterAndReplace()
    {
        var book = new RemarkBook();
        Assert.Null(book.Register(new CloseRemark("mod.a", [new RemarkLine(true, "You and {1}, then?")])));
        Assert.Null(book.Register(new CloseRemark("mod.a", [new RemarkLine(true, "So, {1}?")])));
        Assert.NotNull(book.Register(new CloseRemark("", [new RemarkLine(true, "Hm.")])));
        Assert.NotNull(book.Register(new CloseRemark("mod.b", [])));
        Assert.NotNull(book.Register(new CloseRemark("mod.c", [new RemarkLine(true, " ")])));

        Assert.Equal([RemarkBook.Own.Id, "mod.a"], book.All.Select(r => r.Id));
        Assert.Equal("So, {1}?", book.All[1].Lines[0].Text);
        Assert.Same(CloseRemarks.Pick(book.All, 42, Ana, 3, RngPurpose.Test), CloseRemarks.Pick(book.All, 42, Ana, 3, RngPurpose.Test));
    }

    /// <summary>
    /// Each side's last remark day saves with the book, and a version 3 book reads with none made.
    /// </summary>
    [Fact]
    public void RemarkDaysSave()
    {
        var book = new BondBook();
        var bond = book.Get(Bo, Ana);
        bond.Remarked(Bo, 9.5);
        book.Get(Cy, Di).Days = 2;

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new BondBook();
        read.Read(stream);

        var back = read.Find(Ana, Bo)!;
        Assert.Equal((double.NegativeInfinity, 9.5), (back.RemarkAtA, back.RemarkAtB));
        Assert.Equal(9.5, back.RemarkAt(Bo));
        Assert.Equal(double.NegativeInfinity, read.Find(Cy, Di)!.RemarkAtA);

        using var old = new MemoryStream();
        using (var w = new BinaryWriter(old, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(3);
            for (int i = 0; i < 4; i++) w.Write(0);
        }

        old.Position = 0;
        read.Read(old);
        Assert.Empty(read.Bonds);
    }

    /// <summary>
    /// Since when a partner has waited to remark is saved, and a remark clears it.
    /// </summary>
    [Fact]
    public void RemarkWaitsSave()
    {
        var book = new BondBook();
        var bond = book.Get(Bo, Ana);
        bond.Waiting(Bo, 40);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new BondBook();
        read.Read(stream);

        var back = read.Find(Ana, Bo)!;
        Assert.Equal(40, back.RemarkWait(Bo));
        Assert.Equal(double.NegativeInfinity, back.RemarkWait(Ana));

        back.Remarked(Bo, 60);
        Assert.Equal(double.NegativeInfinity, back.RemarkWait(Bo));
    }

    /// <summary>
    /// A version 4 book's remark days read as the start of that day, and -1 as none.
    /// </summary>
    [Fact]
    public void Version4RemarkDaysReadAsHours()
    {
        var book = new BondBook();
        var bond = book.Get(Ana, Bo);
        using var v5 = new MemoryStream();
        book.Write(v5);
        var bytes = v5.ToArray();

        using var v4 = new MemoryStream();
        using (var w = new BinaryWriter(v4, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(4);
            w.Write(bytes, 4, bytes.Length - 8);
            w.Write(1);
            w.Write(bond.A.Value);
            w.Write(bond.B.Value);
            w.Write(3L);
            w.Write(-1L);
        }

        v4.Position = 0;
        var read = new BondBook();
        read.Read(v4);

        var back = read.Find(Ana, Bo)!;
        Assert.Equal((72.0, double.NegativeInfinity), (back.RemarkAtA, back.RemarkAtB));
    }

    #endregion
}
