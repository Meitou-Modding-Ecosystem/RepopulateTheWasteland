using System.Reflection;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The body and face a child stands up with (docs/repopulate-the-wasteland.md "Growing up"): short legs, a slim soft body, a big head, a flat
/// chest and a younger face (decided: variant 5e of the child look experiments), grown slider by slider to its adult look. Its head shape is
/// <see cref="ChildHead"/>.
/// </summary>
public static class ToddlerBody
{
    /// <summary>
    /// The body sliders a child starts at, by name (100 neutral). Several are below the races' editor limits, which a toddler needs. A bust slider
    /// of 0 squeezes the breast bones flat front to back and draws a point, so the flat chest is 40.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, float> Start = new Dictionary<string, float>
    {
        [Inheritance.HeightSlider] = 55, ["Leg length"] = 88, ["Frame"] = 72, ["Shoulders"] = 68, ["Arm bulk"] = 92, ["Legs bulk"] = 98,
        ["Stomach"] = 118, ["Waist"] = 105, ["Hands"] = 70, ["Feet"] = 70, ["Neck length"] = 70, ["Head size"] = 120, ["Chest"] = 80,
        ["Hips"] = 92, ["Breast size"] = 40, ["Breast height"] = 100, ["Breast spacing"] = 100,
    };

    /// <summary>
    /// The sliders a child starts at even when its adult look leaves them out (then at their neutral 100); the bust sliders only where it has
    /// them (a man's look has none).
    /// </summary>
    static readonly HashSet<string> AlwaysSet = [Inheritance.HeightSlider, "Head size", "Chest", "Hips"];

    /// <summary>
    /// How far a toddler's face poses are moved from its adult face's (fading out as it grows): bigger eyes, a small upturned nose, full cheeks
    /// and a narrow jaw.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, float> Face = new Dictionary<string, float>
    {
        ["big_eyes"] = 0.9f, ["long_nose"] = -0.9f, ["tiltup_nose"] = 0.6f, ["high_nose"] = -0.45f, ["wide_cheeks"] = 0.75f, ["narrow_jaw"] = 0.75f,
    };

    /// <summary>
    /// The horn length poses of a race's editor (a Shek's <c>bone_horns_top_short</c>, <c>bone_horns_bottom_short</c> and
    /// <c>bone_horns_body_short</c>), each at the weight of its slider's end with the shortest horns (its <c>max</c>; a pose's weight is the
    /// slider × 0.01); empty for a race without horns or unknown limits.
    /// </summary>
    public static Dictionary<string, float> ShortestHorns(AppearanceLimits? limits)
    {
        var horns = new Dictionary<string, float>(StringComparer.Ordinal);
        if (limits is null) return horns;

        foreach (var range in limits.Ranges)
            if (range.Target is { } pose && IsHornLength(pose)) horns[pose] = range.Max * 0.01f;
        return horns;
    }

    /// <summary>
    /// Whether <paramref name="pose"/> shortens horns as it grows (a Shek's <c>bone_horns_*_short</c>).
    /// </summary>
    static bool IsHornLength(string pose) =>
        pose.Contains("horns", StringComparison.OrdinalIgnoreCase) && pose.EndsWith("_short", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The sliders a toddler grows from: the body's (where <paramref name="adult"/> has them, or <see cref="AlwaysSet"/>), the face's and the
    /// horns' (<paramref name="horns"/>, <see cref="ShortestHorns"/>: a newborn Shek starts with the shortest), each with its toddler value and
    /// the adult value it grows to.
    /// </summary>
    public static Dictionary<string, (float Start, float Adult)> Growing(FcsRecord adult, IReadOnlyDictionary<string, float>? horns = null)
    {
        var growing = new Dictionary<string, (float, float)>(StringComparer.Ordinal);
        foreach (var (slider, value) in Start)
            if (AlwaysSet.Contains(slider) || adult.Floats.ContainsKey(slider)) growing[slider] = (value, Own(adult, slider, 100));
        foreach (var (pose, offset) in Face)
        {
            float own = Own(adult, pose, 0);
            growing[pose] = (own + offset, own);
        }

        foreach (var (pose, shortest) in horns ?? new Dictionary<string, float>()) growing[pose] = (shortest, Own(adult, pose, 0));

        return growing;
    }

    /// <summary>
    /// <paramref name="look"/>'s <paramref name="slider"/>, or <paramref name="neutral"/> when it has none.
    /// </summary>
    static float Own(FcsRecord look, string slider, float neutral) => look.Floats.TryGetValue(slider, out float v) ? v : neutral;

    /// <summary>
    /// Whether <paramref name="line"/> grows from an older toddler body (Chubby, before the face and head size grew too).
    /// </summary>
    public static bool Older(Lineage line) => line.Body.Count > 0 && !line.Body.ContainsKey("Head size");

    /// <summary>
    /// Moves a child growing from an older toddler body onto this one, keeping the adult look it grows to: a slider it already grows starts again
    /// from this toddler's value toward its adult value, a new one takes its value in <paramref name="look"/> (the child's look now, which that slider never changed).
    /// </summary>
    public static void Upgrade(Lineage line, FcsRecord look)
    {
        foreach (var (slider, (start, adult)) in Growing(look))
        {
            if (slider == Inheritance.HeightSlider) continue;

            line.Body[slider] = line.Body.TryGetValue(slider, out var old) ? (start, old.Adult) : (start, adult);
        }
    }

    /// <summary>
    /// <paramref name="look"/> with the toddler's sliders (a copy is not made).
    /// </summary>
    public static FcsRecord Toddler(FcsRecord look)
    {
        foreach (var (slider, (start, _)) in Growing(look)) look.Floats[slider] = start;
        return look;
    }

    /// <summary>
    /// A slider at <paramref name="progress"/> of growing up from <paramref name="start"/> to <paramref name="adult"/>.
    /// </summary>
    public static float At(float start, float adult, float progress) => start + (adult - start) * Math.Clamp(progress, 0, 1);

    /// <summary>
    /// The engine's look builder without the editor's limits (internal: found by reflection, null on an engine without it).
    /// </summary>
    static readonly MethodInfo? BuildLook = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.Bodies.CharacterAssembly")
        ?.GetMethod("ApplyLook", BindingFlags.NonPublic | BindingFlags.Static, [typeof(PopulationData), typeof(CharacterCold), typeof(FcsRecord), typeof(GameRecord)]);

    /// <summary>
    /// Whether this engine can give a look past the editor's limits.
    /// </summary>
    public static bool PastLimits => BuildLook?.ReturnType == typeof(bool);

    /// <summary>
    /// Gives <paramref name="cold"/> <paramref name="look"/> as it is, past the editor's limits; false when the engine can't (then edit it the
    /// usual way, which keeps the limits) or the look could not be built.
    /// </summary>
    public static bool Apply(PopulationData data, CharacterCold cold, FcsRecord look) =>
        PastLimits && BuildLook!.Invoke(null, [data, cold, look, null]) is true;
}
