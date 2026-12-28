using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The Postpartum effect on a birth parent after the birth (docs/repopulate-the-wasteland.md "Postpartum"): a fifth of the usual speed, half the
/// work speed (<see cref="PostpartumWork"/>) and half the attack, block and reload speed. It lasts the setting's hours from the child's birth, which
/// the family book keeps, so no state of its own is saved. A soak or massage at a bathhouse clears every Bad effect; unless the setting lets it,
/// the family system puts this one back at the next check with the hours that are left.
/// </summary>
public static class Postpartum
{
    /// <summary>
    /// What the effect leaves of the top speed, out of a fight (a speed cap) and in one (the race's combat move speed).
    /// </summary>
    public const float MoveFactor = 0.2f;

    /// <summary>
    /// What the effect leaves of the speed of every kind of work: machines, crafting, research, farming, building, repairing and dismantling.
    /// </summary>
    public const float WorkFactor = 0.5f;

    /// <summary>
    /// What the effect leaves of the attack, block and reload speed (a bolt's flight is not the archer's speed and is left alone).
    /// </summary>
    public const float CombatFactor = 0.5f;

    /// <summary>
    /// The key of the mod's speed cap (<c>CharacterCold.SpeedCaps</c>).
    /// </summary>
    public const string CapKey = RepopulateTheWastelandEntry.Id + ".postpartum";

    /// <summary>
    /// The effect: Bad, so it shows red on the State line; its own term slows the steps of a fight, the speed cap the rest.
    /// </summary>
    public static readonly StatusEffect Effect = new("rtw.postpartum", ModText.Get("Postpartum"))
    {
        Description = ModText.Get("Recovering from giving birth: moves at a fifth of the usual speed, and works and fights at half speed."),
        Tone = StatusEffectTone.Bad,
        Stacking = StatusEffectStacking.Refresh,
        Terms = [new StatusEffectTerm(ModifierTarget.Of(BodyNumber.CombatMoveSpeed), ModifierOp.Multiply, MoveFactor)],
    };

    /// <summary>
    /// Whether the character has the effect; a read only, safe on any thread while the serial step is not running.
    /// </summary>
    public static bool On(CharacterCold cold) => cold.Stats is { } stats && Effect.On(stats) is not null;

    /// <summary>
    /// The hours of postpartum left for <paramref name="parent"/> at <paramref name="now"/>: from their latest birth, 0 when it is over or they
    /// never gave birth.
    /// </summary>
    public static double HoursLeft(IEnumerable<Delivery> births, LastingId parent, double now, int hours)
    {
        double latest = double.NegativeInfinity;
        foreach (var birth in births)
        {
            if (birth.BirthParent == parent) latest = Math.Max(latest, birth.At);
        }

        return Math.Max(0, latest + hours - now);
    }

    /// <summary>
    /// The birth parents still in their postpartum hours at <paramref name="now"/>, with the hours left, by lasting id.
    /// </summary>
    public static SortedDictionary<ulong, (LastingId Parent, double Left)> Recovering(IEnumerable<Delivery> births, double now, int hours)
    {
        var recovering = new SortedDictionary<ulong, (LastingId, double)>();
        foreach (var birth in births)
        {
            double left = birth.At + hours - now;
            if (left <= 0) continue;
            if (recovering.TryGetValue(birth.BirthParent.Value, out var known) && known.Item2 >= left) continue;

            recovering[birth.BirthParent.Value] = (birth.BirthParent, left);
        }

        return recovering;
    }

    /// <summary>
    /// The walking cap for a character whose top speed is <paramref name="topSpeed"/> (units a second).
    /// </summary>
    public static float Cap(float topSpeed) => Math.Max(0, topSpeed) * MoveFactor;

    /// <summary>
    /// A combat rate the game asked about, slowed when the character has the effect.
    /// </summary>
    public static float Rate(CombatSpeedKind kind, float rate, bool postpartum) =>
        postpartum && kind != CombatSpeedKind.Projectile ? rate * CombatFactor : rate;
}
