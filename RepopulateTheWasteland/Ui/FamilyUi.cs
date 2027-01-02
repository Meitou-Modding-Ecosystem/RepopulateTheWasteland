using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Editing;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The mod's interface (docs/repopulate-the-wasteland.md "Interface"): character panel lines (partner, family window; every family action is on
/// the Family Planning Board, <see cref="BoardUi"/>), the pregnancy status, the birth pop-up that opens the character editor on the child, and the family window. Host thread; reads only
/// the system's published <see cref="FamilyView"/>.
/// </summary>
public sealed class FamilyUi(Func<FamilySystem?> system, ModContext context) : IUiExtension
{
    /// <summary>
    /// Window sizes and spacing, pixels.
    /// </summary>
    const float Width = 420, Margin = 16, Row = 24, PopupHeight = 130, NamePopupHeight = 170, NoticeWidth = 1000;

    public string Id => "families";

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _gold = "", _dim = "", _panel = "", _title = "", _text = "", _button = "", _close = "", _name = "", _later = "", _typing = "", _edit = "", _editLater = "";

    /// <summary>
    /// The character the family window shows; none while closed.
    /// </summary>
    CharacterId _shown = CharacterId.None;

    /// <summary>
    /// The child the birth pop-up is for; none while closed.
    /// </summary>
    CharacterId _born = CharacterId.None;

    /// <summary>
    /// The name typed in the birth pop-up; null until it shows the child's name.
    /// </summary>
    string? _typed;

    /// <summary>
    /// The grown child the editor pop-up is for; none while closed.
    /// </summary>
    CharacterId _grown = CharacterId.None;

    /// <summary>
    /// The character editor's sire and birth boxes.
    /// </summary>
    readonly EditorRoles _roles = new(system);

