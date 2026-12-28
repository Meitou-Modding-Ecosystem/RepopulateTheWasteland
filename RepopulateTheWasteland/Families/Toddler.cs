using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A growing child (docs/repopulate-the-wasteland.md "Growing up"): the Toddler effect while it grows, which slows its work
/// (<see cref="PostpartumWork"/>), and for its first steps after standing up the First steps effect: no faster than
/// <see cref="FirstStepsMph"/>, stumbling every <see cref="StumbleShortest"/> to <see cref="StumbleLongest"/> seconds. Both are worked out from the
/// family book's times, so no state of their own is saved.
/// </summary>
public static class Toddler
{
    /// <summary>
    /// The top speed during the first steps, in the game's miles an hour (decided: 3).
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
    /// The key of the mod's first steps speed cap (<c>CharacterCold.SpeedCaps</c>).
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
        Description = ModText.Get("Still learning to walk: no faster than a slow walk, and stumbles now and then."),
        Tone = StatusEffectTone.Neutral,
        Stacking = StatusEffectStacking.Refresh,
    };

    /// <summary>
    /// The first steps' top speed in world units a second.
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
    /// The walking cap during the first steps for a character whose top speed is <paramref name="topSpeed"/> (units a second): never above it.
    /// </summary>
    public static float Cap(float topSpeed) => Math.Min(Math.Max(0, topSpeed), FirstStepsSpeed);

    /// <summary>
    /// The seconds to the next stumble for a roll in [0, 1): between <see cref="StumbleShortest"/> and <see cref="StumbleLongest"/>.
    /// </summary>
    public static float SecondsToStumble(float roll) => StumbleShortest + Math.Clamp(roll, 0, 1) * (StumbleLongest - StumbleShortest);

    /// <summary>
    /// Whether a child may stumble now: on its own feet, out of a bed, cage or seat, not carried, not fighting and walking.
    /// </summary>
    public static bool MayStumble(bool standing, bool held, bool carried, bool fighting, float speed) =>
        standing && !held && !carried && !fighting && speed > MovingSpeed;

    /// <summary>
    /// The speed, units a second, over which a child counts as walking for a stumble.
    /// </summary>
    public const float MovingSpeed = 1;

    /// <summary>
    /// The stumble clip for a child: the engine's own light hit reaction from the front, asked of <paramref name="choose"/> (the combat
    /// system's stumble chooser) for each of the child's body parts from the one <paramref name="start"/> picks, so the first part that has one
    /// gives it; null when none does (an animal, or data with no stumbles).
    /// </summary>
    public static (int Clip, float Seconds)? Stumble(IReadOnlyList<string> parts, int start, Func<string, (int Clip, float Seconds)?> choose)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (choose(parts[(start + i) % parts.Count]) is { Seconds: > 0 } clip) return clip;
        }

        return null;
    }
}
