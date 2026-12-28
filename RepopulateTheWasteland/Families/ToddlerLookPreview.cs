using System.Reflection;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// PREVIEW ONLY (never merged): five proposed toddler looks as body slider sets, applied past the race's editor limits through the engine's
/// internal look builder, for pictures to choose from.
/// </summary>
public static class ToddlerLookPreview
{
    /// <summary>
    /// The proposals, 1 to 5, by slider name (100 neutral).
    /// </summary>
    public static readonly Dictionary<string, float>[] Looks =
    [
        // 1 Even: everything shorter and slighter, adult proportions below the neck
        new()
        {
            ["Height"] = 55, ["Leg length"] = 100, ["Frame"] = 65, ["Shoulders"] = 70, ["Arm bulk"] = 80, ["Legs bulk"] = 80, ["Hands"] = 65,
            ["Feet"] = 65, ["Neck length"] = 80,
        },
        // 2 Short legs: a toddler's longer body and shorter legs
        new()
        {
            ["Height"] = 55, ["Leg length"] = 88, ["Frame"] = 70, ["Shoulders"] = 70, ["Arm bulk"] = 85, ["Legs bulk"] = 85, ["Hands"] = 65,
            ["Feet"] = 70, ["Neck"] = 85, ["Neck length"] = 75,
        },
        // 3 Chubby: short legs, round belly, soft limbs
        new()
        {
            ["Height"] = 55, ["Leg length"] = 88, ["Frame"] = 80, ["Shoulders"] = 75, ["Arm bulk"] = 120, ["Legs bulk"] = 120, ["Stomach"] = 135,
            ["Waist"] = 115, ["Hands"] = 70, ["Feet"] = 70, ["Neck length"] = 70,
        },
        // 4 Lanky: taller and thin
        new()
        {
            ["Height"] = 65, ["Leg length"] = 100, ["Frame"] = 60, ["Shoulders"] = 65, ["Arm bulk"] = 65, ["Legs bulk"] = 65, ["Hands"] = 70,
            ["Feet"] = 75,
        },
        // 5 Tiny: the smallest body, short legs
        new()
        {
            ["Height"] = 50, ["Leg length"] = 85, ["Frame"] = 60, ["Shoulders"] = 60, ["Arm bulk"] = 80, ["Legs bulk"] = 80, ["Hands"] = 60,
            ["Feet"] = 65, ["Neck length"] = 65, ["Stomach"] = 110,
        },
    ];

    /// <summary>
    /// Every slider a look sets, put back to 100 before a look so looks applied one after another don't mix; the head stays the character's own.
    /// </summary>
    static readonly string[] Reset = Looks.SelectMany(l => l.Keys).Distinct().ToArray();

    static readonly MethodInfo? ApplyLook = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.Bodies.CharacterAssembly")?.GetMethod("ApplyLook", BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>
    /// Gives the character proposal <paramref name="number"/> (also flattening the bust); a message for the debug row.
    /// </summary>
    public static string Apply(PopulationData data, CharacterCold cold, FcsRecord look, int number)
    {
        if (number < 1 || number > Looks.Length) return "Type a look number from 1 to 5 in the field.";
        if (ApplyLook is null) return "This Meitou has no ApplyLook.";

        foreach (var slider in Reset) look.Floats[slider] = 100;
        foreach (var (slider, value) in Looks[number - 1]) look.Floats[slider] = value;
        look.Floats["Breast size"] = 0;
        bool ok = (bool)ApplyLook.Invoke(null, [data, cold, look, null])!;
        return ok ? $"Toddler look {number} on {cold.Name}." : $"Toddler look {number} could not be built on {cold.Name}.";
    }
}
