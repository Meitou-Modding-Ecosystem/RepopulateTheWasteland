using System.Numerics;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// Where the bed clothes window puts its texts and slots (<see cref="BedClothesWindow"/>), in layout pixels from the window's inside: each half a
/// heading over two columns of captioned slots and the weapon rows under them, each caption centred over its slot and as wide as its text needs.
/// </summary>
/// <param name="sizes">Each worn place's slot size in cells.</param>
/// <param name="measure">A text's size on one line in layout pixels (zero when the interface can't measure yet).</param>
/// <param name="name">A worn place's caption.</param>
/// <param name="heading">A half's heading.</param>
/// <param name="help">The help line under the halves.</param>
public sealed class BedClothesLayout(
    IReadOnlyDictionary<string, (int Width, int Height)> sizes,
    Func<string, Vector2> measure,
    Func<string, string> name,
    Func<BedRole, string> heading,
    string help)
{
    #region Measures

    /// <summary>
    /// The side of an item cell in layout pixels, a little under the game's 25 so the largest slots fit.
    /// </summary>
    public const float Cell = 20;

    const float Side = 12, Gap = 12, Top = 8, Bottom = 12;

    /// <summary>
    /// Room left of and right of a caption's text, and the least height of a line.
    /// </summary>
    const float TextPad = 6, LeastLine = 18;

    /// <summary>
    /// The width of a caption when the interface can't measure it yet.
    /// </summary>
    const float UnmeasuredCaption = 120;

    /// <summary>
    /// The worn places in each half's two columns: the left from the head down, the right from the legs down.
    /// </summary>
    public static readonly string[][] Columns = [["head", "shirt", "armour", "belt"], ["legs", "boots", "backpack_attach"]];

    /// <summary>
    /// The weapon places, each a row across the half under its two columns.
    /// </summary>
    public static readonly string[] WeaponRows = ["back", "hip"];

    public static readonly BedRole[] Roles = [BedRole.Sire, BedRole.Birth];

    public static string HeadingOf(BedRole role) => "Heading." + role;

    public static string CaptionOf(BedRole role, string slot) => $"Caption.{role}.{slot}";

    public const string Help = "Help";

    #endregion

    #region Results

    /// <summary>
    /// A text widget's place.
    /// </summary>
    public readonly record struct Box(string Name, float X, float Y, float Width, float Height);

    /// <summary>
    /// An item slot of worn place <paramref name="Place"/>, its top-left <paramref name="X"/>, <paramref name="Y"/> from the caption widget
    /// <paramref name="Anchor"/>, which is drawn in the same window space as the slot.
    /// </summary>
    public readonly record struct Slot(BedRole Role, string Place, string Anchor, float X, float Y);

    /// <summary>
    /// The texts' places: each half's heading and captions, then the help line.
    /// </summary>
    public List<Box> Boxes { get; } = [];

    public List<Slot> Slots { get; } = [];

    /// <summary>
    /// The window's inside.
    /// </summary>
    public Vector2 Inside { get; private set; }

    /// <summary>
    /// Lays the window out.
    /// </summary>
    public BedClothesLayout Build()
    {
        Boxes.Clear();
        Slots.Clear();
        float x = Side;
        foreach (var role in Roles)
        {
            LayHalf(role, x);
            x += HalfWidth + 2 * Gap;
        }

        float width = 2 * Side + 2 * HalfWidth + 2 * Gap;
        float helpHeight = HelpHeight(width - 2 * Side);
        float helpTop = WeaponsTop + ColumnHeight(WeaponRows) + Gap / 2;
        Boxes.Add(new Box(Help, Side, helpTop, width - 2 * Side, helpHeight));
        Inside = new Vector2(width, helpTop + helpHeight + Bottom);
        return this;
    }

    #endregion

    #region Sizes

    (int Width, int Height) Size(string slot) => sizes.TryGetValue(slot, out var size) ? size : (2, 2);

    float LineHeight => Math.Max(LeastLine, measure("Ag").Y + 2);

    /// <summary>
    /// The room a caption's text needs across: its measured width with padding on both sides.
    /// </summary>
    float CaptionWidth(string text)
    {
        float measured = measure(text).X;
        return measured > 0 ? measured + 2 * TextPad : UnmeasuredCaption;
    }

    /// <summary>
    /// The width of a column of a half: its widest slot or its widest caption.
    /// </summary>
    float ColumnWidth(string[] column) => column.Max(slot => Math.Max(Size(slot).Width * Cell, CaptionWidth(name(slot))));

    float ColumnHeight(string[] column) => column.Sum(slot => LineHeight + Size(slot).Height * Cell + Gap / 2);

    float HalfWidth => new[]
    {
        ColumnWidth(Columns[0]) + Gap + ColumnWidth(Columns[1]),
        ColumnWidth(WeaponRows),
        Roles.Max(role => CaptionWidth(heading(role))),
    }.Max();

    float HeadingHeight => LineHeight + 6;

    /// <summary>
    /// The top of the weapon rows, under the taller column.
    /// </summary>
    float WeaponsTop => Top + HeadingHeight + Columns.Max(ColumnHeight);

    /// <summary>
    /// The help line's height across <paramref name="width"/>: the lines its words wrap to, with one to spare for the wrap's ragged ends.
    /// </summary>
    float HelpHeight(float width)
    {
        float measured = measure(help).X;
        int lines = measured > 0 ? (int)Math.Ceiling(measured / width) + 1 : 3;
        return lines * LineHeight;
    }

    #endregion

    #region Placement

    /// <summary>
    /// One sleeper's half from <paramref name="left"/>: its heading, then its two columns of captioned slots and its weapon rows.
    /// </summary>
    void LayHalf(BedRole role, float left)
    {
        Boxes.Add(new Box(HeadingOf(role), left, Top, HalfWidth, HeadingHeight));

        float x = left;
        foreach (var column in Columns)
        {
            float width = ColumnWidth(column);
            LaySlots(role, x, Top + HeadingHeight, width, column);
            x += width + Gap;
        }

        LaySlots(role, left, WeaponsTop, HalfWidth, WeaponRows);
    }

    /// <summary>
    /// The slots of <paramref name="slots"/> one under another from <paramref name="x"/>, <paramref name="y"/>, each under its caption and both
    /// centred in <paramref name="width"/>.
    /// </summary>
    void LaySlots(BedRole role, float x, float y, float width, string[] slots)
    {
        foreach (string slot in slots)
        {
            var (w, h) = Size(slot);
            float captionWidth = Math.Min(width, CaptionWidth(name(slot)));
            Boxes.Add(new Box(CaptionOf(role, slot), x + (width - captionWidth) / 2, y, captionWidth, LineHeight));
            Slots.Add(new Slot(role, slot, CaptionOf(role, slot), (captionWidth - w * Cell) / 2, LineHeight));
            y += LineHeight + h * Cell + Gap / 2;
        }
    }

    #endregion
}
