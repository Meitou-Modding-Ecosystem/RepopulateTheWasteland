using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Baby food: the jars, the Cooking Fire and the kitchens' crafts as records; a baby's belly, going hungry and what it holds back; what a
/// carrier keeps; eating from a carrier's inventory, at a crib and nowhere else; and saving a baby's food.
/// </summary>
public sealed class BabyFoodTests
{
    #region Records

    /// <summary>
    /// A database with each base, the Campfire (unless <paramref name="withCampfire"/> is false) and the game Cooking Stove's crafting work.
    /// </summary>
    static GameDatabase Game(bool withCampfire = true, bool withBases = true)
    {
        static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };
        var file = new FcsFile();
        if (withBases)
        {
            foreach (var food in Ids.BabyFoods)
            {
                var item = Rec(food.Base, FcsRecordType.Item, food.BaseName);
                item.Filenames["mesh"] = $@".\data\items\{food.BaseName}.mesh";
                item.Ints["value"] = 40;
                item.Ints["item function"] = food.BaseName == "Dried Meat" ? 3 : 0;
                item.Floats["weight kg"] = 1;
                file.Records.Add(item);
            }
        }

        if (withCampfire)
        {
            var campfire = Rec(Ids.Campfire, FcsRecordType.Building, Ids.CampfireName);
            campfire.Strings["building category"] = "CAMPING";
            campfire.References["functionality"] = [new FcsReference("20-test", 0, 0, 0)];
            campfire.Instances.Add(new FcsInstance { Id = "node", Target = Ids.UseNode, Position = new Vector3(0, 0, 8), Rotation = Quaternion.Identity });
            file.Records.Add(campfire);
        }

        var stove = Rec(Ids.Kitchens[0], FcsRecordType.BuildingFunctionality, "cooking general");
        stove.Ints["function"] = CraftBench.CraftingFunction;
        stove.References["item crafts"] = [new FcsReference("21-test", 5, 0, 0)];
        file.Records.Add(stove);
        file.Records.Add(Rec("21-test", FcsRecordType.Item, "Stew"));

        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// The records applied as the data phase would.
    /// </summary>
    static GameDatabase Built(GameDatabase game)
    {
        var file = new FcsFile();
        file.Records.AddRange(FoodRecords.Build(game));
        game.Apply(file, Ids.FileName);
        return game;
    }

    [Fact]
    public void EachBaseMakesAJarOfFortyPortionsThatNobodyGrownEats()
    {
        var game = Built(Game());

        foreach (var food in Ids.BabyFoods)
        {
            var jar = game.Find(food.Jar)!;
            var (function, charges) = ItemInfo.FunctionOf(jar);
            Assert.Equal((0, 40f), (function, charges));
            Assert.Equal((2, 2), (jar.GetInt("inventory footprint width"), jar.GetInt("inventory footprint height")));
            var ingredient = Assert.Single(jar.GetReferences("ingredients"));
            Assert.Equal((food.Base, 100), (ingredient.TargetStringId, ingredient.Values.Value0));
            Assert.Equal(FoodRecords.Hours, jar.GetInt("production time"));
            Assert.Equal(Ids.BabyFoodIcon, jar.Filenames["icon"]);
            Assert.False(jar.GetBool("auto icon image"));
            Assert.Equal(food.Name, jar.Name);
            Assert.Equal(1f, ItemInfo.From(jar).Quality);
        }
    }

