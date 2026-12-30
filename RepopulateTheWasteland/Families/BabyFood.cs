using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// How a baby not yet aged up eats (docs/repopulate-the-wasteland.md "Baby food"): it holds up to <see cref="Belly"/> game hours of food, eats
/// a jar's portions (its charges) as its belly empties, and while it is empty it is hungry: the time it spends hungry does not count toward
/// being ready to age up. A carried baby eats from the inventory of whoever carries it (their bags too), then from a squad mate's within the
/// game's own reach for sharing food; a baby in a crib eats from whoever stands at the crib; a baby on the ground does not eat.
/// </summary>
public static class BabyFood
{
    /// <summary>
    /// The portions a baby eats a game day (decided: 30).
    /// </summary>
    public const int PerDay = 30;

    /// <summary>
    /// Game hours one portion keeps a baby fed.
    /// </summary>
    public const double PortionHours = 24.0 / PerDay;

    /// <summary>
    /// Game hours of food a baby holds at most, so it eats a meal at a time (my choice: 8, a third of a day).
    /// </summary>
    public const double Belly = 8;

    /// <summary>
    /// World units (0.1 m) within which a carried baby eats from a squad mate's inventory: the game's own reach for eating from a mate's
    /// backpack (<c>FeedSystem.ShareReach</c>, 20 m).
    /// </summary>
    public const float ShareReach = FeedSystem.ShareReach;

    /// <summary>
    /// The food <paramref name="baby"/> has gone through in the <paramref name="hours"/> since the last check: what its belly lacks becomes time
    /// hungry. True when it went hungry now (it had food at the last check).
    /// </summary>
    public static bool Digest(Baby baby, double hours)
    {
        if (hours <= 0) return false;

        bool had = baby.Fed > 0;
        baby.Fed -= hours;
        if (baby.Fed >= 0) return false;

        baby.Unfed += -baby.Fed;
        baby.Fed = 0;
        return had;
    }

    /// <summary>
    /// Feeds <paramref name="baby"/> from <paramref name="pantries"/>, in order, a portion at a time until its belly is full or there is no
    /// more: an open jar before a full one. Returns the portions eaten.
    /// </summary>
    public static int Eat(Baby baby, IEnumerable<Inventory> pantries)
    {
        int eaten = 0;
        foreach (var pantry in pantries)
        {
            while (baby.Fed + PortionHours <= Belly + 1e-9 && Jar(pantry) is { } jar)
            {
                jar.Charges -= 1;
                if (jar.Charges < 1) pantry.Remove(jar);
                baby.Fed += PortionHours;
                eaten++;
            }
        }

        return eaten;
    }

    /// <summary>
    /// The jar of baby food in <paramref name="pantry"/> (its bags too) a baby eats from next: the emptiest with a portion left.
    /// </summary>
    static ItemInstance? Jar(Inventory pantry) =>
        pantry.All()
            .Where(i => Babies.IsFood(i.Record) && i.Charges >= 1)
            .OrderBy(i => i.Charges)
            .FirstOrDefault();

    /// <summary>
    /// Whether <paramref name="pantry"/> holds any baby food.
    /// </summary>
    public static bool Holds(Inventory pantry) => Jar(pantry) is not null;

    /// <summary>
    /// The inventories a baby carried by the character in slot <paramref name="slot"/> eats from: the carrier's, then each squad mate's alive
    /// within <see cref="ShareReach"/>, in squad order.
    /// </summary>
    public static IEnumerable<Inventory> Carried(World world, int slot)
    {
        var table = world.Characters;
        if (table.Cold(slot) is not { } cold) yield break;
        if (cold.Inventory is { } own) yield return own;
        if (cold.SquadId < 0 || world.Squads.Find(cold.SquadId) is not { } squad) yield break;

        var here = table.Next[slot].Position;
        foreach (var m in squad.Members)
        {
            if (!table.TryResolveNext(m, out int s) || s == slot || !table.Next[s].Alive) continue;
            if (Vector3.DistanceSquared(table.Next[s].Position, here) > ShareReach * ShareReach) continue;
            if (table.Cold(s)?.Inventory is { } theirs) yield return theirs;
        }
    }

    /// <summary>
    /// The inventories a baby in a crib at <paramref name="crib"/> eats from: each living player character's within reach of the crib, in slot
    /// order.
    /// </summary>
    public static IEnumerable<Inventory> AtCrib(World world, Vector3 crib)
    {
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Inventory: { } inventory }) continue;
            if (Babies.InReach(table.Next[s].Position, crib)) yield return inventory;
        }
    }
}
