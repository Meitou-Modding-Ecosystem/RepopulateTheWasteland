using System.Numerics;
using System.Reflection;
using Meitou.Simulation.Carriers;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Mod clips with the engine's optional timing and drawn pose (<c>ModClip.Start</c>, <c>Rate</c>, <c>Drawn</c>; MeitouClientSandbox, not yet
/// upstream), found by reflection: on a Meitou without them the clip is the plain name and end, as before.
/// </summary>
public static class ModClips
{
    /// <summary>
    /// <c>ModClip.Start</c>, <c>Rate</c> and <c>Drawn</c>, each null where the engine lacks it.
    /// </summary>
    static readonly PropertyInfo? StartProperty = Find("Start"), RateProperty = Find("Rate"), DrawnProperty = Find("Drawn");

    /// <summary>
    /// The engine's <c>ModClipPose(Vector3, Quaternion)</c>, null where it lacks it.
    /// </summary>
    static readonly Type? PoseType = typeof(ModClip).Assembly.GetType("Meitou.Simulation.Carriers.ModClipPose");

    /// <summary>
    /// Whether the engine has the shared clock (<c>Start</c>).
    /// </summary>
    public static bool HasClock => StartProperty is not null;

    /// <summary>
    /// Whether the engine draws a mod clip at a pose (<c>Drawn</c>).
    /// </summary>
    public static bool HasDrawnPose => DrawnProperty is not null && PoseType is not null;

    static PropertyInfo? Find(string name) => typeof(ModClip).GetProperty(name, BindingFlags.Public | BindingFlags.Instance) is { CanWrite: true } p
        ? p
        : null;

    /// <summary>
    /// A clip held until <paramref name="until"/>, from the shared start <paramref name="start"/> at <paramref name="rate"/> (null: the task's)
    /// and drawn at <paramref name="drawn"/> (null: where the character is), as far as the engine has each.
    /// </summary>
    public static ModClip Make(string name, long until, long? start = null, float? rate = null, (Vector3 Position, Quaternion Rotation)? drawn = null)
    {
        object clip = new ModClip(name, until);
        if (start is { } s) StartProperty?.SetValue(clip, (long?)s);
        if (rate is { } r) RateProperty?.SetValue(clip, (float?)r);
        if (drawn is { } d && HasDrawnPose) DrawnProperty!.SetValue(clip, Activator.CreateInstance(PoseType!, d.Position, d.Rotation));
        return (ModClip)clip;
    }

    /// <summary>
    /// The shared start of a clip made by <see cref="Make"/> (null: none, or an engine without it).
    /// </summary>
    public static long? StartOf(ModClip clip) => StartProperty?.GetValue(clip) as long?;
}