    [Fact]
    public void TheCookingFireIsTheCampfireCookingEveryJarAndTheKitchensFoodKnownFromTheStart()
    {
        var game = Built(Game());

        var fire = game.Find(Ids.CookingFire)!;
        Assert.Equal(Ids.CookingFireFunction, fire.GetReferences("functionality").Single().TargetStringId);
        Assert.Equal("CAMPING", fire.GetString("building category"));
        Assert.Single(fire.Instances.Values, i => i.Target == Ids.UseNode);

        var bench = CraftBench.From(game, game.Find(Ids.CookingFireFunction)!)!;
        Assert.Equal([.. Ids.BabyFoods.Select(f => f.Jar), "21-test"], bench.Options.Select(o => o.Item));
        Assert.All(bench.Options, o => Assert.Equal((CraftKind.Item, FoodRecords.Batch), (o.Kind, o.Store)));

        var research = Assert.Single(FamilyResearch.Build(game, FoodRecords.Build(game)));
        Assert.Contains(research.References["enable buildings"], r => r.TargetStringId == Ids.CookingFire);
        Assert.Equal(Ids.BabyFoods.Select(f => f.Jar), research.References["enable item"].Select(r => r.TargetStringId));
        Assert.DoesNotContain(FoodRecords.Build(game), r => r.StringId is Ids.DefaultStart or Ids.LowStart);
    }

    [Fact]
    public void TheStoveCooksTheJarsBesideItsOwnFood()
    {
        var game = Built(Game());

        var stove = CraftBench.From(game, game.Find(Ids.Kitchens[0])!)!;
        Assert.Equal(Ids.BabyFoods.Select(f => f.Jar), stove.Options.Select(o => o.Item).Where(Babies.IsFood));
        Assert.Contains("21-test", game.Find(Ids.Kitchens[0])!.GetReferences("item crafts").Select(r => r.TargetStringId));
    }

    [Fact]
    public void WithoutTheCampfireTheJarsAreStillCookedAtTheStove()
    {
        var game = Built(Game(withCampfire: false));

        Assert.Null(game.Find(Ids.CookingFire));
        Assert.Null(game.Find(Ids.CookingFireFunction));
        Assert.NotNull(game.Find(Ids.BabyFoodCactus));
        Assert.False(Assert.Single(FamilyResearch.Build(game, FoodRecords.Build(game))).References.ContainsKey("enable buildings"));
    }

    [Fact]
    public void WithoutTheBasesThereIsNoBabyFood() => Assert.Empty(FoodRecords.Build(Game(withBases: false)));

