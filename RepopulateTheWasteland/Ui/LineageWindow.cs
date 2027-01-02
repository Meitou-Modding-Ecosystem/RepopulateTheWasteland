using System.Globalization;
using System.Numerics;
using System.Reflection;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The My Lineage window (docs/repopulate-the-wasteland.md "My Lineage"): the family tree of one character with portraits, opened from the Family
/// Planning Board's panel. The character is highlighted in blue, the dead are greyed, each portrait has a row of buttons under it (the first folds
/// or opens the branch under it, remembered for each character), titles from other mods stand over the portraits. Drag to move round the tree, the
/// wheel scrolls it; − and + zoom it and the zoom fits the whole tree by itself when the window opens or a branch folds or opens. Host thread;
/// reads only <see cref="LineageSystem.View"/> and changes the world only through commands.
/// </summary>
public sealed class LineageWindow(Func<LineageSystem?> lineage, ModContext context)
{
    #region Layout

    /// <summary>
    /// The window's size in design units (<see cref="WindowZoom"/>), its margin and the tree area's top.
    /// </summary>
    public const float Width = 1120, Height = 660, Margin = 16, TreeTop = 56;

    /// <summary>
    /// The tree area's size in design units.
    /// </summary>
    public const float ViewWidth = Width - 2 * Margin, ViewHeight = Height - TreeTop - Margin;

    /// <summary>
    /// The smallest and largest zoom of the tree, and one step of − and +.
    /// </summary>
    public const float MinZoom = 0.3f, MaxZoom = 1.6f, ZoomStep = 1.15f;

    /// <summary>
    /// How far one wheel step scrolls, design units.
    /// </summary>
    const float WheelStep = 80;

    /// <summary>
    /// The highlight of the character whose tree it is (the blue of the request's sample, #243D56), a card's and a line's colour.
    /// </summary>
    static readonly Vector4 Blue = new(0.141f, 0.239f, 0.337f, 1), Card = new(0.12f, 0.11f, 0.09f, 1), LineColour = new(0.55f, 0.50f, 0.40f, 1);

    /// <summary>
    /// The tint of a dead relative's portrait.
    /// </summary>
    static readonly Vector4 Grey = new(0.42f, 0.42f, 0.42f, 1);

    /// <summary>
    /// <c>UiNode.PortraitOf</c> (Meitou 0.42.0): set by reflection so the mod still loads from its 0.36.0 floor, where portraits fall back to initials.
    /// </summary>
    static readonly PropertyInfo? PortraitOf = typeof(UiNode).GetProperty("PortraitOf", BindingFlags.Public | BindingFlags.Instance);

    #endregion

    #region State

    /// <summary>
    /// Whether the window is open. Host thread, as is everything here.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// The character whose tree it is and their lasting id (none: nobody chosen).
    /// </summary>
    CharacterId _viewer = CharacterId.None;

    /// <summary>
    /// The viewer's lasting id, once the view knows them.
    /// </summary>
    LastingId _focus = LastingId.None;

    /// <summary>
    /// The viewer's folded branches as shown: the saved ones, changed at once by a click while the command goes to the world.
    /// </summary>
    HashSet<LastingId>? _folded;

    /// <summary>
    /// Each viewer's folded branches as last clicked, kept until the world's view has them: commands wait while the game is paused, and a window
    /// opened again before then would show the saved set.
    /// </summary>
    readonly Dictionary<LastingId, HashSet<LastingId>> _clicked = [];

    /// <summary>
    /// The titles chosen first as shown, over the saved ones until the world has them.
    /// </summary>
    readonly Dictionary<LastingId, string> _titleFirst = [];

    /// <summary>
    /// The person whose title menu is open; none: closed.
    /// </summary>
    LastingId _titleMenu = LastingId.None;

    /// <summary>
    /// The tree's zoom, and how far it is moved (design units of the window at the tree's zoom).
    /// </summary>
    float _treeZoom = 1, _panX, _panY;

