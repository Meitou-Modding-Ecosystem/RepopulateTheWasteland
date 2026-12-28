using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A growing child's body (docs/repopulate-the-wasteland.md "Growing up"): it stands up small and chubby, its head its own size, as a child copy
/// of its race whose editor has no limits, and grows into its inherited adult body, taking its race back when grown.
/// </summary>
public static class ToddlerBody
{
    /// <summary>
    /// The prefix of the child RACE records the mod makes, one per registered race: <c>rtw.child.race.&lt;race string id&gt;</c>.
    /// </summary>
    public const string ChildRacePrefix = "rtw.child.race.";

    /// <summary>
    /// String on a child RACE: the race it grows into.
    /// </summary>
    public const string GrowsInto = "rtw grows into";

    /// <summary>
    /// The body sliders a child stands up with (decided: the third proposed look, "chubby": short legs, a round belly and soft limbs, the head
    /// left at its own size), each eased to the adult's while it grows.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, float> Start = new Dictionary<string, float>(StringComparer.Ordinal)
    {
        ["Height"] = 55, ["Leg length"] = 88, ["Frame"] = 80, ["Shoulders"] = 75, ["Arm bulk"] = 120, ["Legs bulk"] = 120, ["Stomach"] = 135,
        ["Waist"] = 115, ["Hands"] = 70, ["Feet"] = 70, ["Neck length"] = 70, ["Breast size"] = 0,
    };

    /// <summary>
    /// The value a slider the adult look leaves unset grows toward (the game's neutral).
    /// </summary>
    public const float Neutral = 100;

    /// <summary>
    /// The race <paramref name="race"/> is the child copy of; null when it is no child race.
    /// </summary>
    public static string? AdultRaceOf(GameRecord race) => race.GetString(GrowsInto) is { Length: > 0 } adult ? adult : null;

    /// <summary>
    /// The adult's value of each <see cref="Start"/> slider in <paramref name="adult"/> (NaN where it leaves one unset).
    /// </summary>
    public static Dictionary<string, float> AdultOf(FcsRecord adult) =>
        Start.Keys.ToDictionary(k => k, k => adult.Floats.TryGetValue(k, out float v) ? v : float.NaN, StringComparer.Ordinal);

    /// <summary>
    /// <paramref name="look"/> with each body slider <paramref name="progress"/> (0 to 1) of the way from <see cref="Start"/> to
    /// <paramref name="adult"/>; grown, a slider the adult left unset is unset again.
    /// </summary>
    public static FcsRecord Shape(FcsRecord look, IReadOnlyDictionary<string, float> adult, float progress)
    {
        float t = Math.Clamp(progress, 0, 1);
        foreach (var (key, start) in Start)
        {
            float target = adult.GetValueOrDefault(key, float.NaN);
            if (float.IsNaN(target) && t >= 1) look.Floats.Remove(key);
            else look.Floats[key] = start + ((float.IsNaN(target) ? Neutral : target) - start) * t;
        }

        return look;
    }

    /// <summary>
    /// <paramref name="look"/> naming <paramref name="race"/> as its race.
    /// </summary>
    public static FcsRecord OfRace(FcsRecord look, string race)
    {
        look.References["race"] = [new FcsReference(race, 0, 0, 0)];
        return look;
    }
}
