using System.Numerics;
using System.Text.Json;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A grown carrier standing idle rocks the baby they carry: the clips come in, loop and go out, and the baby shows in their arms only while
/// they rock it.
/// </summary>
public sealed class CradlingTests
{
    const float Tick = 0.05f;
    const string Mesh = "baby_held.mesh?baby_d.dds";

    [Fact]
    public void AnIdleCarrierRaisesTheirArmsThenRocksTheBaby()
    {
        var start = Cradling.Next(null, true, Mesh, 100, () => true, Tick);

        Assert.Equal(new Cradling.Cradle(Cradling.Phase.In, 100 + Cradling.Ticks(Cradling.InSeconds, Tick), Mesh), start);
        Assert.Equal(start, Cradling.Next(start, true, Mesh, start!.Until, () => true, Tick));
        var hold = Cradling.Next(start, true, Mesh, start.Until + 1, () => true, Tick);
        Assert.Equal(new Cradling.Cradle(Cradling.Phase.Hold, long.MaxValue, Mesh), hold);
        Assert.Equal(hold, Cradling.Next(hold, true, Mesh, 1_000_000, () => true, Tick));
    }

    [Fact]
    public void TheArmsComeDownOnceTheBabyLeavesThemAndThenTheCradlingEnds()
    {
        var hold = new Cradling.Cradle(Cradling.Phase.Hold, long.MaxValue, Mesh);

        var lower = Cradling.Next(hold, true, null, 500, () => true, Tick);
        Assert.Equal(new Cradling.Cradle(Cradling.Phase.Out, 500 + Cradling.Ticks(Cradling.OutSeconds, Tick), Mesh), lower);
        Assert.Equal(lower, Cradling.Next(lower, true, Mesh, lower!.Until, () => true, Tick));
        Assert.Null(Cradling.Next(lower, true, Mesh, lower.Until + 1, () => true, Tick));

        var rising = new Cradling.Cradle(Cradling.Phase.In, 600, Mesh);
        Assert.Equal(Cradling.Phase.Out, Cradling.Next(rising, true, null, 590, () => true, Tick)!.Phase);
    }

    [Fact]
    public void AnythingButStandingIdleEndsItAtOnce()
    {
        foreach (var phase in Enum.GetValues<Cradling.Phase>())
            Assert.Null(Cradling.Next(new Cradling.Cradle(phase, 900, Mesh), false, Mesh, 100, () => true, Tick));
    }

    [Fact]
    public void NobodyCradlesWithoutABabyOrTheClips()
    {
        Assert.Null(Cradling.Next(null, true, null, 100, () => true, Tick));
        Assert.Null(Cradling.Next(null, true, Mesh, 100, () => false, Tick));
        Assert.Null(Cradling.Next(null, false, Mesh, 100, () => true, Tick));
    }

    [Fact]
    public void ABabySwappedWhileRockingShowsInTheArms()
    {
        var hold = new Cradling.Cradle(Cradling.Phase.Hold, long.MaxValue, Mesh);

        Assert.Equal(hold with { Mesh = "other" }, Cradling.Next(hold, true, "other", 100, () => true, Tick));
    }

    [Fact]
    public void OnlyAStillCharacterOnTheirFeetWithNothingElseToDoIsIdle()
    {
        Assert.True(Cradling.Idle(true, true, false, false, false, false, null));
        Assert.True(Cradling.Idle(true, true, false, false, false, false, Cradling.Hold));
        Assert.False(Cradling.Idle(false, true, false, false, false, false, null));
        Assert.False(Cradling.Idle(true, false, false, false, false, false, null));
        Assert.False(Cradling.Idle(true, true, true, false, false, false, null));
        Assert.False(Cradling.Idle(true, true, false, true, false, false, null));
        Assert.False(Cradling.Idle(true, true, false, false, true, false, null));
        Assert.False(Cradling.Idle(true, true, false, false, false, true, null));
        Assert.False(Cradling.Idle(true, true, false, false, false, false, "rtw_labor"));
    }

    [Theory]
    [InlineData(Ids.Newborn, "repopulatethewasteland_baby_basket")]
    [InlineData(Ids.NewbornTengu, "repopulatethewasteland_baby_tengu")]
    [InlineData(Ids.NewbornNinja, "repopulatethewasteland_baby_ninja")]
    public void EachLookIsHeldAsItsOwnHeldMeshWithItsOwnTexture(string item, string stem) =>
        Assert.Equal(stem + "_held.mesh?" + stem + "_d.dds", Ids.HeldMesh(item));