    /// <summary>
    /// Whether the zoom fits the tree and centres the viewer at the next frame (opened, a branch folded or opened, another character chosen).
    /// </summary>
    bool _fit = true;

    /// <summary>
    /// The person to keep in view at the next fit (none: the viewer).
    /// </summary>
    LastingId _keep = LastingId.None;

    /// <summary>
    /// This frame's tree.
    /// </summary>
    LineageLayout? _layout;

    /// <summary>
    /// The registered styles and action.
    /// </summary>
    string _window = "", _title = "", _text = "", _dim = "", _name = "", _deadName = "", _earned = "", _button = "", _card = "", _active = "",
        _line = "", _initials = "", _menu = "", _action = "";

    /// <summary>
    /// Nodes made this frame, for unique ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The window's zoom this frame.
    /// </summary>
    WindowZoom _zoom = new(1, 1, true, true);

    /// <summary>
    /// Each registered text style's own text scale.
    /// </summary>
    readonly Dictionary<string, float> _textScales = [];

    /// <summary>
    /// Opens the window on <paramref name="viewer"/>'s tree (none: asks for a character).
    /// </summary>
    public void Open(CharacterId viewer)
    {
        IsOpen = true;
        Show(viewer);
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    public void Close() => (IsOpen, _titleMenu) = (false, LastingId.None);

    /// <summary>
    /// Closes the title menu if one is open; returns whether one was.
    /// </summary>
    public bool CloseMenu()
    {
        if (_titleMenu.IsNone) return false;

        _titleMenu = LastingId.None;
        return true;
    }

    /// <summary>
    /// Shows <paramref name="viewer"/>'s tree, fitted.
    /// </summary>
    void Show(CharacterId viewer)
    {
        (_viewer, _focus, _folded, _titleMenu, _fit, _keep) = (viewer, LastingId.None, null, LastingId.None, true, LastingId.None);
    }

    /// <summary>
    /// Registers the styles, the action and the control, and puts the window in the HUD's overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        Styles(registration);
        string control = registration.RegisterControl("lineage", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 23);
    }

    #endregion

    #region Frame

    /// <summary>
    /// The window this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window(UiFrameContext frame)
    {
        if (!IsOpen || lineage() is not { } system) return new UiNode("rtw-lineage") { Visible = false };

        _made = 0;
        _zoom = WindowZoom.Of(frame, Width, Height, FamilySettings.Current.WindowSize / 100f);
        var view = system.View;
        var person = Viewer(view);
        var panel = new UiNode("rtw-lineage-window") { Placement = Placed(frame.Viewport.Height), Style = _window };
        panel.Children.Add(Label(Heading(person), Margin, 12, 640, 30, _title));
        TopButtons(panel);
        if (person is null) panel.Children.Add(Label(ModText.Get("Select one of your characters, then open My Lineage."), Margin, TreeTop, 800, 28, _dim));
        else panel.Children.Add(Tree(view, person));

        var root = new UiNode("rtw-lineage") { Pickable = false };
        root.Children.Add(panel);
        return root;
    }

    /// <summary>
    /// The viewer as the tree knows them; null for nobody chosen. A character with no family yet is a tree of one.
    /// </summary>
    LineagePerson? Viewer(LineageView view)
    {
        if (_viewer.IsNone || view.Of(_viewer) is not { } person) return null;

        _focus = person.Id;
        return person;
    }

    /// <summary>
    /// The window's title: whose lineage it is.
    /// </summary>
    static string Heading(LineagePerson? person) => person is null || person.Name.Length == 0
        ? ModText.Get("My Lineage")
        : ModText.Format("My Lineage: {1}", person.Name);

