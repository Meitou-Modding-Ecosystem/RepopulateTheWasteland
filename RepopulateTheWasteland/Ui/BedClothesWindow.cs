using System.Globalization;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Ui;
using Meitou.Modding;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The bed clothes window of a double bed (docs/repopulate-the-wasteland.md "Bed clothes"): the sire's slots on the left, the birth giver's on the
/// right, one per worn place, each as large as the largest item that place takes. Items go in and out as in the game's inventory windows.
/// </summary>
public sealed class BedClothesWindow(ModContext context, IReadOnlyDictionary<string, (int Width, int Height)> sizes)
{
    #region Layout

    /// <summary>
    /// The window's id among the mod's windows.
    /// </summary>
    const string Screen = "bed-clothes";

    const string Root = "Root";
    const string Help = "Help";

    /// <summary>
    /// The side of an item cell in layout pixels, a little under the game's 25 so the largest slots fit.
    /// </summary>
    const float Cell = 20;

    const float Side = 12, Gap = 12, Caption = 18, Heading = 24, HelpHeight = 36, Top = 8, Bottom = 12;

    /// <summary>
    /// The window template's frame round its inside: borders and the caption bar.
    /// </summary>
    const float FrameWidth = 6, FrameHeight = 45;

    /// <summary>
    /// The least width of a slot's column, so its caption fits.
    /// </summary>
    const float LeastColumn = 84;

    /// <summary>
    /// The worn places in each half's two columns: the left from the head down, the right from the legs down.
    /// </summary>
    static readonly string[][] Columns = [["head", "shirt", "armour", "belt"], ["legs", "boots", "backpack_attach"]];

    /// <summary>
    /// The weapon places, each a row across the half under its two columns.
    /// </summary>
    static readonly string[] WeaponRows = ["back", "hip"];

    static readonly BedRole[] Roles = [BedRole.Sire, BedRole.Birth];

    /// <summary>
    /// The bed (site id) the window shows.
    /// </summary>
    string? _site;

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen => context.Interface.IsWindowOpen(Screen);

    /// <summary>
    /// The bed the window shows while open.
    /// </summary>
    public string? Site => IsOpen ? _site : null;

    static string HeadingOf(BedRole role) => "Heading." + role;

    static string CaptionOf(BedRole role, string slot) => $"Caption.{role}.{slot}";

    /// <summary>
    /// The width of a column of a half: its widest slot, or its caption's room.
    /// </summary>
    float ColumnWidth(string[] column) => Math.Max(LeastColumn, column.Max(slot => Size(slot).Width) * Cell);

    float ColumnHeight(string[] column) => column.Sum(slot => Caption + Size(slot).Height * Cell + Gap / 2);

    (int Width, int Height) Size(string slot) => sizes.TryGetValue(slot, out var size) ? size : (2, 2);

    float HalfWidth => Math.Max(ColumnWidth(Columns[0]) + Gap + ColumnWidth(Columns[1]), ColumnWidth(WeaponRows));

    /// <summary>
    /// The top of the weapon rows, under the taller column.
    /// </summary>
    float WeaponsTop => Top + Heading + Columns.Max(ColumnHeight);

    /// <summary>
    /// The window's inside in layout pixels.
    /// </summary>
    Vector2 Inside => new(2 * Side + 2 * HalfWidth + 2 * Gap, WeaponsTop + ColumnHeight(WeaponRows) + HelpHeight + Bottom);

    #endregion

    #region Registration

    /// <summary>
    /// Registers the window with the game; Initialize only.
    /// </summary>
    public void Register() => context.AddWindow(Screen, Layout(), Bind);

    /// <summary>
    /// Opens the window on bed <paramref name="site"/>, or closes it when it already shows that bed.
    /// </summary>
    public void Toggle(string site)
    {
        if (Site == site)
        {
            Close();
            return;
        }

        _site = site;
        context.Interface.OpenWindow(Screen);
    }

    public void Close() => context.Interface.CloseWindow(Screen);

