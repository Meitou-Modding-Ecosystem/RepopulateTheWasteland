using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Children other mods register (<see cref="RepopulateApi"/>): they become growing children of the book, held or growing, with parents only
/// where the registering mod names them, and survive a save.
/// </summary>
public sealed class ChildRegistryTests
{
    const string Source = "children.mod";

    /// <summary>
    /// A character this mod never saw becomes a growing child of the given age, the registering mod's, with no parents.
    /// </summary>
    [Fact]
    public void AnUnknownCharacterBecomesAGrowingChild()
    {
        var (world, book) = New();
        var kid = Spawn(world);

        Assert.True(ChildRegistry.Register(book, world, kid, 6, false, Source, 1000));

        var line = Assert.Single(book.Lineages.Values);
        Assert.Equal(Source, line.Source);
        Assert.True(line.BirthParent.IsNone && line.OtherParent.IsNone);
        Assert.True(book.IsChild(line.Child));
        Assert.Equal(6, ChildRegistry.AgeDays(book, world, kid, 1000)!.Value, 6);
        Assert.Equal(8, ChildRegistry.AgeDays(book, world, kid, 1048)!.Value, 6);
    }

    /// <summary>
    /// A held child stays at its age however long passes, until the mod gives it another; a growing one ages.
    /// </summary>
    [Fact]
    public void AHeldChildKeepsItsAgeUntilTheModMovesIt()
    {
        var (world, book) = New();
        var held = Spawn(world);
        var growing = Spawn(world);
        ChildRegistry.Register(book, world, held, 3, true, Source, 1000);
        ChildRegistry.Register(book, world, growing, 3, false, Source, 1000);

        ChildRegistry.Hold(book, 1240);

        Assert.Equal(3, ChildRegistry.AgeDays(book, world, held, 1240)!.Value, 6);
        Assert.Equal(13, ChildRegistry.AgeDays(book, world, growing, 1240)!.Value, 6);
        ChildRegistry.Register(book, world, held, 4, true, Source, 1240);
        ChildRegistry.Hold(book, 2000);
        Assert.Equal(4, ChildRegistry.AgeDays(book, world, held, 2000)!.Value, 6);
    }

    /// <summary>
    /// Nothing is registered for a bad age, no source, no character or a dead one.
    /// </summary>
    [Fact]
    public void BadRegistrationsAreRefused()
    {
        var (world, book) = New();
        var kid = Spawn(world);
        var dead = Spawn(world);
        Assert.True(world.Characters.Remove(dead));
        world.RunTick();

        Assert.False(ChildRegistry.Register(book, world, kid, -1, false, Source, 0));
        Assert.False(ChildRegistry.Register(book, world, kid, double.NaN, false, Source, 0));
        Assert.False(ChildRegistry.Register(book, world, kid, double.PositiveInfinity, false, Source, 0));
        Assert.False(ChildRegistry.Register(book, world, kid, 1, false, " ", 0));
        Assert.False(ChildRegistry.Register(book, world, CharacterId.None, 1, false, Source, 0));
        Assert.False(ChildRegistry.Register(book, world, dead, 1, false, Source, 0));
        Assert.Empty(book.Lineages);
    }

    /// <summary>
    /// Registering a child born here only overrides its age: its parents stay, it stays this mod's, and another mod can't rename them.
    /// </summary>
    [Fact]
    public void AChildBornHereOnlyTakesTheAge()
    {
        var (world, book) = New();
        var (kid, mum, dad) = (Spawn(world), Spawn(world), Spawn(world));
        var id = world.LastingIds.GetOrGive(kid);
        var line = new Lineage(id, world.LastingIds.GetOrGive(mum), world.LastingIds.GetOrGive(dad), 0) { Shown = 1 };
        book.Lineages[id] = line;

        Assert.True(ChildRegistry.Register(book, world, kid, 2, true, Source, 1000));

        Assert.Null(line.Source);
        Assert.Equal(world.LastingIds.GetOrGive(mum), line.BirthParent);
        Assert.Equal(2, line.HeldAge);
        Assert.True(line.Shown < 0);
        Assert.False(ChildRegistry.SetParents(book, world, kid, dad, mum));
        Assert.Equal(world.LastingIds.GetOrGive(mum), line.BirthParent);
    }

    /// <summary>
    /// Parents named for a registered child make them kin, so neither can pair with it, and siblings follow.
    /// </summary>
    [Fact]
    public void NamedParentsMakeKin()
    {
        var (world, book) = New();
        var (kid, brother, mum) = (Spawn(world), Spawn(world), Spawn(world));
        ChildRegistry.Register(book, world, kid, 1, false, Source, 100);
        ChildRegistry.Register(book, world, brother, 1, false, Source, 100);

        Assert.True(ChildRegistry.SetParents(book, world, kid, mum, CharacterId.None));
        Assert.True(ChildRegistry.SetParents(book, world, brother, mum, CharacterId.None));
        Assert.False(ChildRegistry.SetParents(book, world, kid, kid, CharacterId.None));
        Assert.False(ChildRegistry.SetParents(book, world, mum, kid, CharacterId.None));

        var (k, b, m) = (world.LastingIds.GetOrGive(kid), world.LastingIds.GetOrGive(brother), world.LastingIds.GetOrGive(mum));
        Assert.True(Kinship.Close(book, k, m));
        Assert.True(Kinship.Close(book, k, b));
        Assert.Equal([k, b], Kinship.Children(book, m));
    }

