using System.Collections.Frozen;
using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A baby's first stage: the Baby item, carrier and crib records, the baby's tag, readiness, the crib's rows and bars, drawing the baby in its
/// crib, saving babies, and in a world: the birth, carriers holding only a baby, games saved when the carrier was the baby or when a crib had no
/// inventory, and putting a baby in a crib's inventory and taking it out.
/// </summary>
public sealed class ChildhoodTests
{
    #region Records

    /// <summary>
    /// A database with the Scavenger's Basket and the Bread (unless <paramref name="withBasket"/> is false), the Clothing Bench's function and
    /// Clothing Manufacture (unless <paramref name="withBench"/> is false), a bed functionality, the game Bed and, with
    /// <paramref name="withCribLook"/>, the crib's imported look.
    /// </summary>
    static GameDatabase Game(bool withBasket = true, bool withBench = true, bool withCribLook = false, bool withBabyModels = false)
    {
        static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };
        var bed = Rec(Ids.GameBed, FcsRecordType.Building, Ids.GameBedName);
        bed.References["functionality"] = [new FcsReference("10-test", 0, 0, 0)];
        bed.References["parts"] = [new FcsReference("11-test", 0, 100, 0)];
        bed.Ints["build materials"] = 4;
        bed.Instances.Add(new FcsInstance { Id = "bednode", Target = Ids.UseNode, Position = new Vector3(0, 0, 12), Rotation = Quaternion.Identity });
        var file = new FcsFile();
        file.Records.AddRange([Rec("10-test", FcsRecordType.BuildingFunctionality, "Bed"), bed]);
        if (withCribLook)
        {
            foreach (var (_, lookId, _, _) in Ids.Cribs)
            {
                var look = Rec(lookId, FcsRecordType.Building, "Crib model");
                look.References["parts"] = [new FcsReference(Part(lookId), 0, 100, 0)];
                look.Ints["build materials"] = 5;
                file.Records.Add(look);
            }
        }

        if (withBabyModels)
        {
            foreach (var (_, _, material, _) in Ids.Newborns) file.Records.Add(Rec(material, FcsRecordType.MaterialSpecsClothing, "Baby model"));
        }

        if (withBasket)
        {
            var basket = Rec(Ids.ScavengersBasket, FcsRecordType.Container, Ids.ScavengersBasketName);
            basket.Ints["value"] = 250;
            basket.Ints["slot"] = 12;
            basket.References["material"] = [new FcsReference("12-test", 0, 0, 0)];
            file.Records.Add(basket);
            var bread = Rec(Ids.Bread, FcsRecordType.Item, Ids.BreadName);
            bread.Filenames["mesh"] = @".\data\items\misc\bread.mesh";
            bread.Filenames["physics file"] = @".\data\items\misc\bread.XML";
            bread.Ints["item function"] = 3;
            bread.Ints["inventory footprint width"] = 3;
            bread.Ints["value"] = 300;
            bread.Floats["charges"] = 60;
            bread.Floats["icon zoom"] = 0.87f;
            bread.Floats["weight kg"] = 0.5f;
            bread.References["material"] = [new FcsReference("13-test", 0, 0, 0)];
            bread.References["ingredients"] = [new FcsReference("14-test", 0, 0, 0)];
            file.Records.Add(bread);
        }

        if (withBench)
        {
            var bench = Rec(Ids.ClothingBenchFunction, FcsRecordType.BuildingFunctionality, "Clothing Bench");
            bench.References["backpack crafts"] = [new FcsReference("15-test", 0, 0, 0)];
            var lesson = Rec(Ids.ClothingManufacture, FcsRecordType.Research, "Clothing Manufacture");
            lesson.References["enable backpack"] = [new FcsReference("15-test", 0, 0, 0)];
            file.Records.AddRange([bench, lesson]);
        }

        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// A child aged up at a crib stands first right in front of it, whichever way the crib is turned, then on any open side round it out to 6 m,
    /// and last beside its carer.
    /// </summary>
    [Fact]
    public void AnAgedUpChildFindsGroundRoundTheCrib()
    {
        var crib = new Vector3(100, 0, 100);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var carer = new Vector3(300, 0, 300);
        var spots = Babies.SpotsAround(crib, turn, carer);

        var front = Vector3.Transform(Vector3.UnitZ, turn);
        Assert.True(Vector3.Dot(Vector3.Normalize(spots[0] - crib), front) > 0.99f);
        Assert.All(spots.SkipLast(1), s => Assert.InRange(Vector2.Distance(new(s.X, s.Z), new(crib.X, crib.Z)), Babies.CribHalfDepth, 60.01f));
        Assert.Equal(carer, spots[^1]);

        var westOnly = FamilySystem.FirstWalkable(spots, (x, z) => x < crib.X - 30);
        Assert.NotNull(westOnly);
        Assert.True(westOnly.Value.X < crib.X - 30);
        Assert.Equal(carer, FamilySystem.FirstWalkable(spots, (x, z) => x > 200));
        Assert.Null(FamilySystem.FirstWalkable(spots, (x, z) => false));
    }

    /// <summary>
    /// A carer walks to the crib's interaction point on their own side, clear of the crib and within its reach.
    /// </summary>
    [Fact]
    public void ACarerWalksToTheNearerSideOfTheCrib()
    {
        var crib = new Vector3(0, 0, 0);
        var node = Babies.NodeNearest(crib, Quaternion.Identity, new Vector3(0, 0, -200));

        Assert.True(node.Z < -Babies.CribHalfDepth);
        Assert.True(Babies.InReach(node, crib));
    }

    /// <summary>
    /// The records applied as the data phase would.
    /// </summary>
    static GameDatabase Built(GameDatabase game)
    {
        var file = new FcsFile();
        file.Records.AddRange(ChildhoodRecords.Build(game));
        game.Apply(file, Ids.FileName);
        return game;
    }

    [Fact]
    public void ABabyShowsNoQuality()
    {
        var game = Built(Game());

        Assert.All(Ids.Newborns, n => Assert.Equal(1f, ItemInfo.From(game.Find(n.Item)!).Quality));
    }

