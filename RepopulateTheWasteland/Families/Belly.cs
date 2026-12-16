using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The visible belly (docs/repopulate-the-wasteland.md "Belly"): look bulges in front of the lower spine that grows in steps through the
/// pregnancy. It uses the engine's look bulges (MeitouClientSandbox, not yet upstream), found by reflection: the mod's own bulge layer
/// (<c>ModContext.AddLookBulges</c>) where the game has one, else the older shared list <c>CharacterCold.LookBulges</c>; on a game without either
/// the belly is not shown and nothing else changes.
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
    /// The engine's fork-only shared list <c>CharacterCold.LookBulges</c>, null on a game without it; used only when the game has no bulge layers.
    /// </summary>
    static readonly PropertyInfo? Property = typeof(CharacterCold).GetProperty("LookBulges");

    /// <summary>
    /// The mod's own bulge layer (<c>ModContext.AddLookBulges</c>), null until <see cref="Register"/> found one.
    /// </summary>
    static BulgeLayer? s_layer;

    /// <summary>
    /// Older forks expose just one shared slot. Replace or clear only the list this mod last installed on that character.
    /// </summary>
    static readonly ConditionalWeakTable<CharacterCold, IList> SharedLists = new();

    /// <summary>
    /// The engine's <c>LookBulge</c> type, null on a game without look bulges.
    /// </summary>
    static Type? BulgeType => s_layer?.BulgeType ?? Property?.PropertyType.GetGenericArguments().FirstOrDefault();

    /// <summary>
    /// Whether this game can show the belly.
    /// </summary>
    public static bool Available => s_layer is not null || (Property is not null && BulgeType is not null);

    /// <summary>
    /// Whether the belly is drawn through the mod's own bulge layer rather than the shared list.
    /// </summary>
    public static bool Layered => s_layer is not null;

    /// <summary>
    /// Takes the mod's own bulge layer when the game has them (<c>ModContext.AddLookBulges</c>, found by reflection), rounding its strength to
    /// <see cref="Steps"/>. Call it from <c>Initialize</c>; on a game without layers the belly keeps to the shared list, or does nothing.
    /// </summary>
    public static void Register(object context)
    {
        var add = context.GetType().GetMethod("AddLookBulges", Type.EmptyTypes);
        Use(add?.Invoke(context, null));
    }

    /// <summary>
    /// Draws the belly through <paramref name="layer"/> (null: back to the shared list), when it has the layer calls; tests hand in a stand-in.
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
        if (!Available) return;

        step = Math.Clamp(step, 0, Steps);
        int now = Current(cold);
        if (now == step) return;

        if (s_layer is { } layer) ShowLayered(layer, cold, step);
        else if (now >= 0)
        {
            Property!.SetValue(cold, step == 0 ? Empty() : List(step));
            SharedLists.Remove(cold);
            if (step != 0 && Property.GetValue(cold) is IList stored) SharedLists.Add(cold, stored);
        }
    }

    /// <summary>
    /// The step <paramref name="cold"/> shows now (0 for none, -1 for a look the belly did not set).
    /// </summary>
    internal static int Current(CharacterCold cold) => s_layer is { } layer ? CurrentLayered(layer, cold) : CurrentShared(cold);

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
    /// The step the shared list shows on <paramref name="cold"/>: read back from its first bulge's push, 0 for none.
    /// </summary>
    static int CurrentShared(CharacterCold cold)
    {
        var shared = Property!.GetValue(cold);
        if (shared is null or IList { Count: 0 }) return 0;
        if (shared is not IList list) return -1;
        if (!SharedLists.TryGetValue(cold, out var owned) || !ReferenceEquals(list, owned)) return -1;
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

    /// <summary>
    /// The calls of the engine's <c>ModLookBulges</c> layer, found by reflection: <c>Set</c>, <c>SetStrength</c>, <c>StrengthOf</c>, <c>Of</c>,
    /// <c>Clear</c> and <c>Steps</c>.
    /// </summary>
    sealed class BulgeLayer
    {
        /// <summary>
        /// The layer object.
        /// </summary>
        readonly object _layer;

        /// <summary>
        /// <c>Set(CharacterCold, IReadOnlyList&lt;LookBulge&gt;)</c>.
        /// </summary>
        readonly MethodInfo _set;

        /// <summary>
        /// <c>SetStrength(CharacterCold, float)</c>.
        /// </summary>
        readonly MethodInfo _setStrength;

        /// <summary>
        /// <c>StrengthOf(CharacterCold)</c>.
        /// </summary>
        readonly Func<CharacterCold, float> _strengthOf;

        /// <summary>
        /// <c>Of(CharacterCold)</c>.
        /// </summary>
        readonly Func<CharacterCold, IEnumerable> _of;

        /// <summary>
        /// <c>Clear(CharacterCold)</c>.
        /// </summary>
        readonly MethodInfo _clear;

        /// <summary>
        /// The engine's <c>LookBulge</c> type, read from <c>Set</c>'s list.
        /// </summary>
        public Type BulgeType { get; }

        BulgeLayer(object layer, MethodInfo set, MethodInfo setStrength, MethodInfo strengthOf, MethodInfo of, MethodInfo clear, Type bulgeType)
        {
            _layer = layer;
            _set = set;
            _setStrength = setStrength;
            _strengthOf = strengthOf.CreateDelegate<Func<CharacterCold, float>>(layer);
            _of = of.CreateDelegate<Func<CharacterCold, IEnumerable>>(layer);
            _clear = clear;
            BulgeType = bulgeType;
        }

        /// <summary>
        /// The calls of <paramref name="layer"/>, null when it lacks any of them.
        /// </summary>
        public static BulgeLayer? Of(object layer)
        {
            var type = layer.GetType();
            var set = type.GetMethods().FirstOrDefault(m => m.Name == "Set" && Takes(m, typeof(CharacterCold)));
            var bulgeType = set?.GetParameters()[1].ParameterType.GetGenericArguments().FirstOrDefault();
            var setStrength = type.GetMethod("SetStrength", [typeof(CharacterCold), typeof(float)]);
            var strengthOf = type.GetMethod("StrengthOf", [typeof(CharacterCold)]);
            var of = type.GetMethod("Of", [typeof(CharacterCold)]);
            var clear = type.GetMethod("Clear", [typeof(CharacterCold)]);
            if (set is null || bulgeType is null || setStrength is null || strengthOf is null || of is null || clear is null
                || strengthOf.ReturnType != typeof(float) || !typeof(IEnumerable).IsAssignableFrom(of.ReturnType)) return null;

            return new BulgeLayer(layer, set, setStrength, strengthOf, of, clear, bulgeType);
        }

        /// <summary>
        /// Rounds the layer's strengths to <paramref name="steps"/>, where the layer can.
        /// </summary>
        public void SetSteps(int steps) => _layer.GetType().GetProperty("Steps")?.SetValue(_layer, steps);

        /// <summary>
        /// Sets the layer's bulges on <paramref name="cold"/>.
        /// </summary>
        public void Set(CharacterCold cold, IList bulges) => _set.Invoke(_layer, [cold, bulges]);

        /// <summary>
        /// Sets the layer's strength on <paramref name="cold"/>.
        /// </summary>
        public void SetStrength(CharacterCold cold, float strength) => _setStrength.Invoke(_layer, [cold, strength]);

        /// <summary>
        /// The layer's strength on <paramref name="cold"/>.
        /// </summary>
        public float StrengthOf(CharacterCold cold) => _strengthOf(cold);

        /// <summary>
        /// How many bulges the layer has on <paramref name="cold"/>.
        /// </summary>
        public int Count(CharacterCold cold)
        {
            var list = _of(cold);
            return list is ICollection collection ? collection.Count : list.Cast<object>().Count();
        }

        /// <summary>
        /// Takes the layer's bulges off <paramref name="cold"/>.
        /// </summary>
        public void Clear(CharacterCold cold) => _clear.Invoke(_layer, [cold]);

        /// <summary>
        /// Whether <paramref name="method"/> takes a <paramref name="first"/> and a generic list.
        /// </summary>
        static bool Takes(MethodInfo method, Type first)
        {
            var parameters = method.GetParameters();
            return parameters.Length == 2 && parameters[0].ParameterType == first && parameters[1].ParameterType.IsGenericType;
        }
    }
}
