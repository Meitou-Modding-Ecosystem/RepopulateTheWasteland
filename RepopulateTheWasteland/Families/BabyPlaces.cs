using GutenStructure.Localisation;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Where a baby may be (docs/repopulate-the-wasteland.md "Babies"): in a character's own inventory (its main grid), in a Baby Carrier, or in a
/// crib. The engine lets a mod refuse a move only into its own containers, so a baby put anywhere else (another bag, a chest, a building's
/// storage, a bag lying on the ground) is taken out at the next family check: into that character's main grid, else their empty worn carrier,
/// else the ground at their feet; out of a container or a bag on the ground, onto the ground beside it. Nothing is lost, and the ground stays
/// the last resort it was before. The game's own choices never put one in a storage (<see cref="Stores"/>).
/// </summary>
public static class BabyPlaces
{
    /// <summary>
    /// Whether a baby may lie in a storage the game picks for a character to put things in: a crib only.
    /// </summary>
    public static bool Stores(string? storageRecord, string? item) => item is null || !Babies.Holds(item) || storageRecord is not null && Ids.IsCrib(storageRecord);

    /// <summary>
    /// Takes every baby out of where it may not be, with a notice when any moved.
    /// </summary>
    public static void Check(World world)
    {
        bool moved = Bags(world);
        moved |= Containers(world);
        moved |= Storages(world);
        moved |= GroundBags(world);
        if (moved) world.Post(ModText.Get("Babies can only be carried in your arms or a Baby Carrier, or laid in a crib."));
    }

    /// <summary>
    /// The babies in <paramref name="bag"/> when it is not a Baby Carrier (none in a carrier, whose own rule keeps one).
    /// </summary>
    public static IReadOnlyList<ItemInstance> Misplaced(ItemInstance bag) =>
        bag.Record == Ids.BabyCarrier || bag.Contents is not { } contents ? [] : [.. contents.All().Where(i => Babies.Holds(i.Record))];

    /// <summary>
    /// Babies in a character's bag that is no carrier go to their main grid, else their empty worn carrier, else their feet.
    /// </summary>
    static bool Bags(World world)
    {
        bool moved = false;
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s)?.Inventory is not { } inventory) continue;

            foreach (var bag in inventory.Items.Where(i => i.Contents is not null).ToArray())
            foreach (var baby in Misplaced(bag))
            {
                if (!bag.Contents!.Remove(baby)) continue;

                moved = true;
                if (!Carry(inventory, baby)) world.GroundItems.Drop(baby, table.Next[s].Position, 0);
            }
        }

        return moved;
    }

    /// <summary>
    /// Puts <paramref name="baby"/> where a character may carry it: their main grid, else their worn Baby Carrier while it holds no baby; false
    /// when neither has room.
    /// </summary>
    public static bool Carry(Inventory inventory, ItemInstance baby)
    {
        if (inventory.HasRoomIn("main", baby) && inventory.Add(baby)) return true;

        return inventory.Backpack is { Record: Ids.BabyCarrier, Contents: { } carrier } && !carrier.All().Any(i => Babies.Holds(i.Record))
            && carrier.Add(baby);
    }

    /// <summary>
    /// Babies in a container (a chest, a cupboard, anything of the game's with contents) lie down beside it.
    /// </summary>
    static bool Containers(World world)
    {
        bool moved = false;
        foreach (var container in world.Fixtures.All)
        {
            if (container.Contents is { } contents) moved |= Out(world, contents, container.Position);
        }

        return moved;
    }

    /// <summary>
    /// Babies in a building's storage that is no crib lie down beside the building.
    /// </summary>
    static bool Storages(World world)
    {
        bool moved = false;
        foreach (var machine in world.Machines.All)
        {
            if (machine.Storage is not { } storage || world.Buildings.Find(machine.Site) is { } site && Ids.IsCrib(site.Record)) continue;

            moved |= Out(world, storage, machine.Position);
        }

        return moved;
    }

    /// <summary>
    /// Babies in a bag lying on the ground (no carrier) lie down beside it.
    /// </summary>
    static bool GroundBags(World world)
    {
        bool moved = false;
        foreach (var lying in world.GroundItems.All.Where(g => g.Item.Contents is not null).ToArray())
        {
            if (lying.Item.Record != Ids.BabyCarrier) moved |= Out(world, lying.Item.Contents!, lying.Position);
        }

        return moved;
    }

    /// <summary>
    /// Lays every baby in <paramref name="contents"/> (and in bags inside it) on the ground at <paramref name="at"/>.
    /// </summary>
    static bool Out(World world, Inventory contents, Vector3 at)
    {
        bool moved = false;
        foreach (var baby in contents.All().Where(i => Babies.Holds(i.Record)).ToArray())
        {
            if (!contents.Remove(baby)) continue;

            world.GroundItems.Drop(baby, at, 0);
            moved = true;
        }

        if (moved) world.Machines.Touch();
        return moved;
    }

    #region Carried in the arms

    /// <summary>
    /// The penalty to melee attack and melee defence while a baby is in a character's own inventory (decided: 10, however many babies).
    /// </summary>
    public const float ArmsPenalty = 10;

    /// <summary>
    /// The effect while a baby is in a character's own inventory: melee attack and melee defence each <see cref="ArmsPenalty"/> lower; a baby in
    /// a Baby Carrier costs nothing.
    /// </summary>
    public static readonly StatusEffect InArms = new("rtw.baby.in.arms", ModText.Get("Baby in arms"))
    {
        Description = ModText.Get("Carrying a baby without a Baby Carrier: 10 less melee attack and melee defence."),
        Tone = StatusEffectTone.Bad,
        Stacking = StatusEffectStacking.Refresh,
        Terms =
        [
            new StatusEffectTerm(ModifierTarget.Of(Meitou.Data.Gameplay.Bodies.StatsEnumerated.MeleeAttack), ModifierOp.Add, -ArmsPenalty),
            new StatusEffectTerm(ModifierTarget.Of(Meitou.Data.Gameplay.Bodies.StatsEnumerated.MeleeDefence), ModifierOp.Add, -ArmsPenalty),
        ],
    };

    /// <summary>
    /// Whether a baby is in <paramref name="inventory"/>'s own grid, not in a bag.
    /// </summary>
    public static bool HoldsInArms(Inventory inventory) => inventory.Items.Any(i => Babies.Holds(i.Record));

    /// <summary>
    /// Puts <see cref="InArms"/> on every living character with a baby in their own inventory and takes it off everyone else who has it.
    /// </summary>
    public static void Arms(World world)
    {
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Stats: { } stats } cold) continue;

            bool holds = cold.Inventory is { } inventory && HoldsInArms(inventory);
            bool on = InArms.On(stats) is not null;
            if (holds && !on) InArms.Apply(world, table.IdOf(s), double.PositiveInfinity);
            else if (!holds && on) InArms.Remove(world, table.IdOf(s));
        }
    }

    #endregion
}

/// <summary>
/// Keeps the game's own choices from putting a baby in a storage (stashing loot, ditching, hauling): a crib only (<see cref="BabyPlaces.Stores"/>).
/// Any thread: a pure read.
/// </summary>
public sealed class BabyStores : Meitou.Simulation.Items.IStorageFilter
{
    /// <inheritdoc/>
    public bool Allows(World world, CharacterId who, string storage, Meitou.Simulation.Items.StorageUse use, string? record) =>
        use != Meitou.Simulation.Items.StorageUse.Put || BabyPlaces.Stores(world.Buildings.Find(storage)?.Record, record);
}
