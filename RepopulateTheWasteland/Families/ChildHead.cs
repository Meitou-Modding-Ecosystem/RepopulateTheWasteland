using System.Collections;
using System.Numerics;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A growing child's head shape (docs/repopulate-the-wasteland.md "Growing up"): look bulges on the head that give it high round cheeks, a fuller
/// forehead and a smaller chin and jaw, fading out as it grows (decided: variant 5e of the child look experiments). It uses a look bulge layer of
/// its own (<c>ModContext.AddLookBulges</c>), found by reflection as the belly's is: on a game without layers the head keeps its shape.
/// </summary>
public static class ChildHead
{
    /// <summary>
    /// The bone the bulges are placed from.
    /// </summary>
    public const string Bone = "Bip01 Head";

    /// <summary>
    /// One bulge: its centre from <see cref="Bone"/> (model units, +X the character's left, +Y up, +Z forward; about Y 0 at the mouth and Y 2 at
    /// the crown), its reach, its push for a toddler and the side it pushes.
    /// </summary>
    public readonly record struct Shape(Vector3 Offset, float Radius, float Push, Vector3 Direction);

    /// <summary>
    /// The head's bulges: a cheek under each eye, the forehead, the chin and each side of the jaw.
    /// </summary>
    public static readonly Shape[] Shapes =
    [
        new(new Vector3(0.55f, 0.9f, 0.7f), 0.45f, 0.08f, new Vector3(1, 0, 1)),
        new(new Vector3(-0.55f, 0.9f, 0.7f), 0.45f, 0.08f, new Vector3(-1, 0, 1)),
        new(new Vector3(0, 1.7f, 0.75f), 0.6f, 0.1f, Vector3.UnitZ),
        new(new Vector3(0, -0.45f, 0.9f), 0.4f, -0.08f, Vector3.UnitZ),
        new(new Vector3(0.55f, -0.2f, 0.4f), 0.45f, -0.08f, Vector3.UnitX),
        new(new Vector3(-0.55f, -0.2f, 0.4f), 0.45f, -0.08f, -Vector3.UnitX),
    ];

    /// <summary>
    /// How many strengths the head grows through (each a new look the renderer builds on a worker): one per growth step.
    /// </summary>
    public const int Steps = 20;

    /// <summary>
    /// The mod's head bulge layer, null until <see cref="Register"/> found one.
    /// </summary>
    static BulgeLayer? s_layer;

    /// <summary>
    /// Whether this game can shape the head.
    /// </summary>
    public static bool Available => s_layer is not null;

    /// <summary>
    /// Takes a bulge layer of the mod's own for heads when the game has them. Call it from <c>Initialize</c>.
    /// </summary>
    public static void Register(object context) => Use(context.GetType().GetMethod("AddLookBulges", Type.EmptyTypes)?.Invoke(context, null));

    /// <summary>
    /// Draws heads through <paramref name="layer"/> (null: none); tests hand in a layer of their own.
    /// </summary>
    internal static void Use(object? layer)
    {
        s_layer = layer is null ? null : BulgeLayer.Of(layer);
        s_layer?.SetSteps(Steps);
    }

    /// <summary>
    /// The bulges' strength at <paramref name="progress"/> of growing up: full for a toddler, none once grown.
    /// </summary>
    public static float Strength(float progress) => 1 - Math.Clamp(progress, 0, 1);

    /// <summary>
    /// Shapes <paramref name="cold"/>'s head for <paramref name="progress"/> of growing up (1 takes the shape off), touching the look only when
    /// it changed.
    /// </summary>
    public static void Show(CharacterCold cold, float progress)
    {
        if (s_layer is not { } layer) return;

        float strength = Strength(progress);
        if (strength <= 0)
        {
            if (layer.Count(cold) > 0) layer.Clear(cold);
            return;
        }

        if (layer.Count(cold) != Shapes.Length) layer.Set(cold, List(layer));
        if (Math.Abs(layer.StrengthOf(cold) - strength) >= 0.5f / Steps) layer.SetStrength(cold, strength);
    }

    /// <summary>
    /// The head's bulges at full strength, as the engine's bulges.
    /// </summary>
    static IList List(BulgeLayer layer)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(layer.BulgeType))!;
        var direction = layer.BulgeType.GetProperty("Direction");
        foreach (var shape in Shapes)
        {
            object bulge = Activator.CreateInstance(layer.BulgeType, Bone, shape.Offset, shape.Radius, shape.Push)!;
            direction?.SetValue(bulge, shape.Direction);
            list.Add(bulge);
        }

        return list;
    }
}
