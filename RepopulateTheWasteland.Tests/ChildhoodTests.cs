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
    static GameDatabase Game(bool withBasket = true, bool withBench = true, bool withCribLook = false)
    {
        static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };
        var bed = Rec(Ids.GameBed, FcsRecordType.Building, Ids.GameBedName);
        bed.References["functionality"] = [new FcsReference("10-test", 0, 0, 0)];
        bed.References["parts"] = [new FcsReference("11-test", 0, 100, 0)];
        bed.Ints["build materials"] = 4;
        var file = new FcsFile();
        file.Records.AddRange([Rec("10-test", FcsRecordType.BuildingFunctionality, "Bed"), bed]);
        if (withCribLook)
        {
            var look = Rec(Ids.CribLook, FcsRecordType.Building, "Crib model");
            look.References["parts"] = [new FcsReference("900401-" + Ids.FileName, 0, 100, 0)];
            look.Ints["build materials"] = 5;
            file.Records.Add(look);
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
    public void TheCarrierIsTheBasketWorthNothing()
    {
        var carrier = Built(Game()).Find(Ids.BabyCarrier)!;

        Assert.Equal(FcsRecordType.Container, carrier.Type);
        Assert.Equal("Baby Carrier", carrier.Name);
        Assert.Equal(0, carrier.Ints["value"]);
        Assert.Equal(12, carrier.Ints["slot"]);
        Assert.Equal("12-test", carrier.GetReferences("material").Single().TargetStringId);
    }

    [Fact]
    public void TheCarrierHasRoomForOneBabyOnly()
    {
        var carrier = Built(Game()).Find(Ids.BabyCarrier)!;

        Assert.Equal((3, 1), (carrier.Ints["storage size width"], carrier.Ints["storage size height"]));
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
        Assert.Equal((3, 0, 1), (baby.Ints["inventory footprint width"], baby.Ints["value"], baby.Ints["stackable"]));
        Assert.Equal((0.87f, 0.5f), (baby.Floats["icon zoom"], baby.Floats["weight kg"]));
        Assert.False(baby.Ints.ContainsKey("item function"));
        Assert.False(baby.Floats.ContainsKey("charges"));
        Assert.Empty(baby.GetReferences("ingredients"));
    }

    [Fact]
    public void OnlyTheBabyItemIsABaby()
    {
        Assert.True(Babies.Holds(Ids.Newborn));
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
        Assert.Contains(ChildhoodRecords.Build(game), r => r.StringId == Ids.DefaultStart
            && r.References["enable buildings"].Single().TargetStringId == Ids.Crib);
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

    [Fact]
    public void TheCribIsAStorageForOneBabyAndNothingElse()
    {
        var game = Built(Game());

        var crib = Meitou.Data.Gameplay.Construction.MachineData.From(game, game.Find(Ids.Crib)!)!;

        Assert.True(crib.IsStorageBuilding);
        Assert.Equal((3, 1), (crib.StorageWidth, crib.StorageHeight));
        Assert.True(crib.TakesByHand(Ids.Newborn, FcsRecordType.Item));
        Assert.False(crib.TakesByHand(Ids.Bread, FcsRecordType.Item));
        Assert.False(crib.TakesByHand(Ids.BabyCarrier, FcsRecordType.Container));
        Assert.Equal(1, game.Find(Ids.Newborn)!.GetInt("stackable"));
    }

    [Fact]
    public void TheCribModelIsCommittedWithItsBlock()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        string structures = Path.Combine(dir!.FullName, "RepopulateTheWasteland", "Structures");

        Assert.True(File.Exists(Path.Combine(structures, "crib.glb")));
        Assert.Contains("\"crib\": 4", File.ReadAllText(Path.Combine(structures, "ids.json")));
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
    public void ACribWithABabyOffersAgeUpAndTakeOut()
    {
        var view = View(cribs: new() { ["site"] = new BabyView(7, "Ann", "Bo", 0, true) });

        var rows = CribRows.For(view, "site", [First, Second]);

        Assert.Equal([CribAction.AgeUp, CribAction.TakeOut], rows.Select(r => r.Action));
        Assert.All(rows, r => Assert.Equal((First, 7UL, false), (r.Who, r.Baby, r.Unavailable)));
    }

    [Fact]
    public void ABabyNotYetReadyCanBeTakenOutButNotAgedUp()
    {
        var view = View(cribs: new() { ["site"] = new BabyView(7, "Ann", "Bo", 2, false) });

        var rows = CribRows.For(view, "site", [First]);

        Assert.Equal(("Age up the baby (2 days left)", true), (rows[0].Caption, rows[0].Unavailable));
        Assert.Equal(("Take the baby out", false), (rows[1].Caption, rows[1].Unavailable));
    }

    [Fact]
    public void AnEmptyCribTakesABabyBeforeItIsReady()
    {
        var view = View(carried: new() { [Second] = [new BabyView(3, "Ann", "Bo", 2, false)] });

        var row = CribRows.For(view, "site", [First, Second]).Single();

        Assert.Equal((Second, CribAction.PutIn, 3UL, false), (row.Who, row.Action, row.Baby, row.Unavailable));
        Assert.Equal("Put the baby in the crib", row.Caption);
        Assert.Empty(CribRows.For(view, "site", [First]));
    }

    [Fact]
    public void TheCribsBarsShowTheBabysParentsRaceAgeAndReadiness()
    {
        var baby = new BabyView(1, "Ann", "Bo", 3, false) { Race = "Greenlander", DaysOld = 1, Grown = 0.25f };

        Assert.Equal(
            [("Baby of Ann and Bo", 1f, ""), ("Race: Greenlander", 1f, ""), ("Age", 0.25f, "1 day"), ("Ready to age up", 0.25f, "3 days left")],
            CribRows.Bars(baby));
        Assert.Equal(["Baby of Ann and Bo", "Age", "Ready to age up"], CribRows.Bars(baby with { Race = "" }).Select(b => b.Name));
        Assert.Equal(("4 days", "yes"), (CribRows.Bars(baby with { DaysOld = 4, Ready = true })[2].Value, CribRows.Bars(baby with { Ready = true })[3].Value));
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

    [Fact]
    public void TheBabyLiesOnTheMattressTurnedWithTheCrib()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var crib = new CribView(new BabyView(1, "", "", 0, true), new Vector3(100, 20, 300), turn);

        var placed = CribDrawing.Transform(crib);

        Assert.True(Vector3.Distance(new Vector3(100, 20 + CribDrawing.Rest.Y, 300), placed.Translation) < 1e-3f);
        var along = Vector3.TransformNormal(Vector3.UnitX, placed);
        Assert.Equal(Vector3.Transform(Vector3.UnitX, turn).X, along.X, 4);
        Assert.Equal(Vector3.Transform(Vector3.UnitX, turn).Z, along.Z, 4);
    }

    [Fact]
    public void TwoCarriedBabiesAreNamedByTheirParents()
    {
        var view = View(carried: new()
        {
            [First] = [new BabyView(3, "Ann", "Bo", 0, true), new BabyView(4, "Cy", "Di", 0, true)],
        });

        var rows = CribRows.For(view, "site", [First]);

        Assert.Equal(["Put the baby of Ann and Bo in the crib", "Put the baby of Cy and Di in the crib"], rows.Select(r => r.Caption));
        Assert.All(rows, r => Assert.False(r.Unavailable));
    }

    [Fact]
    public void TheCarrierTooltipNamesTheParentsAndTheDaysLeft()
    {
        Assert.Equal([("Baby of", "Ann and Bo"), ("Ready to age up", "3 days left")], CribRows.Tooltip(new BabyView(1, "Ann", "Bo", 3, false)));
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

    [Fact]
    public void ABabyInACarrierGoesIntoTheCribsInventoryBeforeItIsReady()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var settings = new FamilySettings { CarrierDays = 2 };
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, new LastingId(10), new LastingId(11), world.GameHours, "race");
        var carrier = WornCarrier(inventory);
        var baby = BabyItem(1);
        Assert.True(carrier.Contents!.AddTo("backpack_content", baby));
        world.RunTick();

        nursery.Check(world, settings, world.GameHours, NoAgeUp);
        Assert.Equal(1UL, nursery.View.CarriedBy(parent).Single().Key);

        nursery.Handle(world, new CribCommand(parent, crib.Id, CribAction.PutIn) { Tick = 0 }, settings, NoAgeUp);
        Assert.Equal((crib.Id, crib.Position), (book.Babies[1].Crib, book.Babies[1].CribAt));
        Assert.Equal([baby], beds[crib.Id].Items);
        Assert.DoesNotContain(baby, inventory.All());
        Assert.Same(carrier, inventory.Backpack);

        nursery.Check(world, settings, world.GameHours, NoAgeUp);
        Assert.Empty(nursery.View.CarriedBy(parent));
        Assert.Equal((1UL, false), (nursery.View.Cribs[crib.Id].Baby.Key, nursery.View.Cribs[crib.Id].Baby.Ready));
        Assert.Equal(crib.Position, nursery.View.Cribs[crib.Id].At);
    }

    [Fact]
    public void ABabyIsTakenOutOfTheCribBeforeItIsReady()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        var baby = BabyItem(1);
        Assert.True(beds[crib.Id].Add(baby));
        world.RunTick();
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Equal(crib.Id, book.Babies[1].Crib);

        nursery.Handle(world, new CribCommand(parent, crib.Id, CribAction.TakeOut) { Tick = 0 }, new FamilySettings(), NoAgeUp);

        Assert.Empty(beds[crib.Id].Items);
        Assert.Contains(baby, inventory.All());
        Assert.Null(book.Babies[1].Crib);
        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Empty(nursery.View.Cribs);
        Assert.Equal(1UL, nursery.View.CarriedBy(parent).Single().Key);
    }

    [Fact]
    public void AFullCribTakesNoSecondBaby()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        book.Babies[2] = new Baby(2, default, default, 0, "race");
        Assert.True(beds[crib.Id].Add(BabyItem(1)));
        var second = BabyItem(2);
        inventory.Items.Add(second);
        world.RunTick();

        nursery.Handle(world, new CribCommand(parent, crib.Id, CribAction.PutIn) { Tick = 0 }, new FamilySettings(), NoAgeUp);

        Assert.Contains(second, inventory.All());
        Assert.Single(beds[crib.Id].Items);
        Assert.Null(book.Babies[2].Crib);
    }

    [Fact]
    public void ABabyLaidInTheCribByHandIsFoundThere()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        var baby = BabyItem(1);
        Assert.True(beds[crib.Id].Add(baby));

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);
        Assert.Equal(crib.Id, book.Babies[1].Crib);
        Assert.Equal(1UL, nursery.View.Cribs[crib.Id].Baby.Key);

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
        Assert.Equal((Ids.Newborn, (ulong?)1), (baby.Record, Babies.Key(baby.ModTag)));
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
        Assert.Equal((Ids.Newborn, (ulong?)1), (baby.Record, Babies.Key(baby.ModTag)));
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
        Assert.Equal((Ids.Newborn, "main"), (baby.Record, baby.Section));
        Assert.True(book.Babies.ContainsKey(1));
    }

    [Fact]
    public void ABirthWithAFullInventoryLaysTheBabyOnTheGround()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        Assert.True(inventory.AddTo("main", new ItemInstance { Record = "rock", Width = Inventory.MainWidth, Height = Inventory.MainHeight }));
        world.RunTick();

        Assert.True(nursery.Give(world, parent, new Baby(1, default, default, 0, "race")));

        Assert.DoesNotContain(inventory.All(), i => i.Record == Ids.Newborn);
        Assert.Contains(world.GroundItems.All, g => g.Item.Record == Ids.Newborn && Babies.Key(g.Item.ModTag) == 1);
    }

    [Fact]
    public void ACarrierGivesBackAnythingButABaby()
    {
        using var world = NewWorld();
        var book = new FamilyBook();
        var nursery = new Nursery(book, null, _ => { }, Make);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        var carrier = WornCarrier(inventory, width: 4);
        var baby = BabyItem(1);
        var rock = new ItemInstance { Record = "rock" };
        Assert.True(carrier.Contents!.AddTo("backpack_content", baby));
        Assert.True(carrier.Contents.AddTo("backpack_content", rock));
        world.RunTick();

        nursery.Check(world, new FamilySettings(), world.GameHours, NoAgeUp);

        Assert.Equal([baby], carrier.Contents.Items);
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
        Assert.Equal((Ids.Newborn, (ulong?)1), (baby.Record, Babies.Key(baby.ModTag)));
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
        Assert.Single(world.GroundItems.All, g => g.Item.Record == Ids.Newborn && Babies.Key(g.Item.ModTag) == 1);
    }

    [Fact]
    public void AgeUpTakesTheBabyFromTheCribOnlyWhenReadyAndTheChildStood()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        var (parent, _) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, world.GameHours, "race");
        Assert.True(beds[crib.Id].Add(BabyItem(1)));
        world.RunTick();
        var command = new CribCommand(parent, crib.Id, CribAction.AgeUp) { Tick = 0 };
        var settings = new FamilySettings { CarrierDays = 2 };
        int asked = 0;
        Vector3? at = null;
        bool Stands(World _, Baby baby, CharacterId who, Vector3 spot)
        {
            asked++;
            at = spot;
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
    public void APickedUpBabyGoesIntoTheCribToo()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        var newborn = new ItemInstance { Record = Ids.Newborn, ModTag = Babies.Tag(1) };
        inventory.Items.Add(newborn);
        world.RunTick();

        nursery.Check(world, new FamilySettings { CarrierDays = 0 }, world.GameHours, NoAgeUp);
        Assert.Equal(1UL, nursery.View.CarriedBy(parent).Single().Key);

        nursery.Handle(world, new CribCommand(parent, crib.Id, CribAction.PutIn) { Tick = 0 }, new FamilySettings { CarrierDays = 0 }, NoAgeUp);
        Assert.Equal(crib.Id, book.Babies[1].Crib);
        Assert.DoesNotContain(newborn, inventory.All());
        Assert.Equal([newborn], beds[crib.Id].Items);
    }

    [Fact]
    public void AnUnfinishedCribTakesNoBaby()
    {
        using var world = NewWorld();
        var (book, beds, nursery) = Nursery();
        var crib = Crib(world, new Vector3(1000, 0, 1000), beds, complete: false);
        var (parent, inventory) = Parent(world, new Vector3(1010, 0, 1000));
        book.Babies[1] = new Baby(1, default, default, 0, "race");
        inventory.Items.Add(BabyItem(1));
        world.RunTick();

        nursery.Handle(world, new CribCommand(parent, crib.Id, CribAction.PutIn) { Tick = 0 }, new FamilySettings { CarrierDays = 0 }, NoAgeUp);

        Assert.Null(book.Babies[1].Crib);
        Assert.Empty(beds[crib.Id].Items);
    }

    /// <summary>
    /// A book, the cribs' inventories by site id (each crib the Baby's 3 x 1, as the records make it) and a nursery over both, making items with
    /// <paramref name="make"/> (none: no Baby item can be made).
    /// </summary>
    static (FamilyBook Book, Dictionary<string, Inventory> Beds, Nursery Nursery) Nursery(Func<string, ItemInstance?>? make = null)
    {
        var book = new FamilyBook();
        var beds = new Dictionary<string, Inventory>();
        return (book, beds, new Nursery(book, null, _ => { }, make, (_, site) => beds.GetValueOrDefault(site)));
    }

    static bool NoAgeUp(World world, Baby baby, CharacterId who, Vector3 at) => false;

    /// <summary>
    /// The tests' item factory: the Baby item and the carrier as the records make them (the Bread's 3 x 1 footprint), anything else 1 x 1.
    /// </summary>
    static ItemInstance? Make(string record) => record switch
    {
        Ids.Newborn => new ItemInstance { Record = Ids.Newborn, Width = 3 },
        Ids.BabyCarrier => Carrier(),
        _ => new ItemInstance { Record = record },
    };

    static ItemInstance BabyItem(ulong key) => new() { Record = Ids.Newborn, Width = 3, ModTag = Babies.Tag(key) };

    static ItemInstance Carrier(int width = 3) => new() { Record = Ids.BabyCarrier, Width = 2, Height = 2, Contents = new Inventory(width, 1) };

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

    static BuildSite Crib(World world, Vector3 at, Dictionary<string, Inventory> beds, bool complete = true)
    {
        var site = new BuildSite { Id = $"{world.Buildings.All.Count + 1}-zone1.1-INGAME", Record = Ids.Crib, Position = at, Complete = complete, Materials = [] };
        world.Buildings.Add(site);
        beds[site.Id] = new Inventory(3, 1);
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
