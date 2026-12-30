using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// EXPERIMENT (pictures to choose from, not for players): child look variants read from <c>child-look-experiment.json</c> in the mod's folder,
/// applied to selected characters by the F10 row "Families: look experiment". A variant sets body sliders, moves face sliders and adds head
/// bulges (only what the engine already offers mods). Each character's look before
/// its first variant is kept, so variants never stack and "off" puts it back.
/// </summary>
public static class ChildLookExperiment
{
    /// <summary>
    /// The variants file's name in the mod's folder.
    /// </summary>
    public const string FileName = "child-look-experiment.json";

    /// <summary>
    /// One variant: body sliders set outright (100 neutral), face sliders moved by an offset and head bulges. <see cref="Childlike"/> also
    /// gives a plain head and short hair.
    /// </summary>
    public sealed record Variant
    {
        /// <summary>
        /// What the variant tries, for the pictures' captions.
        /// </summary>
        public string Note { get; init; } = "";

        /// <summary>
        /// Body sliders set outright.
        /// </summary>
        public Dictionary<string, float> Body { get; init; } = [];

        /// <summary>
        /// Face sliders moved by these amounts from the character's own.
        /// </summary>
        public Dictionary<string, float> Face { get; init; } = [];

        /// <summary>
        /// Head bulges.
        /// </summary>
        public List<Bulge> Bulges { get; init; } = [];

        /// <summary>
        /// Whether the variant also gives a plain head and short hair.
        /// </summary>
        public bool Childlike { get; init; } = true;
    }

    /// <summary>
    /// A look bulge as the file gives it: model units from the bone, +Z forward, +Y up; a zero direction pushes every way.
    /// </summary>
    public sealed record Bulge
    {
        /// <summary>
        /// The bone it is placed from.
        /// </summary>
        public string Bone { get; init; } = "Bip01 Head";

        /// <summary>
        /// Its centre from the bone.
        /// </summary>
        public float[] Offset { get; init; } = [0, 0, 0];

        /// <summary>
        /// Its reach.
        /// </summary>
        public float Radius { get; init; } = 1;

        /// <summary>
        /// How far it moves the surface (the engine holds it below 0.45 of the reach).
        /// </summary>
        public float Push { get; init; }

        /// <summary>
        /// The side it pushes, null for forward.
        /// </summary>
        public float[]? Direction { get; init; }

        /// <summary>
        /// Its reach along X, Y and Z as shares of the radius, null for a ball.
        /// </summary>
        public float[]? Stretch { get; init; }

        /// <summary>
        /// "female" or "male" to draw it only on that sex, empty for both.
        /// </summary>
        public string Sex { get; init; } = "";

        /// <summary>
        /// Whether it is drawn on a character of this sex.
        /// </summary>
        public bool On(bool female) => Sex.Length == 0 || Sex.Equals(female ? "female" : "male", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The engine's bulge, its push scaled by <paramref name="strength"/>.
        /// </summary>
        public LookBulge ToLook(float strength) => new(Bone, Vec(Offset), Radius, Push * strength)
        {
            Direction = Direction is { } d ? Vec(d) : Vector3.UnitZ,
            Stretch = Stretch is { } s ? Vec(s) : Vector3.One,
        };

        static Vector3 Vec(float[] v) => v.Length == 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.Zero;
    }

    /// <summary>
    /// The variants file's shape.
    /// </summary>
    sealed record VariantFile
    {
        public Dictionary<string, Variant> Variants { get; init; } = [];
    }

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>
    /// The mod's folder, set by <see cref="Register"/>.
    /// </summary>
    static string? s_folder;

    /// <summary>
    /// The mod's bulge layer for heads, null on an engine without look bulges.
    /// </summary>
    static ModLookBulges? s_bulges;

    /// <summary>
    /// Each character's look before its first variant, by slot.
    /// </summary>
    static readonly Dictionary<int, FcsRecord> Originals = [];

