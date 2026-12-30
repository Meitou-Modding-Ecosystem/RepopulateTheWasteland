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

    /// <summary>
    /// The window template's frame round its inside: borders and the caption bar.
    /// </summary>
    const float FrameWidth = 6, FrameHeight = 45;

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

    static string HeadingText(BedRole role) => role == BedRole.Sire ? ModText.Get("Sire") : ModText.Get("Birth giver");

    static string HelpText => ModText.Get("A partner lying in this bed changes into their side's clothes, and back once they get up. Someone has to stand by the bed to change what is in it.");

    /// <summary>
    /// The window laid out with the texts as <paramref name="bind"/> measures them.
    /// </summary>
    BedClothesLayout LayoutFor(UiWindowBind bind) =>
        new BedClothesLayout(sizes, text => bind.TextSize(text), SlotName, HeadingText, HelpText).Build();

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
        List<string> widgets = [Text(BedClothesLayout.Help, "Kenshi_TextboxStandardText", "Center")];
        foreach (var role in BedClothesLayout.Roles)
        {
            widgets.Add(Text(BedClothesLayout.HeadingOf(role), "Kenshi_TextboxStandardText", "Center"));
            widgets.AddRange(BedClothes.Slots.Select(slot => Text(BedClothesLayout.CaptionOf(role, slot), "Kenshi_TextboxStandardText", "Center")));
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
        var layout = LayoutFor(bind);
        var size = (layout.Inside + new Vector2(FrameWidth, FrameHeight)) * bind.UiScale;
        b.TemplateScale = bind.UiScale;
        b.Positions[Root] = new(0, 0, size.X, size.Y);
        b.Text[Root] = ModText.Get("Bed clothes").ToUpper(CultureInfo.CurrentCulture);
        if (_site is not { } site) return;

        PlaceTexts(bind, layout);
        PlaceSlots(bind, layout, BedClothesSystem.KeyOf(site));
    }

    /// <summary>
    /// The headings, captions and help line where <paramref name="layout"/> puts them, with their texts.
    /// </summary>
    static void PlaceTexts(UiWindowBind bind, BedClothesLayout layout)
    {
        foreach (var box in layout.Boxes)
        {
            bind.Place(box.Name, box.X, box.Y, box.Width, box.Height);
            bind.Bindings.Text[box.Name] = TextOf(box.Name);
        }
    }

    /// <summary>
    /// The text of the layout widget <paramref name="name"/>.
    /// </summary>
    static string TextOf(string name)
    {
        if (name == BedClothesLayout.Help) return HelpText;

        foreach (var role in BedClothesLayout.Roles)
        {
            if (name == BedClothesLayout.HeadingOf(role)) return HeadingText(role);

            string? slot = BedClothes.Slots.FirstOrDefault(s => BedClothesLayout.CaptionOf(role, s) == name);
            if (slot is not null) return SlotName(slot);
        }

        return "";
    }

    /// <summary>
    /// Each slot under its caption: placed from the caption widget, so slot and caption share one origin whatever the window's frame.
    /// </summary>
    static void PlaceSlots(UiWindowBind bind, BedClothesLayout layout, string key)
    {
        foreach (var slot in layout.Slots)
        {
            bind.ItemSlot(new UiItemSlot(key, BedClothes.Section(slot.Role, slot.Place), slot.X, slot.Y)
            {
                Cell = BedClothesLayout.Cell,
                Anchor = slot.Anchor,
            });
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