    /// <summary>
    /// A registered child's parent gets no postpartum from it: it was not born here.
    /// </summary>
    [Fact]
    public void ARegisteredChildIsNoDelivery()
    {
        var (world, book) = New();
        var (kid, mum) = (Spawn(world), Spawn(world));
        ChildRegistry.Register(book, world, kid, 0, false, Source, 100);
        ChildRegistry.SetParents(book, world, kid, mum, CharacterId.None);

        Assert.Empty(book.Deliveries());
    }

    /// <summary>
    /// Growing up lets go of a held age and moves the child to the end of childhood; a grown one can't grow up again.
    /// </summary>
    [Fact]
    public void GrowingUpEndsChildhood()
    {
        var (world, book) = New();
        var kid = Spawn(world);
        ChildRegistry.Register(book, world, kid, 2, true, Source, 1000);

        Assert.True(ChildRegistry.GrowUp(book, world, kid, 30, 1000));
        ChildRegistry.Hold(book, 1001);

        var line = book.Lineages.Values.Single();
        Assert.True(double.IsNaN(line.HeldAge));
        Assert.True(ChildRegistry.AgeDays(book, world, kid, 1001) >= 30);
        line.Grown = true;
        Assert.False(ChildRegistry.GrowUp(book, world, kid, 30, 1001));
        Assert.Null(ChildRegistry.AgeDays(book, world, kid, 1001));
    }

    /// <summary>
    /// The save keeps who registered a child and the age it is held at; a child born here comes back with neither.
    /// </summary>
    [Fact]
    public void TheSaveKeepsSourceAndHeldAge()
    {
        var (world, book) = New();
        var (held, growing) = (Spawn(world), Spawn(world));
        ChildRegistry.Register(book, world, held, 5, true, Source, 1000);
        ChildRegistry.Register(book, world, growing, 1, false, "other.mod", 1000);
        var own = new LastingId(999);
        book.Lineages[own] = new Lineage(own, new(1), new(2), 10);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);

        var h = read.Lineages[world.LastingIds.GetOrGive(held)];
        var g = read.Lineages[world.LastingIds.GetOrGive(growing)];
        Assert.Equal((Source, 5.0), (h.Source, h.HeldAge));
        Assert.Equal("other.mod", g.Source);
        Assert.True(double.IsNaN(g.HeldAge));
        Assert.Null(read.Lineages[own].Source);
        Assert.True(double.IsNaN(read.Lineages[own].HeldAge));
    }

    /// <summary>
    /// With no family system in the world, the public API answers false and null instead of throwing.
    /// </summary>
    [Fact]
    public void TheApiAnswersNothingWithoutAFamilySystem()
    {
        var (world, _) = New();
        var kid = Spawn(world);

        Assert.False(RepopulateApi.RegisterChild(world, kid, 1, false, Source));
        Assert.False(RepopulateApi.SetChildParents(world, kid, CharacterId.None, CharacterId.None));
        Assert.False(RepopulateApi.GrowUp(world, kid));
        Assert.False(RepopulateApi.IsChild(world, kid));
        Assert.Null(RepopulateApi.ChildAgeDays(world, kid));
        Assert.True(RepopulateApi.GrowthDays() >= 1);
    }

    /// <summary>
    /// The API's members keep the shapes reflection callers look up: static, engine and plain types only.
    /// </summary>
    [Fact]
    public void TheApiIsReachableByReflection()
    {
        var type = typeof(RepopulateApi).Assembly.GetType("RepopulateTheWasteland.RepopulateApi")!;

        Assert.NotNull(type.GetMethod("RegisterChild", [typeof(World), typeof(CharacterId), typeof(double), typeof(bool), typeof(string)]));
        Assert.NotNull(type.GetMethod("SetChildParents", [typeof(World), typeof(CharacterId), typeof(CharacterId), typeof(CharacterId)]));
        Assert.NotNull(type.GetMethod("GrowUp", [typeof(World), typeof(CharacterId)]));
        Assert.NotNull(type.GetMethod("IsChild", [typeof(World), typeof(CharacterId)]));
        Assert.Equal(typeof(double?), type.GetMethod("ChildAgeDays", [typeof(World), typeof(CharacterId)])!.ReturnType);
        Assert.Equal(1, (int)type.GetField("Version")!.GetValue(null)!);
    }

    static (World World, FamilyBook Book) New()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
        return (world, new FamilyBook());
    }

    static CharacterId Spawn(World world)
    {
        var cold = new CharacterCold { Name = "Kid", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats() };
        return world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
    }
}