    MyGuiLayout Layout()
    {
        List<string> widgets = [Text(Help, "Kenshi_TextboxStandardText", "Center")];
        foreach (var role in Roles)
        {
            widgets.Add(Text(HeadingOf(role), "Kenshi_TextboxStandardText", "Center"));
            widgets.AddRange(BedClothes.Slots.Select(slot => Text(CaptionOf(role, slot), "Kenshi_TextboxStandardText", "Left")));
        }

        return MyGuiReader.ParseLayout($"""
            <MyGUI type="Layout">
              <Widget type="Window" skin="Kenshi_WindowCX" position_real="0 0 0.3 0.5" layer="Window" name="{Root}">
                <Property key="Caption" value="BED CLOTHES"/>
                {string.Join('\n', widgets)}
              </Widget>
            </MyGUI>
            """);
    }

    /// <summary>
    /// A text box the binding places.
    /// </summary>
    static string Text(string name, string skin, string align) => $"""
        <Widget type="TextBox" skin="{skin}" position_real="0 0 0.1 0.05" name="{name}">
          <Property key="WordWrap" value="true"/><Property key="TextAlign" value="{align}"/>
        </Widget>
        """;

    #endregion

    #region Binding

    void Bind(UiWindowBind bind)
    {
        var b = bind.Bindings;
        var size = (Inside + new Vector2(FrameWidth, FrameHeight)) * bind.UiScale;
        b.TemplateScale = bind.UiScale;
        b.Positions[Root] = new(0, 0, size.X, size.Y);
        b.Text[Root] = ModText.Get("Bed clothes").ToUpper(CultureInfo.CurrentCulture);
        if (_site is not { } site) return;

        string key = BedClothesSystem.KeyOf(site);
        float x = Side;
        foreach (var role in Roles)
        {
            BindHalf(bind, key, role, x);
            x += HalfWidth + 2 * Gap;
        }

        float helpTop = Inside.Y - Bottom - HelpHeight;
        bind.Place(Help, Side, helpTop, Inside.X - 2 * Side, HelpHeight);
        b.Text[Help] = ModText.Get("A partner lying in this bed changes into their side's clothes, and back once they get up. Someone has to stand by the bed to change what is in it.");
    }

    /// <summary>
    /// One sleeper's half from <paramref name="left"/>: its heading, then its two columns of captioned slots.
    /// </summary>
    void BindHalf(UiWindowBind bind, string key, BedRole role, float left)
    {
        bind.Place(HeadingOf(role), left, Top, HalfWidth, Heading);
        bind.Bindings.Text[HeadingOf(role)] = role == BedRole.Sire ? ModText.Get("Sire") : ModText.Get("Birth giver");

        float x = left;
        foreach (var column in Columns)
        {
            float width = ColumnWidth(column);
            BindSlots(bind, key, role, x, Top + Heading, width, column);
            x += width + Gap;
        }

        BindSlots(bind, key, role, left, WeaponsTop, HalfWidth, WeaponRows);
    }

    /// <summary>
    /// The captioned slots of <paramref name="slots"/> one under another from <paramref name="x"/>, <paramref name="y"/>, centred in
    /// <paramref name="width"/>.
    /// </summary>
    void BindSlots(UiWindowBind bind, string key, BedRole role, float x, float y, float width, string[] slots)
    {
        foreach (string slot in slots)
        {
            bind.Place(CaptionOf(role, slot), x, y, width, Caption);
            bind.Bindings.Text[CaptionOf(role, slot)] = SlotName(slot);
            var (w, h) = Size(slot);
            bind.ItemSlot(new UiItemSlot(key, BedClothes.Section(role, slot), x + (width - w * Cell) / 2, y + Caption) { Cell = Cell });
            y += Caption + h * Cell + Gap / 2;
        }
    }

    /// <summary>
    /// A worn place's name as the window shows it.
    /// </summary>
    public static string SlotName(string slot) => slot switch
    {
        "head" => ModText.Get("Hat"),
        "shirt" => ModText.Get("Shirt"),
        "armour" => ModText.Get("Body armour"),
        "legs" => ModText.Get("Pants"),
        "boots" => ModText.Get("Boots"),
        "belt" => ModText.Get("Belt"),
        "back" => ModText.Get("Weapon on the back"),
        "hip" => ModText.Get("Weapon on the hip"),
        _ => ModText.Get("Backpack"),
    };

    #endregion
}