    /// <summary>
    /// The window's place at this frame's zoom: across the middle of the screen, as the board's.
    /// </summary>
    UiPlacement Placed(float screenHeight)
    {
        float width = Width * _zoom.Scale, height = Height * _zoom.Scale;
        float top = Math.Max(0, Math.Min(BoardWindow.WindowTop * _zoom.Scale, screenHeight - height));
        return new UiPlacement(width, height, Left: new UiLength(-width / 2, 0.5f), Top: new UiLength(top, 0));
    }

    /// <summary>
    /// Fit, −, the zoom, + and close, at the title bar's right.
    /// </summary>
    void TopButtons(UiNode panel)
    {
        float right = Width - Margin - 32;
        panel.Children.Add(Button("X", "close", right, 12, 32));
        panel.Children.Add(Button("+", "zoom|1", right - 44, 12, 32, _treeZoom < MaxZoom - 0.001f, ModText.Get("Zoom in")));
        panel.Children.Add(Label(Percent(_treeZoom), right - 110, 12, 62, 28, _text));
        panel.Children.Add(Button("−", "zoom|-1", right - 146, 12, 32, _treeZoom > MinZoom + 0.001f, ModText.Get("Zoom out")));
        panel.Children.Add(Button(ModText.Get("Fit"), "fit", right - 238, 12, 84, tooltip: ModText.Get("Fit the whole tree and show the character")));
        panel.Children.Add(Label(ModText.Get("Drag to move round the tree. The wheel scrolls."), Margin, 38, 640, 18, _dim));
    }

