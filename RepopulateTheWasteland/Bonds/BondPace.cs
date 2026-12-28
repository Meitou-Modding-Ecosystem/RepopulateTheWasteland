using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// Something that can give a bond day now (docs/repopulate-the-wasteland.md "Bonds"): its owner, the people it can be shared with, what it is,
/// and whether it is a paired trigger (between exactly these two: first aid) or one shared by a group (a fight, a town, training, resting).
/// </summary>
public sealed record BondTrigger(LastingId Owner, BondSource Source, IReadOnlyList<LastingId> With, bool Paired);

/// <summary>
/// The pace of bonding: each character is ready to bond on a game day with the setting's chance, bonds at most once a day, on the first trigger
/// that day. A paired trigger bonds its two; a group trigger picks one of the others, preferring those it already has
/// <see cref="Preferred"/> bond days with. Bathing or a meal together is not paced: it gives its bond day once a day on its own.
/// </summary>
public static class BondPace
{
    /// <summary>
    /// Bond days from which a group trigger picks among the ones the owner already has this many with.
    /// </summary>
    public const int Preferred = 3;

    /// <summary>
    /// Whether <paramref name="who"/> is ready to bond on <paramref name="day"/>, rolled once per character and day.
    /// </summary>
    public static bool Ready(ulong seed, LastingId who, long day, RngPurpose purpose, int chancePercent) =>
        Rng.Float(Rng.Hash(seed, who.Value ^ ((ulong)day * 0x9E37_79B9_7F4A_7C15), purpose, ReadySalt)) * 100 < chancePercent;

    /// <summary>
    /// The pairs that bond now, in trigger order: paired triggers first, then group ones, each owner at most once and nobody twice in a day.
    /// <paramref name="ready"/> says whether an owner rolled ready today; <paramref name="bondedToday"/> whether someone bonded today already
    /// (updated as pairs are chosen); <paramref name="days"/> a pair's bond days, below 0 for a pair that can't bond now (it had its bond day today);
    /// <paramref name="roll"/> a roll in [0, 1) for an owner.
    /// </summary>
    public static List<(LastingId A, LastingId B, BondSource Source)> Resolve(
        IEnumerable<BondTrigger> triggers,
        Func<LastingId, bool> ready,
        HashSet<LastingId> bondedToday,
        Func<LastingId, LastingId, int> days,
        Func<LastingId, float> roll)
    {
        var bonded = new List<(LastingId, LastingId, BondSource)>();
        foreach (var trigger in triggers.OrderBy(t => t.Paired ? 0 : 1))
        {
            if (!ready(trigger.Owner) || bondedToday.Contains(trigger.Owner)) continue;
            if (Choose(trigger, bondedToday, days, roll) is not { } other) continue;

            bondedToday.Add(trigger.Owner);
            bondedToday.Add(other);
            bonded.Add((trigger.Owner, other, trigger.Source));
        }

        return bonded;
    }

    /// <summary>
    /// The one the trigger's owner bonds with: of those not bonded today (and not a pair that had its bond day), the ones with <see cref="Preferred"/> or more bond days if any, else
    /// all; picked by the owner's roll. Null when nobody is free.
    /// </summary>
    public static LastingId? Choose(BondTrigger trigger, HashSet<LastingId> bondedToday, Func<LastingId, LastingId, int> days,
        Func<LastingId, float> roll)
    {
        var free = trigger.With
            .Where(w => w != trigger.Owner && !bondedToday.Contains(w) && days(trigger.Owner, w) >= 0)
            .Distinct()
            .OrderBy(w => w.Value)
            .ToList();
        if (free.Count == 0) return null;

        var close = free.Where(w => days(trigger.Owner, w) >= Preferred).ToList();
        var from = close.Count > 0 ? close : free;
        return from[Math.Min(from.Count - 1, (int)(roll(trigger.Owner) * from.Count))];
    }

    /// <summary>
    /// The ready roll's salt.
    /// </summary>
    const ulong ReadySalt = 0x5254_5752_4541_4459;
}
