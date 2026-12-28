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
        // 1 Small adult
        new() { ["Height"] = 55 },
        // 2 Classic toddler
        new()
        {
            ["Height"] = 55, ["Head size"] = 150, ["Leg length"] = 70, ["Hands"] = 80, ["Feet"] = 85, ["Neck"] = 80, ["Neck length"] = 80,
            ["Shoulders"] = 85, ["Frame"] = 90,
        },
        // 3 Chubby
        new()
        {
            ["Height"] = 55, ["Head size"] = 145, ["Leg length"] = 70, ["Hands"] = 85, ["Feet"] = 85, ["Neck"] = 80, ["Neck length"] = 75,
            ["Shoulders"] = 85, ["Frame"] = 110, ["Arm bulk"] = 130, ["Legs bulk"] = 130, ["Stomach"] = 140, ["Waist"] = 120,
        },
        // 4 Lanky kid
        new()
        {
            ["Height"] = 65, ["Head size"] = 125, ["Leg length"] = 95, ["Frame"] = 80, ["Arm bulk"] = 75, ["Legs bulk"] = 80, ["Shoulders"] = 85,
        },
        // 5 Storybook
        new()
        {
            ["Height"] = 50, ["Head size"] = 175, ["Leg length"] = 60, ["Hands"] = 70, ["Feet"] = 80, ["Neck"] = 70, ["Neck length"] = 70,
            ["Shoulders"] = 80, ["Stomach"] = 115,
        },
    ];

    static readonly MethodInfo? ApplyLook = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.Bodies.CharacterAssembly")?.GetMethod("ApplyLook", BindingFlags.NonPublic | BindingFlags.Static);

    /// <summary>
    /// Gives the character proposal <paramref name="number"/> (also flattening the bust); a message for the debug row.
    /// </summary>
    public static string Apply(PopulationData data, CharacterCold cold, FcsRecord look, int number)
    {
        if (number < 1 || number > Looks.Length) return "Type a look number from 1 to 5 in the field.";
        if (ApplyLook is null) return "This Meitou has no ApplyLook.";

        foreach (var (slider, value) in Looks[number - 1]) look.Floats[slider] = value;
        look.Floats["Breast size"] = 0;
        bool ok = (bool)ApplyLook.Invoke(null, [data, cold, look, null])!;
        return ok ? $"Toddler look {number} on {cold.Name}." : $"Toddler look {number} could not be built on {cold.Name}.";
    }
}
