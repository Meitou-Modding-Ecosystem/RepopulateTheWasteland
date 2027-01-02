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
    /// Only grown characters pair: registering a partner as a child ends their couple, a child can't be paired again, and a couple a save
    /// still holds with a child in it no longer counts as grown, so it plays no couple animation or sound and tries for no child.
    /// </summary>
    [Fact]
    public void AChildIsInNoCouple()
    {
        var (world, book) = New();
        var a = Spawn(world);
        var b = Spawn(world);
        var la = world.LastingIds.GetOrGive(a);
        var lb = world.LastingIds.GetOrGive(b);
        Assert.True(book.Pair(la, lb));
        var couple = Assert.Single(book.Couples);
        Assert.True(book.BothGrown(couple));

        Assert.True(ChildRegistry.Register(book, world, b, 6, true, Source, 1000));
        Assert.Empty(book.Couples);
        Assert.False(book.BothGrown(couple));
        Assert.False(book.Pair(la, lb));
        Assert.False(book.Pair(lb, la));
    }

    /// <summary>
    /// Either parent of a pregnancy can't be registered as a child, alone or in a family tree, and nothing changes.
    /// </summary>
    [Fact]
    public void AnExpectingParentCannotBecomeAChild()
    {
        var (world, book) = New();
        var carrier = Spawn(world);
        var other = Spawn(world);
        var lc = world.LastingIds.GetOrGive(carrier);
        var lo = world.LastingIds.GetOrGive(other);
        Assert.True(book.Conceive(new Expecting(lc, lo, 0)));

        Assert.False(ChildRegistry.Register(book, world, carrier, 6, false, Source, 1000));
        Assert.False(ChildRegistry.Register(book, world, other, 6, false, Source, 1000));
        Assert.Equal($"L:{lo.Value} is expecting a child, so can't be a child",
            Register(book, world, $$"""{"people":[{"id":"L:{{lo.Value}}","ageDays":3}]}""", 1000));
        Assert.Empty(book.Lineages);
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
        Assert.False(RepopulateApi.IsPregnant(world, kid));
        Assert.NotNull(RepopulateApi.RegisterFamily(world, Source, """{"people":[{"id":"K:a"}]}"""));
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
        Assert.Equal(typeof(string), type.GetMethod("RegisterFamily", [typeof(World), typeof(string), typeof(string)])!.ReturnType);
        Assert.Equal(typeof(bool), type.GetMethod("IsPregnant", [typeof(World), typeof(CharacterId)])!.ReturnType);
        Assert.Equal(2, (int)type.GetField("Version")!.GetValue(null)!);
    }

    /// <summary>
    /// A woman counts as pregnant while the book has her carrying, and a character with no lasting id yet is asked without being given one.
    /// </summary>
    [Fact]
    public void PregnancyIsReadFromTheBookWithoutGivingIds()
    {
        var (world, book) = New();
        var (mum, dad, stranger) = (Spawn(world), Spawn(world), Spawn(world));
        var (lm, ld) = (world.LastingIds.GetOrGive(mum), world.LastingIds.GetOrGive(dad));

        Assert.False(FamilySystem.Carries(book, world, mum));
        Assert.True(book.Conceive(new Expecting(lm, ld, 0)));
        Assert.True(FamilySystem.Carries(book, world, mum));
        Assert.False(FamilySystem.Carries(book, world, dad));
        Assert.False(FamilySystem.Carries(book, world, stranger));
        Assert.True(world.Characters.Cold(stranger.Slot)!.LastingId.IsNone);
    }

    /// <summary>
    /// Siblings whose parent nobody knows become siblings by naming the same key, and a grandparent can hang above that unknown parent.
    /// </summary>
    [Fact]
    public void SiblingsShareAnUnknownParentByKey()
    {
        var (world, book) = New();
        var (a, b, dad) = (Spawn(world), Spawn(world), Spawn(world));
        string json = $$"""
            {"people":[
              {"id":"{{L(world, a)}}","birthParent":"K:mother","otherParent":"{{L(world, dad)}}","childhood":0.5},
              {"id":"{{L(world, b)}}","birthParent":"K:mother","childhood":0.25,"hold":true},
              {"id":"K:mother","name":"Aiko","birthParent":"K:granny"}
            ]}
            """;

        Assert.Null(Register(book, world, json, 1000));

        var (la, lb) = (world.LastingIds.GetOrGive(a), world.LastingIds.GetOrGive(b));
        Assert.Equal([lb], Kinship.Siblings(book, la));
        Assert.True(Kinship.Close(book, la, lb));
        var mother = book.Lineages[la].BirthParent;
        Assert.Equal(ChildRegistry.AbsentHigh, mother.Value & 0xFFFF_FFFF_0000_0000);
        Assert.Equal("Aiko", book.Names[mother]);
        Assert.False(book.Lineages[mother].BirthParent.IsNone);
        Assert.True(book.Lineages[mother].Grown);
        Assert.Equal(15, ChildRegistry.AgeDays(book, world, a, 1000)!.Value, 6);
        Assert.Equal(7.5, book.Lineages[lb].HeldAge, 6);
        Assert.Null(Register(book, world, """{"people":[{"id":"K:mother","name":"Aiko Tanaka"}]}""", 1000));
        Assert.Equal("Aiko Tanaka", book.Names[mother]);
    }

    /// <summary>
    /// A parent who died (named by lasting id, no longer in the world) is linked and keeps the name the mod gave.
    /// </summary>
    [Fact]
    public void ADeadParentIsLinkedByLastingId()
    {
        var (world, book) = New();
        var kid = Spawn(world);

        Assert.Null(Register(book, world, $$"""{"people":[{"id":"{{L(world, kid)}}","otherParent":"L:777","ageDays":2},{"id":"L:777","name":"Hiro"}]}""", 0));

        var line = book.Lineages[world.LastingIds.GetOrGive(kid)];
        Assert.Equal(new LastingId(777), line.OtherParent);
        Assert.Equal("Hiro", book.Names[new LastingId(777)]);
    }

    /// <summary>
    /// A child born here keeps its parents whatever a tree says, and a parent a tree leaves out stays as it was.
    /// </summary>
    [Fact]
    public void ATreeLeavesParentsItDoesNotOwn()
    {
        var (world, book) = New();
        var (kid, mum, other) = (Spawn(world), Spawn(world), Spawn(world));
        var id = world.LastingIds.GetOrGive(kid);
        book.Lineages[id] = new Lineage(id, world.LastingIds.GetOrGive(mum), default, 0);
        var stranger = Spawn(world);
        ChildRegistry.Register(book, world, stranger, 1, false, Source, 0);
        ChildRegistry.SetParents(book, world, stranger, mum, CharacterId.None);

        Assert.Null(Register(book, world, $$"""{"people":[{"id":"{{L(world, kid)}}","birthParent":"{{L(world, other)}}"},{"id":"{{L(world, stranger)}}","otherParent":"{{L(world, other)}}"}]}""", 0));

        Assert.Equal(world.LastingIds.GetOrGive(mum), book.Lineages[id].BirthParent);
        var s = book.Lineages[world.LastingIds.GetOrGive(stranger)];
        Assert.Equal(world.LastingIds.GetOrGive(mum), s.BirthParent);
        Assert.Equal(world.LastingIds.GetOrGive(other), s.OtherParent);
    }

    /// <summary>
    /// A tree with anything wrong changes nothing and says what is wrong.
    /// </summary>
    [Theory]
    [InlineData("""{"people":[]}""", "no people")]
    [InlineData("""{"people":[{"name":"x"}]}""", "no id")]
    [InlineData("""{"people":[{"id":"K:a"},{"id":"K:a"}]}""", "twice")]
    [InlineData("""{"people":[{"id":"K:a","birthParent":"K:a"}]}""", "own parent")]
    [InlineData("""{"people":[{"id":"K:a","birthParent":"K:b","otherParent":"K:b"}]}""", "both parents")]
    [InlineData("""{"people":[{"id":"K:a","birthParent":"K:b"},{"id":"K:b","otherParent":"K:a"}]}""", "own ancestor")]
    [InlineData("""{"people":[{"id":"K:a","childhood":0.5}]}""", "no living character")]
    [InlineData("""{"people":[{"id":"K:a","birthParent":"K:m"},{"id":"K:b","childhood":-1}]}""", "negative")]
    [InlineData("""{"people":[{"id":"K:a","childhood":0.5,"ageDays":3}]}""", "both")]
    [InlineData("""{"people":""", "not valid JSON")]
    [InlineData("", "no family tree")]
    public void ABadTreeChangesNothing(string json, string reason)
    {
        var (world, book) = New();

        Assert.Contains(reason, Register(book, world, json, 0));
        Assert.Empty(book.Lineages);
        Assert.Empty(book.Absent);
        Assert.Empty(book.Names);
    }

    /// <summary>
    /// The save keeps the absent relatives' keys, names and counter, so a key registered again after a load names the same person.
    /// </summary>
    [Fact]
    public void TheSaveKeepsAbsentRelatives()
    {
        var (world, book) = New();
        Assert.Null(Register(book, world, """{"people":[{"id":"K:a","name":"Ann","birthParent":"K:m"}]}""", 0));

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);

        Assert.Equal(book.Absent, read.Absent);
        Assert.Equal(book.Names, read.Names);
        Assert.Equal(book.NextUnknown, read.NextUnknown);
        Assert.Null(Register(read, world, """{"people":[{"id":"K:b","birthParent":"K:m"}]}""", 0));
        Assert.Equal(read.Absent[Source + "\nK:m"], read.Lineages[read.Absent[Source + "\nK:b"]].BirthParent);
    }

    /// <summary>
    /// Two mods' keys never name the same person, even when the text is the same.
    /// </summary>
    [Fact]
    public void KeysBelongToTheirMod()
    {
        var (world, book) = New();
        var tree = FamilyTree.Parse("""{"people":[{"id":"K:a","birthParent":"K:m"}]}""").Tree!;

        Assert.Null(ChildRegistry.RegisterFamily(book, world, "one.mod", tree, 30, 0));
        Assert.Null(ChildRegistry.RegisterFamily(book, world, "two.mod", tree, 30, 0));

        Assert.Equal(4, book.Absent.Count);
        Assert.NotEqual(book.Absent["one.mod\nK:m"], book.Absent["two.mod\nK:m"]);
    }

    static string? Register(FamilyBook book, World world, string json, double now)
    {
        var (tree, error) = FamilyTree.Parse(json);
        return tree is null ? error : ChildRegistry.RegisterFamily(book, world, Source, tree, 30, now);
    }

    static string L(World world, CharacterId who) => "L:" + world.LastingIds.GetOrGive(who).Value;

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
