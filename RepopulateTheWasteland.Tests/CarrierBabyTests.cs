using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using Xunit;

namespace RepopulateTheWasteland.Tests;

public class CarrierBabyTests
{
    [Fact]
    public void ACarrierShowsTheLookOfTheBabyInIt()
    {
        foreach (var (item, _, _, _) in Ids.Newborns)
            Assert.Equal(Ids.HeldMesh(item), CarrierBaby.Mesh(Ids.BabyCarrier, [Ids.BabyFoodCactus, item]));
    }

    [Fact]
    public void AnEmptyCarrierOrAnotherBagShowsNoBaby()
    {
        Assert.Null(CarrierBaby.Mesh(Ids.BabyCarrier, []));
        Assert.Null(CarrierBaby.Mesh(Ids.BabyCarrier, [Ids.BabyFoodCactus]));
        Assert.Null(CarrierBaby.Mesh("some-other-bag", [Ids.Newborn]));
        Assert.Null(CarrierBaby.Mesh(Ids.BabyCarrier, null));
    }

    [Fact]
    public void TheBabyLeavesTheCarrierWhileItIsRockedInTheArms()
    {
        string mesh = Ids.HeldMesh(Ids.Newborn);

        Assert.Equal(mesh, CarrierBaby.Showing(mesh, null));
        Assert.Equal(mesh, CarrierBaby.Showing(mesh, new Cradling.Cradle(Cradling.Phase.In, 10, mesh)));
        Assert.Null(CarrierBaby.Showing(mesh, new Cradling.Cradle(Cradling.Phase.Hold, long.MaxValue, mesh)));
        Assert.Equal(mesh, CarrierBaby.Showing(mesh, new Cradling.Cradle(Cradling.Phase.Out, 10, mesh)));
    }
}

public class CarrierBabyWorldTests
{
    [Fact]
    public void AWornCarrierShowsItsBabyOnTheBackUntilItIsTakenOut()
    {
        using var world = CradlingTests.NewWorld();
        var (who, inventory) = CradlingTests.Carrier(world);
        var bag = new Meitou.Simulation.Items.Inventory(ChildhoodRecords.CarrierWidth, ChildhoodRecords.CarrierHeight);
        inventory.Items.Add(new Meitou.Simulation.Items.ItemInstance { Record = Ids.BabyCarrier, Section = "backpack_attach", Contents = bag });
        var baby = new Meitou.Simulation.Items.ItemInstance { Record = Ids.NewbornTengu, Width = 3, Height = 3, ModTag = Babies.Tag(1) };
        Assert.True(bag.Add(baby));
        var cold = world.Characters.Cold(who.Slot)!;
        var carrier = new CarrierBaby();

        carrier.Refresh(world);
        carrier.Step(world, new Dictionary<Meitou.Simulation.CharacterId, Cradling.Cradle>());
        var shown = Assert.Single(cold.BoneMeshes);
        Assert.Equal(new Meitou.Simulation.BoneMesh(CarrierBaby.Key, Ids.HeldMesh(Ids.NewbornTengu), CarrierBaby.Bone, CarrierBaby.Offset, CarrierBaby.Turn),
            shown);

        carrier.Step(world, new Dictionary<Meitou.Simulation.CharacterId, Cradling.Cradle> { [who] = new(Cradling.Phase.Hold, long.MaxValue, "x") });
        Assert.Empty(cold.BoneMeshes);

        Assert.True(bag.Remove(baby));
        carrier.Refresh(world);
        carrier.Step(world, new Dictionary<Meitou.Simulation.CharacterId, Cradling.Cradle>());
        Assert.Empty(cold.BoneMeshes);
        Assert.Empty(carrier.Shown);
    }
}
