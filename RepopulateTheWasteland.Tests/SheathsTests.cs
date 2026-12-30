using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Weapons hidden while lying in a couple animation or labor (<see cref="Sheaths"/>), and baby food kept by a Feed babies worker
/// (<see cref="JarKeeper"/>).
/// </summary>
public sealed class SheathsTests
{
    const string Katana = "katana", Knife = "knife", Plate = "plate", Stone = "stone";

    sealed class Scene : IDisposable
    {
        public readonly World World;
        public readonly PopulationData Data;
        public readonly List<IReadOnlySet<string>> Built = [];
        public readonly List<CharacterCold> Refreshed = [];
        public readonly Sheaths Sheaths;

        public Scene()
        {
            Data = new PopulationData { Db = Database(), Sites = [], Factions = [] };
            var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
            World = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
                [new MovementSystem(new PathService(ground, true))]);
            Sheaths = new Sheaths(Data, Refreshed.Add, (_, hidden) =>
            {
                Built.Add(hidden);
                return Look();
            });
        }

        /// <summary>
        /// A character wearing <paramref name="records"/> (weapons on the back first, then the hip), with a look of its own.
        /// </summary>
        public CharacterId Person(params string[] records)
        {
            var inventory = new Inventory();
            foreach (string record in records) Assert.True(InventoryCommands.TryEquip(inventory, Data.Items.Create(record)!), record);
            var cold = new CharacterCold
            {
                Name = "Partner", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Inventory = inventory,
                Appearance = Look(),
            };
            return World.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, World.Tick);
        }

        public CharacterCold Cold(CharacterId who) => World.Characters.Cold(who.Slot)!;

        public void Dispose() => World.Dispose();
    }

    static CharacterAppearance Look() => new() { Race = GameRecord.Synthetic("1-test", FcsRecordType.Race, "Test race") };

    static GameDatabase Database()
    {
        var file = new FcsFile();
        file.Records.Add(Record(Katana, FcsRecordType.Weapon, AttachSlot.Weapon));
        file.Records.Add(Record(Knife, FcsRecordType.Weapon, AttachSlot.Weapon));
        file.Records.Add(Record(Plate, FcsRecordType.Armour, AttachSlot.Body));
        file.Records.Add(Record(Stone, FcsRecordType.Item, AttachSlot.None));
        file.Records.Add(Record(Ids.BabyFoods[0].Jar, FcsRecordType.Item, AttachSlot.None));
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    static FcsRecord Record(string id, FcsRecordType type, AttachSlot slot)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = id, RecordType = type };
        record.Ints["slot"] = (int)slot;
        record.Ints["inventory footprint width"] = 2;
        record.Ints["inventory footprint height"] = 2;
        return record;
    }

    #region Weapons

    [Fact]
    public void ThePinnedEngineCanHideWornPlaces()
    {
        // A failure here means the engine's internal look builder (CharacterAssembly.BuildLook) changed its signature: weapons show again.
        Assert.True(Sheaths.Works);
    }

    [Fact]
    public void ALyingPartnerIsDrawnWithoutTheirWeaponsWhichStayWorn()
    {
        using var scene = new Scene();
        var who = scene.Person(Plate, Katana, Knife);
        var cold = scene.Cold(who);

        scene.Sheaths.Keep(scene.World, [who]);

        Assert.True(scene.Sheaths.Bare(who));
        Assert.NotNull(cold.OwnAppearance);
        Assert.Equal(["back", "hip"], scene.Built.Single().Order(StringComparer.Ordinal));
        Assert.Equal(3, cold.Inventory!.Items.Count(i => i.Section is "back" or "hip" or "armour"));
    }

    [Fact]
    public void ThePlayersOwnHiddenSlotsStayHidden()
    {
        using var scene = new Scene();
        var who = scene.Person(Plate, Katana);
        scene.Cold(who).HiddenSlots = ["armour"];

        Assert.Equal(["armour", "back", "hip"], Sheaths.Hidden(scene.Cold(who)).Order(StringComparer.Ordinal));
        scene.Sheaths.Keep(scene.World, [who]);
        Assert.Contains("armour", scene.Built.Single());
    }

    [Fact]
    public void TheBareLookIsBuiltOnceUntilTheEngineRebuildsTheirLook()
    {
        using var scene = new Scene();
        var who = scene.Person(Katana);

        scene.Sheaths.Keep(scene.World, [who]);
        scene.Sheaths.Keep(scene.World, [who]);
        Assert.Single(scene.Built);

        // Their gear changed: the engine gave them a new look, so the bare one is built again from it.
        scene.Cold(who).Appearance = Look();
        scene.Cold(who).OwnAppearance = null;
        scene.Sheaths.Keep(scene.World, [who]);
        Assert.Equal(2, scene.Built.Count);
        Assert.NotNull(scene.Cold(who).OwnAppearance);
    }

    [Fact]
    public void GettingUpGivesThePlayersLookBack()
    {
        using var scene = new Scene();
        var who = scene.Person(Katana);
        scene.Sheaths.Keep(scene.World, [who]);

        scene.Sheaths.Keep(scene.World, []);

        Assert.False(scene.Sheaths.Bare(who));
        Assert.Same(scene.Cold(who), Assert.Single(scene.Refreshed));
    }

    [Fact]
    public void ALookTheEngineRebuiltMeanwhileIsLeftAlone()
    {
        using var scene = new Scene();
        var who = scene.Person(Katana);
        scene.Sheaths.Keep(scene.World, [who]);
        scene.Cold(who).OwnAppearance = null;

        scene.Sheaths.Keep(scene.World, []);

        Assert.Empty(scene.Refreshed);
    }

    [Fact]
    public void SomeoneWithoutWeaponsKeepsTheirLook()
    {
        using var scene = new Scene();
        var who = scene.Person(Plate);

        scene.Sheaths.Keep(scene.World, [who]);

        Assert.False(scene.Sheaths.Bare(who));
        Assert.Empty(scene.Built);
        Assert.Null(scene.Cold(who).OwnAppearance);
    }

    #endregion

    #region Baby food

    [Fact]
    public void ThePinnedEngineTakesTheJarKeeper()
    {
        var filter = Assert.IsAssignableFrom<IDitchItemFilter>(JarKeeper.Filter());

        // It answers the filter only: no tick phase of its own runs.
        var map = filter.GetType().GetInterfaceMap(typeof(ITickSystem));
        Assert.DoesNotContain(map.TargetMethods, m => m.DeclaringType == filter.GetType());
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void AFeedBabiesWorkerKeepsTheirBabyFood(bool feeds, bool jar, bool kept)
    {
        using var scene = new Scene();
        var who = scene.Person();
        if (feeds) scene.Cold(who).Jobs.Add(new PermaJob(FeedJob.Type, "crib"));
        var item = scene.Data.Items.Create(jar ? Ids.BabyFoods[0].Jar : Stone)!;
        var filter = (IDitchItemFilter)JarKeeper.Filter()!;

        Assert.Equal(kept, filter.Keeps(scene.World, new DitchItemAsk(scene.World.Tick, who, DitchKind.Resources, item)));
    }

    #endregion
}
