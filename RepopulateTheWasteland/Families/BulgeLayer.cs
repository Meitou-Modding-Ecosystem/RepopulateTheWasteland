using System.Collections;
using System.Reflection;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The calls of the engine's <c>ModLookBulges</c> layer, found by reflection: <c>Set</c>, <c>SetStrength</c>, <c>StrengthOf</c>, <c>Of</c>,
/// <c>Clear</c> and <c>Steps</c>; shared by the belly and the growing child's head.
/// </summary>
internal sealed class BulgeLayer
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
