using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The mod's interface (docs/repopulate-the-wasteland.md "Interface"): right-click rows to pair a couple and try for a child, character panel
/// lines, the pregnancy status, the birth pop-up that opens the character editor on the child, and the family window. Host thread; reads only
/// the system's published <see cref="FamilyView"/>.
/// </summary>
public sealed class FamilyUi(Func<FamilySystem?> system, ModContext context) : IUiExtension
{
    /// <summary>
    /// Window sizes and spacing, pixels.
    /// </summary>
    const float Width = 420, Margin = 16, Row = 24, PopupHeight = 130;

    public string Id => "families";

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _dim = "", _panel = "", _title = "", _text = "", _button = "", _close = "", _name = "", _later = "";

    /// <summary>
    /// The character the family window shows; none while closed.
    /// </summary>
    CharacterId _shown = CharacterId.None;

    /// <summary>
    /// The child the birth pop-up is for; none while closed.
    /// </summary>
    CharacterId _born = CharacterId.None;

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
        _later = registration.RegisterAction("families-later", _ => _born = CharacterId.None);
        registration.AddCharacterMenuVerbs(Verbs);
        registration.AddCharacterPanelLines(Lines);
        registration.AddCharacterStatus(Status);
        string control = registration.RegisterControl("families", Overlay);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 21);
        context.AddKeyAction("families.window", "Family window", key => Toggle(key.Selected.FirstOrDefault()));
    }

    #region Rows, lines and status

    /// <summary>
    /// Right-click rows on a player character, for the first selected player character: pair, unpair, start or stop trying.
    /// </summary>
    IEnumerable<UiMenuVerb> Verbs(UiMenuContext menu)
    {
        if (!menu.Target.IsPlayer || menu.Selected is not [var me, ..] || me == menu.Target.Id) yield break;

        var them = menu.Target.Id;
        var mine = system()?.View.Of(me);
        bool partners = mine?.Partner is { } p && p.Character == them;
        if (!partners)
        {
            yield return new UiMenuVerb("Pair as a couple", () => menu.Enqueue(new PairCommand(me, them) { Tick = menu.Tick }));
            yield break;
        }

        bool trying = mine!.Trying;
        yield return new UiMenuVerb(trying ? "Stop trying for a child" : "Try for a child",
            () => menu.Enqueue(new TryingCommand(me, !trying) { Tick = menu.Tick }));
        yield return new UiMenuVerb("Unpair", () => menu.Enqueue(new UnpairCommand(me) { Tick = menu.Tick }));
    }

    /// <summary>
    /// The character panel's lines: partner and trying (a press switches it), and a button for the family window.
    /// </summary>
    IEnumerable<UiCharacterLine> Lines(UiCharacterContext c)
    {
        if (!c.Character.IsPlayer) yield break;

        var person = system()?.View.Of(c.Id);
        if (person?.Partner is { } partner)
        {
            bool trying = person.Trying;
            yield return new UiCharacterLine("Partner", partner.Name);
            yield return new UiCharacterLine("Trying for a child", trying ? "Yes" : "No",
                Press: () => c.Enqueue(new TryingCommand(c.Id, !trying) { Tick = c.Tick }));
            if (system()?.Animations is { All.Count: > 0 } animations)
            {
                string? chosen = person.Animation;
                yield return new UiCharacterLine("Together in bed", animations.Find(chosen)?.Name ?? "Sleep",
                    Tooltip: "Click to choose how the couple lies together in a Double Bed.",
                    Press: () => c.Enqueue(new AnimationCommand(c.Id, animations.Next(chosen)) { Tick = c.Tick }));
            }
        }

        yield return new UiCharacterLine("Family", "Open", Press: () => Toggle(c.Id));
    }

    /// <summary>
    /// The status box: pregnant with days left, or growing up with days left.
    /// </summary>
    UiCharacterStatus? Status(UiCharacterContext c)
    {
        var person = system()?.View.Of(c.Id);
        if (person?.DaysLeft is { } days) return new UiCharacterStatus("Pregnant", Days(days), $"{person.Stage} stage");
        if (person?.GrowingDaysLeft is { } grow) return new UiCharacterStatus("Growing up", Days(grow));

        return null;
    }

    static string Days(int days) => days == 1 ? "1 day left" : $"{days} days left";

    #endregion

    #region Overlay

    /// <summary>
    /// The birth pop-up, else the family window, else nothing.
    /// </summary>
    UiNode Overlay(UiFrameContext frame)
    {
        if (!_roles.Opened.IsNone && !context.Interface.IsOpen(ModScreen.CharacterEditor)) _roles.Opened = CharacterId.None;
        if (_born.IsNone && system()?.Births.TryDequeue(out var child) == true) _born = child;
        if (!_born.IsNone) return BirthPopup();
        if (!_shown.IsNone && system()?.View.Of(_shown) is { } person) return Window(person);

        return new UiNode("families") { Visible = false };
    }

    /// <summary>
    /// The pop-up after a birth: a button that opens the character editor on the child to name them.
    /// </summary>
    UiNode BirthPopup()
    {
        var panel = Panel(PopupHeight);
        panel.Children.Add(Label("families-born", "A child is born", Margin, 12, Width - Margin * 2, 28, _title));
        panel.Children.Add(Label("families-born-text", "Open the character editor to give the child a name.", Margin, 44, Width - Margin * 2,
            Row, _text));
        panel.Children.Add(Button("families-name-button", "Name the child", Margin, 82, 180, _name));
        panel.Children.Add(Button("families-later-button", "Later", Width - Margin - 100, 82, 100, _later));
        return Root(panel);
    }

    /// <summary>
    /// Opens the character editor on the child; the pop-up stays while the editor can't open yet.
    /// </summary>
    void NameChild()
    {
        if (!context.Interface.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(_born))) return;

        _roles.Opened = _born;
        _born = CharacterId.None;
    }

    /// <summary>
    /// The family window: partner, parents, children and siblings.
    /// </summary>
    UiNode Window(PersonView person)
    {
        var rows = new List<string>();
        rows.Add($"Partner: {Who(person.Partner)}{(person.Partner is not null && person.Trying ? ", trying for a child" : "")}");
        if (person.DaysLeft is { } days) rows.Add($"Pregnant: {Days(days)} ({person.Stage} stage)");
        if (person.GrowingDaysLeft is { } grow) rows.Add($"Growing up: {Days(grow)}");
        rows.Add($"Parents: {Who(person.BirthParent)} and {Who(person.OtherParent)}");
        rows.Add($"Children: {List(person.Children)}");
        rows.Add($"Siblings: {List(person.Siblings)}");
        rows.Add($"Can sire: {YesNo(person.Role, OffspringRole.Sire)}. Can birth: {YesNo(person.Role, OffspringRole.Birth)}.");

        float height = 56 + rows.Count * Row + Margin;
        var panel = Panel(height);
        panel.Children.Add(Label("families-title", "Family", Margin, 12, Width - Margin * 2 - 40, 28, _title));
        panel.Children.Add(Button("families-x", "×", Width - Margin - 30, 12, 30, _close));
        for (int i = 0; i < rows.Count; i++)
            panel.Children.Add(Label($"families-row{i}", rows[i], Margin, 52 + i * Row, Width - Margin * 2, Row, _text));

        return Root(panel);
    }

    /// <summary>
    /// Opens the family window on <paramref name="who"/>, or closes it when it shows them already.
    /// </summary>
    void Toggle(CharacterId who) => _shown = _shown == who || who.IsNone ? CharacterId.None : who;

    static string Who(Relative? r) => r is null || r.Name.Length == 0 ? "unknown" : r.Alive ? r.Name : $"{r.Name} (dead)";

    static string List(IReadOnlyList<Relative> people) => people.Count == 0 ? "none" : string.Join(", ", people.Select(Who));

    static string YesNo(OffspringRole? role, OffspringRole flag) => role is { } r ? r.HasFlag(flag) ? "yes" : "no" : "race not registered";

    #endregion

    #region Nodes

    void Styles(UiRegistration registration)
    {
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

    UiNode Root(UiNode panel)
    {
        var root = new UiNode("families") { Pickable = false };
        root.Children.Add(panel);
        return root;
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
