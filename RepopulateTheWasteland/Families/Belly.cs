using System.Collections;
using System.Numerics;
using System.Reflection;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The visible belly (docs/repopulate-the-wasteland.md "Belly"): a look bulge in front of the lower spine that grows in steps through the
/// pregnancy. It uses the engine's look bulges (<c>CharacterCold.LookBulges</c>, MeitouClientSandbox, not yet upstream), found by reflection: on a
/// game without them the belly is not shown and nothing else changes.
/// </summary>
public static class Belly
{
    /// <summary>
    /// The bone the belly is placed from.
    /// </summary>
    public const string Bone = "Bip01 Spine";

    /// <summary>
    /// The belly's centre from the bone (model units, +Z forward): about half a unit inside the belly's surface on <c>human_female.mesh</c>, so the
    /// whole front of the belly moves rather than a few vertices next to the centre (measured against the base game's female body and
    /// skeleton: about 1.6 units forward at full term, the chest and groin under 0.05).
    /// </summary>
    public static readonly Vector3 Offset = new(0, 1.3f, 0.8f);

    /// <summary>
    /// The belly's reach in model units.
    /// </summary>
    public const float Radius = 5.0f;

    /// <summary>
    /// The push at full term in model units (the engine holds it below 0.45 of the radius).
    /// </summary>
    public const float FullPush = 2.25f;

    /// <summary>
    /// How many sizes the belly grows through (each a new look the renderer builds on a worker).
    /// </summary>
    public const int Steps = 8;

    /// <summary>
    /// The share of the pregnancy before the belly shows.
    /// </summary>
    public const double Hidden = 1.0 / 6;

    /// <summary>
    /// The engine's <c>CharacterCold.LookBulges</c>, null on a game without look bulges.
    /// </summary>
    static readonly PropertyInfo? Property = typeof(CharacterCold).GetProperty("LookBulges");

    /// <summary>
    /// The engine's <c>LookBulge</c> type, null on a game without look bulges.
    /// </summary>
    static readonly Type? BulgeType = Property?.PropertyType.GetGenericArguments().FirstOrDefault();

    /// <summary>
    /// Whether this game can show the belly.
    /// </summary>
    public static bool Available => Property is not null && BulgeType is not null;

    /// <summary>
    /// The belly's size step at <paramref name="progress"/> of the pregnancy: 0 (none) until <see cref="Hidden"/>, then up to <see cref="Steps"/>
    /// at the end.
    /// </summary>
    public static int Step(double progress)
    {
        if (progress <= Hidden) return 0;

        double grown = Math.Clamp((progress - Hidden) / (1 - Hidden), 0, 1);
        return Math.Max(1, (int)Math.Ceiling(grown * Steps));
    }

    /// <summary>
    /// The push at <paramref name="step"/>.
    /// </summary>
    public static float Push(int step) => FullPush * Math.Clamp(step, 0, Steps) / Steps;

    /// <summary>
    /// Shows step <paramref name="step"/> on <paramref name="cold"/> (0 takes the belly off), touching the look only when the step changed.
    /// </summary>
    public static void Show(CharacterCold cold, int step)
    {
        if (!Available) return;

        int now = Current(cold);
        if (now == step) return;

        Property!.SetValue(cold, step == 0 ? Empty() : List(Push(step)));
    }

    /// <summary>
    /// The step <paramref name="cold"/> shows now: read back from its push, 0 for none.
    /// </summary>
    static int Current(CharacterCold cold)
    {
        if (Property!.GetValue(cold) is not IList { Count: > 0 } list) return 0;
        if (list[0] is not { } bulge || BulgeType!.GetProperty("Push")?.GetValue(bulge) is not float push) return -1;

        return (int)Math.Round(push / FullPush * Steps);
    }

    /// <summary>
    /// An empty list of the engine's bulges.
    /// </summary>
    static IList Empty() => (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(BulgeType!))!;

    /// <summary>
    /// A list of the one belly bulge with <paramref name="push"/>.
    /// </summary>
    static IList List(float push)
    {
        var list = Empty();
        list.Add(Activator.CreateInstance(BulgeType!, Bone, Offset, Radius, push));
        return list;
    }
}
