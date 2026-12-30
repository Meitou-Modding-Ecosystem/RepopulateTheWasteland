using System.Globalization;
using System.Numerics;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A baby not yet aged up (docs/repopulate-the-wasteland.md "Babies"): it has no character yet, only this entry and a Baby item whose mod tag
/// names <see cref="Key"/>, carried, on the ground or in a crib's inventory.
/// </summary>
public sealed class Baby(ulong key, LastingId birthParent, LastingId otherParent, double born, string race)
{
    /// <summary>
    /// The baby's own number in the book (<see cref="FamilyBook.NextBaby"/>), which its Baby item's tag holds.
    /// </summary>
    public ulong Key { get; } = key;

    /// <summary>
    /// The parent who birthed it.
    /// </summary>
    public LastingId BirthParent { get; } = birthParent;

    /// <summary>
    /// The other parent.
    /// </summary>
    public LastingId OtherParent { get; } = otherParent;

    /// <summary>
    /// Game hours of the birth.
    /// </summary>
    public double Born { get; set; } = born;

    /// <summary>
    /// The birth parent's RACE when it was born, whose child record it ages up as.
    /// </summary>
    public string Race { get; } = race;

    /// <summary>
    /// The crib (a building site's id) whose inventory held its Baby item at the last check; null when it lay in none.
    /// </summary>
    public string? Crib { get; set; }

    /// <summary>
    /// Where that crib stands, so a baby of an older save is set down there if its crib is gone.
    /// </summary>
    public Vector3 CribAt { get; set; }

    /// <summary>
    /// A baby a game saved before cribs had an inventory left in its crib with no Baby item: the next check makes one, in the crib's
    /// inventory, else on the ground where the crib stood.
    /// </summary>
    public bool NeedsItem { get; set; }

    /// <summary>
    /// Game hours of food in its belly (<see cref="BabyFood"/>): a new baby, and one from a game saved before babies ate, starts full.
    /// </summary>
    public double Fed { get; set; } = BabyFood.Belly;

    /// <summary>
    /// Game hours it has gone hungry, which do not count toward its being ready to age up.
    /// </summary>
    public double Unfed { get; set; }

    /// <summary>
    /// The game hour its growing is counted from: its birth, later by the time it went hungry.
    /// </summary>
    public double GrowsFrom => Born + Unfed;

    /// <summary>
    /// Whether its belly is empty.
    /// </summary>
    public bool Hungry => Fed <= 0;

    /// <summary>
    /// Its health (<see cref="GroundBabies.Health"/> full): a predator eating it on the ground takes it down, and none left is its death.
    /// </summary>
    public float Health { get; set; } = GroundBabies.Health;

    /// <summary>
    /// The game hour until which it is safe from predators on the ground, having been laid there by the mod (none before).
    /// </summary>
    public double SafeUntil { get; set; } = double.NegativeInfinity;
}

/// <summary>
/// The rules of a baby's first stage: the Baby item's tag, when a baby is ready to age up, and how near a crib a character must be to use it.
/// </summary>
public static class Babies
{
    /// <summary>
    /// The start of a Baby item's mod tag (a Baby Carrier's in a game saved before 0.31.0); the baby's key follows.
    /// </summary>
    public const string TagPrefix = "rtw.baby:";

    /// <summary>
    /// World units (0.1 m) from a crib within which a character puts a baby in, takes it out or ages it up (my choice: about an arm's reach
    /// beyond the bed's half length).
    /// </summary>
    public const float CribReach = 40;

    /// <summary>
    /// Half the crib's depth in world units (0.1 m): the model is 0.57 m deep at 0.91 m tall, built 1.1 m tall (Structures/crib.json), with its
    /// long side along its local X.
    /// </summary>
    public const float CribHalfDepth = 3.5f;

    /// <summary>
    /// The crib's interaction points in its own frame (its use nodes, <c>Records/ChildhoodRecords.cs</c>): one in front of each long side, a
    /// step clear of it, where a carer stands to reach in. +Z is its front.
    /// </summary>
    public static readonly Vector3[] CribNodes = [new(0, 0, CribHalfDepth + 5), new(0, 0, -(CribHalfDepth + 5))];

    /// <summary>
    /// The crib's interaction point nearest <paramref name="from"/>, in the world, for a crib at <paramref name="crib"/> turned by
    /// <paramref name="turn"/>.
    /// </summary>
    public static Vector3 NodeNearest(Vector3 crib, Quaternion turn, Vector3 from) =>
        CribNodes.Select(n => crib + Vector3.Transform(n, turn)).MinBy(n => Vector3.DistanceSquared(n, from));

