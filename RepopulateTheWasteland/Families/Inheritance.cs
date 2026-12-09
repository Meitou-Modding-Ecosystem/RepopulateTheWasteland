using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// What a child takes from its parents (docs/repopulate-the-wasteland.md "Birth"): looks between theirs, and a share of their skills.
/// </summary>
public static class Inheritance
{
    /// <summary>
    /// The share of each parent's stat a child starts with (decided: 20% from one plus 20% from the other).
    /// </summary>
    public const float SkillShare = 0.2f;

    /// <summary>
    /// The slider growing up moves; the rest of the look is the adult's from birth.
    /// </summary>
    public const string HeightSlider = "Height";

    /// <summary>
    /// The child's stat from its parents' stored levels.
    /// </summary>
    public static float Skill(float birthParent, float otherParent) => SkillShare * birthParent + SkillShare * otherParent;

    /// <summary>
    /// The stats a child inherits: every stat with storage of its own.
    /// </summary>
    public static IEnumerable<StatsEnumerated> Stats() =>
        Enum.GetValues<StatsEnumerated>().Where(s => s != StatsEnumerated.None && StatsInfo.StorageOf(s) == s);

    /// <summary>
    /// The child's look: <paramref name="child"/> (its own rolled look: head, hair, the keys its race has) with each slider and colour both
    /// parents have set at a point between theirs (<paramref name="mix"/> gives it, 0 the birth parent's, 1 the other's, per key index), or the one
    /// parent's where only one has it. Out-of-range values are clamped by the game when the look is applied.
    /// </summary>
    public static FcsRecord Blend(FcsRecord child, FcsRecord? birthParent, FcsRecord? otherParent, Func<int, float> mix)
    {
        var look = Meitou.Data.Characters.CharacterDraft.Copy(child);
        int k = 0;
        foreach (string key in child.Floats.Keys.Order(StringComparer.Ordinal).ToArray())
        {
            if (Between(birthParent?.Floats, otherParent?.Floats, key, mix(k++)) is { } value) look.Floats[key] = value;
        }

        foreach (string key in child.Vector3S.Keys.Order(StringComparer.Ordinal).ToArray())
        {
            var a = birthParent?.Vector3S.GetValueOrDefault(key);
            var b = otherParent?.Vector3S.GetValueOrDefault(key);
            bool hasA = birthParent?.Vector3S.ContainsKey(key) == true, hasB = otherParent?.Vector3S.ContainsKey(key) == true;
            float t = mix(k++);
            if (hasA && hasB) look.Vector3S[key] = System.Numerics.Vector3.Lerp(a!.Value, b!.Value, t);
            else if (hasA) look.Vector3S[key] = a!.Value;
            else if (hasB) look.Vector3S[key] = b!.Value;
        }

        return look;
    }

    /// <summary>
    /// A value between two parents' for <paramref name="key"/>, null when neither has it.
    /// </summary>
    static float? Between(IDictionary<string, float>? a, IDictionary<string, float>? b, string key, float t)
    {
        bool hasA = a?.TryGetValue(key, out float va) == true, hasB = b?.TryGetValue(key, out float vb) == true;
        va = hasA ? a![key] : 0;
        vb = hasB ? b![key] : 0;
        if (hasA && hasB) return va + (vb - va) * t;
        if (hasA) return va;
        if (hasB) return vb;
        return null;
    }

    /// <summary>
    /// The <see cref="HeightSlider"/> value at <paramref name="progress"/> of growing up.
    /// </summary>
    public static float Height(float start, float adult, float progress) => start + (adult - start) * Math.Clamp(progress, 0, 1);
}