    public void Register(UiRegistration registration)
    {
        Styles(registration);
        _roles.Register(registration);
        _close = registration.RegisterAction("families-close", _ => _shown = CharacterId.None);
        _name = registration.RegisterAction("families-name", _ => NameChild());
        _later = registration.RegisterAction("families-later", _ => CloseBirth());
        _typing = registration.RegisterAction("families-name-text", a => _typed = a.Text);
        _edit = registration.RegisterAction("families-edit", _ => EditGrown());
        _editLater = registration.RegisterAction("families-edit-later", _ => _grown = CharacterId.None);
        registration.AddCharacterPanelLines(Lines);
        registration.AddCharacterStatus(Status);
        string control = registration.RegisterControl("families", Overlay);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 21);
    }

    #region Lines and status

    /// <summary>
    /// The character panel's lines: the partner (read only) and a button for the family window.
    /// </summary>
    IEnumerable<UiCharacterLine> Lines(UiCharacterContext c)
    {
        if (!c.Character.IsPlayer) yield break;

        if (system()?.View.Of(c.Id) is { Couples.Count: > 0 } person) yield return new UiCharacterLine(ModText.Get("Partner"), person.PartnerNames);
        yield return new UiCharacterLine(ModText.Get("Family"), ModText.Get("Open"), Press: () => Toggle(c.Id));
    }

    /// <summary>
    /// The status box: pregnant with days left, or growing up with days left.
    /// </summary>
    UiCharacterStatus? Status(UiCharacterContext c)
    {
        var person = system()?.View.Of(c.Id);
        if (person?.DaysLeft is { } days) return new UiCharacterStatus(ModText.Get("Pregnant"), Words.DaysLeft(days), Words.StageName(person.Stage));
        if (person?.GrowingDaysLeft is { } grow) return new UiCharacterStatus(ModText.Get("Growing up"), Words.DaysLeft(grow));

        return null;
    }


    #endregion

    #region Overlay

    /// <summary>
    /// The labor notice, and the birth pop-up or else the family window.
    /// </summary>
    UiNode Overlay(UiFrameContext frame)
    {
        if (!_roles.Opened.IsNone && !context.Interface.IsOpen(ModScreen.CharacterEditor)) _roles.Opened = CharacterId.None;
        if (_born.IsNone && system()?.Births.TryDequeue(out var child) == true) _born = child;
        if (_born.IsNone && _grown.IsNone && system()?.GrewUp.TryDequeue(out var grown) == true) _grown = grown;

        var shown = new List<UiNode>();
        if (LaborNotice() is { } notice) shown.Add(notice);
        if (!_born.IsNone) shown.Add(BirthPopup());
        else if (!_grown.IsNone) shown.Add(GrownPopup());
        else if (!_shown.IsNone && system()?.View.Of(_shown) is { } person) shown.Add(Window(person));

        var root = new UiNode("families") { Pickable = false, Visible = shown.Count > 0 };
        root.Children.AddRange(shown);
        return root;
    }

    /// <summary>
    /// The flashing gold notice across the top of the screen while anyone is in labor; null between flashes and when nobody is.
    /// </summary>
    UiNode? LaborNotice()
    {
        if (system()?.InLabor is not { Count: > 0 } names || !Labor.Lit(Environment.TickCount64)) return null;

        return new UiNode("families-labor", UiNodeKind.Label)
        {
            Placement = new UiPlacement(NoticeWidth, 48, Left: new UiLength(-NoticeWidth / 2, 0.5f), Top: new UiLength(0, 0.15f)),
            Text = Labor.Notice(names),
            Style = _gold,
        };
    }

    /// <summary>
    /// The pop-up when a child stands up: a box with its name to keep or change. Its looks wait until it is grown (<see cref="GrownPopup"/>): the
    /// character editor knows only grown bodies.
    /// </summary>
    UiNode BirthPopup()
    {
        if (_typed is null && system()?.View.Of(_born)?.Name is { Length: > 0 } name) _typed = name;

        var panel = Panel(NamePopupHeight);
        panel.Children.Add(Label("families-born", ModText.Get("A child stands up"), Margin, 12, Width - Margin * 2, 28, _title));
        panel.Children.Add(Label("families-born-text", ModText.Get("Give the child a name."), Margin, 44, Width - Margin * 2, Row, _text));
        panel.Children.Add(Label("families-born-later", ModText.Get("You can change their looks once they are grown."), Margin, 44 + Row,
            Width - Margin * 2, Row, _text));
        panel.Children.Add(new UiNode("families-name-box", UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(Width - Margin * 2, 28, Left: Margin, Top: 84),
            Text = _typed ?? "",
            Action = _typing,
            MaxLength = MaxName,
        });
        panel.Children.Add(Button("families-name-button", ModText.Get("Done"), Margin, 122, 120, _name));
        panel.Children.Add(Button("families-later-button", ModText.Get("Later"), Width - Margin - 100, 122, 100, _later));
        return panel;
    }

    /// <summary>
    /// The longest name the box takes.
    /// </summary>
    const int MaxName = 32;

    /// <summary>
    /// Gives the child the typed name (a rename only, its looks untouched) and closes the pop-up.
    /// </summary>
    void NameChild()
    {
        if (NameToGive(_typed, system()?.View.Of(_born)?.Name) is { } name)
            context.Enqueue(new EditCharacter(_born, null, name, EditKind.Recruit) { Tick = context.Tick });
        CloseBirth();
    }

    /// <summary>
    /// The name to give from what was typed: trimmed, and null when empty or unchanged from <paramref name="current"/>.
    /// </summary>
    public static string? NameToGive(string? typed, string? current) =>
        typed?.Trim() is { Length: > 0 } name && name != current ? name : null;

    void CloseBirth()
    {
        _born = CharacterId.None;
        _typed = null;
    }

    /// <summary>
    /// The pop-up when a child has grown up: a button that opens the character editor on them, now within the grown limits.
    /// </summary>
    UiNode GrownPopup()
    {
        string name = system()?.View.Of(_grown)?.Name ?? "";
        var panel = Panel(PopupHeight);
        panel.Children.Add(Label("families-grown", ModText.Format("{1} has grown up", name), Margin, 12, Width - Margin * 2, 28, _title));
        panel.Children.Add(Label("families-grown-text", ModText.Get("Open the character editor to change their looks."), Margin, 44,
            Width - Margin * 2, Row, _text));
        panel.Children.Add(Button("families-edit-button", ModText.Get("Edit looks"), Margin, 82, 180, _edit));
        panel.Children.Add(Button("families-edit-later-button", ModText.Get("Later"), Width - Margin - 100, 82, 100, _editLater));
        return panel;
    }

    /// <summary>
    /// Opens the character editor on the grown child; the pop-up stays while the editor can't open yet.
    /// </summary>
    void EditGrown()
    {
        if (!context.Interface.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(_grown))) return;

        _roles.Opened = _grown;
        _grown = CharacterId.None;
    }

    /// <summary>
    /// The family window: partners (a row each), parents, children and siblings.
    /// </summary>
    UiNode Window(PersonView person)
    {
        var rows = new List<string>();
        if (person.Couples.Count == 0) rows.Add(ModText.Format("Partner: {1}", Who(null)));
        foreach (var couple in person.Couples)
        {
            rows.Add(couple.Trying
                ? ModText.Format("Partner: {1}, trying for a child", Who(couple.Partner))
                : ModText.Format("Partner: {1}", Who(couple.Partner)));
        }

        if (person.DaysLeft is { } days) rows.Add(ModText.Format("Pregnant: {1} ({2})", Words.DaysLeft(days), Words.StageName(person.Stage)));
        if (person.GrowingDaysLeft is { } grow) rows.Add(ModText.Format("Growing up: {1}", Words.DaysLeft(grow)));
        rows.Add(ModText.Format("Parents: {1} and {2}", Who(person.BirthParent), Who(person.OtherParent)));
        rows.Add(ModText.Format("Children: {1}", List(person.Children)));
        rows.Add(ModText.Format("Siblings: {1}", List(person.Siblings)));
        rows.Add(ModText.Format("Can sire: {1}. Can birth: {2}.", YesNo(person.Role, OffspringRole.Sire), YesNo(person.Role, OffspringRole.Birth)));

        float height = 56 + rows.Count * Row + Margin;
        var panel = Panel(height);
        panel.Children.Add(Label("families-title", ModText.Get("Family"), Margin, 12, Width - Margin * 2 - 40, 28, _title));
        panel.Children.Add(Button("families-x", "×", Width - Margin - 30, 12, 30, _close));
        for (int i = 0; i < rows.Count; i++)
            panel.Children.Add(Label($"families-row{i}", rows[i], Margin, 52 + i * Row, Width - Margin * 2, Row, _text));

        return panel;
    }

    /// <summary>
    /// Opens the family window on <paramref name="who"/>, or closes it when it shows them already.
    /// </summary>
    public void Toggle(CharacterId who) => _shown = _shown == who || who.IsNone ? CharacterId.None : who;

    static string Who(Relative? r) => r is null || r.Name.Length == 0 ? ModText.Get("unknown") : r.Alive ? r.Name : ModText.Format("{1} (dead)", r.Name);

    static string List(IReadOnlyList<Relative> people) => people.Count == 0 ? ModText.Get("none") : string.Join(", ", people.Select(Who));

    static string YesNo(OffspringRole? role, OffspringRole flag) => role is { } r ? Words.YesNo(r.HasFlag(flag)) : ModText.Get("race not registered");

    #endregion

    #region Nodes

    void Styles(UiRegistration registration)
    {
        _gold = registration.RegisterStyle("families-labor", new UiStyle
        {
            Text = new Vector4(1f, 0.78f, 0.2f, 1), TextScale = 1.8f, TextAlign = "Center",
        });
        _dim = registration.RegisterStyle("families-dim", new UiStyle { Background = new Vector4(0, 0, 0, 0.35f) });
        _panel = registration.RegisterStyle("families-panel", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.97f) });
        _title = registration.RegisterStyle("families-title", new UiStyle
        {
            Text = new Vector4(0.95f, 0.85f, 0.55f, 1), TextScale = 1.15f, TextAlign = "Left VCenter",
        });
        _text = registration.RegisterStyle("families-text", new UiStyle
        {
            Text = new Vector4(0.92f, 0.92f, 0.88f, 1), TextScale = 0.95f, TextAlign = "Left VCenter",
        });
        _button = registration.RegisterStyle("families-button", new UiStyle
        {
            Background = new Vector4(0.24f, 0.21f, 0.16f, 1),
            Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
            Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
            TextAlign = "Center",
        });
    }

    UiNode Panel(float height) => new("families-panel")
    {
        Placement = new UiPlacement(Width, height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(-height / 2, 0.4f)),
        Style = _panel,
    };

    static UiNode Label(string id, string text, float x, float y, float w, float h, string style) => new(id, UiNodeKind.Label)
    {
        Placement = new UiPlacement(w, h, Left: x, Top: y),
        Text = text,
        Style = style,
    };

    UiNode Button(string id, string text, float x, float y, float w, string action) => new(id, UiNodeKind.Button)
    {
        Placement = new UiPlacement(w, 28, Left: x, Top: y),
        Text = text,
        Style = _button,
        Action = action,
    };

    #endregion
}