    /// <summary>
    /// Where a child aged up at a crib may stand, best first, in the world: in front of the crib (its +Z, then its back) a little past where the
    /// carer stands, then further out in front, then rings all round at 2, 4 and 6 m, eight ways each (a crib against a wall or indoors has
    /// ground on some side only), then where <paramref name="carer"/> stands.
    /// </summary>
    public static IReadOnlyList<Vector3> SpotsAround(Vector3 crib, Quaternion turn, Vector3 carer)
    {
        float front = CribHalfDepth + 12;
        var local = new List<Vector3>
        {
            new(0, 0, front), new(0, 0, -front),
            new(-8, 0, front), new(8, 0, front), new(0, 0, front + 10), new(-8, 0, -front), new(8, 0, -front),
        };
        foreach (float radius in (ReadOnlySpan<float>)[20, 40, 60])
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = MathF.PI / 2 + i * MathF.PI / 4;
                local.Add(new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius));
            }
        }

        var spots = local.Select(l => crib + Vector3.Transform(l, turn)).ToList();
        spots.Add(carer);
        return spots;
    }

    /// <summary>
    /// Ticks a crib action waits for its character to walk to the crib before it is dropped (my choice: five game minutes at 30 ticks a second).
    /// </summary>
    public const long WalkTicks = 5 * 60 * 30;

    /// <summary>
    /// The most jars of baby food a Baby Carrier holds beside its baby (decided: 5).
    /// </summary>
    public const int CarrierFood = 5;

    /// <summary>
    /// Whether an item of <paramref name="record"/> is a jar of baby food.
    /// </summary>
    public static bool IsFood(string record) => Records.Ids.BabyFoods.Any(f => f.Jar == record);

    /// <summary>
    /// Whether an item of <paramref name="record"/> is a baby (the Baby item).
    /// </summary>
    public static bool Holds(string record) => record is Records.Ids.Newborn or Records.Ids.NewbornTengu or Records.Ids.NewbornNinja;

    /// <summary>
    /// The Baby item baby <paramref name="key"/> is born as: one of its looks (<see cref="Records.Ids.Newborns"/>), picked evenly from a hash of
    /// the baby's key and its birth parent, so the same baby always gets the same look back when its item is made again.
    /// </summary>
    public static string ItemOf(ulong key, LastingId birthParent)
    {
        ulong h = key * 0x9E3779B97F4A7C15UL ^ birthParent.Value;
        h ^= h >> 31;
        h *= 0xBF58476D1CE4E5B9UL;
        h ^= h >> 29;
        return Records.Ids.Newborns[(int)(h % (ulong)Records.Ids.Newborns.Count)].Item;
    }

    /// <summary>
    /// The mod tag of the Baby item that is baby <paramref name="key"/>.
    /// </summary>
    public static string Tag(ulong key) => TagPrefix + key.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The baby a Baby item's mod tag names; null for any other tag.
    /// </summary>
    public static ulong? Key(string? tag) =>
        tag is not null && tag.StartsWith(TagPrefix, StringComparison.Ordinal)
        && ulong.TryParse(tag.AsSpan(TagPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out ulong key)
            ? key
            : null;

    /// <summary>
    /// Game hours at which a baby born at <paramref name="born"/> is ready to age up.
    /// </summary>
    public static double ReadyAt(double born, int carrierDays) => born + Math.Max(0, carrierDays) * 24.0;

    /// <summary>
    /// Whether a baby born at <paramref name="born"/> is ready to age up at <paramref name="now"/>.
    /// </summary>
    public static bool Ready(double born, double now, int carrierDays) => now >= ReadyAt(born, carrierDays);

    /// <summary>
    /// Whole game days since a baby born at <paramref name="born"/> was born, at <paramref name="now"/> (0 on its first day).
    /// </summary>
    public static int DaysOld(double born, double now) => Math.Max(0, (int)Math.Floor((now - born) / 24));

    /// <summary>
    /// How far a baby born at <paramref name="born"/> is on its way to being ready to age up at <paramref name="now"/>, 0 to 1 (1 at once when
    /// babies are ready at birth).
    /// </summary>
    public static float Grown(double born, double now, int carrierDays) =>
        carrierDays <= 0 ? 1 : (float)Math.Clamp((now - born) / (carrierDays * 24.0), 0, 1);

    /// <summary>
    /// Whole game days, rounded up, until a baby born at <paramref name="born"/> is ready to age up (0 once it is).
    /// </summary>
    public static int DaysLeft(double born, double now, int carrierDays) => (int)Math.Ceiling(Math.Max(0, ReadyAt(born, carrierDays) - now) / 24);

    /// <summary>
    /// Whether a character at <paramref name="at"/> can reach a crib at <paramref name="crib"/>, on the ground plane.
    /// </summary>
    public static bool InReach(Vector3 at, Vector3 crib) =>
        Vector2.DistanceSquared(new Vector2(at.X, at.Z), new Vector2(crib.X, crib.Z)) <= CribReach * CribReach;
}
