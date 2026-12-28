using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The board's encouragement: one pair per character, kept in the save, and each chat slot held for the partner half the time.
/// </summary>
public sealed class EncouragementTests
{
    static readonly LastingId Ana = new(1), Bo = new(2), Cy = new(3), Di = new(4);

    /// <summary>
    /// Encouraging a pair ends any other encouragement either one had; ending it leaves the rest.
    /// </summary>
    [Fact]
    public void OnePairPerCharacter()
    {
        var book = new BondBook();
        book.Encourage(Ana, Bo, true);
        book.Encourage(Cy, Di, true);

        book.Encourage(Cy, Ana, true);

        Assert.Equal([(1UL, 3UL)], book.Encouraged);
        Assert.Equal(Cy, book.EncouragedWith(Ana));
        Assert.Null(book.EncouragedWith(Bo));
        Assert.Null(book.EncouragedWith(Di));

        book.Encourage(Ana, Cy, false);
        Assert.Empty(book.Encouraged);
        book.Encourage(Ana, Ana, true);
        Assert.Empty(book.Encouraged);
    }

    /// <summary>
    /// The encouraged pairs survive a save, and a version 2 book (before encouragement) reads with none.
    /// </summary>
    [Fact]
    public void EncouragementIsSaved()
    {
        var book = new BondBook();
        book.Encourage(Bo, Ana, true);
        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;

        var read = new BondBook();
        read.Read(stream);

        Assert.Equal([(1UL, 2UL)], read.Encouraged);

        using var old = new MemoryStream();
        using (var w = new BinaryWriter(old, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(2);
            w.Write(0);
            w.Write(0);
            w.Write(0);
        }

        old.Position = 0;
        read.Read(old);
        Assert.Empty(read.Encouraged);
    }

    /// <summary>
    /// Slots are whole spans of the setting's hours.
    /// </summary>
    [Fact]
    public void SlotsAreSpansOfTheGap()
    {
        Assert.Equal(0, Encouragement.Slot(0, 12));
        Assert.Equal(0, Encouragement.Slot(11.9, 12));
        Assert.Equal(1, Encouragement.Slot(12, 12));
        Assert.Equal(5, Encouragement.Slot(5.5, 0));
    }

    /// <summary>
    /// About half the slots are held, the same each time for a world, character and slot.
    /// </summary>
    [Fact]
    public void HalfTheSlotsAreHeld()
    {
        int held = Enumerable.Range(0, 2000).Count(slot => Encouragement.Holds(42, Ana, slot, RngPurpose.Test));

        Assert.InRange(held, 900, 1100);
        Assert.Equal(Encouragement.Holds(42, Ana, 7, RngPurpose.Test), Encouragement.Holds(42, Ana, 7, RngPurpose.Test));
    }

    /// <summary>
    /// A held slot is held for the partner only: they may chat, neither may chat with anyone else, others are free.
    /// </summary>
    [Fact]
    public void AHeldSlotWaitsForThePartner()
    {
        var held = new Dictionary<LastingId, LastingId> { [Ana] = Bo };

        Assert.True(Encouragement.MayChat(held, Ana, Bo));
        Assert.True(Encouragement.MayChat(held, Bo, Ana));
        Assert.False(Encouragement.MayChat(held, Ana, Cy));
        Assert.True(Encouragement.MayChat(held, Bo, Cy));
        Assert.True(Encouragement.MayChat(held, Cy, Di));
    }

    /// <summary>
    /// Each encouraged character holds the slot by its own roll.
    /// </summary>
    [Fact]
    public void EachHoldsByItsOwnRoll()
    {
        var book = new BondBook();
        book.Encourage(Ana, Bo, true);

        for (long slot = 0; slot < 50; slot++)
        {
            var held = Encouragement.Held(book, 42, slot, RngPurpose.Test);
            Assert.Equal(Encouragement.Holds(42, Ana, slot, RngPurpose.Test), held.GetValueOrDefault(Ana) == Bo);
            Assert.Equal(Encouragement.Holds(42, Bo, slot, RngPurpose.Test), held.GetValueOrDefault(Bo) == Ana);
            Assert.False(held.ContainsKey(Cy));
        }
    }

    /// <summary>
    /// The pair panel says when the two are encouraged, or whom either is encouraged with instead.
    /// </summary>
    [Fact]
    public void PanelLinesNameTheEncouragement()
    {
        var ana = new BondPerson(new CharacterId(1, 0), "Ana", Temper.Smart, Kin.Shek, "Shek");
        var bo = new BondPerson(new CharacterId(2, 0), "Bo", Temper.Dumb, Kin.Shek, "Shek");
        var cy = new BondPerson(new CharacterId(3, 0), "Cy", Temper.Brave, Kin.Shek, "Shek");
        var squads = new[] { new BondSquad(1, "Squad", [ana, bo, cy]) };
        var together = BondView.Empty with
        {
            Squads = squads,
            Encouraged = new Dictionary<CharacterId, CharacterId> { [ana.Id] = bo.Id, [bo.Id] = ana.Id },
        };

        Assert.Equal(["Encouraged to spend time together"], BoardWindow.EncourageLines(together, ana, bo));
        Assert.Equal(["Ana is encouraged with Bo"], BoardWindow.EncourageLines(together, ana, cy));
        Assert.Empty(BoardWindow.EncourageLines(BondView.Empty with { Squads = squads }, ana, cy));
        Assert.Empty(BoardWindow.EncourageLines(together, ana, ana));
    }
}
