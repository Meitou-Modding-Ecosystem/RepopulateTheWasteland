using System.Text;
using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A save from the last release (0.13.0: family book layout 1, bond book layout 2) loads whole into this version. The bytes are written here
/// as 0.13.0 wrote them, field by field, so a later change to either book's reader that breaks the released layout fails here.
/// </summary>
public sealed class OldSaveTests
{
    static readonly LastingId Ana = new(1), Bo = new(2), Kid = new(3), Cy = new(4);

    /// <summary>
    /// Every list of a 0.13.0 family book comes back: the couple, the pregnancy, the growing child's line, the rest and the role override.
    /// </summary>
    [Fact]
    public void A013FamilyBookLoads()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(1);

            w.Write(1);
            w.Write(Ana.Value);
            w.Write(Bo.Value);
            w.Write(true);
            w.Write(12L);
            w.Write("spooning");

            w.Write(1);
            w.Write(Ana.Value);
            w.Write(Bo.Value);
            w.Write(250.5);

            w.Write(1);
            w.Write(Kid.Value);
            w.Write(Ana.Value);
            w.Write(Bo.Value);
            w.Write(100.0);
            w.Write(false);
            w.Write(0.2f);
            w.Write(0.9f);
            w.Write(0.4f);

            w.Write(1);
            w.Write(Cy.Value);
            w.Write(300.0);

            w.Write(1);
            w.Write(Cy.Value);
            w.Write((byte)1);
            w.Write((byte)2);
        }

        stream.Position = 0;
        var book = new FamilyBook();
        book.Read(stream);

        var couple = Assert.Single(book.Couples);
        Assert.Equal((Ana, Bo, true, 12L, "spooning"), (couple.A, couple.B, couple.Trying, couple.RolledDay, couple.Animation));
        Assert.Empty(couple.Off);
        Assert.Equal(new Expecting(Ana, Bo, 250.5), book.Pregnancies[Ana]);

        var line = book.Lineages[Kid];
        Assert.Equal((Ana, Bo, 100.0, 100.0, false), (line.BirthParent, line.OtherParent, line.Born, line.Delivered, line.Grown));
        Assert.Equal((0.2f, 0.9f, 0.4f), (line.StartHeight, line.AdultHeight, line.Shown));
        Assert.True(book.IsChild(Kid));

        Assert.Equal(300.0, book.RestUntil[Cy]);
        Assert.Equal(new RoleOverride(true, false), book.Overrides[Cy]);
        Assert.Empty(book.Babies);
        Assert.Equal(stream.Length, stream.Position);
    }

    /// <summary>
    /// A 0.13.0 bond book comes back: the bond with its talk and arc, the arcs had and the day each last bonded.
    /// </summary>
    [Fact]
    public void A013BondBookLoads()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(2);

            w.Write(1);
            w.Write(Ana.Value);
            w.Write(Bo.Value);
            w.Write(9);
            w.Write(7L);
            w.Write((byte)BondSource.Fight);
            w.Write((byte)BondLevel.Close);
            w.Write(true);
            w.Write(7L);
            w.Write(2);
            w.Write(1);
            w.Write(160.25);
            Strings(w, "chat-a", "chat-b");
            Strings(w, "race-a");
            w.Write("whos-braver");
            w.Write(3);
            w.Write(5L);
            w.Write(150.0);

            w.Write(1);
            w.Write(Ana.Value);
            Strings(w, "whos-braver");

            w.Write(1);
            w.Write(Ana.Value);
            w.Write(7L);
        }

        stream.Position = 0;
        var book = new BondBook();
        book.Read(stream);

        var bond = Assert.Single(book.Bonds.Values);
        Assert.Equal((Ana, Bo, 9, 7L, BondSource.Fight, BondLevel.Close), (bond.A, bond.B, bond.Days, bond.CreditDay, bond.Source, bond.Told));
        Assert.Equal((true, 7L, 2, 1, 160.25), (bond.LowIsA, bond.TalkDay, bond.ChatsToday, bond.RaceToday, bond.LastChat));
        Assert.Equal(["chat-a", "chat-b"], bond.UsedChats.Order(StringComparer.Ordinal));
        Assert.Equal(["race-a"], bond.UsedRace);
        Assert.Equal(("whos-braver", 3, 5L, 150.0), (bond.Arc, bond.NextBeat, bond.PairedDay, bond.LastBeat));
        Assert.Equal(["whos-braver"], book.ArcsHad[Ana]);
        Assert.Equal(7L, book.BondedDay[Ana]);
        Assert.Empty(book.Encouraged);
        Assert.Equal(stream.Length, stream.Position);
    }

    static void Strings(BinaryWriter w, params string[] strings)
    {
        w.Write(strings.Length);
        foreach (string s in strings) w.Write(s);
    }
}