    [Theory]
    [InlineData("Wolfkin child", "Wolfkin child", "Wolfkin", "Wolfkin")]
    [InlineData("Ana", "Wolfkin child", "Wolfkin", null)]
    [InlineData("Wolfkin child", "Wolfkin child", "", null)]
    public void AGrownChildTakesItsRacesNameUnlessThePlayerNamedIt(string name, string record, string race, string? grown) =>
        Assert.Equal(grown, FamilySystem.GrownName(name, record, race));

    [Theory]
    [InlineData("Shek child", "Shek child", "Ruka", "Ruka")]
    [InlineData("Ana", "Shek child", "Ruka", null)]
    [InlineData("Shek child", "Shek child", null, null)]
    [InlineData("Shek child", "Shek child", "", null)]
    public void AChildWhoStandsUpTakesARandomNameUnlessItHasOne(string name, string record, string? picked, string? expected)
    {
        ulong asked = 0;
        Assert.Equal(expected, FamilySystem.ChildName(name, record, roll => { asked = roll; return picked; }, 42));
        if (name == record) Assert.Equal(42ul, asked);
    }

    [Theory]
    [InlineData("  Ruka ", "Shek child", "Ruka")]
    [InlineData("Ruka", "Ruka", null)]
    [InlineData("   ", "Ruka", null)]
    [InlineData(null, "Ruka", null)]
    public void TheBirthPopUpRenamesOnlyToANewNonEmptyName(string? typed, string current, string? given) =>
        Assert.Equal(given, RepopulateTheWasteland.Ui.FamilyUi.NameToGive(typed, current));

    /// <summary>
    /// A child halfway grown from a toddler height of 55 to 100 and a stomach of 135 to 100.
    /// </summary>
    static Lineage Halfway() => new(new(1), new(2), new(3), 0)
    {
        StartHeight = 55, AdultHeight = 100, Shown = 0.5f, Body = { ["Stomach"] = (135, 100) },
    };

    static FcsRecord LookWith(float height, float stomach)
    {
        var look = new FcsRecord { StringId = "look", RecordType = FcsRecordType.CharacterAppearance };
        look.Floats[Inheritance.HeightSlider] = height;
        look.Floats["Stomach"] = stomach;
        look.Floats["Jaw"] = 100;
        return look;
    }

    [Fact]
    public void AnEditedChildIsShownAtItsGrowingSize()
    {
        var now = ToddlerEdits.Now(Halfway(), LookWith(120, 80));

        Assert.Equal(77.5f, now.Floats[Inheritance.HeightSlider]);
        Assert.Equal(117.5f, now.Floats["Stomach"]);
        Assert.Equal(100, now.Floats["Jaw"]);
    }

    [Fact]
    public void RandomizingAChildChangesTheLookItGrowsUpToNotItsSize()
    {
        var line = Halfway();

        // The editor showed the child clamped to the grown limits (height 80, stomach 117.5); the player randomized the height only.
        ToddlerEdits.Retarget(line, LookWith(112, 117.5f), LookWith(80, 117.5f));

        Assert.Equal(112, line.AdultHeight);
        Assert.Equal(55, line.StartHeight);
        Assert.Equal((135f, 100f), line.Body["Stomach"]);
        Assert.True(ToddlerEdits.Now(line, LookWith(112, 117.5f)).Floats[Inheritance.HeightSlider] < 100);
    }

    [Fact]
    public void ResettingOrOnlyRenamingAChildLeavesItsGrownLook()
    {
        var line = Halfway();

        ToddlerEdits.Retarget(line, LookWith(80, 117.5f), LookWith(80, 117.5f));

        Assert.Equal(100, line.AdultHeight);
        Assert.Equal((135f, 100f), line.Body["Stomach"]);
    }

    [Fact]
    public void WithoutTheEditorsLimitsAnEditedChildOnlyKeepsItsSize()
    {
        var line = Halfway();

        ToddlerEdits.Retarget(line, LookWith(112, 90), null);

        Assert.Equal(100, line.AdultHeight);
        Assert.Equal((135f, 100f), line.Body["Stomach"]);
    }

