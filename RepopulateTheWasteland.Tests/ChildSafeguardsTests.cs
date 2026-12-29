using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// No child is ever a parent-to-be: every pregnancy goes through one door that refuses a child, a pregnancy a child is part of is found and
/// ended, and a body far smaller than its race lets a grown one be counts as a child's.
/// </summary>
public sealed class ChildSafeguardsTests
{
    const string Source = "children.mod";

    /// <summary>
    /// The door refuses a child as either parent (this mod's, registered or from outside), a missing parent, one character twice and a
    /// carrier already carrying; two grown characters pass.
    /// </summary>
    [Fact]
    public void TheDoorRefusesAChild()
    {
        var book = new FamilyBook();
        LastingId a = new(1), b = new(2), kid = new(3), outside = new(4);
        book.Lineages[kid] = new Lineage(kid, a, b, 0);
        book.Outside.Add(outside);

        Assert.False(book.Conceive(new Expecting(kid, a, 0)));
        Assert.False(book.Conceive(new Expecting(a, kid, 0)));
        Assert.False(book.Conceive(new Expecting(outside, b, 0)));
        Assert.False(book.Conceive(new Expecting(b, outside, 0)));
        Assert.False(book.Conceive(new Expecting(a, default, 0)));
        Assert.False(book.Conceive(new Expecting(default, a, 0)));
        Assert.False(book.Conceive(new Expecting(a, a, 0)));
        Assert.Empty(book.Pregnancies);

        Assert.True(book.Conceive(new Expecting(a, b, 0)));
        Assert.False(book.Conceive(new Expecting(a, b, 5)));
        Assert.Equal(0, book.Pregnancies[a].Conceived);
    }

    /// <summary>
    /// A pregnancy whose parent has come to count as a child can't be moved on, is listed to be ended, and ends; one of two grown parents
    /// moves and is not listed.
    /// </summary>
    [Fact]
    public void AChildsPregnancyIsFoundAndEnded()
    {
        var book = new FamilyBook();
        LastingId a = new(1), b = new(2), c = new(3), d = new(4);
        Assert.True(book.Conceive(new Expecting(a, b, 0)));
        Assert.True(book.Conceive(new Expecting(c, d, 0)));
        Assert.True(book.Reschedule(a, -24));
        Assert.Empty(book.ChildPregnancies());

        book.Outside.Add(d);
        Assert.False(book.Reschedule(c, -24));
        var ended = Assert.Single(book.ChildPregnancies());
        Assert.Equal(c, ended.Carrier);
        Assert.True(book.EndPregnancy(c));
        Assert.Equal([a], book.Pregnancies.Keys);
        Assert.False(book.EndPregnancy(c));
    }

    /// <summary>
    /// A save holding a pregnancy whose parent the save also holds as a growing child (written before a parent counted as one) loads it, and
    /// lists it to be ended before anything of it is shown.
    /// </summary>
    [Fact]
    public void ASavedChildsPregnancyIsListedOnLoad()
    {
        var book = new FamilyBook();
        LastingId a = new(1), b = new(2);
        Assert.True(book.Conceive(new Expecting(a, b, 0)));
        book.Lineages[b] = new Lineage(b, default, default, 0);

        var loaded = RoundTrip(book);

        Assert.Equal(a, Assert.Single(loaded.ChildPregnancies()).Carrier);
    }

    /// <summary>
    /// A body more than the margin under its race's lowest grown Height is a child's; one at or just under it, one with no Height, a
    /// race whose limits aren't known and a body that isn't a number are not.
    /// </summary>
    [Theory]
    [InlineData(55f, 80f, true)]
    [InlineData(69.9f, 80f, true)]
    [InlineData(70f, 80f, false)]
    [InlineData(78f, 80f, false)]
    [InlineData(100f, 80f, false)]
    [InlineData(55f, null, false)]
    [InlineData(float.NaN, 80f, false)]
    public void ASmallBodyIsAChilds(float height, float? adultMin, bool child)
    {
        var look = new FcsRecord { StringId = "look", Name = "look", RecordType = FcsRecordType.Character };
        look.Floats[Inheritance.HeightSlider] = height;
        Assert.Equal(child, OutsideChildren.IsSmallBody(look, adultMin));

        look.Floats.Remove(Inheritance.HeightSlider);
        Assert.False(OutsideChildren.IsSmallBody(look, adultMin));
    }

    /// <summary>
    /// Random runs of everything that touches couples, children and pregnancies (pairing at any bond, registering a child, growing it up,
    /// another mod calling it a child or no longer, conceiving, moving a pregnancy on, births, saving and loading): after every step, once the
    /// family check has ended what it lists, no pregnancy has a child for a parent and no couple a child in it.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NoChildIsEverAParentToBe(int seed)
    {
        var random = new Random(seed);
        var world = NewWorld();
        var people = Enumerable.Range(0, 8).Select(_ => Spawn(world)).ToArray();
        var ids = people.Select(p => world.LastingIds.GetOrGive(p)).ToArray();
        var book = new FamilyBook();
        double now = 1000;

        for (int step = 0; step < 400; step++)
        {
            int i = random.Next(ids.Length), j = random.Next(ids.Length);
            switch (random.Next(9))
            {
                case 0: book.Pair(ids[i], ids[j]); break;
                case 1: ChildRegistry.Register(book, world, people[i], random.Next(0, 30), random.Next(2) == 0, Source, now); break;
                case 2: ChildRegistry.GrowUp(book, world, people[i], 30, now); break;
                case 3: book.Outside.Add(ids[i]); break;
                case 4: book.Outside.Remove(ids[i]); break;
                case 5: book.Conceive(new Expecting(ids[i], ids[j], now)); break;
                case 6: book.Reschedule(ids[i], now - random.Next(0, 400)); break;
                case 7: book.EndPregnancy(ids[i]); break;
                case 8: book = Reload(book); break;
            }

            now += random.Next(0, 48);
            Check(book);
            Assert.DoesNotContain(book.Pregnancies.Values, p => book.IsChild(p.Carrier) || book.IsChild(p.Other));
            Assert.DoesNotContain(book.Couples, c => Growing(book, c.A) || Growing(book, c.B));
        }
    }

    /// <summary>
    /// Whether the book holds <paramref name="id"/> as a growing child of its own lines (one only another mod calls a child stays in its couple,
    /// which does nothing while it does).
    /// </summary>
    static bool Growing(FamilyBook book, LastingId id) => book.Lineages.TryGetValue(id, out var line) && !line.Grown;

    /// <summary>
    /// What the family check does with the book: ends every pregnancy it lists.
    /// </summary>
    static void Check(FamilyBook book)
    {
        foreach (var p in book.ChildPregnancies().ToArray()) book.EndPregnancy(p.Carrier);
    }

    /// <summary>
    /// The book after a save and load, keeping who another mod calls a child (that is found again, not saved).
    /// </summary>
    static FamilyBook Reload(FamilyBook book)
    {
        var loaded = RoundTrip(book);
        loaded.Outside.UnionWith(book.Outside);
        return loaded;
    }

    static FamilyBook RoundTrip(FamilyBook book)
    {
        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var loaded = new FamilyBook();
        loaded.Read(stream);
        return loaded;
    }

    static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    static CharacterId Spawn(World world)
    {
        var cold = new CharacterCold { Name = "Someone", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats() };
        return world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
    }
}
