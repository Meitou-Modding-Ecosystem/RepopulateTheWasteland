using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// One of a child's two parents.
/// </summary>
public enum Parent
{
    /// <summary>
    /// The parent who gave birth.
    /// </summary>
    Birth,

    /// <summary>
    /// The other parent.
    /// </summary>
    Other,
}

/// <summary>
/// What a child takes from its parents (docs/repopulate-the-wasteland.md "Birth"): looks leaning toward the parent it favours, that parent's head,
/// hair (never a beard), and a share of their skills.
/// </summary>
public static class Inheritance
{
    /// <summary>
    /// The share of each parent's stat a child starts with (decided: 20% from one plus 20% from the other).
    /// </summary>
    public const float SkillShare = 0.2f;

    /// <summary>
    /// The height slider, which growing up moves with the toddler body's (<see cref="ToddlerBody"/>).
    /// </summary>
    public const string HeightSlider = "Height";

    /// <summary>
    /// The hair hue slider (HSB × 100), blended the short way round the colour wheel.
    /// </summary>
    public const string HueSlider = "Hair Colour";

    /// <summary>
    /// The share of a child's sliders that lean toward the parent it favours (decided: half).
    /// </summary>
    public const float LeaningShare = 0.5f;

    /// <summary>
    /// How far a leaning slider sits toward the favoured parent (decided: 80%).
    /// </summary>
    public const float Lean = 0.8f;

    /// <summary>
    /// The band, either side of halfway, a slider that doesn't lean lands in (placeholder for "mostly in the middle": 40% to 60%).
    /// </summary>
    public const float MiddleBand = 0.1f;

    /// <summary>
    /// Where one slider sits between the parents (0 the birth parent's, 1 the other's): a <paramref name="leaning"/> one <see cref="Lean"/> of the
    /// way to the <paramref name="favoured"/> parent; else within <see cref="MiddleBand"/> of halfway by <paramref name="middleRoll"/> (in [0, 1)).
    /// </summary>
    public static float Mix(Parent favoured, bool leaning, float middleRoll)
    {
        if (leaning) return favoured == Parent.Other ? Lean : 1 - Lean;

        return 0.5f - MiddleBand + 2 * MiddleBand * middleRoll;
    }

    /// <summary>
    /// Which of <paramref name="count"/> slider indices lean: exactly <see cref="LeaningShare"/> of them (rounded), those with the lowest
    /// <paramref name="roll"/> (ties by index).
    /// </summary>
    public static HashSet<int> Leaning(int count, Func<int, float> roll)
    {
        int take = (int)MathF.Round(count * LeaningShare, MidpointRounding.AwayFromZero);
        return [.. Enumerable.Range(0, count).OrderBy(roll).ThenBy(i => i).Take(take)];
    }

    /// <summary>
    /// The number of keys <see cref="Blend"/> gives a mix index: the look's sliders and colours.
    /// </summary>
    public static int MixCount(FcsRecord look) => look.Floats.Count + look.Vector3S.Count;

    /// <summary>
    /// The look's pickers a child takes whole from one parent: head and hair style (a child has no beard, <see cref="Beardless"/>).
    /// </summary>
    public static readonly string[] PickedKeys = ["head", "hair style"];

    /// <summary>
    /// The look's beard picker.
    /// </summary>
    public const string BeardKey = "beard";

    /// <summary>
    /// <paramref name="look"/> with no beard (an empty picker, as the game writes for none): a growing child has none.
    /// </summary>
    public static FcsRecord Beardless(FcsRecord look)
    {
        look.Strings[BeardKey] = "";
        return look;
    }

    /// <summary>
    /// The child's stat from its parents' stored levels.
    /// </summary>
    public static float Skill(float birthParent, float otherParent) => SkillShare * birthParent + SkillShare * otherParent;

    /// <summary>
    /// The child's level of <paramref name="stat"/> from its parents' stored levels: <see cref="Skill"/>, but Athletics always starts at 0, so a
    /// child's first steps run until it earns <see cref="Toddler.SteadyAthletics"/> itself.
    /// </summary>
    public static float SkillOf(StatsEnumerated stat, float birthParent, float otherParent) =>
        stat == StatsEnumerated.Athletics ? 0 : Skill(birthParent, otherParent);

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
            float t = mix(k++);
            var value = key == HueSlider ? HueBetween(birthParent?.Floats, otherParent?.Floats, key, t) : Between(birthParent?.Floats,
                otherParent?.Floats, key, t);
            if (value is { } v) look.Floats[key] = v;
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
    /// <paramref name="look"/> with each of <see cref="PickedKeys"/> taken from a parent: the <paramref name="favoured"/> one first, then the
    /// other. A parent's pick counts only when set and when <paramref name="fits"/> (look, key, id) finds it among the child's race and sex
    /// choices; with neither, the child keeps its own roll.
    /// </summary>
    public static FcsRecord Pick(FcsRecord look, FcsRecord? birthParent, FcsRecord? otherParent, Parent favoured,
        Func<FcsRecord, string, string, bool> fits)
    {
        var picked = Meitou.Data.Characters.CharacterDraft.Copy(look);
        FcsRecord?[] order = favoured == Parent.Other ? [otherParent, birthParent] : [birthParent, otherParent];
        foreach (string key in PickedKeys)
        {
            if (FirstFitting(picked, key, order, fits) is { } id) picked.Strings[key] = id;
        }

        return picked;
    }

    /// <summary>
    /// The first parent's set value for <paramref name="key"/> that fits the child; null for none.
    /// </summary>
    static string? FirstFitting(FcsRecord look, string key, FcsRecord?[] parents, Func<FcsRecord, string, string, bool> fits)
    {
        foreach (var parent in parents)
        {
            if (parent?.Strings.GetValueOrDefault(key) is not { Length: > 0 } id) continue;
            if (fits(look, key, id)) return id;
        }

        return null;
    }

    /// <summary>
    /// A hue between two parents' for <paramref name="key"/> the short way round the wheel (0 and 100 are the same red), null when neither has it.
    /// </summary>
    static float? HueBetween(IDictionary<string, float>? a, IDictionary<string, float>? b, string key, float t)
    {
        if (a?.TryGetValue(key, out float va) != true || b?.TryGetValue(key, out float vb) != true) return Between(a, b, key, t);

        return Hue(va, vb, t);
    }

    /// <summary>
    /// The hue <paramref name="t"/> of the way from <paramref name="from"/> to <paramref name="to"/> the short way round a wheel of 100.
    /// </summary>
    public static float Hue(float from, float to, float t)
    {
        float step = to - from;
        if (step > 50) step -= 100;
        if (step < -50) step += 100;

        float hue = (from + step * t) % 100;
        return hue < 0 ? hue + 100 : hue;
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