    /// <summary>
    /// Takes the layers the experiment draws through and the folder its file is in.
    /// </summary>
    public static void Register(object context, string folder)
    {
        s_folder = folder;
        s_bulges = context.GetType().GetMethod("AddLookBulges", Type.EmptyTypes)?.Invoke(context, null) as ModLookBulges;
    }

    /// <summary>
    /// The variants in the file, or why there are none.
    /// </summary>
    public static (Dictionary<string, Variant>? Variants, string? Error) Load()
    {
        string path = Path.Combine(s_folder ?? "", FileName);
        if (!File.Exists(path)) return (null, $"No {FileName} in the mod's folder.");

        try
        {
            var file = JsonSerializer.Deserialize<VariantFile>(File.ReadAllText(path), Json);
            return (new Dictionary<string, Variant>(file?.Variants ?? [], StringComparer.OrdinalIgnoreCase), null);
        }
        catch (JsonException e)
        {
            return (null, $"{FileName} could not be read: {e.Message}");
        }
    }

    /// <summary>
    /// The variant name and growing progress (0 a toddler, 1 grown) in a row's field: "name" or "name@progress".
    /// </summary>
    public static (string Name, float Progress) Parse(string field)
    {
        string[] parts = field.Trim().Split('@', 2);
        float progress = parts.Length == 2 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float p) ? Math.Clamp(p, 0, 1) : 0;
        return (parts[0].Trim(), progress);
    }

    /// <summary>
    /// The look before the character's first variant (kept now if this is its first), as a copy to change.
    /// </summary>
    public static FcsRecord Original(int slot, FcsRecord current)
    {
        if (!Originals.TryGetValue(slot, out var kept)) Originals[slot] = kept = CharacterDraft.Copy(current);
        return CharacterDraft.Copy(kept);
    }

    /// <summary>
    /// The look kept for <paramref name="slot"/>, forgotten; null when it had no variant.
    /// </summary>
    public static FcsRecord? Forget(int slot) => Originals.Remove(slot, out var kept) ? kept : null;

    /// <summary>
    /// <paramref name="look"/> (the character's own) with <paramref name="variant"/>'s sliders at <paramref name="progress"/> of growing up: body
    /// sliders from the variant's toward the character's own, face offsets fading to none.
    /// </summary>
    public static FcsRecord Sliders(FcsRecord look, Variant variant, float progress)
    {
        foreach (var (slider, value) in variant.Body)
        {
            float own = look.Floats.TryGetValue(slider, out float o) ? o : 100;
            look.Floats[slider] = ToddlerBody.At(value, own, progress);
        }

        foreach (var (slider, offset) in variant.Face)
            look.Floats[slider] = (look.Floats.TryGetValue(slider, out float o) ? o : 0) + offset * (1 - progress);

        look.Bools.TryGetValue("sex female", out bool female);
        if (female && !variant.Body.ContainsKey("Breast size")) look.Floats["Breast size"] = ToddlerBody.At(0, OwnOr(look, "Breast size"), progress);
        return look;
    }

    static float OwnOr(FcsRecord look, string slider) => look.Floats.TryGetValue(slider, out float v) ? v : 100;

    /// <summary>
    /// Draws <paramref name="variant"/>'s bulges for the sex on <paramref name="cold"/> at <paramref name="progress"/> (null takes
    /// them off).
    /// </summary>
    public static void Draw(CharacterCold cold, Variant? variant, float progress, bool female = false)
    {
        float strength = 1 - progress;
        var bulges = variant?.Bulges.Where(b => b.On(female)).Select(b => b.ToLook(strength)).ToList() ?? [];
        if (bulges.Count == 0 || strength <= 0) s_bulges?.Clear(cold);
        else s_bulges?.Set(cold, bulges);
    }

    /// <summary>
    /// The character's look and build as one line per slider, for the log.
    /// </summary>
    public static string Describe(CharacterCold cold, FcsRecord look)
    {
        var floats = look.Floats.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}={f.Value:0.##}");
        var strings = look.Strings.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}={f.Value}");
        return $"{cold.Name} ({cold.Appearance?.Race?.StringId}): {string.Join("; ", floats)} | {string.Join("; ", strings)}";
    }
}
