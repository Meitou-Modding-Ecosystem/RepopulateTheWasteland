using System.Collections;
using System.Numerics;
using System.Reflection;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The visible belly (docs/repopulate-the-wasteland.md "Belly"): look bulges in front of the lower spine that grows in steps through the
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
    /// One look bulge of the belly: its centre from <see cref="Bone"/> (model units, +Z forward), its reach and its push at full term (the engine
    /// holds a push below 0.45 of the reach).
    /// </summary>
    public readonly record struct Shape(Vector3 Offset, float Radius, float FullPush);

    /// <summary>
    /// The belly's bulges, applied in turn: a deeper, higher one rounds the top from under the breasts and a shallower, lower one fills the
    /// front down to the groin, so the side view is one smooth curve rather than a point at the navel. Fitted against the base game's
    /// <c>human_female.mesh</c> and skeleton: about 1.5 units forward at full term, the chest and groin about 0.1. The last two sit inside each
    /// breast (its front vertices' centre, 0.7 back) and enlarge it slightly: up to about 0.23 units at full term.
    /// </summary>
    public static readonly Shape[] Shapes =
    [
        new(new Vector3(0, 1.15f, -0.43f), 4.1f, 1.84f),
        new(new Vector3(0, 0.83f, 0.54f), 4.5f, 2.02f),
        new(new Vector3(0.9f, 3.86f, 0.84f), 1.8f, 0.8f),
        new(new Vector3(-0.92f, 3.84f, 0.84f), 1.8f, 0.8f),
    ];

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
    /// The push of <paramref name="shape"/> at <paramref name="step"/>.
    /// </summary>
    public static float Push(Shape shape, int step) => shape.FullPush * Math.Clamp(step, 0, Steps) / Steps;

    /// <summary>
    /// Shows step <paramref name="step"/> on <paramref name="cold"/> (0 takes the belly off), touching the look only when the step changed.
    /// </summary>
    public static void Show(CharacterCold cold, int step)
    {
        if (!Available) return;

        int now = Current(cold);
        if (now == step) return;

        Property!.SetValue(cold, step == 0 ? Empty() : List(step));
    }

    /// <summary>
    /// The step <paramref name="cold"/> shows now: read back from its first bulge's push, 0 for none.
    /// </summary>
    static int Current(CharacterCold cold)
    {
        if (Property!.GetValue(cold) is not IList { Count: > 0 } list) return 0;
        if (list[0] is not { } bulge || BulgeType!.GetProperty("Push")?.GetValue(bulge) is not float push) return -1;

        return list.Count == Shapes.Length ? (int)Math.Round(push / Shapes[0].FullPush * Steps) : -1;
    }

    /// <summary>
    /// An empty list of the engine's bulges.
    /// </summary>
    static IList Empty() => (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(BulgeType!))!;

    /// <summary>
    /// A list of the belly's bulges at <paramref name="step"/>.
    /// </summary>
    static IList List(int step)
    {
        var list = Empty();
        foreach (var shape in Shapes) list.Add(Activator.CreateInstance(BulgeType!, Bone, shape.Offset, shape.Radius, Push(shape, step)));
        return list;
    }
}
