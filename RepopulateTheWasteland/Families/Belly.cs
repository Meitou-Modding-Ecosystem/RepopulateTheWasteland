using System.Collections;
using System.Numerics;
using System.Reflection;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The visible belly (docs/repopulate-the-wasteland.md "Belly"): look bulges in front of the lower spine that grows in steps through the
/// pregnancy. It uses the mod's own look bulge layer (<c>ModContext.AddLookBulges</c>, Meitou 0.34.0), found by reflection so older Meitou
/// releases still load the mod: there the belly is not shown and nothing else changes.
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
    /// The mod's own bulge layer (<c>ModContext.AddLookBulges</c>), null until <see cref="Register"/> found one.
    /// </summary>
    static BulgeLayer? s_layer;

    /// <summary>
    /// The engine's <c>LookBulge</c> type, null on a game without look bulges.
    /// </summary>
    static Type? BulgeType => s_layer?.BulgeType;

    /// <summary>
    /// Whether this game can show the belly.
    /// </summary>
    public static bool Available => s_layer is not null;

    /// <summary>
    /// Takes the mod's own bulge layer when the game has them (<c>ModContext.AddLookBulges</c>, found by reflection), rounding its strength to
    /// <see cref="Steps"/>. Call it from <c>Initialize</c>; on a game without layers the belly does nothing.
    /// </summary>
    public static void Register(object context)
    {
        var add = context.GetType().GetMethod("AddLookBulges", Type.EmptyTypes);
        Use(add?.Invoke(context, null));
    }

    /// <summary>
    /// Draws the belly through <paramref name="layer"/> (null: no belly), when it has the layer calls; tests hand in a stand-in.
    /// </summary>
    internal static void Use(object? layer)
    {
        s_layer = layer is null ? null : BulgeLayer.Of(layer);
        s_layer?.SetSteps(Steps);
    }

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
        if (s_layer is not { } layer) return;

        step = Math.Clamp(step, 0, Steps);
        if (Current(cold) != step) ShowLayered(layer, cold, step);
    }

    /// <summary>
    /// The step <paramref name="cold"/> shows now (0 for none, -1 for bulges the belly did not set).
    /// </summary>
    internal static int Current(CharacterCold cold) => s_layer is { } layer ? CurrentLayered(layer, cold) : 0;

    /// <summary>
    /// Shows <paramref name="step"/> through the mod's layer: the full-term bulges once, scaled by the layer's strength, so each step only
    /// changes the strength.
    /// </summary>
    static void ShowLayered(BulgeLayer layer, CharacterCold cold, int step)
    {
        if (step == 0)
        {
            layer.Clear(cold);
            return;
        }

        if (layer.Count(cold) != Shapes.Length) layer.Set(cold, List(Steps));
        layer.SetStrength(cold, (float)step / Steps);
    }

    /// <summary>
    /// The step the mod's layer shows on <paramref name="cold"/>: its strength in steps, 0 with no bulges.
    /// </summary>
    static int CurrentLayered(BulgeLayer layer, CharacterCold cold)
    {
        int count = layer.Count(cold);
        if (count == 0) return 0;

        return count == Shapes.Length ? (int)Math.Round(layer.StrengthOf(cold) * Steps) : -1;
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
