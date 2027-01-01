using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Children from outside this mod (<see cref="OutsideChildren"/>): whatever sign another mod leaves that a character may be a child makes it
/// one, so it can't pair, and a couple or pregnancy it is in does nothing more.
/// </summary>
public sealed class OutsideChildrenTests
{
    /// <summary>
    /// Child races, race ids and child body meshes are told by their names, written any way; grown races, and words that only hold the
    /// letters, are not.
    /// </summary>
    [Theory]
    [InlineData("Greenlander Child", true)]
    [InlineData("ShekChild", true)]
    [InlineData("ShekChild_F_Mesh.mesh", true)]
    [InlineData("12-ChildrenOfKenshi.mod", true)]
    [InlineData("Scorchlander infant", true)]
    [InlineData("Hive Baby", true)]
    [InlineData("Shek Kid", true)]
    [InlineData("ShekKid", true)]
    [InlineData("Young Greenlander", true)]
    [InlineData("Teen Scorchlander", true)]
    [InlineData("Greenlander", false)]
    [InlineData("Shek", false)]
    [InlineData("Hive Prince", false)]
    [InlineData("Skeleton", false)]
    [InlineData("Kidney Thief", false)]
    [InlineData("Youngster", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ChildNamesAreTold(string? name, bool child) => Assert.Equal(child, OutsideChildren.NamesAChild(name));

    /// <summary>
    /// The marks Children of Kenshi's original scripts left in a look count while they say carried or growing, and stop once it is marked grown;
    /// a look without them says nothing.
    /// </summary>
    [Fact]
    public void GrowthMarksCountUntilGrown()
    {
        Assert.False(OutsideChildren.GrowthMarks(Look()));
        Assert.True(OutsideChildren.GrowthMarks(Look(bools: [("CKBloodlinesActive", true)])));
        Assert.True(OutsideChildren.GrowthMarks(Look(strings: [("GrowthRaceKey", "Greenlander")])));
        Assert.False(OutsideChildren.GrowthMarks(Look(strings: [("GrowthRaceKey", "")])));
        Assert.True(OutsideChildren.GrowthMarks(Look(bools: [("CKBloodlinesReleased", true)])));
        Assert.False(OutsideChildren.GrowthMarks(Look(bools: [("CKBloodlinesReleased", true), ("GrowthMature", true)])));
        Assert.False(OutsideChildren.GrowthMarks(Look(bools: [("CKBloodlinesActive", false)])));
    }

    /// <summary>
    /// Each sign on its own makes a child: growth marks, a Happy Families child template (for good, as it keeps their age to itself) or a child
    /// race; a child race marked grown does not, and a grown character with none of them is grown.
    /// </summary>
    [Fact]
    public void EachSignMakesAChild()
    {
        Assert.Equal(OutsideChildren.Reason.None, OutsideChildren.Of(Look(), "Greenlander", "1-gamedata.base", "male.mesh", "Drifter"));
        Assert.Equal(OutsideChildren.Reason.None, OutsideChildren.Of(null, null, null, null, null));
        Assert.Equal(OutsideChildren.Reason.GrowthMarks,
            OutsideChildren.Of(Look(strings: [("GrowthRaceKey", "Shek")]), "Shek", "1-gamedata.base", "shek.mesh", "Drifter"));
        Assert.Equal(OutsideChildren.Reason.HappyFamilies, OutsideChildren.Of(Look(), "Greenlander", "1-gamedata.base", "male.mesh", "HF_RandomGreenlander"));
        Assert.Equal(OutsideChildren.Reason.ChildRace, OutsideChildren.Of(Look(), "Greenlander Child", "5-kids.mod", "male.mesh", "Drifter"));
        Assert.Equal(OutsideChildren.Reason.ChildRace, OutsideChildren.Of(null, "Shek", "1-gamedata.base", "ShekChild_M_Mesh.mesh", null));
        Assert.Equal(OutsideChildren.Reason.None,
            OutsideChildren.Of(Look(bools: [("GrowthMature", true)]), "ShekChild", "12-ChildrenOfKenshi.mod", "shek.mesh", "Drifter"));
    }

    /// <summary>
    /// A character in the world counts by its race, and by Children of Kenshi's own answer when that mod runs (asked by reflection, as here
    /// through a stand-in with its name); one that neither calls a child is grown.
    /// </summary>
    [Fact]
    public void TheWorldsCharactersAreAsked()
    {
        var world = NewWorld();
        var grown = Spawn(world, "Greenlander");
        var smallRace = Spawn(world, "Greenlander Child");
        var cokChild = Spawn(world, "Greenlander");
        MeitouChildrenOfKenshi.ChildrenApi.Children.Add(cokChild);
        try
        {
            Assert.Equal(OutsideChildren.Reason.None, OutsideChildren.Of(world, grown, _ => null));
            Assert.Equal(OutsideChildren.Reason.ChildRace, OutsideChildren.Of(world, smallRace, _ => null));
            Assert.Equal(OutsideChildren.Reason.ChildrenOfKenshi, OutsideChildren.Of(world, cokChild, _ => null));
            Assert.Equal(OutsideChildren.Reason.HappyFamilies, OutsideChildren.Of(world, grown, _ => "HF_RandomGreenlander"));
        }
        finally
        {
            MeitouChildrenOfKenshi.ChildrenApi.Children.Remove(cokChild);
        }
    }

    /// <summary>
    /// Children of Kenshi's pregnancies are read through its API's <c>IsPregnant</c> (version 2), by reflection as here through the stand-in.
    /// </summary>
    [Fact]
    public void ChildrenOfKenshisPregnanciesAreAsked()
    {
        var world = NewWorld();
        var (mum, other) = (Spawn(world, "Greenlander"), Spawn(world, "Greenlander"));
        MeitouChildrenOfKenshi.ChildrenApi.Pregnant.Add(mum);
        try
        {
            Assert.True(OutsideChildren.ChildrenOfKenshiPregnant(world, mum));
            Assert.False(OutsideChildren.ChildrenOfKenshiPregnant(world, other));
        }
        finally
        {
            MeitouChildrenOfKenshi.ChildrenApi.Pregnant.Remove(mum);
        }
    }

    /// <summary>
    /// A child from outside can't be paired either way, and a couple already holding one counts as not grown, so it lies together, plays and
    /// tries for nothing; once no sign says so any longer the pair can be paired again.
    /// </summary>
    [Fact]
    public void AnOutsideChildIsInNoCouple()
    {
        var book = new FamilyBook();
        var a = new LastingId(1);
        var b = new LastingId(2);
        Assert.True(book.Pair(a, b));
        var couple = Assert.Single(book.Couples);

        book.Outside.Add(b);
        Assert.True(book.IsChild(b));
        Assert.False(book.BothGrown(couple));
        book.Unpair(a, b);
        Assert.False(book.Pair(a, b));
        Assert.False(book.Pair(b, a));

        book.Outside.Clear();
        Assert.True(book.Pair(a, b));
    }

    static FcsRecord Look((string Key, bool Value)[]? bools = null, (string Key, string Value)[]? strings = null)
    {
        var look = new FcsRecord { StringId = "look", Name = "look", RecordType = FcsRecordType.Character };
        foreach (var (key, value) in bools ?? []) look.Bools[key] = value;
        foreach (var (key, value) in strings ?? []) look.Strings[key] = value;
        return look;
    }

    static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    static CharacterId Spawn(World world, string race)
    {
        var cold = new CharacterCold
        {
            Name = "Someone",
            IsPlayer = true,
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Race = new RaceData { StringId = "1-" + race, Name = race },
        };
        return world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick);
    }
}