    [Fact]
    public void TheJarPictureIsCommitted()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        Assert.True(File.Exists(Path.Combine(dir!.FullName, "RepopulateTheWasteland", "items", "icons", Ids.BabyFoodIcon)));
    }

    [Fact]
    public void TheFeedBabiesJobIsListedAndOfferedOnTheCrib()
    {
        Assert.Contains(FeedJob.Number, NumbersTests.Listed());
        var offer = FeedJob.Offer();
        Assert.Equal(Ids.Cribs.Select(c => c.Crib), offer.Buildings);
        Assert.Equal(Meitou.Simulation.Production.ModJobTakers.People, offer.Takers);
        Assert.InRange(offer.Caption.Length, 1, 32);
    }

    #endregion

    #region Hunger

    [Fact]
    public void ABabyIsBornFullAndEatsThirtyPortionsADay()
    {
        var baby = new Baby(1, default, default, 0, "race");
        Assert.Equal((BabyFood.Belly, 0d, false), (baby.Fed, baby.Unfed, baby.Hungry));

        var jar = Jar(40);
        var pantry = Pantry(jar);
        int eaten = 0;
        for (int hour = 0; hour < 24; hour++)
        {
            BabyFood.Digest(baby, 1);
            eaten += BabyFood.Eat(baby, [pantry]);
        }

        Assert.Equal(BabyFood.PerDay, eaten);
        Assert.Equal(10f, jar.Charges);
        Assert.Equal(0d, baby.Unfed);
    }

    [Fact]
    public void TimeHungryHoldsBackGrowing()
    {
        var baby = new Baby(1, default, default, 100, "race") { Fed = 2 };

        Assert.True(BabyFood.Digest(baby, 5));
        Assert.Equal((0d, 3d, true), (baby.Fed, baby.Unfed, baby.Hungry));
        Assert.False(BabyFood.Digest(baby, 4));
        Assert.Equal(107d, baby.GrowsFrom);
        Assert.False(Babies.Ready(baby.GrowsFrom, 100 + 4 * 24, 4));
        Assert.True(Babies.Ready(baby.GrowsFrom, 107 + 4 * 24, 4));
    }

    [Fact]
    public void ABabyEatsTheOpenJarFirstAndTheEmptyJarIsGone()
    {
        var baby = new Baby(1, default, default, 0, "race") { Fed = 0 };
        var open = Jar(3);
        var full = Jar(40);
        var pantry = Pantry(full, open);

        int eaten = BabyFood.Eat(baby, [pantry]);

        Assert.Equal((int)(BabyFood.Belly / BabyFood.PortionHours), eaten);
        Assert.DoesNotContain(open, pantry.All());
        Assert.Equal(40f - (eaten - 3), full.Charges);
        Assert.Equal(BabyFood.Belly, baby.Fed, 6);
    }

    [Fact]
    public void ACarrierKeepsOneBabyAndFiveJars()
    {
        var contents = new Inventory(20, 20);
        var babies = new[] { Baby(1), Baby(2) };
        var jars = Enumerable.Range(0, 7).Select(_ => Jar(40)).ToArray();
        var rock = new ItemInstance { Record = "rock" };
        foreach (var item in babies.Concat(jars).Append(rock)) Assert.True(contents.Add(item));

        var extra = Families.Nursery.Extra(contents);

        Assert.Equal([rock, babies[1], jars[5], jars[6]], extra);
    }

    #endregion

    #region In a world

    [Fact]
    public void ACarriedBabyEatsFromItsCarriersBags()
    {
        using var world = NewWorld();
        var (nursery, book) = Nursery();
        var (_, inventory) = Parent(world, new Vector3(1000, 0, 1000));
        var carrier = new ItemInstance { Record = Ids.BabyCarrier, Width = 2, Height = 2, Contents = new Inventory(7, 5) };
        Assert.True(inventory.AddTo("backpack_attach", carrier));
        var jar = Jar(40);
        Assert.True(carrier.Contents!.Add(Baby(1)));
        Assert.True(carrier.Contents.Add(jar));
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        world.RunTick();

        for (int hour = 0; hour <= 12; hour++) nursery.Check(world, new FamilySettings(), hour, NoAgeUp);

        Assert.Equal(0d, book.Babies[1].Unfed);
        Assert.Equal(40f - 12 / BabyFood.PortionHours, jar.Charges, 3);
    }

    [Fact]
    public void ABabyOnTheGroundGoesHungryAndSaysSo()
    {
        using var world = NewWorld();
        var (nursery, book) = Nursery();
        var (_, inventory) = Parent(world, new Vector3(1000, 0, 1000));
        Assert.True(inventory.Add(Jar(40)));
        world.GroundItems.Drop(Baby(1), new Vector3(1000, 0, 1000), 0);
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        world.RunTick();

        nursery.Check(world, new FamilySettings(), 0, NoAgeUp);
        nursery.Check(world, new FamilySettings(), 10, NoAgeUp);

        Assert.Equal((0d, 2d), (book.Babies[1].Fed, book.Babies[1].Unfed));
        Assert.True(nursery.View.All[1].Hungry);
    }

    [Theory]
    [MemberData(nameof(ChildhoodTests.CribRecords), MemberType = typeof(ChildhoodTests))]
    public void ABabyInACribEatsFromWhoeverStandsAtIt(string record)
    {
        using var world = NewWorld();
        var beds = new Dictionary<string, Inventory>();
        var (nursery, book) = Nursery(beds);
        var site = new BuildSite { Id = "1-zone1.1-INGAME", Record = record, Position = new Vector3(1000, 0, 1000), Complete = true, Materials = [] };
        world.Buildings.Add(site);
        beds[site.Id] = new Inventory(3, 3);
        Assert.True(beds[site.Id].Add(Baby(1)));
        book.Babies[1] = new Baby(1, default, default, 0, "race") { Fed = 0 };
        var (_, far) = Parent(world, new Vector3(2000, 0, 1000));
        Assert.True(far.Add(Jar(40)));
        world.RunTick();

        nursery.Check(world, new FamilySettings(), 0, NoAgeUp);
        Assert.Equal(0d, book.Babies[1].Fed);

        var (_, near) = Parent(world, site.Position + new Vector3(0, 0, 10));
        var jar = Jar(40);
        Assert.True(near.Add(jar));
        world.RunTick();
        nursery.Check(world, new FamilySettings(), 0, NoAgeUp);

        Assert.Equal(BabyFood.Belly, book.Babies[1].Fed, 6);
        Assert.Equal(30f, jar.Charges);
    }

    [Fact]
    public void ABabysFoodIsSaved()
    {
        var book = new FamilyBook();
        book.Babies[3] = new Baby(3, default, default, 500, "race") { Fed = 2.5, Unfed = 7 };

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);

        Assert.Equal((2.5, 7d), (read.Babies[3].Fed, read.Babies[3].Unfed));
    }

    #endregion

    static ItemInstance Jar(float charges) =>
        new() { Record = Ids.BabyFoodGreenfruit, Width = 2, Height = 2, Charges = charges, MaxCharges = FoodRecords.Charges };

    static ItemInstance Baby(ulong key) => new() { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(key) };

    static Inventory Pantry(params ItemInstance[] items)
    {
        var pantry = new Inventory(10, 10);
        foreach (var item in items) Assert.True(pantry.Add(item));
        return pantry;
    }

    static (Nursery Nursery, FamilyBook Book) Nursery(Dictionary<string, Inventory>? beds = null)
    {
        var book = new FamilyBook();
        return (new Nursery(book, null, _ => { }, record => new ItemInstance { Record = record }, (_, site) => beds?.GetValueOrDefault(site)), book);
    }

    [Fact]
    public void AFeederStillWalkingIntoAStoreHasArrivedWithinReach()
    {
        using var world = NewWorld();
        var store = new Vector3(100, 0, 100);
        var (who, _) = Parent(world, store + new Vector3(14, 0, 0));
        world.Characters.TryResolveNext(who, out int slot);
        world.Characters.Next[slot].Task = (byte)CharacterTask.GoTo;

        Assert.True(FeedJob.Arrived(world, slot, store, FeedJob.StoreReach));
        Assert.False(FeedJob.Arrived(world, slot, store + new Vector3(200, 0, 0), FeedJob.StoreReach));
    }

    [Fact]
    public void AFeederOnAnotherFloorHasNotArrived()
    {
        using var world = NewWorld();
        var crib = new Vector3(100, 0, 100);
        var (who, _) = Parent(world, crib + new Vector3(10, 0, 0));
        world.Characters.TryResolveNext(who, out int slot);

        Assert.True(FeedJob.Arrived(world, slot, crib, FeedJob.Reach));
        Assert.False(FeedJob.Arrived(world, slot, crib + new Vector3(0, 35, 0), FeedJob.Reach));
    }

    static bool NoAgeUp(World world, Baby baby, CharacterId who, IReadOnlyList<Vector3> spots) => false;

    static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    static (CharacterId Who, Inventory Inventory) Parent(World world, Vector3 at)
    {
        var inventory = new Inventory();
        var cold = new CharacterCold
        {
            Name = "Parent",
            IsPlayer = true,
            Faction = world.Players.Factions[0].Index,
            Medical = new MedicalState([]),
            Stats = new CharacterStats(),
            Inventory = inventory,
        };
        return (world.Characters.Spawn(new CharacterHot { Position = at }, cold, world.Tick), inventory);
    }
}
