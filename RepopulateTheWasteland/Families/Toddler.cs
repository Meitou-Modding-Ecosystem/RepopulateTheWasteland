using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A growing child (docs/repopulate-the-wasteland.md "Growing up"): the Toddler effect while it grows, which slows its work
/// (<see cref="PostpartumWork"/>), and for its first steps after standing up the First steps effect: a top speed rising from
/// <see cref="FirstStepsMph"/> to its own over the walking up days, in a fight too, and a forward stumble every <see cref="StumbleShortest"/> to
/// <see cref="StumbleLongest"/> seconds for the first steps days or until its Athletics reaches <see cref="SteadyAthletics"/>. All are worked out
/// from the family book's times and the child's stats, so no state of their own is saved.
/// </summary>
public static class Toddler
{
    /// <summary>
    /// The top speed on standing up, in the game's miles an hour (decided: 3).
    /// </summary>
    public const float FirstStepsMph = 3;

    /// <summary>
    /// The game's miles an hour in a world unit a second (the engine's speed readout: units a second times 0.22369362).
    /// </summary>
    public const float MphPerUnit = 0.22369362f;

    /// <summary>
    /// The shortest and longest seconds between two stumbles during the first steps (decided: 10 to 30).
    /// </summary>
    public const int StumbleShortest = 10, StumbleLongest = 30;

    /// <summary>
    /// The Athletics level at which a child stops stumbling, even inside its first steps days (decided: 10).
    /// </summary>
    public const float SteadyAthletics = 10;

    /// <summary>
    /// The key of the mod's first steps speed cap (<c>CharacterCold.SpeedCaps</c>, which holds out of a fight) and of its cap on the child's
    /// running speed range (the character's <c>ModifierTable</c> set, which holds in a fight too).
    /// </summary>
    public const string CapKey = RepopulateTheWastelandEntry.Id + ".first.steps";

    /// <summary>
    /// The effect a growing child has: plain colour (a bath does not clear it), slowing its work by the setting.
    /// </summary>
    public static readonly StatusEffect Effect = new("rtw.toddler", ModText.Get("Toddler"))
    {
        Description = ModText.Get("Still a small child: works slowly while growing up."),
        Tone = StatusEffectTone.Neutral,
        Stacking = StatusEffectStacking.Refresh,
    };

    /// <summary>
    /// The effect for the first steps after standing up: plain colour; the speed cap and the stumbles are the family system's.
    /// </summary>
    public static readonly StatusEffect FirstSteps = new("rtw.first.steps", ModText.Get("First steps"))
    {
        Description = ModText.Get("Still learning to walk: no faster than 3 mph at first, rising to a full run over the next days, and may stumble now and then."),
        Tone = StatusEffectTone.Neutral,
        Stacking = StatusEffectStacking.Refresh,
    };

    /// <summary>
    /// The top speed on standing up in world units a second.
    /// </summary>
    public static float FirstStepsSpeed => FirstStepsMph / MphPerUnit;

    /// <summary>
    /// Whether the character has <see cref="Effect"/>; a read only, safe on any thread while the serial step is not running.
    /// </summary>
    public static bool On(CharacterCold cold) => cold.Stats is { } stats && Effect.On(stats) is not null;

    /// <summary>
    /// What a growing child keeps of the speed of every kind of work, from the setting's per cent.
    /// </summary>
    public static float WorkFactor(int percent) => Math.Clamp(percent, 0, 100) / 100f;

    /// <summary>
    /// The game hours of growing up left for a child that stood up at <paramref name="born"/>, 0 once grown.
    /// </summary>
    public static double GrowingLeft(double born, double now, int growthDays) => Math.Max(0, born + Math.Max(1, growthDays) * 24.0 - now);

    /// <summary>
    /// The game hours of first steps left for a child that stood up at <paramref name="born"/>, 0 once they are over or with none set.
    /// </summary>
    public static double FirstStepsLeft(double born, double now, int days) => days <= 0 ? 0 : Math.Max(0, born + days * 24.0 - now);

    /// <summary>
    /// The game hours of walking up to speed left for a child that stood up at <paramref name="born"/>, 0 once over or with none set.
    /// </summary>
    public static double WalkUpLeft(double born, double now, int days) => FirstStepsLeft(born, now, days);

    /// <summary>
    /// Whether a child stumbles: inside its first steps days and under <see cref="SteadyAthletics"/>.
    /// </summary>
    public static bool Stumbles(double born, double now, int days, float athletics) =>
        FirstStepsLeft(born, now, days) > 0 && athletics < SteadyAthletics;

