using System.Reflection;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Production;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Halves the work speed of a character with <see cref="Postpartum.Effect"/> (docs/repopulate-the-wasteland.md "Postpartum"), and slows a growing
/// child's with <see cref="Toddler.Effect"/> to the setting's share ("Growing up"). The engine has no
/// work speed for mods to change, so a Harmony prefix on each step that turns a frame of work into progress halves the frame it is handed: the
/// machine step (production, crafting, research and farming) and the building, door repair and dismantling steps. Each is far over the JIT's
/// inlining size, so the prefix always runs.
/// </summary>
public static class PostpartumWork
{
    /// <summary>
    /// The steps patched, by type and method name; each takes the worker as <c>cold</c> and the frame as <c>dt</c>.
    /// </summary>
    public static readonly (Type Type, string Method)[] Steps =
    [
        (typeof(ProductionSystem), "WorkStep"),
        (typeof(ConstructionSystem), "BuildStep"),
        (typeof(ConstructionSystem), "DoorStep"),
        (typeof(ConstructionSystem), "DismantleStep"),
    ];

    /// <summary>
    /// Patches every step; logs each the running game lacks (renamed or reshaped), whose work then goes at the usual speed.
    /// </summary>
    public static void Register(ModContext context)
    {
        var prefix = new HarmonyMethod(typeof(PostpartumWork), nameof(Prefix));
        foreach (var (type, method) in Steps)
        {
            if (Target(type, method) is { } target) context.Harmony.Patch(target, prefix: prefix);
            else context.Log($"postpartum: {type.Name}.{method} not in this game, so its work goes at the usual speed");
        }
    }

    /// <summary>
    /// The step to patch: a method of that name taking a <see cref="CharacterCold"/> named <c>cold</c> and a float named <c>dt</c>; null when the
    /// running game has none.
    /// </summary>
    public static MethodInfo? Target(Type type, string method) =>
        AccessTools.Method(type, method) is { } m && HasParameter(m, "cold", typeof(CharacterCold)) && HasParameter(m, "dt", typeof(float))
            ? m
            : null;

    /// <summary>
    /// The frame a step works with: <paramref name="dt"/>, times <see cref="Postpartum.WorkFactor"/> while the worker has the effect.
    /// </summary>
    public static float Frame(float dt, bool postpartum) => postpartum ? dt * Postpartum.WorkFactor : dt;

    /// <summary>
    /// The frame a step works with: <see cref="Frame(float, bool)"/>, then times <paramref name="toddlerFactor"/> while the worker is a growing
    /// child.
    /// </summary>
    public static float Frame(float dt, bool postpartum, bool toddler, float toddlerFactor) =>
        toddler ? Frame(dt, postpartum) * toddlerFactor : Frame(dt, postpartum);

    static bool HasParameter(MethodInfo method, string name, Type type) =>
        method.GetParameters().Any(p => p.Name == name && p.ParameterType == type);

    /// <summary>
    /// The prefix: Harmony binds <paramref name="cold"/> and <paramref name="dt"/> by the step's own parameter names.
    /// </summary>
    static void Prefix(CharacterCold cold, ref float dt) =>
        dt = Frame(dt, Postpartum.On(cold), Toddler.On(cold), Toddler.WorkFactor(FamilySettings.Current.ToddlerWorkPercent));
}