    /// <summary>
    /// A zoom as a whole percent.
    /// </summary>
    static string Percent(float zoom) => ((int)MathF.Round(zoom * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    #endregion

    #region Tree

    /// <summary>
    /// The tree area: a scroll view that only cuts off what it holds (the children fit it, so it never scrolls itself), a surface that moves the
    /// tree by dragging and the wheel, and the tree's nodes over it.
    /// </summary>
    UiNode Tree(LineageView view, LineagePerson person)
    {
        _folded ??= Shown(_clicked, person.Id, view.FoldedBy(person.Id));
        _layout = LineageLayout.Of(view.Graph, person.Id, _folded);
        if (_fit) Fit(_layout, _keep.IsNone ? person.Id : _keep);
        ClampPan(_layout);

        var area = new UiNode("rtw-lineage-area", UiNodeKind.ScrollView) { Placement = _zoom.At(Margin, TreeTop, ViewWidth, ViewHeight), ScrollBar = false };
        area.Children.Add(new UiNode("rtw-lineage-surface", UiNodeKind.Panel)
        {
            Placement = _zoom.At(0, 0, ViewWidth, ViewHeight),
            Action = _action,
            Argument = "pan",
            Pointer = UiPointerEvents.Drag | UiPointerEvents.Wheel,
        });

        // The tree's nodes sit on a sibling of the dragged surface, not on it: a press on a node under one asking for drags goes to that one.
        var canvas = new UiNode("rtw-lineage-canvas", UiNodeKind.Panel)
        {
            Placement = _zoom.At(0, 0, ViewWidth, ViewHeight),
            Pickable = false,
            Action = _action,
            Argument = "pan",
            Pointer = UiPointerEvents.Wheel,
        };
        Draw(canvas, view, _layout);
        area.Children.Add(canvas);
        return area;
    }

    /// <summary>
    /// Fits the zoom to the whole tree, width and height (within <see cref="MinZoom"/> and 1) and moves the tree to show <paramref name="keep"/> in the middle.
    /// </summary>
    void Fit(LineageLayout layout, LastingId keep)
    {
        _fit = false;
        _keep = LastingId.None;
        _treeZoom = FitZoom(layout.Width, layout.Height);
        if (layout.CardOf(keep) is not { } card) return;

        _panX = (card.X + LineageLayout.CardWidth / 2) * _treeZoom - ViewWidth / 2;
        _panY = (card.Y + LineageLayout.CardHeight / 2) * _treeZoom - ViewHeight / 2;
    }

    /// <summary>
    /// The zoom that fits a whole tree <paramref name="treeWidth"/> by <paramref name="treeHeight"/> into the area (fitting the width alone cut the
    /// bottom row off): no larger than 1, no smaller than <see cref="MinZoom"/>.
    /// </summary>
    public static float FitZoom(float treeWidth, float treeHeight) =>
        Math.Clamp(Math.Min(ViewWidth / Math.Max(1, treeWidth), ViewHeight / Math.Max(1, treeHeight)), MinZoom, 1);

    /// <summary>
    /// Keeps the tree in the area: a tree smaller than the area stands in its middle, a larger one can't be moved past its edges.
    /// </summary>
    void ClampPan(LineageLayout layout)
    {
        _panX = Clamp(_panX, layout.Width * _treeZoom, ViewWidth);
        _panY = Clamp(_panY, layout.Height * _treeZoom, ViewHeight);
    }

    /// <summary>
    /// A move along one axis kept within a tree <paramref name="size"/> long in an area <paramref name="room"/> long.
    /// </summary>
    public static float Clamp(float pan, float size, float room) => size <= room ? (size - room) / 2 : Math.Clamp(pan, 0, size - room);

    /// <summary>
    /// The tree's lines, notes and portraits on the canvas; only what shows in the area is made.
    /// </summary>
    void Draw(UiNode canvas, LineageView view, LineageLayout layout)
    {
        foreach (var line in layout.Lines) if (LineNode(line) is { } node) canvas.Children.Add(node);

        foreach (var tag in layout.Tags)
        {
            string name = view.Graph.People.GetValueOrDefault(tag.Partner)?.Name is { Length: > 0 } n ? n : ModText.Get("unknown");
            if (Shows(tag.X - 90, tag.Y - 20, 180, 18)) canvas.Children.Add(TreeLabel(ModText.Format("with {1}", name), tag.X - 90, tag.Y - 20, 180, 18, _dim));
        }

        foreach (var card in layout.Cards)
        {
            if (Shows(card.X, card.Y, LineageLayout.CardWidth, LineageLayout.CardHeight)) CardNodes(canvas, view, card);
        }

        if (!_titleMenu.IsNone && layout.CardOf(_titleMenu) is { } open) canvas.Children.Add(TitleMenu(view, open));
    }

    /// <summary>
    /// Whether a box of the tree (design units at zoom 1) shows in the area.
    /// </summary>
    bool Shows(float x, float y, float w, float h)
    {
        float left = x * _treeZoom - _panX, top = y * _treeZoom - _panY;
        return left < ViewWidth && top < ViewHeight && left + w * _treeZoom > 0 && top + h * _treeZoom > 0;
    }

    /// <summary>
    /// A place on the canvas for a box of the tree, in screen pixels.
    /// </summary>
    UiPlacement TreeAt(float x, float y, float w, float h) =>
        _zoom.At(x * _treeZoom - _panX, y * _treeZoom - _panY, Math.Max(1, w * _treeZoom), Math.Max(1, h * _treeZoom));

    /// <summary>
    /// A line as a thin box; null when it doesn't show.
    /// </summary>
    UiNode? LineNode(LineageLine line)
    {
        const float thick = 2;
        float x = Math.Min(line.X1, line.X2), y = Math.Min(line.Y1, line.Y2);
        float w = Math.Max(thick, Math.Abs(line.X2 - line.X1)), h = Math.Max(thick, Math.Abs(line.Y2 - line.Y1));
        if (!Shows(x - 1, y - 1, w + 2, h + 2)) return null;

        return new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Panel) { Placement = TreeAt(x - thick / 2, y - thick / 2, w, h), Style = _line, Pickable = false };
    }

    #endregion

    #region Cards

    /// <summary>
    /// One portrait's nodes: the card (blue for the viewer), the first title, the portrait or initials, the name and the button row.
    /// </summary>
    void CardNodes(UiNode canvas, LineageView view, LineageCard card)
    {
        var person = view.Person(card.Person) ?? new LineagePerson(card.Person, CharacterId.None, "", false);
        float x = card.X, y = card.Y, w = LineageLayout.CardWidth;
        bool viewer = card.Person == _focus;
        canvas.Children.Add(new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Panel)
        {
            Placement = TreeAt(x, y + LineageLayout.PortraitTop, w, LineageLayout.PortraitSize + LineageLayout.NameHeight),
            Style = viewer ? _active : _card,
            Pickable = false,
        });

        TitleNode(canvas, view, person, x, y);
        Portrait(canvas, person, x + (w - LineageLayout.PortraitSize) / 2, y + LineageLayout.PortraitTop);
        string name = person.Baby ? ModText.Get("Baby") : person.Name.Length > 0 ? person.Name : ModText.Get("unknown");
        canvas.Children.Add(TreeLabel(name, x, y + LineageLayout.NameTop, w, LineageLayout.NameHeight, person.Alive ? _name : _deadName, Tooltip(person)));
        Buttons(canvas, card, x, y + LineageLayout.ButtonsTop);
    }

