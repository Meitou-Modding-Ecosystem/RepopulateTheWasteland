using System.Reflection;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The body a child stands up with (docs/repopulate-the-wasteland.md "Growing up"): short legs, a round belly and soft limbs (decided: look 3,
/// "Chubby", of the toddler pictures), grown slider by slider to its adult look. The head and the rest of the look are the adult's from the start.
/// </summary>
public static class ToddlerBody
{
    /// <summary>
    /// The sliders a child starts at, by name (100 neutral). Several are below the races' editor limits, which a toddler needs.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, float> Start = new Dictionary<string, float>
    {
        [Inheritance.HeightSlider] = 55, ["Leg length"] = 88, ["Frame"] = 80, ["Shoulders"] = 75, ["Arm bulk"] = 120, ["Legs bulk"] = 120,
        ["Stomach"] = 135, ["Waist"] = 115, ["Hands"] = 70, ["Feet"] = 70, ["Neck length"] = 70, ["Breast size"] = 0,
    };

    /// <summary>
    /// <paramref name="look"/> with the toddler's sliders (a copy is not made).
    /// </summary>
    public static FcsRecord Toddler(FcsRecord look)
    {
        foreach (var (slider, value) in Start) look.Floats[slider] = value;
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
