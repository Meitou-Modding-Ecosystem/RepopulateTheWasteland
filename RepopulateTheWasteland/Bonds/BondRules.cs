using GutenStructure.Localisation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The bond's rules (docs/repopulate-the-wasteland.md "Bonds"), apart from the world so tests can check them.
/// </summary>
public static class BondRules
{
    /// <summary>
    /// Game seconds a shared fight must last, or damage the pair must deal and take in it, to count (decided: 10 s or 200 damage, no short
    /// battles).
    /// </summary>
    public const float FightSeconds = 10, FightDamage = 200;

    /// <summary>
    /// World units (0.1 m) within which two characters' training at dummies counts (decided: 20 m).
    /// </summary>
    public const float TrainingReach = 200;

    /// <summary>
    /// The level of a pair with <paramref name="days"/> bond days, Courting at <paramref name="courting"/>; Partners while a couple.
    /// </summary>
    public static BondLevel LevelOf(int days, int courting, bool couple)
    {
        if (couple) return BondLevel.Partners;

        int court = Math.Max(1, courting);
        if (days >= court) return BondLevel.Courting;
        if (days * 3 >= court * 2) return BondLevel.Close;
        if (days * 3 >= court) return BondLevel.Friendly;

        return BondLevel.Strangers;
    }

    /// <summary>
    /// Whether a pair with <paramref name="days"/> bond days may be paired: Courting at <paramref name="courting"/>, or any level when
    /// <paramref name="anyLevel"/> (the setting).
    /// </summary>
    public static bool MayPair(int days, int courting, bool anyLevel) => anyLevel || LevelOf(days, courting, false) >= BondLevel.Courting;

    /// <summary>
    /// Gives <paramref name="bond"/> a bond day for <paramref name="day"/> from <paramref name="source"/>; false when that day gave one already.
    /// </summary>
    public static bool Credit(Bond bond, long day, BondSource source)
    {
        if (bond.CreditDay >= day) return false;

        bond.CreditDay = day;
        bond.Days++;
        bond.Source = source;
        return true;
    }

    /// <summary>
    /// Whether a shared fight of <paramref name="seconds"/> and <paramref name="damage"/> counts.
    /// </summary>
    public static bool FightCounts(float seconds, float damage) => seconds >= FightSeconds || damage >= FightDamage;

    /// <summary>
    /// The game day of <paramref name="hours"/>.
    /// </summary>
    public static long Day(double hours) => (long)Math.Floor(hours / 24);

    /// <summary>
    /// The arc day of <paramref name="today"/> for a couple paired on <paramref name="pairedDay"/> (1 on the day they paired).
    /// </summary>
    public static long ArcDay(long today, long pairedDay) => today - pairedDay + 1;

    /// <summary>
    /// The arc a couple starts (docs/repopulate-the-wasteland.md "Bond talk"): of <paramref name="arcs"/>, those the pair has played least
    /// (<paramref name="played"/>), then those no other couple is playing (<paramref name="inUse"/>), then the lowest <paramref name="roll"/>,
    /// so two couples of the same personalities hear different arcs; null when there are none.
    /// </summary>
    public static string? PickArc(IReadOnlyList<BondArc> arcs, Func<BondArc, int> played, Func<string, bool> inUse, Func<string, ulong> roll)
    {
        return arcs
            .OrderBy(played)
            .ThenBy(arc => inUse(arc.Id) ? 1 : 0)
            .ThenBy(arc => roll(arc.Id))
            .ThenBy(arc => arc.Id, StringComparer.Ordinal)
            .FirstOrDefault()?.Id;
    }

    /// <summary>
    /// What the pair's level reads as on the board.
    /// </summary>
    public static string Name(BondLevel level) => level switch
    {
        BondLevel.Friendly => ModText.Mark("Friendly"),
        BondLevel.Close => ModText.Mark("Close"),
        BondLevel.Courting => ModText.Mark("Courting"),
        BondLevel.Partners => ModText.Mark("Partners"),
        _ => ModText.Mark("Strangers"),
    };
}
