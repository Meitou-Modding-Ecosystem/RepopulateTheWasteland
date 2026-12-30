using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using Xunit;

namespace RepopulateTheWasteland.Tests;

public class GroundBabiesTests
{
    static readonly Vector3 Spot = new(1000, 0, 1000);

    static ItemInstance BabyItem(ulong key = 1) => new() { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(key) };

    static (GroundBabies Ground, FamilyBook Book) Ground()
    {
        var book = new FamilyBook();
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        return (new GroundBabies(book, _ => { }), book);
    }

    /// <summary>
    /// A wild animal of another faction (the test world has no relation table, so every other faction is hostile) at <paramref name="at"/>.
    /// </summary>
    static CharacterId Animal(World world, Vector3 at, bool player = false) =>
        world.Characters.Spawn(new CharacterHot { Position = at }, new CharacterCold
        {
            Name = "Beast",
            IsPlayer = player,
            Faction = player ? world.Players.Factions[0].Index : 99,
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Fighter = new Fighter(null) { IsAnimal = true },
        }, world.Tick);

    /// <summary>
    /// Steps the ground's check once a game second for <paramref name="seconds"/>, at game hour <paramref name="hour"/>.
    /// </summary>
    static void Run(World world, GroundBabies ground, int seconds, double hour = 10)
    {
        for (int s = 0; s <= seconds; s++)
        {
            for (int t = 0; t < 30; t++) world.RunTick();
            ground.Step(world, null, hour, []);
        }
    }

    [Fact]
    public void APredatorInReachEatsTheBabyInAboutTenSeconds()
    {
        using var world = CradlingTests.NewWorld();
        var (ground, book) = Ground();
        world.GroundItems.Drop(BabyItem(), Spot, 0);
        Animal(world, Spot + new Vector3(10, 0, 0));

        Run(world, ground, 5);
        Assert.True(book.Babies[1].Health is > 0 and < GroundBabies.Health);

        Run(world, ground, 6);
        Assert.False(book.Babies.ContainsKey(1));
        Assert.DoesNotContain(world.GroundItems.All, g => Babies.Holds(g.Item.Record));
        Assert.Equal([GroundBabies.Danger.Eaten, GroundBabies.Danger.Devoured], ground.Alerts.Select(a => a.Danger));
    }

    [Fact]
    public void APredatorFarOffIsANearWarningAndEatsNothing()
    {
        using var world = CradlingTests.NewWorld();
        var (ground, book) = Ground();
        world.GroundItems.Drop(BabyItem(), Spot, 0);
        Animal(world, Spot + new Vector3(GroundBabies.NoticeRange - 50, 0, 0));

        Run(world, ground, 0);

        Assert.Equal(GroundBabies.Health, book.Babies[1].Health);
        Assert.Equal(GroundBabies.Danger.Near, Assert.Single(ground.Alerts).Danger);
    }

    [Fact]
    public void NoWarningPastTheNoticeRangeOrForThePlayersOwnAnimal()
    {
        using var world = CradlingTests.NewWorld();
        var (ground, _) = Ground();
        world.GroundItems.Drop(BabyItem(), Spot, 0);
        Animal(world, Spot + new Vector3(GroundBabies.NoticeRange + 50, 0, 0));
        Animal(world, Spot + new Vector3(10, 0, 0), player: true);

        Run(world, ground, 3);

        Assert.Empty(ground.Alerts);
    }

    [Fact]
    public void ABabyTheModLaidOnTheGroundIsSafeForAnHour()
    {
        using var world = CradlingTests.NewWorld();
        var (ground, book) = Ground();
        var item = BabyItem();
        world.GroundItems.Drop(item, Spot, 0);
        Animal(world, Spot + new Vector3(10, 0, 0));

        ground.Step(world, null, 10, [item]);
        Run(world, ground, 3, hour: 10.5);
        Assert.Equal(GroundBabies.Health, book.Babies[1].Health);
        Assert.Empty(ground.Alerts);

        Run(world, ground, 3, hour: 11.01);
        Assert.True(book.Babies[1].Health < GroundBabies.Health);
    }

    [Fact]
    public void ACribHealsAHurtBaby()
    {
        using var world = CradlingTests.NewWorld();
        var (ground, book) = Ground();
        book.Babies[1].Health = 20;
        book.Babies[1].Crib = "crib";

        ground.Step(world, null, 10, []);

        Assert.Equal(GroundBabies.Health, book.Babies[1].Health);
    }

    [Fact]
    public void AnAnimalThatIsNoAnimalOrOfThePlayerIsNoPredator()
    {
        using var world = CradlingTests.NewWorld();
        var person = new CharacterCold { Faction = 99, Medical = new MedicalState([]), Stats = new CharacterStats() };
        var beast = new CharacterCold { Faction = 99, Medical = new MedicalState([]), Stats = new CharacterStats(), Fighter = new Fighter(null) { IsAnimal = true } };
        var pet = new CharacterCold { Faction = 99, IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Fighter = new Fighter(null) { IsAnimal = true } };

        Assert.False(GroundBabies.Predator(world, null, world.Player.Faction, person));
        Assert.True(GroundBabies.Predator(world, null, world.Player.Faction, beast));
        Assert.False(GroundBabies.Predator(world, null, world.Player.Faction, pet));
    }

    [Fact]
    public void ABabysHealthAndSafetyAreSaved()
    {
        var book = new FamilyBook();
        book.Babies[3] = new Baby(3, default, default, 500, "race") { Health = 42.5f, SafeUntil = 612.25 };

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);

        Assert.Equal((42.5f, 612.25), (read.Babies[3].Health, read.Babies[3].SafeUntil));
    }
}