    [Fact]
    public void TheLogNamesACharacterWithItsId()
    {
        using var world = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false },
            new OpenGroundWalkability((_, _) => WorldWater.Height + 100), []);
        var who = world.Characters.Spawn(new CharacterHot(), new CharacterCold { Name = "Invex", Medical = new MedicalState([]), Stats = new CharacterStats() },
            world.Tick);
        var id = world.LastingIds.GetOrGive(who);

        Assert.Equal($"Invex ({id.Value})", LogName.Of(world, id));
        Assert.Equal("12345", LogName.Of(world, new LastingId(12345)));
    }

    [Fact]
    public void TheCarrierIsTheBasketWorthNothing()
    {
        var carrier = Built(Game()).Find(Ids.BabyCarrier)!;

        Assert.Equal(FcsRecordType.Container, carrier.Type);
        Assert.Equal("Baby Carrier", carrier.Name);
        Assert.Equal(0, carrier.Ints["value"]);
        Assert.Equal(12, carrier.Ints["slot"]);
    }

    [Fact]
    public void TheCarrierIsWornAsItsOwnModel()
    {
        var game = Built(Game());
        var carrier = game.Find(Ids.BabyCarrier)!;
        var look = game.Find(Ids.BabyCarrierLook)!;

        Assert.Equal((@".\mods\RepopulateTheWasteland\items\carrier\rtw_baby_carrier_male.mesh", @".\mods\RepopulateTheWasteland\items\carrier\rtw_baby_carrier_female.mesh"),
            (carrier.Filenames["mesh"], carrier.Filenames["mesh female"]));
        Assert.Equal(Ids.BabyCarrierLook, carrier.GetReferences("material").Single().TargetStringId);
        Assert.Equal(FcsRecordType.MaterialSpecsClothing, look.Type);
        Assert.Equal((Ids.BabyCarrierTexture, Ids.BabyCarrierNormals), (look.Filenames["texture map"], look.Filenames["normal map"]));
        Assert.All(new[] { Ids.BabyCarrierMesh, Ids.BabyCarrierMeshFemale, Ids.BabyCarrierTexture, Ids.BabyCarrierNormals },
            path => Assert.True(File.Exists(Path.Combine(ModItems(), "..", "..", path[@".\mods\".Length..].Replace('\\', '/'))), path));
    }

    /// <summary>
    /// The mod's items folder in the repo, which the package ships as it is.
    /// </summary>
    static string ModItems([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "RepopulateTheWasteland", "items");

    [Fact]
    public void TheCarrierHasRoomForOneBabyAndFiveJars()
    {
        var carrier = Built(Game()).Find(Ids.BabyCarrier)!;
        var grid = new Inventory(carrier.Ints["storage size width"], carrier.Ints["storage size height"]);

        Assert.Equal((7, 5), (grid.Width, grid.Height));
        Assert.True(grid.Add(new ItemInstance { Record = Ids.Newborn, Width = 3, Height = 3 }));
        for (int i = 0; i < Babies.CarrierFood; i++)
            Assert.True(grid.Add(new ItemInstance { Record = Ids.BabyFoodCactus, Width = FoodRecords.Footprint, Height = FoodRecords.Footprint }));
    }

    [Fact]
    public void TheClothingBenchMakesTheCarrierOnceClothingManufactureIsDone()
    {
        var game = Built(Game());

        Assert.Equal(["15-test", Ids.BabyCarrier], game.Find(Ids.ClothingBenchFunction)!.GetReferences("backpack crafts").Select(r => r.TargetStringId));
        Assert.Equal(["15-test", Ids.BabyCarrier], game.Find(Ids.ClothingManufacture)!.GetReferences("enable backpack").Select(r => r.TargetStringId));
    }

    [Fact]
    public void WithoutTheBenchTheCarrierIsNotMade()
    {
        var records = ChildhoodRecords.Build(Game(withBench: false));

        Assert.Contains(records, r => r.StringId == Ids.BabyCarrier);
        Assert.DoesNotContain(records, r => r.StringId is Ids.ClothingBenchFunction or Ids.ClothingManufacture);
    }

    [Fact]
    public void ABabySetDownLooksLikeBreadButIsNoFood()
    {
        var baby = Built(Game()).Find(Ids.Newborn)!;

        Assert.Equal((FcsRecordType.Item, "Baby"), (baby.Type, baby.Name));
        Assert.Equal(@".\data\items\misc\bread.mesh", baby.Filenames["mesh"]);
        Assert.Equal(@".\data\items\misc\bread.XML", baby.Filenames["physics file"]);
        Assert.Equal("13-test", baby.GetReferences("material").Single().TargetStringId);
        Assert.Equal((3, 3, 0, 1), (baby.Ints["inventory footprint width"], baby.Ints["inventory footprint height"], baby.Ints["value"],
            baby.Ints["stackable"]));
        Assert.Equal((0.87f, 0.5f), (baby.Floats["icon zoom"], baby.Floats["weight kg"]));
        Assert.False(baby.Ints.ContainsKey("item function"));
        Assert.False(baby.Floats.ContainsKey("charges"));
        Assert.Empty(baby.GetReferences("ingredients"));
    }

    /// <summary>
    /// With its models imported, each look of the Baby is its own model on the ground and in a hand, shows its own picture in an inventory, and
    /// is otherwise the same item: named Baby, 3 x 3, worth nothing.
    /// </summary>
    [Fact]
    public void EachBabyLookIsItsOwnModelAndPicture()
    {
        var game = Built(Game(withBabyModels: true));

        foreach (var (item, mesh, material, icon) in Ids.Newborns)
        {
            var baby = game.Find(item)!;
            Assert.Equal((FcsRecordType.Item, "Baby"), (baby.Type, baby.Name));
            Assert.Equal((mesh, mesh, icon), (baby.Filenames["mesh"], baby.Filenames["ground mesh"], baby.Filenames["icon"]));
            Assert.Equal(material, baby.GetReferences("material").Single().TargetStringId);
            Assert.False(baby.GetBool("auto icon image"));
            Assert.Equal((3, 3, 0), (baby.Ints["inventory footprint width"], baby.Ints["inventory footprint height"], baby.Ints["value"]));
        }

        Assert.Equal(3, Ids.Newborns.Select(n => n.Mesh).Distinct().Count());
    }

    /// <summary>
    /// A birth picks among the three looks evenly, and the same baby always gets the same look back.
    /// </summary>
    [Fact]
    public void ABirthPicksALookEvenlyAndKeepsIt()
    {
        var counts = new Dictionary<string, int>();
        for (ulong key = 1; key <= 3000; key++)
        {
            string look = Babies.ItemOf(key, new LastingId(77));
            Assert.Equal(look, Babies.ItemOf(key, new LastingId(77)));
            counts[look] = counts.GetValueOrDefault(look) + 1;
        }

        Assert.Equal(Ids.Newborns.Select(n => n.Item).Order(), counts.Keys.Order());
        Assert.All(counts.Values, c => Assert.InRange(c, 850, 1150));
    }

    /// <summary>
    /// The models, their settings and blocks, and the inventory pictures are committed where the import and the game look for them.
    /// </summary>
    [Fact]
    public void EachBabyModelHasItsOwnColourTexture()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        string models = Path.Combine(dir!.FullName, "RepopulateTheWasteland", "ItemModels");

        var colours = new[] { "baby-basket", "baby-tengu", "baby-ninja" }
            .Select(m => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Pixels(BaseColour(Path.Combine(models, m + ".glb"))))))
            .ToArray();

        Assert.Equal(colours.Length, colours.Distinct().Count());
    }

    /// <summary>
    /// An encoded image's pixels as RGB, so two encodings of one picture compare equal.
    /// </summary>
    static byte[] Pixels(byte[] encoded) =>
        StbImageSharp.ImageResult.FromMemory(encoded, StbImageSharp.ColorComponents.RedGreenBlue).Data;

    /// <summary>
    /// The encoded base colour image of a .glb's first material.
    /// </summary>
    static byte[] BaseColour(string glb)
    {
        byte[] bytes = File.ReadAllBytes(glb);
        int jsonLength = BitConverter.ToInt32(bytes, 12);
        using var doc = System.Text.Json.JsonDocument.Parse(bytes.AsMemory(20, jsonLength));
        var root = doc.RootElement;
        int texture = root.GetProperty("materials")[0].GetProperty("pbrMetallicRoughness").GetProperty("baseColorTexture").GetProperty("index").GetInt32();
        int image = root.GetProperty("textures")[texture].GetProperty("source").GetInt32();
        var view = root.GetProperty("bufferViews")[root.GetProperty("images")[image].GetProperty("bufferView").GetInt32()];
        int offset = view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
        int binStart = 20 + jsonLength + 8;
        return bytes.AsSpan(binStart + offset, view.GetProperty("byteLength").GetInt32()).ToArray();
    }

    [Fact]
    public void TheBabyModelsAndPicturesAreCommitted()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        string mod = Path.Combine(dir!.FullName, "RepopulateTheWasteland");
        string ids = File.ReadAllText(Path.Combine(mod, "ItemModels", "ids.json"));

        foreach (var (block, model) in (ReadOnlySpan<(int, string)>)[(0, "baby-basket"), (1, "baby-tengu"), (2, "baby-ninja")])
        {
            Assert.True(File.Exists(Path.Combine(mod, "ItemModels", model + ".glb")));
            Assert.True(File.Exists(Path.Combine(mod, "ItemModels", model + ".json")));
            Assert.Contains($"\"{model}\": {block}", ids);
            var (_, mesh, material, icon) = Ids.Newborns[block];
            Assert.Equal($"repopulatethewasteland_{model.Replace('-', '_')}.mesh", mesh);
            Assert.Equal($"{950000 + 100 * block}-{Ids.FileName}", material);
            Assert.True(File.Exists(Path.Combine(mod, "items", "icons", icon)));
        }
    }

    [Fact]
    public void OnlyTheBabyItemIsABaby()
    {
        Assert.All(Ids.Newborns, n => Assert.True(Babies.Holds(n.Item)));
        Assert.False(Babies.Holds(Ids.BabyCarrier));
        Assert.False(Babies.Holds(Ids.ScavengersBasket));
    }

    [Fact]
    public void TheCribIsTheBedNobodySleepsInKnownFromTheStart()
    {
        var game = Built(Game());
        var crib = game.Find(Ids.Crib)!;

        Assert.Equal("Crib", crib.Name);
        Assert.Equal(Ids.CribFunction, crib.GetReferences("functionality").Single().TargetStringId);
        Assert.Equal("11-test", crib.GetReferences("parts").Single().TargetStringId);
        Assert.Equal(4, crib.Ints["build materials"]);
        Assert.Contains(Ids.Crib, FamilyResearch.Build(game, ChildhoodRecords.Build(game)).Single().References["enable buildings"].Select(r => r.TargetStringId));
        Assert.DoesNotContain(ChildhoodRecords.Build(game), r => r.StringId is Ids.DefaultStart or Ids.LowStart);
    }

    /// <summary>
    /// The first part the structure import gives the look <paramref name="look"/>: its block's building id + 1.
    /// </summary>
    static string Part(string look) => (int.Parse(look[..look.IndexOf('-')]) + 1) + "-" + Ids.FileName;

    /// <summary>
    /// Every look of the crib is the same crib in all but its model: the Bed's cost, the crib's work, storage and interaction points, one build
    /// menu entry and known from the start, with or without the imported looks.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryCribLookIsTheSameCribInOneMenuEntry(bool withLooks)
    {
        var game = Built(Game(withCribLook: withLooks));
        var unlocked = FamilyResearch.Build(game, ChildhoodRecords.Build(game))
            .Single().References["enable buildings"]
            .Select(r => r.TargetStringId)
            .ToHashSet();
        var plain = game.Find(Ids.Crib)!;

        Assert.Equal(4, Ids.Cribs.Count);
        Assert.Equal(Ids.Cribs.Count, Ids.Cribs.Select(c => c.Look).Distinct().Count());
        foreach (var (id, look, name, _) in Ids.Cribs)
        {
            var crib = game.Find(id)!;
            Assert.Equal((name, FcsRecordType.Building), (crib.Name, crib.Type));
            Assert.Equal(withLooks ? Part(look) : "11-test", crib.GetReferences("parts").Single().TargetStringId);
            Assert.Equal("Crib", crib.GetString("building group"));
            Assert.Equal(plain.GetString("building category"), crib.GetString("building category"));
            Assert.Equal(4, crib.Ints["build materials"]);
            Assert.Equal(Ids.CribFunction, crib.GetReferences("functionality").Single().TargetStringId);
            Assert.Equal(plain.Instances.Values.Select(i => (i.Target, i.Position)), crib.Instances.Values.Select(i => (i.Target, i.Position)));
            Assert.True(Ids.IsCrib(id));
            Assert.Contains(id, unlocked);

            var storage = Meitou.Data.Gameplay.Construction.MachineData.From(game, crib)!;
            Assert.True(storage.IsStorageBuilding);
            Assert.Equal((3, 3), (storage.StorageWidth, storage.StorageHeight));
            Assert.All(Ids.Newborns, n => Assert.True(storage.TakesByHand(n.Item, FcsRecordType.Item)));
            Assert.False(storage.TakesByHand(Ids.Bread, FcsRecordType.Item));
        }

        Assert.False(Ids.IsCrib(Ids.DoubleBed));
        Assert.False(Ids.IsCrib(null));
    }

    [Fact]
    public void TheCribTakesItsOwnLookWithTheBedsCost()
    {
        var crib = Built(Game(withCribLook: true)).Find(Ids.Crib)!;

        Assert.Equal(("Crib", FcsRecordType.Building), (crib.Name, crib.Type));
        Assert.Equal("900401-" + Ids.FileName, crib.GetReferences("parts").Single().TargetStringId);
        Assert.Equal(Ids.CribFunction, crib.GetReferences("functionality").Single().TargetStringId);
        Assert.Equal(4, crib.Ints["build materials"]);
        Assert.Equal("INTERIOR", crib.GetString("building category"));
    }

    /// <summary>
    /// The crib has an interaction point in front of each long side, whether it takes its own look or the Bed's, and none of the Bed's own.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCribHasAnInteractionPointOnEachSide(bool withLook)
    {
        var crib = Built(Game(withCribLook: withLook)).Find(Ids.Crib)!;
        var nodes = crib.Instances.Values.Where(i => i.Target == Ids.UseNode).Select(i => i.Position).ToList();

        Assert.Equal(2, nodes.Count);
        Assert.Contains(nodes, n => n.Z > Babies.CribHalfDepth);
        Assert.Contains(nodes, n => n.Z < -Babies.CribHalfDepth);
    }

    [Fact]
    public void TheCribIsAStorageForOneBabyAndNothingElse()
    {
        var game = Built(Game());

        var crib = Meitou.Data.Gameplay.Construction.MachineData.From(game, game.Find(Ids.Crib)!)!;

        Assert.True(crib.IsStorageBuilding);
        Assert.Equal((3, 3), (crib.StorageWidth, crib.StorageHeight));
        Assert.All(Ids.Newborns, n => Assert.True(crib.TakesByHand(n.Item, FcsRecordType.Item)));
        Assert.False(crib.TakesByHand(Ids.Bread, FcsRecordType.Item));
        Assert.False(crib.TakesByHand(Ids.BabyCarrier, FcsRecordType.Container));
        Assert.Equal(1, game.Find(Ids.Newborn)!.GetInt("stackable"));
    }

    [Fact]
    public void EveryCribModelIsCommittedWithItsBlock()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        string structures = Path.Combine(dir!.FullName, "RepopulateTheWasteland", "Structures");
        string ids = File.ReadAllText(Path.Combine(structures, "ids.json"));

        foreach (var (model, block) in (ReadOnlySpan<(string, int)>)[("crib", 4), ("crib-bone", 5), ("crib-hiver", 6), ("crib-skeleton", 7)])
        {
            Assert.True(File.Exists(Path.Combine(structures, model + ".glb")), model);
            Assert.True(File.Exists(Path.Combine(structures, model + ".json")), model);
            Assert.Contains($"\"{model}\": {block}", ids);
            Assert.Contains(Ids.Cribs, c => c.Look == (900000 + 100 * block) + "-" + Ids.FileName);
        }
    }

    [Fact]
    public void WithoutTheBasketThereIsNoCarrier()
    {
        var records = ChildhoodRecords.Build(Game(withBasket: false));

        Assert.DoesNotContain(records, r => r.StringId is Ids.BabyCarrier or Ids.Newborn or Ids.ClothingBenchFunction or Ids.ClothingManufacture);
        Assert.Contains(records, r => r.StringId == Ids.Crib);
    }

    #endregion

    #region Rules

    [Fact]
    public void TheTagNamesTheBaby()
    {
        Assert.Equal("rtw.baby:42", Babies.Tag(42));
        Assert.Equal(42UL, Babies.Key(Babies.Tag(42)));
        Assert.Null(Babies.Key("husbandry.capsule:42"));
        Assert.Null(Babies.Key("rtw.baby:"));
        Assert.Null(Babies.Key("rtw.baby:-1"));
        Assert.Null(Babies.Key(null));
    }

    [Theory]
    [InlineData(0, 48, false, 48)]
    [InlineData(47.5 * 24, 48, false, 1)]
    [InlineData(48 * 24, 48, true, 0)]
    [InlineData(0, 0, true, 0)]
    public void ABabyIsReadyAfterTheCarrierDays(double hoursSinceBirth, int days, bool ready, int left)
    {
        const double born = 100;

        Assert.Equal(ready, Babies.Ready(born, born + hoursSinceBirth, days));
        Assert.Equal(left, Babies.DaysLeft(born, born + hoursSinceBirth, days));
    }

    [Fact]
    public void ACribIsReachedOnTheGround()
    {
        var crib = new Vector3(100, 0, 100);

        Assert.True(Babies.InReach(crib + new Vector3(Babies.CribReach, 50, 0), crib));
        Assert.False(Babies.InReach(crib + new Vector3(Babies.CribReach + 1, 0, 0), crib));
    }

    #endregion

    #region Crib rows

    static readonly CharacterId First = new(1, 1), Second = new(2, 1);

    static NurseryView View(Dictionary<CharacterId, List<BabyView>>? carried = null, Dictionary<string, BabyView>? cribs = null) => new(
        (carried ?? []).ToDictionary(c => c.Key, c => (IReadOnlyList<BabyView>)c.Value).ToFrozenDictionary(),
        (cribs ?? []).ToFrozenDictionary(c => c.Key, c => new CribView(c.Value, Vector3.Zero, Quaternion.Identity)),
        System.Collections.Frozen.FrozenDictionary<ulong, BabyView>.Empty);

    [Fact]
    public void ACribWithABabyOffersOnlyAgeUp()
    {
        var view = View(cribs: new() { ["site"] = new BabyView(7, "Ann", "Bo", 0, true) });

        var row = CribRows.For(view, "site", [First, Second]).Single();

        Assert.Equal((CribAction.AgeUp, First, 7UL, false, "Age up the baby"), (row.Action, row.Who, row.Baby, row.Unavailable, row.Caption));
    }

    [Fact]
    public void ABabyNotYetReadyIsNotAgedUp()
    {
        var view = View(cribs: new() { ["site"] = new BabyView(7, "Ann", "Bo", 2, false) });

        var row = CribRows.For(view, "site", [First]).Single();

        Assert.Equal(("Age up the baby (2 days left)", true), (row.Caption, row.Unavailable));
    }

    [Fact]
    public void AnEmptyCribHasNoRowsEvenForACarriedBaby()
    {
        var view = View(carried: new() { [Second] = [new BabyView(3, "Ann", "Bo", 0, true)] });

        Assert.Empty(CribRows.For(view, "site", [First, Second]));
    }

    [Fact]
    public void TheCribsBarsShowTheBabysParentsRaceAgeAndReadiness()
    {
        var baby = new BabyView(1, "Ann", "Bo", 3, false) { Race = "Greenlander", DaysOld = 1, Grown = 0.25f };

        Assert.Equal(
            [("Baby of Ann and Bo", 1f, ""), ("Race: Greenlander", 1f, ""), ("Age: 1 day", 0.25f, ""), ("Ready to age up: 3 days left", 0.25f, ""),
                ("Fed: 100%", 1f, "")],
            CribRows.Bars(baby));
        Assert.Equal(["Baby of Ann and Bo", "Age: 1 day", "Ready to age up: 3 days left", "Fed: 100%"], CribRows.Bars(baby with { Race = "" }).Select(b => b.Name));
        Assert.Equal(("Fed: 25%", "Fed: hungry, not growing"), (CribRows.Bars(baby with { Fed = 0.25f })[4].Name, CribRows.Bars(baby with { Fed = 0, Hungry = true })[4].Name));
        Assert.Equal(("Age: 4 days", "Ready to age up: yes"), (CribRows.Bars(baby with { DaysOld = 4, Ready = true })[2].Name, CribRows.Bars(baby with { Ready = true })[3].Name));
        Assert.All(CribRows.Bars(baby), bar => Assert.Equal("", bar.Value));
    }

    [Fact]
    public void ABabyInACribUpstairsIsHiddenWhileALowerFloorIsShown()
    {
        var upstairs = new Meitou.Modding.ModInterior("house", 2, 0, 2, false, default, 5);
        var shown = new Dictionary<string, int> { ["house"] = 1 };

        Assert.True(CribDrawing.Hidden(upstairs, shown));
        Assert.False(CribDrawing.Hidden(upstairs with { Floor = 1 }, shown));
        Assert.False(CribDrawing.Hidden(upstairs, new Dictionary<string, int> { ["house"] = int.MaxValue }));
        Assert.False(CribDrawing.Hidden(upstairs, new Dictionary<string, int>()));
        Assert.False(CribDrawing.Hidden(null, shown));
    }

    [Theory]
    [InlineData(0, 4, 0, 0f)]
    [InlineData(36, 4, 1, 0.375f)]
    [InlineData(200, 4, 8, 1f)]
    [InlineData(5, 0, 0, 1f)]
    public void ABabysAgeAndGrowthCountFromItsBirth(double hours, int carrierDays, int daysOld, float grown)
    {
        Assert.Equal(daysOld, Babies.DaysOld(100, 100 + hours));
        Assert.Equal(grown, Babies.Grown(100, 100 + hours, carrierDays), 3);
    }

    /// <summary>
    /// The baby lies on each crib look's own mattress: lower in the smaller looks than in the plain crib, and somewhere a crib's mattress can be
    /// (between 0.3 and 0.7 m up); a record that is no crib look gets the plain crib's.
    /// </summary>
    [Fact]
    public void TheBabyLiesOnEachCribLooksOwnMattress()
    {
        foreach (var (crib, _, _, mattress) in Ids.Cribs)
        {
            var view = new CribView(new BabyView(1, "", "", 0, true), new Vector3(100, 20, 300), Quaternion.Identity) { Record = crib };
            Assert.Equal(20 + mattress, CribDrawing.Transform(view).Translation.Y, 3);
            Assert.InRange(mattress, 3f, 7f);
        }

        Assert.All(Ids.Cribs.Skip(1), c => Assert.True(c.Mattress < Ids.Cribs[0].Mattress));
        Assert.Equal(CribDrawing.Rest(Ids.Crib), CribDrawing.Rest("1-unknown"));
    }

    [Fact]
    public void TheBabyLiesOnTheMattressTurnedWithTheCrib()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var crib = new CribView(new BabyView(1, "", "", 0, true), new Vector3(100, 20, 300), turn);

        var placed = CribDrawing.Transform(crib);

        Assert.True(Vector3.Distance(new Vector3(100, 20 + CribDrawing.Rest(Ids.Crib).Y, 300), placed.Translation) < 1e-3f);
        var along = Vector3.TransformNormal(Vector3.UnitX, placed);
        Assert.Equal(Vector3.Transform(Vector3.UnitX, turn).X, along.X, 4);
        Assert.Equal(Vector3.Transform(Vector3.UnitX, turn).Z, along.Z, 4);
    }

    [Fact]
    public void TheCarrierTooltipNamesTheParentsAndTheDaysLeft()
    {
        Assert.Equal([("Baby of", "Ann and Bo"), ("Ready to age up", "3 days left"), ("Fed", "100%")], CribRows.Tooltip(new BabyView(1, "Ann", "Bo", 3, false)));
        Assert.Equal("yes", CribRows.Tooltip(new BabyView(1, "Ann", "Bo", 0, true))[1].Value);
    }

    #endregion

    #region Saving

    [Fact]
    public void BabiesAreSavedWithTheirCrib()
    {
        var book = new FamilyBook { NextBaby = 9 };
        book.Babies[3] = new Baby(3, new LastingId(10), new LastingId(11), 500, "race-1");
        book.Babies[4] = new Baby(4, new LastingId(12), new LastingId(13), 600, "race-2") { Crib = "5-zone1.2-INGAME", CribAt = new Vector3(1, 2, 3) };

        var read = RoundTrip(book);

        Assert.Equal(9UL, read.NextBaby);
        var carried = read.Babies[3];
        Assert.Equal((10UL, 11UL, 500d, "race-1", (string?)null), (carried.BirthParent.Value, carried.OtherParent.Value, carried.Born, carried.Race, carried.Crib));
        Assert.Equal(("5-zone1.2-INGAME", new Vector3(1, 2, 3)), (read.Babies[4].Crib, read.Babies[4].CribAt));
        Assert.False(read.Babies[4].NeedsItem);
    }

    [Fact]
    public void ABabyStillNeedingItsItemIsSavedSo()
    {
        var book = new FamilyBook();
        book.Babies[4] = new Baby(4, default, default, 600, "race") { Crib = "5-zone1.2-INGAME", NeedsItem = true };

        Assert.True(RoundTrip(book).Babies[4].NeedsItem);
    }

    [Fact]
    public void ABabyInACribOfALayoutThreeSaveNeedsItsItem()
    {
        var book = new FamilyBook();
        book.Babies[4] = new Baby(4, default, default, 600, "race") { Crib = "5-zone1.2-INGAME", CribAt = new Vector3(1, 2, 3) };
        using var stream = new MemoryStream();
        book.Write(stream);

        // Layout 3 is layout 4 without each baby's last byte (whether it needs its item), and the one baby is written last.
        byte[] bytes = stream.ToArray()[..^1];
        BitConverter.GetBytes(3).CopyTo(bytes, 0);
        var read = new FamilyBook();
        read.Read(new MemoryStream(bytes));

        Assert.True(read.Babies[4].NeedsItem);
        Assert.Equal(("5-zone1.2-INGAME", new Vector3(1, 2, 3)), (read.Babies[4].Crib, read.Babies[4].CribAt));
    }

    [Fact]
    public void ACarriedBabyOfALayoutThreeSaveNeedsNoItem()
    {
        var book = new FamilyBook();
        book.Babies[3] = new Baby(3, default, default, 500, "race");
        using var stream = new MemoryStream();
        book.Write(stream);

        byte[] bytes = stream.ToArray()[..^1];
        BitConverter.GetBytes(3).CopyTo(bytes, 0);
        var read = new FamilyBook();
        read.Read(new MemoryStream(bytes));

        Assert.False(read.Babies[3].NeedsItem);
    }

    [Fact]
    public void PostpartumCountsFromTheBirthNotTheAgeUp()
    {
        var book = new FamilyBook();
        book.Babies[3] = new Baby(3, new LastingId(1), new LastingId(2), 500, "race");
        var aged = new Lineage(new LastingId(7), new LastingId(4), new LastingId(2), 900) { Delivered = 100 };
        book.Lineages[aged.Child] = aged;
        var born = new Lineage(new LastingId(8), new LastingId(5), new LastingId(2), 300);
        book.Lineages[born.Child] = born;

        Assert.Equal([new Delivery(new(4), 100), new Delivery(new(5), 300), new Delivery(new(1), 500)], book.Deliveries().OrderBy(d => d.At));
        Assert.Equal(100, RoundTrip(book).Lineages[aged.Child].Delivered);
        Assert.Equal(300, RoundTrip(book).Lineages[born.Child].Delivered);
    }

    [Fact]
    public void AnOlderSaveHasNoBabies()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(2);
            for (int i = 0; i < 5; i++) w.Write(0);
        }

        stream.Position = 0;
        var book = new FamilyBook { NextBaby = 5 };
        book.Babies[1] = new Baby(1, default, default, 0, "");
        book.Read(stream);

        Assert.Empty(book.Babies);
        Assert.Equal(1UL, book.NextBaby);
    }

    static FamilyBook RoundTrip(FamilyBook book)
    {
        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new FamilyBook();
        read.Read(stream);
        return read;
    }

    #endregion

    #region In a world

    /// <summary>
    /// The record of every crib look, for the rules that must hold in each.
    /// </summary>
    public static TheoryData<string> CribRecords() => [.. Ids.Cribs.Select(c => c.Crib)];

    [Theory]
    [MemberData(nameof(CribRecords))]
    public void ABabyLaidInTheCribByHandIsFoundThere(string record)
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds, record: record);
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        var baby = BabyItem(1);
        Assert.True(beds[crib.Id].Add(baby));

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Equal(crib.Id, book.Babies[1].Crib);
        Assert.Equal(1UL, nursery.View.Cribs[crib.Id].Baby.Key);
        Assert.Equal(record, nursery.View.Cribs[crib.Id].Record);

        Assert.True(beds[crib.Id].Remove(baby));
        world.GroundItems.Drop(baby, new Vector3(1000, 0, 1000), 0);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Null(book.Babies[1].Crib);
        Assert.Empty(nursery.View.Cribs);
    }

    [Fact]
    public void ABabyAnOlderSaveLeftInItsCribGetsItsItemThere()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery(Make);
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        book.Babies[1] = new Baby(1, default, default, 0, "race") { Crib = crib.Id, CribAt = crib.Position, NeedsItem = true };

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        var baby = Assert.Single(beds[crib.Id].Items);
        Assert.Equal((true, (ulong?)1), (Babies.Holds(baby.Record), Babies.Key(baby.ModTag)));
        Assert.False(book.Babies[1].NeedsItem);
        Assert.Equal(crib.Id, book.Babies[1].Crib);
        Assert.Empty(world.GroundItems.All);
    }

    [Fact]
    public void ABabyAnOlderSaveLeftInACribNowGoneLiesWhereItStood()
    {
        using var world = NewWorld();
        var (book, _, nursery) = Nursery(Make);
        var at = new Vector3(1000, 0, 1000);
        book.Babies[1] = new Baby(1, default, default, 0, "race") { Crib = "9-zone1.1-INGAME", CribAt = at, NeedsItem = true };

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        var lying = Assert.Single(world.GroundItems.All);
        Assert.Equal((ulong?)1, Babies.Key(lying.Item.ModTag));
        Assert.Null(book.Babies[1].Crib);
        Assert.False(book.Babies[1].NeedsItem);
    }

    [Fact]
    public void ABirthPutsTheBabyItemInTheEmptyWornCarrier()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        var carrier = WornCarrier(inventory);
        world.RunTick();

        Assert.True(nursery.Give(world, parent, new Baby(1, default, default, 0, "race")));

        var baby = Assert.Single(carrier.Contents!.Items);
        Assert.Equal((true, (ulong?)1), (Babies.Holds(baby.Record), Babies.Key(baby.ModTag)));
        Assert.Single(inventory.All(), i => i.Record == Ids.BabyCarrier);
    }

    [Fact]
    public void ABirthWithoutACarrierGivesOnlyTheBabyItem()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        world.RunTick();

        Assert.True(nursery.Give(world, parent, new Baby(1, default, default, 0, "race")));

        var baby = Assert.Single(inventory.All());
        Assert.Equal((true, "main"), (Babies.Holds(baby.Record), baby.Section));
        Assert.True(book.Babies.ContainsKey(1));
    }

    [Fact]
    public void ABirthWithAFullInventoryLaysTheBabyOnTheGround()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var logged = new List<string>();
        var nursery = new Nursery(book, null, logged.Add, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        Assert.True(inventory.AddTo("main", new ItemInstance { Record = "rock", Width = Inventory.MainWidth, Height = Inventory.MainHeight }));
        world.RunTick();

        Assert.True(nursery.Give(world, parent, new Baby(1, default, default, 0, "race")));

        Assert.DoesNotContain(inventory.All(), i => Babies.Holds(i.Record));
        var lying = Assert.Single(world.GroundItems.All, g => Babies.Holds(g.Item.Record) && Babies.Key(g.Item.ModTag) == 1);
        Assert.Contains(logged, l => l.Contains("laid on the ground at"));

        // Where it lies is logged at the check, and again when it changes, here to nowhere.
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Contains(logged, l => l.StartsWith("baby 1: on the ground at"));
        world.GroundItems.Take(lying.Id);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Equal("baby 1: nowhere to be found", logged[^1]);
    }

    [Fact]
    public void ACarrierGivesBackAnythingButABabyAndItsFood()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        var carrier = WornCarrier(inventory, width: 4);
        var baby = BabyItem(1);
        var rock = new ItemInstance { Record = "rock" };
        var jar = new ItemInstance { Record = Ids.BabyFoodCactus, Charges = 40, MaxCharges = 40 };
        Assert.True(carrier.Contents!.AddTo("backpack_content", baby));
        Assert.True(carrier.Contents.AddTo("backpack_content", rock));
        Assert.True(carrier.Contents.AddTo("backpack_content", jar));
        world.RunTick();

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        Assert.Equal([baby, jar], carrier.Contents.Items);
        Assert.Equal("main", rock.Section);
        Assert.Contains(rock, inventory.Items);
    }

    [Fact]
    public void ACarrierThatWasTheBabyGivesItUpAndKeepsItInTheCarrier()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        var carrier = WornCarrier(inventory);
        carrier.ModTag = Babies.Tag(1);
        var rock = new ItemInstance { Record = "rock" };
        Assert.True(carrier.Contents!.AddTo("backpack_content", rock));
        world.RunTick();

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        Assert.Equal("", carrier.ModTag);
        var baby = Assert.Single(carrier.Contents.Items);
        Assert.Equal((true, (ulong?)1), (Babies.Holds(baby.Record), Babies.Key(baby.ModTag)));
        Assert.Contains(rock, inventory.Items);
        Assert.Equal(1UL, nursery.View.CarriedBy(parent).Single().Key);
    }

    [Fact]
    public void ACarrierThatWasTheBabyOnTheGroundLaysTheBabyBesideIt()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        var carrier = Carrier();
        carrier.ModTag = Babies.Tag(1);
        world.GroundItems.Drop(carrier, new Vector3(1000, 0, 1000), 0);
        world.RunTick();

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        Assert.Equal("", carrier.ModTag);
        Assert.Single(world.GroundItems.All, g => Babies.Holds(g.Item.Record) && Babies.Key(g.Item.ModTag) == 1);
    }

    [Theory]
    [MemberData(nameof(CribRecords))]
    public void AgeUpTakesTheBabyFromTheCribOnlyWhenReadyAndTheChildStood(string record)
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds, record: record);
        var (parent, _) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        Assert.True(beds[crib.Id].Add(BabyItem(1)));
        world.RunTick();
        var command = new CribCommand(parent, crib.Id, CribAction.AgeUp) { Tick = 0 };
        var settings = new FamilySettings { CarrierDays = 2 };
        int asked = 0;
        Vector3? at = null;
        bool Stands(World _, Baby baby, CharacterId who, IReadOnlyList<Vector3> spots)
        {
            asked++;
            at = spots[0];
            return baby.Key == 1 && who == parent;
        }

        nursery.Handle(world, command, settings, Stands);
        Assert.Equal(0, asked);

        world.GameHours += 2 * 24;
        nursery.Handle(world, command, settings, NoAgeUp);
        Assert.True(book.Babies.ContainsKey(1));
        Assert.Single(beds[crib.Id].Items);

        nursery.Handle(world, command, settings, Stands);
        Assert.Equal(1, asked);
        Assert.False(book.Babies.ContainsKey(1));
        Assert.Empty(beds[crib.Id].Items);
        Assert.True(Babies.InReach(at!.Value, crib.Position));
    }

    [Fact]
    public void ABabyInAnUnfinishedCribIsNotInACrib()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds, complete: false);
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        Assert.True(beds[crib.Id].Add(BabyItem(1)));

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        Assert.Null(book.Babies[1].Crib);
        Assert.Empty(nursery.View.Cribs);
    }

    static (FamilyBook Book, Dictionary<string, Inventory> Beds, Nursery Nursery) Nursery(Func<string, ItemInstance?>? make = null)
    {
        var book = new FamilyBook();
        var beds = new Dictionary<string, Inventory>();
        return (book, beds, new Nursery(book, null, _ => { }, make, (_, site) => beds.GetValueOrDefault(site)));
    }

    static bool NoAgeUp(World world, Baby baby, CharacterId who, IReadOnlyList<Vector3> spots) => false;

    /// <summary>
    /// The tests' item factory: a Baby item in any look and the carrier as the records make them (3 x 3), anything else 1 x 1.
    /// </summary>
    static ItemInstance? Make(string record) => record switch
    {
        _ when Babies.Holds(record) => new ItemInstance { Record = record, Width = 3, Height = 3 },
        Ids.BabyCarrier => Carrier(),
        _ => new ItemInstance { Record = record },
    };

    static ItemInstance BabyItem(ulong key) => new() { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(key) };

    static ItemInstance Carrier(int width = 3) => new() { Record = Ids.BabyCarrier, Width = 2, Height = 2, Contents = new Inventory(width, 3) };

    /// <summary>
    /// An empty Baby Carrier worn on the back of the character with <paramref name="inventory"/>.
    /// </summary>
    static ItemInstance WornCarrier(Inventory inventory, int width = 3)
    {
        var carrier = Carrier(width);
        Assert.True(inventory.AddTo("backpack_attach", carrier));
        return carrier;
    }

    static World NewWorld()
    {
        var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
        return new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
            [new MovementSystem(new PathService(ground, true))]);
    }

    static BuildSite Crib(World world, Vector3 at, Dictionary<string, Inventory> beds, bool complete = true, string record = Ids.Crib)
    {
        var site = new BuildSite { Id = $"{world.Buildings.All.Count + 1}-zone1.1-INGAME", Record = record, Position = at, Complete = complete, Materials = [] };
        world.Buildings.Add(site);
        beds[site.Id] = new Inventory(3, 3);
        return site;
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

    #endregion
}