    /// <summary>
    /// The walking cap for a character whose top speed is <paramref name="topSpeed"/> (units a second), <paramref name="hours"/> after standing
    /// up: <see cref="FirstStepsSpeed"/> at first, rising evenly to its own top speed at the end of <paramref name="walkUpDays"/>; never above
    /// its own.
    /// </summary>
    public static float Cap(float topSpeed, double hours, int walkUpDays)
    {
        float top = Math.Max(0, topSpeed);
        float share = walkUpDays <= 0 ? 1 : (float)Math.Clamp(hours / (walkUpDays * 24.0), 0, 1);
        float start = Math.Min(top, FirstStepsSpeed);
        return start + (top - start) * share;
    }

    /// <summary>
    /// The cap on the race's running speed range (<c>BodyNumber.RunSpeed</c>) that holds the running value, and so the top speed, at
    /// <paramref name="cap"/> for a character of body scale <paramref name="scale"/>: the engine's running value is the range's point for the
    /// Athletics times (0.5 + 0.5 x scale), and the top speed never exceeds it.
    /// </summary>
    public static float RangeCap(float cap, float scale) => Math.Max(0, cap) / Math.Max(0.01f, 0.5f + 0.5f * scale);

    /// <summary>
    /// The seconds to the next stumble for a roll in [0, 1): between <see cref="StumbleShortest"/> and <see cref="StumbleLongest"/>.
    /// </summary>
    public static float SecondsToStumble(float roll) => StumbleShortest + Math.Clamp(roll, 0, 1) * (StumbleLongest - StumbleShortest);

    /// <summary>
    /// Whether a child may stumble now: on its own feet, out of a bed, cage or seat, not carried, not trading blows and walking. Running at a
    /// foe (<paramref name="charging"/>: out of the combat stance near it, or on a path chase from afar) counts as walking, not as fighting.
    /// </summary>
    public static bool MayStumble(bool standing, bool held, bool carried, bool fighting, bool charging, float speed) =>
        standing && !held && !carried && (!fighting || charging) && speed > MovingSpeed;

    /// <summary>
    /// Whether a fighter is running at its foe: out of the combat stance near it (<c>CharacterCold.CombatRunning</c>) or on a path chase from afar
    /// (<paramref name="chaseTarget"/>, <c>SteerState.ChaseTarget</c>, -1: none), as the engine's own approach test reads it.
    /// </summary>
    public static bool Charging(bool combatRunning, int chaseTarget) => combatRunning || chaseTarget >= 0;

    /// <summary>
    /// The fixed speed (units a second) that holds a stumbling child still: above 0, so the engine takes it in place of every speed mode and
    /// fight pace, and under <see cref="MovingSpeed"/>, so the child counts as standing and its stumble clip plays.
    /// </summary>
    public const float StumbleHold = 0.01f;

    /// <summary>
    /// A child's fixed speed after a check: <see cref="StumbleHold"/> while it stumbles, unless something else set one; back to none once it no
    /// longer stumbles, where the hold was the mod's (<paramref name="ours"/>); else <paramref name="current"/> as it is.
    /// </summary>
    public static float HeldSpeed(float current, bool stumbling, bool ours) =>
        stumbling && (current <= 0 || ours) ? StumbleHold : !stumbling && ours ? 0 : current;

    /// <summary>
    /// The speed, units a second, over which a child counts as walking for a stumble.
    /// </summary>
    public const float MovingSpeed = 1;

    /// <summary>
    /// The stumble clip for a child: the engine's hit reaction from behind, which throws the body forwards, asked of <paramref name="choose"/> (the
    /// combat system's stumble chooser: body part, big, side, 1 behind). First a big one for a leg (<paramref name="legs"/>, from the one
    /// <paramref name="start"/> picks), the base game's "back blow low", a lurch forwards of about two metres; else a light one for any part
    /// (<paramref name="parts"/>), "back blow light", a lurch in place. Null when none fits (an animal, or data with no stumbles). The light hit
    /// from the front the game plays for a blow to the chest ("mid blow light") knocks the body a metre backwards, so it is never asked.
    /// </summary>
    public static (int Clip, float Seconds)? Stumble(IReadOnlyList<string> legs, IReadOnlyList<string> parts, int start,
        Func<string, bool, (int Clip, float Seconds)?> choose)
    {
        return First(legs, start, part => choose(part, true)) ?? First(parts, start, part => choose(part, false));
    }

    /// <summary>
    /// The first clip <paramref name="choose"/> gives for the parts from the one <paramref name="start"/> picks on; null when none does.
    /// </summary>
    static (int Clip, float Seconds)? First(IReadOnlyList<string> parts, int start, Func<string, (int Clip, float Seconds)?> choose)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (choose(parts[(start + i) % parts.Count]) is { Seconds: > 0 } clip) return clip;
        }

        return null;
    }

    /// <summary>
    /// The side a stumble is asked from: behind (the combat system's <c>StumbleChooser</c> side 1), so it throws the child forwards.
    /// </summary>
    public const int StumbleFromBehind = 1;
}
