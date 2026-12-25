using System.Globalization;
using System.Numerics;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A baby not yet aged up (docs/repopulate-the-wasteland.md "Babies"): it has no character yet, only this entry and a Baby Carrier whose mod tag
/// names <see cref="Key"/>, or a crib it lies in.
/// </summary>
public sealed class Baby(ulong key, LastingId birthParent, LastingId otherParent, double born, string race)
{
    /// <summary>
    /// The baby's own number in the book (<see cref="FamilyBook.NextBaby"/>), which its carrier's tag holds.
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
    /// The crib (a building site's id) it lies in; null while carried.
    /// </summary>
    public string? Crib { get; set; }

    /// <summary>
    /// Where that crib stood when it was put in, so a carrier is left there if the crib is gone.
    /// </summary>
    public Vector3 CribAt { get; set; }
}

/// <summary>
/// The rules of a baby's first stage: the carrier's tag, when a baby is ready for a crib, and how near a crib a character must be to use it.
/// </summary>
public static class Babies
{
    /// <summary>
    /// The start of a Baby Carrier's mod tag; the baby's key follows.
    /// </summary>
    public const string TagPrefix = "rtw.baby:";

    /// <summary>
    /// World units (0.1 m) from a crib within which a character puts a baby in, takes it out or ages it up (my choice: about an arm's reach
    /// beyond the bed's half length).
    /// </summary>
    public const float CribReach = 40;

    /// <summary>
    /// Ticks a crib action waits for its character to walk to the crib before it is dropped (my choice: five game minutes at 30 ticks a second).
    /// </summary>
    public const long WalkTicks = 5 * 60 * 30;

    /// <summary>
    /// Whether an item of <paramref name="record"/> holds a baby: a Baby Carrier, or a baby set down (the newborn).
    /// </summary>
    public static bool Holds(string record) => record is Records.Ids.BabyCarrier or Records.Ids.Newborn;

    /// <summary>
    /// The mod tag of the carrier holding baby <paramref name="key"/>.
    /// </summary>
    public static string Tag(ulong key) => TagPrefix + key.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The baby a carrier's mod tag names; null for any other tag.
    /// </summary>
    public static ulong? Key(string? tag) =>
        tag is not null && tag.StartsWith(TagPrefix, StringComparison.Ordinal)
        && ulong.TryParse(tag.AsSpan(TagPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out ulong key)
            ? key
            : null;

    /// <summary>
    /// Game hours at which a baby born at <paramref name="born"/> is ready for a crib.
    /// </summary>
    public static double ReadyAt(double born, int carrierDays) => born + Math.Max(0, carrierDays) * 24.0;

    /// <summary>
    /// Whether a baby born at <paramref name="born"/> is ready for a crib at <paramref name="now"/>.
    /// </summary>
    public static bool Ready(double born, double now, int carrierDays) => now >= ReadyAt(born, carrierDays);

    /// <summary>
    /// Whole game days, rounded up, until a baby born at <paramref name="born"/> is ready for a crib (0 once it is).
    /// </summary>
    public static int DaysLeft(double born, double now, int carrierDays) => (int)Math.Ceiling(Math.Max(0, ReadyAt(born, carrierDays) - now) / 24);

    /// <summary>
    /// Whether a character at <paramref name="at"/> can reach a crib at <paramref name="crib"/>, on the ground plane.
    /// </summary>
    public static bool InReach(Vector3 at, Vector3 crib) =>
        Vector2.DistanceSquared(new Vector2(at.X, at.Z), new Vector2(crib.X, crib.Z)) <= CribReach * CribReach;
}
