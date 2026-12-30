using System.Text.Json;
using System.Numerics;
using Meitou.Simulation.Items;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using Xunit;

namespace RepopulateTheWasteland.Tests;

public class BabyPlacesTests
{
    static ItemInstance Baby(ulong key = 1) => new() { Record = Ids.Newborn, Width = 3, Height = 3, ModTag = Babies.Tag(key) };

    static ItemInstance Bag(string record, int width = 7, int height = 5) =>
        new() { Record = record, Section = "backpack_attach", Contents = new Inventory(width, height) };

    [Fact]
    public void TheGameStoresABabyOnlyInACrib()
    {
        Assert.True(BabyPlaces.Stores(Ids.Crib, Ids.Newborn));
        Assert.True(BabyPlaces.Stores(Ids.Cribs[^1].Crib, Ids.NewbornNinja));
        Assert.False(BabyPlaces.Stores("some-chest", Ids.Newborn));
        Assert.False(BabyPlaces.Stores(null, Ids.NewbornTengu));
        Assert.True(BabyPlaces.Stores("some-chest", Ids.BabyFoodCactus));
        Assert.True(BabyPlaces.Stores("some-chest", null));
    }

    [Fact]
    public void TheGameTakesACarriedBabyToACribOnlyOnceItIsReady()
    {
        static BabyView View(bool ready) => new(1, "a", "b", ready ? 0 : 3, ready);

        Assert.False(BabyPlaces.StoresNow(Ids.Crib, Ids.Newborn, [View(false)]));
        Assert.False(BabyPlaces.StoresNow(Ids.Crib, null, [View(true), View(false)]));
        Assert.True(BabyPlaces.StoresNow(Ids.Crib, Ids.Newborn, [View(true)]));
        Assert.True(BabyPlaces.StoresNow(Ids.Crib, Ids.Newborn, null));
        Assert.True(BabyPlaces.StoresNow(Ids.Crib, Ids.BabyFoodCactus, [View(false)]));
        Assert.False(BabyPlaces.StoresNow("some-chest", Ids.Newborn, [View(true)]));
        Assert.True(BabyPlaces.StoresNow("some-chest", Ids.BabyFoodCactus, [View(false)]));
    }

    [Fact]
    public void ABabyInAnotherBagIsMisplacedButNotInACarrier()
    {
        var bag = Bag("some-backpack");
        var carrier = Bag(Ids.BabyCarrier);
        Assert.True(bag.Contents!.Add(Baby()));
        Assert.True(carrier.Contents!.Add(Baby(2)));

        Assert.Single(BabyPlaces.Misplaced(bag));
        Assert.Empty(BabyPlaces.Misplaced(carrier));
    }

    [Fact]
    public void ABabyInAnotherBagGoesToItsCarriersOwnInventory()
    {
        using var world = CradlingTests.NewWorld();
        var (who, inventory) = CradlingTests.Carrier(world);
        var bag = Bag("some-backpack");
        inventory.Items.Add(bag);
        var baby = Baby();
        Assert.True(bag.Contents!.Add(baby));

        BabyPlaces.Check(world);

        Assert.Contains(baby, inventory.Items);
        Assert.Empty(bag.Contents.Items);
        Assert.True(BabyPlaces.HoldsInArms(inventory));
    }

    [Fact]
    public void WithNoRoomInTheMainGridItGoesToTheEmptyCarrierElseTheGround()
    {
        using var world = CradlingTests.NewWorld();
        var (_, inventory) = CradlingTests.Carrier(world);
        while (inventory.HasRoomIn("main", Baby(99))) Assert.True(inventory.Add(new ItemInstance { Record = "rock", Width = 1, Height = 1 }));
        var carrier = Bag(Ids.BabyCarrier);
        var other = new ItemInstance { Record = "some-backpack", Contents = new Inventory(9, 9) };
        inventory.Items.Add(carrier);
        inventory.Items.Add(other);
        Assert.True(other.Contents!.Add(Baby(1)));
        Assert.True(other.Contents.Add(Baby(2)));

        BabyPlaces.Check(world);

        Assert.Single(carrier.Contents!.Items, i => Babies.Holds(i.Record));
        Assert.Single(world.GroundItems.All, g => Babies.Holds(g.Item.Record));
        Assert.Empty(other.Contents.Items);
    }

    [Theory]
    [InlineData(BabyPlaces.HeldNotice, "arms")]
    [InlineData(BabyPlaces.LaidNotice, "ground")]
    public void TheNoticeSaysWhyWhereAndWhatToUseInEveryLanguage(string notice, string where)
    {
        Assert.Contains("needs to be held", notice);
        Assert.Contains(where, notice);
        Assert.Contains("Baby Carrier", notice);
        Assert.Contains("crib", notice);
        Assert.DoesNotContain(";", notice);
        Assert.DoesNotContain("-", notice);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        string locale = Path.Combine(dir!.FullName, "RepopulateTheWasteland", "Locale");
        foreach (string file in Directory.GetFiles(locale, "*.json"))
        {
            var catalogue = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!;
            Assert.True(catalogue.ContainsKey(notice), Path.GetFileName(file));
        }
    }

    [Fact]
    public void ABabyInABagOnTheGroundLiesDownBesideIt()
    {
        using var world = CradlingTests.NewWorld();
        var bag = new ItemInstance { Record = "some-backpack", Contents = new Inventory(7, 5) };
        var baby = Baby();
        Assert.True(bag.Contents!.Add(baby));
        world.GroundItems.Drop(bag, new Vector3(500, 0, 500), 0);

        BabyPlaces.Check(world);

        Assert.Empty(bag.Contents.Items);
        Assert.Contains(world.GroundItems.All, g => ReferenceEquals(g.Item, baby));
    }

    [Fact]
    public void ABabyInTheArmsCostsMeleeAttackAndDefenceButOneInTheCarrierDoesNot()
    {
        var carried = new Inventory();
        Assert.True(carried.Add(Baby()));
        var worn = new Inventory();
        var carrier = Bag(Ids.BabyCarrier);
        worn.Items.Add(carrier);
        Assert.True(carrier.Contents!.Add(Baby(2)));

        Assert.True(BabyPlaces.HoldsInArms(carried));
        Assert.False(BabyPlaces.HoldsInArms(worn));
        Assert.Equal(2, BabyPlaces.InArms.Terms.Count);
        Assert.All(BabyPlaces.InArms.Terms, t => Assert.Equal(-BabyPlaces.ArmsPenalty, t.Amount));
        Assert.Equal(10, BabyPlaces.ArmsPenalty);
    }
}