    /// <summary>
    /// The name's tooltip: whether they are alive, dead, or not in this world.
    /// </summary>
    static string Tooltip(LineagePerson person) =>
        person.Baby ? ModText.Get("A newborn. Carry them in a Baby Carrier or lay them in a crib until they are ready to age up.")
        : person.Alive ? ""
        : person.Character.IsNone ? ModText.Get("Not in this world")
        : ModText.Get("Deceased");

    /// <summary>
    /// The portrait: the character's live portrait over their initials (shown where the game has no portrait of them), greyed for the dead; a
    /// click on a character shows their own lineage.
    /// </summary>
    void Portrait(UiNode canvas, LineagePerson person, float x, float y)
    {
        float size = LineageLayout.PortraitSize;
        bool drawn = !person.Character.IsNone && PortraitOf is not null;
        if (person.Baby)
        {
            BabyIcon(canvas, person, x, y);
            return;
        }

        if (!drawn) canvas.Children.Add(TreeLabel(Initials(person.Name), x, y, size, size, _initials));

        var picture = new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Image)
        {
            Placement = TreeAt(x, y, size, size),
            Tint = person.Alive ? null : Grey,
            Opacity = person.Alive ? 1 : 0.75f,
            Action = person.Character.IsNone || person.Id == _focus ? "" : _action,
            Argument = $"focus|{person.Character.Slot}.{person.Character.Generation}",
            Pickable = !person.Character.IsNone && person.Id != _focus,
            Tooltip = person.Character.IsNone || person.Id == _focus ? "" : ModText.Format("Show {1}'s lineage", person.Name),
        };
        if (drawn) PortraitOf!.SetValue(picture, (CharacterId?)person.Character);
        canvas.Children.Add(picture);
    }

    /// <summary>
    /// A baby's card picture: the inventory icon of the Baby item it is (the basket, the tengu mask, the ninja), its tooltip saying what a newborn is.
    /// </summary>
    void BabyIcon(UiNode canvas, LineagePerson person, float x, float y)
    {
        float size = LineageLayout.PortraitSize;
        canvas.Children.Add(new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Image)
        {
            Placement = TreeAt(x, y, size, size),
            Image = Path.Combine(context.Folder, "items", "icons", BabyIconOf(person.Look)),
            Tooltip = Tooltip(person),
            Pickable = true,
        });
    }

    /// <summary>
    /// The inventory icon's file of the Baby item <paramref name="item"/>; the basket's for any other.
    /// </summary>
    public static string BabyIconOf(string item) => Ids.Newborns.FirstOrDefault(n => n.Item == item, Ids.Newborns[0]).Icon;

    /// <summary>
    /// Up to two initials of a name; "?" for none.
    /// </summary>
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string initials = string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
        return initials.Length > 0 ? initials : "?";
    }

    /// <summary>
    /// The row of buttons under a portrait: the +/- that folds or opens the branch under it (only with a branch); room for more.
    /// </summary>
    void Buttons(UiNode canvas, LineageCard card, float x, float y)
    {
        if (!card.HasBranch) return;

        const float size = 20;
        string text = card.Collapsed ? "+" : "−";
        string tip = card.Collapsed ? ModText.Get("Show this branch") : ModText.Get("Hide this branch");
        canvas.Children.Add(new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Button)
        {
            Placement = TreeAt(x + (LineageLayout.CardWidth - size) / 2, y + 1, size, size),
            Text = text,
            Style = _button,
            TextScale = TreeText(_button),
            Action = _action,
            Argument = $"fold|{card.Person.Value.ToString(CultureInfo.InvariantCulture)}|{(card.Collapsed ? 0 : 1)}",
            Tooltip = tip,
        });
    }

    #endregion

    #region Titles

    /// <summary>
    /// The first title over the portrait; its tooltip lists them all, a click opens the menu that picks the first.
    /// </summary>
    void TitleNode(UiNode canvas, LineageView view, LineagePerson person, float x, float y)
    {
        var titles = TitlesOf(view, person.Id);
        if (titles.Count == 0) return;

        string all = ModText.Format("Titles: {1}", string.Join(", ", titles.Select(t => t.Text)));
        canvas.Children.Add(new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Button)
        {
            Placement = TreeAt(x - 10, y, LineageLayout.CardWidth + 20, LineageLayout.TitleHeight - 2),
            Text = titles[0].Text,
            Style = _earned,
            TextScale = TreeText(_earned),
            Action = _action,
            Argument = $"titles|{person.Id.Value.ToString(CultureInfo.InvariantCulture)}",
            Tooltip = all,
        });
    }

    /// <summary>
    /// A person's titles as shown: the one picked first here, else the saved pick.
    /// </summary>
    IReadOnlyList<LineageTitle> TitlesOf(LineageView view, LastingId person)
    {
        var titles = view.TitlesOf(person);
        return _titleFirst.TryGetValue(person, out string? first) ? LineageTitles.Ordered(titles, first) : titles;
    }

    /// <summary>
    /// The small menu under a title: each title (the first marked), a click shows it first.
    /// </summary>
    UiNode TitleMenu(LineageView view, LineageCard card)
    {
        var titles = TitlesOf(view, card.Person);
        const float row = 24, width = 220;
        float x = card.X + (LineageLayout.CardWidth - width) / 2, y = card.Y + LineageLayout.TitleHeight;
        var menu = new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Panel)
        {
            Placement = TreeAt(x, y, width, titles.Count * row + 8),
            Style = _menu,
        };
        for (int i = 0; i < titles.Count; i++)
        {
            menu.Children.Add(new UiNode($"rtw-lineage-n{_made++}", UiNodeKind.Button)
            {
                Placement = _zoom.At(4 * _treeZoom, (4 + i * row) * _treeZoom, (width - 8) * _treeZoom, (row - 2) * _treeZoom),
                Text = i == 0 ? "✓ " + titles[i].Text : titles[i].Text,
                Style = _button,
                TextScale = TreeText(_button),
                Action = _action,
                Argument = $"pick|{card.Person.Value.ToString(CultureInfo.InvariantCulture)}|{titles[i].Key}",
                Tooltip = ModText.Format("From {1}", titles[i].Source),
            });
        }

        return menu;
    }

    #endregion

    #region Actions

    /// <summary>
    /// A click, drag or wheel in the window.
    /// </summary>
    void Dispatch(UiActionContext action)
    {
        string[] parts = action.Argument.Split('|', 3);
        switch (parts[0])
        {
            case "close":
                Close();
                break;
            case "pan":
                Pan(action);
                break;
            case "zoom":
                Zoom(parts[1] == "1" ? ZoomStep : 1 / ZoomStep);
                break;
            case "fit":
                _fit = true;
                break;
            case "fold":
                Fold(new LastingId(ulong.Parse(parts[1], CultureInfo.InvariantCulture)), parts[2] == "1");
                break;
            case "focus":
                Show(Character(parts[1]));
                break;
            case "titles":
                var person = new LastingId(ulong.Parse(parts[1], CultureInfo.InvariantCulture));
                _titleMenu = _titleMenu == person ? LastingId.None : person;
                break;
            case "pick":
                Pick(new LastingId(ulong.Parse(parts[1], CultureInfo.InvariantCulture)), parts[2]);
                break;
        }
    }

    /// <summary>
    /// A drag moves the tree with the pointer; the wheel scrolls it up and down; a plain click closes the title menu.
    /// </summary>
    void Pan(UiActionContext action)
    {
        float scale = Math.Max(0.01f, _zoom.Scale);
        switch (action.Kind)
        {
            case UiEventKind.Drag:
                _panX -= action.Delta.X / scale;
                _panY -= action.Delta.Y / scale;
                break;
            case UiEventKind.Wheel:
                _panY -= action.Wheel * WheelStep;
                break;
            case UiEventKind.Press:
                _titleMenu = LastingId.None;
                break;
        }
    }

    /// <summary>
    /// Zooms the tree by <paramref name="factor"/> about the area's middle.
    /// </summary>
    void Zoom(float factor)
    {
        float zoom = Math.Clamp(_treeZoom * factor, MinZoom, MaxZoom);
        float cx = (_panX + ViewWidth / 2) / _treeZoom, cy = (_panY + ViewHeight / 2) / _treeZoom;
        _treeZoom = zoom;
        (_panX, _panY) = (cx * zoom - ViewWidth / 2, cy * zoom - ViewHeight / 2);
    }

    /// <summary>
    /// Folds or opens <paramref name="person"/>'s branch for the viewer at once, saves it through the world, and fits the tree round them.
    /// </summary>
    void Fold(LastingId person, bool folded)
    {
        if (_folded is null) return;

        if (folded) _folded.Add(person);
        else _folded.Remove(person);
        _clicked[_focus] = [.. _folded];
        context.Enqueue(new LineageBranchCommand(_viewer, person.Value, folded) { Tick = context.Tick });
        (_fit, _keep) = (true, person);
    }

    /// <summary>
    /// The folded branches to show for <paramref name="viewer"/>: the ones last clicked while the world's view (<paramref name="saved"/>) has not
    /// caught up with them, else the saved ones (and the clicks are forgotten).
    /// </summary>
    public static HashSet<LastingId> Shown(Dictionary<LastingId, HashSet<LastingId>> clicked, LastingId viewer, IReadOnlySet<LastingId> saved)
    {
        if (clicked.TryGetValue(viewer, out var set) && !set.SetEquals(saved)) return [.. set];

        clicked.Remove(viewer);
        return [.. saved];
    }

    /// <summary>
    /// Shows <paramref name="key"/>'s title first over <paramref name="person"/>'s portrait and closes the menu.
    /// </summary>
    void Pick(LastingId person, string key)
    {
        _titleFirst[person] = key;
        _titleMenu = LastingId.None;
        context.Enqueue(new LineageTitleCommand(person.Value, key) { Tick = context.Tick });
    }

    /// <summary>
    /// A character id from an argument (<c>slot.generation</c>).
    /// </summary>
    static CharacterId Character(string arg)
    {
        string[] parts = arg.Split('.');
        return new CharacterId(int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    #endregion

    #region Nodes

    void Styles(UiRegistration r)
    {
        _window = r.RegisterStyle("rtw-lineage-window", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.97f) });
        _card = r.RegisterStyle("rtw-lineage-card", new UiStyle { Background = Card });
        _active = r.RegisterStyle("rtw-lineage-active", new UiStyle { Background = Blue });
        _line = r.RegisterStyle("rtw-lineage-line", new UiStyle { Background = LineColour });
        _menu = r.RegisterStyle("rtw-lineage-menu", new UiStyle { Background = new Vector4(0.05f, 0.05f, 0.04f, 0.98f) });
        _title = Style(r, "rtw-lineage-title", Text(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f, "Left VCenter"));
        _text = Style(r, "rtw-lineage-text", Text(new Vector4(0.92f, 0.92f, 0.88f, 1), 0.95f, "Center"));
        _dim = Style(r, "rtw-lineage-dim", Text(new Vector4(0.68f, 0.68f, 0.64f, 1), 0.8f, "Left VCenter"));
        _name = Style(r, "rtw-lineage-name", Text(new Vector4(0.94f, 0.92f, 0.86f, 1), 0.85f, "Center"));
        _deadName = Style(r, "rtw-lineage-dead", Text(new Vector4(0.55f, 0.55f, 0.53f, 1), 0.85f, "Center"));
        _initials = Style(r, "rtw-lineage-initials", Text(new Vector4(0.55f, 0.52f, 0.46f, 1), 2.2f, "Center"));
        _earned = Style(r, "rtw-lineage-earned", new UiStyle
        {
            Background = new Vector4(0, 0, 0, 0),
            Hover = new Vector4(0.24f, 0.21f, 0.16f, 0.8f),
            Text = new Vector4(0.95f, 0.80f, 0.45f, 1),
            TextAlign = "Center",
            TextScale = 0.75f,
        });
        _button = Style(r, "rtw-lineage-button", new UiStyle
        {
            Background = new Vector4(0.24f, 0.21f, 0.16f, 1),
            Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
            Disabled = new Vector4(0.14f, 0.13f, 0.12f, 1),
            Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
            TextAlign = "Center",
            TextScale = 0.9f,
        });
        _action = r.RegisterAction("rtw-lineage-act", Dispatch);
    }

    /// <summary>
    /// Registers a style and keeps its text scale.
    /// </summary>
    string Style(UiRegistration r, string name, UiStyle style)
    {
        string key = r.RegisterStyle(name, style);
        _textScales[key] = style.TextScale;
        return key;
    }

    static UiStyle Text(Vector4 colour, float scale, string align) => new() { Text = colour, TextScale = scale, TextAlign = align };

    /// <summary>
    /// A window node's text scale at the player's size: null at 100% (the style's own).
    /// </summary>
    float? WindowText(string style) => _zoom.Size == 1 ? null : _textScales.GetValueOrDefault(style, 1) * _zoom.Size;

    /// <summary>
    /// A tree node's text scale: the style's times the player's size and the tree's zoom, within what the game draws.
    /// </summary>
    float TreeText(string style) => Math.Clamp(_textScales.GetValueOrDefault(style, 1) * _zoom.Size * _treeZoom, 0.1f, UiHost.MaxTextScale);

    UiNode Label(string text, float x, float y, float w, float h, string style) => new($"rtw-lineage-n{_made++}", UiNodeKind.Label)
    {
        Placement = _zoom.At(x, y, w, h),
        Text = text,
        Style = style,
        TextScale = WindowText(style),
    };

    UiNode TreeLabel(string text, float x, float y, float w, float h, string style, string tooltip = "") => new($"rtw-lineage-n{_made++}", UiNodeKind.Label)
    {
        Placement = TreeAt(x, y, w, h),
        Text = text,
        Style = style,
        TextScale = TreeText(style),
        Tooltip = tooltip,
        Pickable = tooltip.Length > 0,
    };

    UiNode Button(string text, string argument, float x, float y, float w, bool enabled = true, string tooltip = "") =>
        new($"rtw-lineage-n{_made++}", UiNodeKind.Button)
        {
            Placement = _zoom.At(x, y, w, 28),
            Text = text,
            Style = _button,
            TextScale = WindowText(_button),
            Action = _action,
            Argument = argument,
            Enabled = enabled,
            Tooltip = tooltip,
        };

    #endregion
}