    [Fact]
    public void EveryBabyModelHasAHeldImportAsLongAsThePlacementWasFittedFor()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RepopulateTheWasteland", "ItemModels");
        foreach (var (_, mesh, _, _) in Ids.Newborns)
        {
            string model = mesh["repopulatethewasteland_".Length..^".mesh".Length].Replace('_', '-');
            using var spec = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, model + ".json")));
            Assert.Equal(0.43f, spec.RootElement.GetProperty("held").GetSingle(), 3);
        }
    }

    [Fact]
    public void AGrownCarrierRocksTheBabyInTheirArmsAndPutsItAway()
    {
        using var world = NewWorld();
        var (cradling, _) = New();
        var (who, inventory) = Carrier(world);
        var baby = new ItemInstance { Record = Ids.NewbornNinja, Width = 3, Height = 3, ModTag = Babies.Tag(1) };
        Assert.True(inventory.Add(baby));
        var cold = world.Characters.Cold(who.Slot)!;

        Run(world, cradling, 1);
        Assert.Equal(Cradling.In, cold.ModClip?.Name);
        Assert.Empty(cold.BoneMeshes);

        Run(world, cradling, (int)Cradling.Ticks(Cradling.InSeconds, world.TickSeconds) + 1);
        Assert.Equal(Cradling.Hold, cold.ModClip?.Name);
        var held = Assert.Single(cold.BoneMeshes);
        Assert.Equal(new BoneMesh(Cradling.Key, Ids.HeldMesh(Ids.NewbornNinja), Cradling.Bone, Cradling.Offset, Cradling.Turn), held);

        Assert.True(inventory.Remove(baby));
        Run(world, cradling, 1);
        Assert.Equal(Cradling.Out, cold.ModClip?.Name);
        Assert.Empty(cold.BoneMeshes);

        Run(world, cradling, (int)Cradling.Ticks(Cradling.OutSeconds, world.TickSeconds) + 1);
        Assert.Null(cold.ModClip);
        Assert.Empty(cradling.Cradles);
    }

    [Fact]
    public void ABabyInTheCarrierIsNotRocked()
    {
        using var world = NewWorld();
        var (cradling, _) = New();
        var (who, inventory) = Carrier(world);
        var carrier = new ItemInstance { Record = Ids.BabyCarrier, Section = "backpack_attach", Contents = new Inventory(7, 5) };
        inventory.Items.Add(carrier);
        Assert.True(carrier.Contents!.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(1) }));

        Run(world, cradling, 3);

        Assert.Null(world.Characters.Cold(who.Slot)!.ModClip);
        Assert.Empty(cradling.Cradles);
    }

    [Fact]
    public void AnOrderEndsTheRockingAtOnceAndLeavesNoBabyInTheArms()
    {
        using var world = NewWorld();
        var (cradling, _) = New();
        var (who, inventory) = Carrier(world);
        Assert.True(inventory.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(1) }));
        var cold = world.Characters.Cold(who.Slot)!;
        Run(world, cradling, (int)Cradling.Ticks(Cradling.InSeconds, world.TickSeconds) + 2);
        Assert.Equal(Cradling.Hold, cold.ModClip?.Name);

        world.Characters.Next[who.Slot].Task = (byte)CharacterTask.GoTo;
        cradling.Step(world);

        Assert.Null(cold.ModClip);
        Assert.Empty(cold.BoneMeshes);
        Assert.Empty(cradling.Cradles);
    }

    [Fact]
    public void AnotherClipIsLeftAlone()
    {
        using var world = NewWorld();
        var (cradling, _) = New();
        var (who, inventory) = Carrier(world);
        Assert.True(inventory.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(1) }));
        var cold = world.Characters.Cold(who.Slot)!;
        var labor = new Meitou.Simulation.Carriers.ModClip("rtw_labor", long.MaxValue);
        cold.ModClip = labor;

        Run(world, cradling, 40);

        Assert.Equal(labor, cold.ModClip);
        Assert.Empty(cradling.Cradles);
    }

    [Fact]
    public void AGrowingChildOrAnotherModsChildCarryingABabyDoesNotCradleIt()
    {
        using var world = NewWorld();
        var (cradling, book) = New();
        var (child, inventory) = Carrier(world);
        Assert.True(inventory.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(1) }));
        var id = world.LastingIds.GetOrGive(child);
        book.Lineages[id] = new Lineage(id, new LastingId(90), new LastingId(91), 0);
        var (registered, bag) = Carrier(world);
        Assert.True(bag.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(2) }));
        book.Outside.Add(world.LastingIds.GetOrGive(registered));

        Run(world, cradling, 40);

        Assert.Empty(cradling.Cradles);
        Assert.Null(world.Characters.Cold(child.Slot)!.ModClip);
        Assert.Null(world.Characters.Cold(registered.Slot)!.ModClip);
    }

    static void Run(World world, Cradling cradling, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.RunTick();
            cradling.Refresh(world);
            cradling.Step(world);
        }
    }

    static (Cradling Cradling, FamilyBook Book) New()
    {
        var book = new FamilyBook();
        return (new Cradling(book, (_, _, _) => true), book);
    }

    internal static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    internal static (CharacterId Who, Inventory Inventory) Carrier(World world)
    {
        var inventory = new Inventory();
        var cold = new CharacterCold
        {
            Name = "Carrier",
            IsPlayer = true,
            Faction = world.Players.Factions[0].Index,
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = inventory,
        };
        return (world.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, world.Tick), inventory);
    }
}
