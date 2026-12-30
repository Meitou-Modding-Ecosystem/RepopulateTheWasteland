using System.Reflection;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// What a growing child's face and hair may show (docs/repopulate-the-wasteland.md "Growing up"): no face paint, tattoo, makeup or scar painted
/// into its head, and no hair longer than short. A child with either is given a plain head or a short style its race and sex offer, picked by a
/// roll, and gets the head and hair it inherited back once it is grown (<see cref="Lineage.GrownHead"/>, <see cref="Lineage.GrownHair"/>).
/// </summary>
public static class ChildLooks
{
    /// <summary>
    /// The look's head picker.
    /// </summary>
    public const string HeadKey = "head";

    /// <summary>
    /// The look's hair picker.
    /// </summary>
    public const string HairKey = "hair style";

    /// <summary>
    /// The heads with paint, tattoos, makeup or scars in their face texture, by string id (<c>ChildLookData/painted-heads.txt</c>).
    /// </summary>
    public static readonly IReadOnlySet<string> PaintedHeads = Load("child-looks/painted-heads.txt");

    /// <summary>
    /// The short and shaved hair styles, by string id (<c>ChildLookData/short-hair.txt</c>).
    /// </summary>
    public static readonly IReadOnlySet<string> ShortHair = Load("child-looks/short-hair.txt");

    /// <summary>
    /// Whether a child may show <paramref name="head"/>: any head but a painted one (none counts as plain).
    /// </summary>
    public static bool PlainHead(string? head) => head is not { Length: > 0 } || !PaintedHeads.Contains(head);

    /// <summary>
    /// Whether a child may show <paramref name="hair"/>: none, or a short or shaved style.
    /// </summary>
    public static bool ShortStyle(string? hair) => hair is not { Length: > 0 } || ShortHair.Contains(hair);

    /// <summary>
    /// The head a child shows in place of <paramref name="head"/>: it, when plain; else the plain head of <paramref name="offered"/> (its race's
    /// heads for its sex, those that <paramref name="fits"/> it) that <paramref name="roll"/> (0 to 1) picks; it again when its race offers none.
    /// </summary>
    public static string Head(string head, IEnumerable<string> offered, Func<string, bool> fits, float roll) =>
        PlainHead(head) ? head : Pick(offered.Where(id => PlainHead(id) && fits(id)), roll) ?? head;

    /// <summary>
    /// The hair a child shows in place of <paramref name="hair"/>: it, when short; else the short style of <paramref name="offered"/> (its race's
    /// hair styles, those that <paramref name="fits"/> it) that <paramref name="roll"/> (0 to 1) picks; none when its race offers no short one.
    /// </summary>
    public static string Hair(string hair, IEnumerable<string> offered, Func<string, bool> fits, float roll) =>
        ShortStyle(hair) ? hair : Pick(offered.Where(id => ShortHair.Contains(id) && fits(id)), roll) ?? "";

    /// <summary>
    /// Gives a growing child's <paramref name="look"/> a child's head and hair (<see cref="Head"/>, <see cref="Hair"/>), keeping what it had on
    /// <paramref name="line"/> the first time, to give back once it is grown (<see cref="Grown"/>). Whether it changed anything.
    /// </summary>
    public static bool Childlike(FcsRecord look, Lineage line, Func<string, IEnumerable<string>> offered, Func<string, string, bool> fits,
        Func<int, float> roll)
    {
        string head = look.Strings.GetValueOrDefault(HeadKey) ?? "", hair = look.Strings.GetValueOrDefault(HairKey) ?? "";
        line.GrownHead ??= head;
        line.GrownHair ??= hair;

        string childHead = Head(head, offered(HeadKey), id => fits(HeadKey, id), roll(0));
        string childHair = Hair(hair, offered(HairKey), id => fits(HairKey, id), roll(1));
        if (childHead == head && childHair == hair) return false;

        look.Strings[HeadKey] = childHead;
        look.Strings[HairKey] = childHair;
        return true;
    }

    /// <summary>
    /// Gives a grown child's <paramref name="look"/> the head and hair it had before <see cref="Childlike"/> where they still fit it, and forgets
    /// them on <paramref name="line"/>.
    /// </summary>
    public static void Grown(FcsRecord look, Lineage line, Func<string, string, bool> fits)
    {
        if (line.GrownHead is { Length: > 0 } head && fits(HeadKey, head)) look.Strings[HeadKey] = head;
        if (line.GrownHair is { } hair && (hair.Length == 0 || fits(HairKey, hair))) look.Strings[HairKey] = hair;
        line.GrownHead = line.GrownHair = null;
    }

    /// <summary>
    /// The entry of <paramref name="ids"/> that <paramref name="roll"/> (0 to 1) picks, in id order so the pick doesn't hang on the data's order;
    /// null for none.
    /// </summary>
    static string? Pick(IEnumerable<string> ids, float roll)
    {
        var sorted = ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return sorted.Length == 0 ? null : sorted[Math.Clamp((int)(roll * sorted.Length), 0, sorted.Length - 1)];
    }

    /// <summary>
    /// The ids in the embedded list <paramref name="name"/>: one per line, blank lines and <c>#</c> comments left out.
    /// </summary>
    static HashSet<string> Load(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The child looks list {name} is missing.");
        using var reader = new StreamReader(stream);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            string id = line.Trim();
            if (id.Length > 0 && id[0] != '#') ids.Add(id);
        }

        return ids;
    }
}
