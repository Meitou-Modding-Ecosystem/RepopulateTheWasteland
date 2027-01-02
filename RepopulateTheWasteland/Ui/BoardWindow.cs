using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The Family Planning Board's window (docs/repopulate-the-wasteland.md "Board menu"): tabs People (each character's sire and birth roles),
/// Bonds (a squad's people on each side, the picked pair's personalities, races and bond between them; Pair once Courting), Couples (trying, bed animation, unpair) and Family (pregnancies and growing children, naming
/// a child), Animations and Races (each race's children and roles, the player's own choices). It reads only the systems' published views and changes the world only through commands.
/// </summary>
public sealed class BoardWindow(Func<FamilySystem?> families, Func<BondSystem?> bonds, ModContext context)
{
    #region Layout

    /// <summary>
    /// The window's size in design units: screen pixels at a <see cref="WindowZoom"/> scale of 1.
    /// </summary>
    public const float Width = 1120, Height = 660;

    /// <summary>
    /// The margin, the tabs' top, the list's top and a row's height.
    /// </summary>
    const float Margin = 16, TabsTop = 52, ListTop = 100, RowHeight = 32;

    /// <summary>
    /// The window's top edge, in design units from the top of the screen (less where the screen is too short to hold it there): centred, its
    /// bottom row (Encourage them, Pair as a couple) lay under the game's message strip above the command bar on a 900 pixel screen.
    /// </summary>
    public const float WindowTop = 40;

    /// <summary>
    /// Rows a page holds.
    /// </summary>
    public const int PageRows = 15;

    /// <summary>
    /// The width of the animation lists beside the furniture panel, and the panel's left edge and width (docs/repopulate-the-wasteland.md
    /// "Furniture for each animation").
    /// </summary>
    public const float ListWidth = 692, PanelLeft = Margin + ListWidth + 16, PanelWidth = Width - Margin - PanelLeft;

    /// <summary>
    /// The tabs.
    /// </summary>
    public enum Tab
    {
        /// <summary>
        /// Every living player character's roles and partner.
        /// </summary>
        People,

        /// <summary>
        /// The pairs with a bond.
        /// </summary>
        Bonds,

        /// <summary>
        /// The couples.
        /// </summary>
        Couples,

        /// <summary>
        /// Pregnancies and growing children.
        /// </summary>
        Family,

        /// <summary>
        /// Every couple animation from every mod, each turned on or off or swapped.
        /// </summary>
        Animations,

        /// <summary>
        /// Every race from every mod: whether it has children and who can sire or carry.
        /// </summary>
        Races,
    }

    #endregion

    #region State

    /// <summary>
    /// Whether the window is open. Host thread, as is everything here.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// The tab shown.
    /// </summary>
    Tab _tab = Tab.Bonds;

    /// <summary>
    /// The page shown.
    /// </summary>
    int _page;

    /// <summary>
    /// The registered styles and action.
    /// </summary>
    string _window = "", _title = "", _text = "", _dim = "", _button = "", _active = "", _row = "", _rowOn = "", _field = "", _action = "";

    /// <summary>
    /// Nodes made this frame, for unique ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The window's zoom this frame (<see cref="WindowZoom"/>).
    /// </summary>
    WindowZoom _zoom = new(1, 1, true, true);

    /// <summary>
    /// Each registered text style's own text scale, multiplied by the player's size.
    /// </summary>
    readonly Dictionary<string, float> _textScales = [];

    /// <summary>
    /// The animation whose furniture the panel shows (null: the first).
    /// </summary>
    string? _furnitureFor;

    /// <summary>
    /// Opens the window, or closes it.
    /// </summary>
    public void Toggle()
    {
        IsOpen = !IsOpen;
        _page = 0;
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    public void Close() => IsOpen = false;

    /// <summary>
    /// Opens the window on <paramref name="tab"/>.
    /// </summary>
    public void Open(Tab tab) => (IsOpen, _tab, _page, _couple) = (true, tab, 0, NoCouple);

    /// <summary>
    /// Opens the guide on a page (the title bar's Guide button); none: no button.
    /// </summary>
    public Action<int>? OpenGuide { get; init; }

    /// <summary>
    /// The couple (one partner and the other) whose animations the Couples tab shows (none: the list of couples).
    /// </summary>
    (CharacterId Who, CharacterId Partner) _couple = NoCouple;

    /// <summary>
    /// No couple picked.
    /// </summary>
    static readonly (CharacterId Who, CharacterId Partner) NoCouple = (CharacterId.None, CharacterId.None);

    /// <summary>
    /// Registers the styles, the action and the control, and puts the window in the HUD's overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        Styles(registration);
        string control = registration.RegisterControl("board", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 22);
    }

    #endregion

    #region Frame

    /// <summary>
    /// The window this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window(UiFrameContext frame)
    {
        if (!IsOpen || families() is not { } family) return new UiNode("rtw-board") { Visible = false };

        _made = 0;
        _zoom = WindowZoom.Of(frame, Width, Height, FamilySettings.Current.WindowSize / 100f);
        var rows = Rows(family, bonds()?.View ?? BondView.Empty);
        int pages = Math.Max(1, (rows.Count + PerPage - 1) / PerPage);
        _page = Math.Clamp(_page, 0, pages - 1);

        var panel = new UiNode("rtw-board-window") { Placement = Placed(frame.Viewport.Height), Style = _window };
        panel.Children.Add(Label(ModText.Get("Family planning"), Margin, 12, 400, 30, _title));
        SizeButtons(panel);
        panel.Children.Add(Button("×", "close", Width - Margin - 32, 12, 32));
        Tabs(panel);
        if (_tab == Tab.People) PeopleSearch(panel);
        if (_tab == Tab.Bonds) BondsTab(panel, bonds()?.View ?? BondView.Empty, family.View);
        else Page(panel, rows, pages);
        if (ShowsFurniture) FurniturePanel(panel, family);

        var root = new UiNode("rtw-board") { Pickable = false };
        root.Children.Add(panel);
        return root;
    }

    /// <summary>
    /// The window's place at this frame's zoom: across the middle of the screen, <see cref="WindowTop"/> from its top or less where the screen is
    /// too short to hold it there.
    /// </summary>
    UiPlacement Placed(float screenHeight)
    {
        float width = Width * _zoom.Scale, height = Height * _zoom.Scale;
        float top = Math.Max(0, Math.Min(WindowTop * _zoom.Scale, screenHeight - height));
        return new UiPlacement(width, height, Left: new UiLength(-width / 2, 0.5f), Top: new UiLength(top, 0));
    }

    /// <summary>
    /// The window's − and + size buttons, left of its close button: − down to the smallest size, + until it fills the screen.
    /// </summary>
    void SizeButtons(UiNode panel)
    {
        float left = Width - Margin - 32 - 2 * 36;
        if (OpenGuide is not null) panel.Children.Add(Button(ModText.Get("Guide"), "guide", left - 124, 12, 116, tooltip: ModText.Get("How family planning works")));
        panel.Children.Add(Button("−", "size|-1", left, 12, 32, _zoom.CanShrink, ModText.Get("Make the window smaller")));
        panel.Children.Add(Button("+", "size|1", left + 36, 12, 32, _zoom.CanGrow, ModText.Get("Make the window larger, up to the whole screen")));
    }

    /// <summary>
    /// The tab buttons.
    /// </summary>
    void Tabs(UiNode panel)
    {
        float x = Margin;
        foreach (var tab in Enum.GetValues<Tab>())
        {
            panel.Children.Add(Button(TabName(tab), $"tab|{tab}", x, TabsTop, 130, style: tab == _tab ? _active : null));
            x += 138;
        }
    }

    /// <summary>
    /// The page's rows, an empty note, and the paging buttons.
    /// </summary>
    void Page(UiNode panel, List<Row> rows, int pages)
    {
        if (rows.Count == 0) panel.Children.Add(Label(_tab == Tab.People && _peopleSearch.Trim().Length > 0 ? NoMatch : Empty(_tab), Margin, ListTop, ShowsFurniture ? ListWidth : Width - Margin * 2, RowHeight, _dim));

        var shown = rows.Skip(_page * PerPage).Take(PerPage).ToList();
        if (_tab == Tab.Races && rows.Count > 0) shown.Insert(0, RaceHeader());
        for (int i = 0; i < shown.Count; i++) AddRow(panel, shown[i], ListTop + i * RowHeight);
        if (pages <= 1) return;

        float y = Height - Margin - 30;
        panel.Children.Add(Button(ModText.Get("Previous"), "page|-1", Margin, y, 110, _page > 0));
        panel.Children.Add(Label(ModText.Format("Page {1} of {2}", _page + 1, pages), Margin + 124, y, 140, 30, _dim));
        panel.Children.Add(Button(ModText.Get("Next"), "page|1", Margin + 270, y, 110, _page < pages - 1));
    }

    /// <summary>
    /// Rows a page of the shown tab holds: one fewer on the Races tab, whose header takes the first.
    /// </summary>
    int PerPage => _tab == Tab.Races ? PageRows - 1 : PageRows;

    /// <summary>
    /// One row's cells.
    /// </summary>
    void AddRow(UiNode panel, Row row, float y)
    {
        AddRow(panel, row, Margin, y);
    }

    /// <summary>
    /// One row's cells from <paramref name="left"/>: a cell with an argument is a button (one that picks a line is drawn as a row, lit when it is
    /// the one picked), any other a label.
    /// </summary>
    void AddRow(UiNode panel, Row row, float left, float y)
    {
        float x = left;
        foreach (var cell in row.Cells)
        {
            var (text, tooltip) = Fitted(cell);
            string? style = cell.Pick ? cell.Picked ? _rowOn : _row : null;
            panel.Children.Add(cell.Argument is { } argument
                ? Button(text, argument, x, y + 2, cell.Width - 8, cell.Enabled, tooltip, style)
                : Label(text, x, y, cell.Width - 8, RowHeight, cell.Dim ? _dim : _text, tooltip));
            x += cell.Width;
        }
    }

    /// <summary>
    /// A text's width estimate per character in design units (the HUD font at the board's size, measured on its rows), and the room a cell keeps.
    /// </summary>
    public const float CharWidth = 8;

    const float CellRoom = 16;

    /// <summary>
    /// A cell's text cut to its width with "..." and, when cut, the whole text leading its tooltip.
    /// </summary>
    public static (string Text, string Tooltip) Fitted(Cell cell)
    {
        int fits = Math.Max(4, (int)((cell.Width - CellRoom) / CharWidth));
        if (cell.Text.Length <= fits) return (cell.Text, cell.Tooltip);

        string whole = cell.Tooltip.Length > 0 ? $"{cell.Text}\n{cell.Tooltip}" : cell.Text;
        return (cell.Text[..(fits - 3)].TrimEnd() + "...", whole);
    }

    static string Empty(Tab tab) => ModText.Get(tab switch
    {
        Tab.Bonds => ModText.Mark("Nobody here can bond yet."),
        Tab.Couples => ModText.Mark("No couples yet. A pair who are courting can be paired on the Bonds tab."),
        Tab.Family => ModText.Mark("No pregnancies or growing children."),
        Tab.Animations => ModText.Mark("No couple animations. Kenshi Animations adds Spooning, and other mods can add more."),
        Tab.Races => ModText.Mark("No races loaded."),
        _ => ModText.Mark("Nobody here."),
    });

    /// <summary>
    /// A tab's button text.
    /// </summary>
    static string TabName(Tab tab) => ModText.Get(tab switch
    {
        Tab.People => ModText.Mark("People"),
        Tab.Bonds => ModText.Mark("Bonds"),
        Tab.Couples => ModText.Mark("Couples"),
        Tab.Family => ModText.Mark("Family"),
        Tab.Races => ModText.Mark("Races"),
        _ => ModText.Mark("Animations"),
    });

    #endregion

    #region Search

    /// <summary>
    /// The People tab's search, and each Bonds side's (left, right): what the player typed, kept while the window is closed.
    /// </summary>
    string _peopleSearch = "";

    readonly string[] _sideSearch = ["", ""];

    /// <summary>
    /// The longest search a box takes.
    /// </summary>
    const int MaxSearch = 40;

    /// <summary>
    /// The least width of a search box's Search label.
    /// </summary>
    const float SearchLabel = 76;

    /// <summary>
    /// The width the Search label <paramref name="text"/> takes at the player's <paramref name="size"/>: the engine draws no text under the
    /// screen's size, so under 100% the label shrinks less than the window and was cut to "Searc" at the smallest size.
    /// </summary>
    public static float SearchLabelWidth(string text, float size) =>
        Math.Max(SearchLabel, text.Length * CharWidth * 0.9f / Math.Clamp(size, 0.1f, 1) + CellRoom);

    /// <summary>
    /// The Search label and its box from <paramref name="left"/> at <paramref name="top"/>, <paramref name="width"/> wide in all.
    /// </summary>
    void SearchRow(UiNode panel, string id, string text, string argument, float left, float top, float width)
    {
        string label = ModText.Get("Search");
        float labelWidth = Math.Min(SearchLabelWidth(label, _zoom.Size), width / 2);
        panel.Children.Add(Label(label, left, top, labelWidth, 28, _dim));
        panel.Children.Add(SearchBox(id, text, argument, left + labelWidth, top, width - labelWidth));
    }

    /// <summary>
    /// What an empty list says when a search hides everyone.
    /// </summary>
    static string NoMatch => ModText.Get("Nobody matches the search.");

    /// <summary>
    /// Whether any of <paramref name="texts"/> holds <paramref name="search"/> (any part, ignoring case and the search's outer spaces); everything
    /// matches an empty search.
    /// </summary>
    public static bool Matches(string search, params string?[] texts)
    {
        string wanted = search.Trim();
        return wanted.Length == 0 || texts.Any(t => t is not null && t.Contains(wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The People tab's search, right of the tab buttons.
    /// </summary>
    void PeopleSearch(UiNode panel)
    {
        float left = Margin + Enum.GetValues<Tab>().Length * 138 + 8;
        SearchRow(panel, "rtw-board-search-people", _peopleSearch, "search|people", left, TabsTop, Width - Margin - left);
    }

    /// <summary>
    /// A search box with a steady id (the box keeps the keys while the window is drawn again) whose every change runs <paramref name="argument"/>.
    /// While it has the keys the game's hotkeys stay off: the engine gives them to the box.
    /// </summary>
    UiNode SearchBox(string id, string text, string argument, float x, float y, float w) => new(id, UiNodeKind.TextBox)
    {
        Placement = _zoom.At(x, y, w, 28),
        Text = text,
        Style = _field,
        TextScale = TextScale(_field),
        MaxLength = MaxSearch,
        Action = _action,
        Argument = argument,
        Tooltip = ModText.Get("Type any part of a name or a race."),
    };

    /// <summary>
    /// Keeps a search box's text: <paramref name="which"/> is <c>people</c> or a Bonds side.
    /// </summary>
    void Search(string which, string text)
    {
        if (which == "people") (_peopleSearch, _page) = (text, 0);
        else if (int.TryParse(which, out int side) && side is 0 or 1) _sideSearch[side] = text;
    }

    #endregion

    #region Bonds tab

    /// <summary>
    /// The width of a side's squad list and of the pair panel between them, pixels.
    /// </summary>
    const float SideWidth = 330, CentreLeft = Margin + SideWidth + 16, CentreWidth = Width - 2 * (Margin + SideWidth + 16);

    /// <summary>
    /// Each side's chosen squad id (-1: the first squad), the person picked on it, and the side whose squad list is open (-1: none).
    /// </summary>
    readonly int[] _squad = [-1, -1];

    /// <summary>
    /// The person picked on each side (none until clicked).
    /// </summary>
    readonly CharacterId[] _pick = [CharacterId.None, CharacterId.None];

    /// <summary>
    /// The side whose squad list is open, -1 for none.
    /// </summary>
    int _open = -1;

    /// <summary>
    /// The Bonds tab: a squad and its people on the left and on the right, and the picked pair between them.
    /// </summary>
    void BondsTab(UiNode panel, BondView view, FamilyView families)
    {
        if (view.Squads.Count == 0)
        {
            panel.Children.Add(Label(Empty(Tab.Bonds), Margin, ListTop, Width - Margin * 2, RowHeight, _dim));
            return;
        }

        for (int side = 0; side < 2; side++) Side(panel, view, side);
        Centre(panel, view, families);
    }

    /// <summary>
    /// One side: its squad's button and either the squad list (open) or the squad's people, each with their level with the other side's pick.
    /// </summary>
    void Side(UiNode panel, BondView view, int side)
    {
        float x = side == 0 ? Margin : Width - Margin - SideWidth;
        var squad = SquadOf(view, _squad[side]);
        panel.Children.Add(Button(ModText.Format("Squad: {1}", squad.Name), $"open|{side}", x, ListTop, SideWidth, tooltip: ModText.Get("Click to choose a squad."),
            style: _open == side ? _active : null));

        SearchRow(panel, $"rtw-board-search-{side}", _sideSearch[side], $"search|{side}", x, ListTop + 36, SideWidth);

        var list = new UiNode($"rtw-board-side{side}", UiNodeKind.ScrollView)
        {
            Placement = _zoom.At(x, ListTop + 72, SideWidth, Height - ListTop - 72 - Margin),
            ScrollStep = RowHeight * _zoom.Scale,
        };
        if (_open == side) SquadButtons(list, view, side);
        else PeopleButtons(list, view, squad, side);
        panel.Children.Add(list);
    }

    /// <summary>
    /// The open squad list: a button per squad.
    /// </summary>
    void SquadButtons(UiNode list, BondView view, int side)
    {
        var squads = SquadsFound(view, _sideSearch[side]);
        if (squads.Count == 0) list.Children.Add(Label(NoMatch, 0, 0, SideWidth - 18, RowHeight, _dim));
        for (int i = 0; i < squads.Count; i++)
        {
            var squad = squads[i];
            list.Children.Add(Button($"{squad.Name} ({squad.People.Count})", $"squad|{side}|{squad.Id}", 0, i * RowHeight, SideWidth - 18));
        }
    }

    /// <summary>
    /// The squads an open squad list shows for <paramref name="search"/>: those whose name or someone's name or race holds it.
    /// </summary>
    public static List<BondSquad> SquadsFound(BondView view, string search) =>
        [.. view.Squads.Where(q => Matches(search, q.Name) || q.People.Any(p => PersonFound(p, search)))];

    /// <summary>
    /// The people of <paramref name="squad"/> a side shows for <paramref name="search"/>, in the squad's order.
    /// </summary>
    public static List<BondPerson> PeopleFound(BondSquad squad, string search) => [.. squad.People.Where(p => PersonFound(p, search))];

    /// <summary>
    /// Whether <paramref name="person"/>'s name or race holds <paramref name="search"/>.
    /// </summary>
    static bool PersonFound(BondPerson person, string search) => Matches(search, person.Name, Race(person));

    /// <summary>
    /// The squad's people, the picked one highlighted.
    /// </summary>
    void PeopleButtons(UiNode list, BondView view, BondSquad squad, int side)
    {
        var other = _pick[1 - side];
        var people = PeopleFound(squad, _sideSearch[side]);
        if (people.Count == 0 && squad.People.Count > 0) list.Children.Add(Label(NoMatch, 0, 0, SideWidth - 18, RowHeight, _dim));
        for (int i = 0; i < people.Count; i++)
        {
            var person = people[i];
            string text = PersonText(view, person, other);
            list.Children.Add(Button(text, $"pick|{side}|{Arg(person.Id)}", 0, i * RowHeight, SideWidth - 18,
                style: person.Id == _pick[side] ? _active : null));
        }
    }

    /// <summary>
    /// The pair panel: who they are, how they take to each other and their bond, with Pair; or what to pick.
    /// </summary>
    void Centre(UiNode panel, BondView view, FamilyView families)
    {
        var a = Find(view, _pick[0]);
        var b = Find(view, _pick[1]);
        List<string> lines = a is null || b is null
            ? [ModText.Get("Pick a pair"), ModText.Get("Choose someone on the left"), ModText.Get("and someone on the right"),
                ModText.Get("to see how they get along.")]
            : [.. PairLines(a, b, view.Find(a.Id, b.Id), view.CourtingDays, PartnerNames(families, a.Id), PartnerNames(families, b.Id),
                    view.PairAnyLevel),
                .. EncourageLines(view, a, b)];

        float y = ListTop;
        foreach (string line in lines)
        {
            panel.Children.Add(Label(line, CentreLeft, y, CentreWidth, 26, y == ListTop ? _title : _text));
            y += 28;
        }

        if (a is null || b is null || a.Id == b.Id) return;

        bool encouraged = view.EncouragedWith(a.Id) == b.Id;
        panel.Children.Add(Button(encouraged ? ModText.Get("Stop encouraging") : ModText.Get("Encourage them"), $"encourage|{Arg(a.Id)}|{Arg(b.Id)}|{(encouraged ? 0 : 1)}",
            CentreLeft, Height - Margin - 74, CentreWidth, tooltip: encouraged
                ? ModText.Get("They go back to talking with whoever is around.")
                : ModText.Get("Half of each one's chats wait for a moment with the other. Ends any other encouragement either has.")));
        if (view.Find(a.Id, b.Id) is { Couple: true }) return;

        bool can = view.CanPair(a.Id, b.Id);
        panel.Children.Add(Button(ModText.Get("Pair as a couple"), $"pair|{Arg(a.Id)}|{Arg(b.Id)}", CentreLeft, Height - Margin - 34, CentreWidth, can,
            can ? ModText.Get("Make them a couple.") : ModText.Get("They can be paired once they are courting.")));
    }

    /// <summary>
    /// The partners of <paramref name="who"/> for the pair panel, null for none.
    /// </summary>
    static string? PartnerNames(FamilyView families, CharacterId who) => families.Of(who) is { Couples.Count: > 0 } p ? p.PartnerNames : null;

    /// <summary>
    /// A person's button text: their name, and their level with <paramref name="other"/> when someone is picked across.
    /// </summary>
    public static string PersonText(BondView view, BondPerson person, CharacterId other)
    {
        if (other.IsNone || other == person.Id) return person.Name;

        var row = view.Find(person.Id, other);
        return ModText.Format("{1}: {2}", person.Name, ModText.Get(BondRules.Name(row?.Level ?? BondLevel.Strangers)));
    }

    /// <summary>
    /// The pair panel's lines: the pair, each one's personality and race, how their personalities and races take to each other, their bond and
    /// bond days, what last raised it, and any partner either already has.
    /// </summary>
    public static List<string> PairLines(BondPerson a, BondPerson b, BondRow? row, int courting, string? partnerA, string? partnerB,
        bool anyLevel = false)
    {
        if (a.Id == b.Id) return [a.Name, ModText.Get("Pick two different people.")];

        var lines = new List<string>
        {
            ModText.Format("{1} and {2}", a.Name, b.Name),
            ModText.Format("{1}: {2}, {3}", a.Name, BondCast.TemperName(a.Temper), Race(a)),
            ModText.Format("{1}: {2}, {3}", b.Name, BondCast.TemperName(b.Temper), Race(b)),
            ModText.Format("Personalities: {1}", ModText.Get(BondCast.TemperFeel(a.Temper, b.Temper))),
        };
        lines.AddRange(RaceLines(a, b));

        int days = row?.Days ?? 0;
        var level = row?.Level ?? BondLevel.Strangers;
        lines.Add(row is { Couple: true } ? ModText.Get("Bond: a couple") : ModText.Format("Bond: {1}", ModText.Get(BondRules.Name(level))));
        lines.Add(days == 1 ? ModText.Get("Bonding for 1 day") : ModText.Format("Bonding for {1} days", days));
        if (row is not { Couple: true }) lines.Add(CourtingLine(days, courting, anyLevel));
        if (row is { } r && Source(r.Source) is { Length: > 0 } source) lines.Add(source);
        if (row is not { Couple: true })
        {
            if (partnerA is not null) lines.Add(ModText.Format("{1} is already with {2}", a.Name, partnerA));
            if (partnerB is not null) lines.Add(ModText.Format("{1} is already with {2}", b.Name, partnerB));
        }

        return lines;
    }

    /// <summary>
    /// The pair panel's encouragement lines: that the two are encouraged, or whom either is encouraged with instead.
    /// </summary>
    public static List<string> EncourageLines(BondView view, BondPerson a, BondPerson b)
    {
        if (a.Id == b.Id) return [];
        if (view.EncouragedWith(a.Id) == b.Id) return [ModText.Get("Encouraged to spend time together")];

        var lines = new List<string>();
        foreach (var who in (BondPerson[])[a, b])
        {
            var with = view.EncouragedWith(who.Id);
            if (!with.IsNone && Find(view, with) is { } partner) lines.Add(ModText.Format("{1} is encouraged with {2}", who.Name, partner.Name));
        }

        return lines;
    }

    /// <summary>
    /// The pair panel's courting line: ready, the days still to go, or that the setting lets them pair now.
    /// </summary>
    public static string CourtingLine(int days, int courting, bool anyLevel)
    {
        if (days >= courting) return ModText.Get("Courting: ready to pair");
        if (anyLevel) return ModText.Format("Courting in {1} more bond days, but they can pair now", courting - days);

        return ModText.Format("Courting in {1} more bond days", courting - days);
    }

    /// <summary>
    /// What each thinks of the other's race, or that their races are nothing special to each other.
    /// </summary>
    static List<string> RaceLines(BondPerson a, BondPerson b)
    {
        var lines = new List<string>();
        if (BondCast.KinLine(a.Name, a.Kin, b.Kin) is { } lineA) lines.Add(lineA);
        if (BondCast.KinLine(b.Name, b.Kin, a.Kin) is { } lineB) lines.Add(lineB);
        if (lines.Count == 0)
            lines.Add(a.Kin == b.Kin && a.Kin != Kin.Other ? ModText.Get("Races: the same people") : ModText.Get("Races: nothing special either way"));

        return lines;
    }

    static string Race(BondPerson person) => person.Race.Length > 0 ? person.Race : BondCast.KinName(person.Kin);

    /// <summary>
    /// The squad with <paramref name="id"/>, or the first.
    /// </summary>
    static BondSquad SquadOf(BondView view, int id) => view.Squads.FirstOrDefault(q => q.Id == id) ?? view.Squads[0];

    /// <summary>
    /// The person with <paramref name="id"/> in any squad, null for none.
    /// </summary>
    static BondPerson? Find(BondView view, CharacterId id) =>
        id.IsNone ? null : view.Squads.SelectMany(q => q.People).FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// Shows squad <paramref name="id"/> on <paramref name="side"/>, closing its list and clearing that side's pick and search (a squad found by
    /// its name showed none of its people under the same search).
    /// </summary>
    void Choose(int side, int id)
    {
        _squad[side] = id;
        _pick[side] = CharacterId.None;
        _sideSearch[side] = "";
        _open = -1;
    }

    #endregion

    #region Rows

    /// <summary>
    /// A cell: its text and width, and for a button its action's argument, whether it is enabled and its tooltip.
    /// </summary>
    public sealed record Cell(string Text, float Width, string? Argument = null, bool Enabled = true, string Tooltip = "")
    {
        /// <summary>
        /// Whether the button picks a line (drawn as a row, left aligned), and whether it is the line picked.
        /// </summary>
        public bool Pick { get; init; }

        /// <summary>
        /// Whether the button's line is the one picked (<see cref="Pick"/>).
        /// </summary>
        public bool Picked { get; init; }

        /// <summary>
        /// Whether a label is drawn dim.
        /// </summary>
        public bool Dim { get; init; }
    }

    /// <summary>
    /// A row of cells.
    /// </summary>
    public sealed record Row(IReadOnlyList<Cell> Cells);

    /// <summary>
    /// The shown tab's rows.
    /// </summary>
    List<Row> Rows(FamilySystem family, BondView view) => _tab switch
    {
        Tab.People => People(family.View, _peopleSearch),
        Tab.Bonds => [],
        Tab.Couples when !_couple.Who.IsNone && family.View.Of(_couple.Who) is { } person && person.With(_couple.Partner) is { } couple =>
            CoupleAnimationRows(family.Animations, family.Animations.Choices(), family.ClipExists, SourceOf, _couple.Who, person.Name, couple,
                FurnitureFor(family.Animations)?.Id),
        Tab.Couples => Couples(family),
        Tab.Animations => AnimationRows(family.Animations, family.Animations.Choices(), family.ClipExists, SourceOf, FurnitureFor(family.Animations)?.Id),
        Tab.Races => RaceRows(family.Races, FamilySettings.Current.Races),
        _ => FamilyRows(family.View),
    };

    /// <summary>
    /// Every living player character with their race, roles and partner, by name; with a <paramref name="search"/>, those whose name, race or
    /// partner's name holds it.
    /// </summary>
    public static List<Row> People(FamilyView view, string search = "") =>
    [
        .. view.People
            .Where(p => p.Value.Name.Length > 0 && p.Value.GrowingDaysLeft is null)
            .Where(p => Matches(search, p.Value.Name, p.Value.Race, p.Value.PartnerNames))
            .OrderBy(p => p.Value.Name, StringComparer.Ordinal)
            .Select(p => new Row(
            [
                new Cell(p.Value.Name, 220),
                new Cell(p.Value.Race, 170),
                new Cell(ModText.Format("Sire: {1}", Role(p.Value.Override.Sire, p.Value.Role, OffspringRole.Sire)), 150, $"sire|{Arg(p.Key)}",
                    Tooltip: ModText.Get("Click to cycle the race's default, yes and no.")),
                new Cell(ModText.Format("Birth: {1}", Role(p.Value.Override.Birth, p.Value.Role, OffspringRole.Birth)), 150, $"birth|{Arg(p.Key)}",
                    Tooltip: ModText.Get("Click to cycle the race's default, yes and no.")),
                new Cell(p.Value.Couples.Count > 0 ? ModText.Format("Partner: {1}", p.Value.PartnerNames) : "", 180),
            ])),
    ];

    /// <summary>
    /// The couples, each once (a character with several partners has a row with each): trying, bed animation and unpair.
    /// </summary>
    List<Row> Couples(FamilySystem family)
    {
        var rows = new List<Row>();
        foreach (var (who, person) in family.View.People.OrderBy(p => p.Value.Name, StringComparer.Ordinal))
        {
            foreach (var couple in person.Couples.OrderBy(c => c.Partner.Name, StringComparer.Ordinal))
            {
                var partner = couple.Partner;
                if (partner.Character.IsNone || !FirstOfPair(person.Name, who, partner.Name, partner.Character)) continue;

                rows.Add(new Row(CoupleCells(family, who, person.Name, couple)));
            }
        }

        return rows;
    }

    /// <summary>
    /// Whether the couple's row is listed under this partner: the one whose name comes first, or with the same name the lower character id.
    /// </summary>
    static bool FirstOfPair(string name, CharacterId who, string partnerName, CharacterId partner)
    {
        int order = string.CompareOrdinal(name, partnerName);
        return order < 0 || order == 0 && (who.Slot, who.Generation).CompareTo((partner.Slot, partner.Generation)) < 0;
    }

    /// <summary>
    /// One couple's row: their names, trying, the bed animation and Unpair.
    /// </summary>
    List<Cell> CoupleCells(FamilySystem family, CharacterId who, string name, CoupleView couple)
    {
        string pair = $"{Arg(who)}|{Arg(couple.Partner.Character)}";
        var cells = new List<Cell>
        {
            new(ModText.Format("{1} and {2}", name, couple.Partner.Name), 300),
            new(couple.Trying ? ModText.Get("Trying for a child") : ModText.Get("Not trying"), 190, $"try|{pair}|{(couple.Trying ? 0 : 1)}",
                Tooltip: ModText.Get("Click to switch. A trying couple may conceive on a night in a Double Bed.")),
        };
        if (family.Animations is { All.Count: > 0 } animations)
            cells.Add(new Cell(InBed(animations, couple), 200, $"couple|{pair}",
                Tooltip: couple.AnimationNote is { } why
                    ? ModText.Format("They sleep as usual: {1}. Click to choose their animations.", why)
                    : ModText.Get("Click to choose which animations this couple lies together with in a Double Bed.")));
        else cells.Add(new Cell("", 200));
        cells.Add(new Cell(ModText.Get("Unpair"), 120, $"unpair|{pair}"));
        return cells;
    }

    /// <summary>
    /// One row per couple animation: its name, the mod it comes from, its clips by part (as swapped), and buttons to turn it on or off and to swap.
    /// </summary>
    public static List<Row> AnimationRows(AnimationBook book, AnimationChoices choices, Func<string, bool> clipExists,
        Func<CoupleAnimation, string> source, string? picked = null)
    {
        var rows = new List<Row>();
        foreach (var animation in book.All)
        {
            bool on = !choices.Off.Contains(animation.Id), swapped = animation.AllowSwap && choices.Swapped.Contains(animation.Id);
            string details = Details(animation, swapped, clipExists, source(animation));
            rows.Add(new Row(
            [
                .. AboutCells(animation, swapped, clipExists, source(animation), details, animation.Id == picked),
                new Cell(on ? ModText.Get("On") : ModText.Get("Off"), OnWidth, $"aoff|{animation.Id}",
                    Tooltip: ModText.Get("Click to turn it on or off for everyone.") + $"\n{details}"),
                SwapCell(animation, swapped, $"aswap|{animation.Id}", SwapEveryone, details),
            ]));
        }

        return rows;
    }

    static Cell SwapCell(CoupleAnimation animation, bool swapped, string argument, string hint, string details) =>
        animation.AllowSwap
            ? new Cell(swapped ? ModText.Get("Swapped") : ModText.Get("Swap parts"), SwapWidth, argument,
                Tooltip: ModText.Get(hint) + $"\n{details}")
            : new Cell(ModText.Get("Swap parts"), SwapWidth, Enabled: false, Tooltip: details);

    /// <summary>
    /// The widths of an animation row's cells: name, mod, on/off and swap (<see cref="ListWidth"/> together).
    /// </summary>
    const float NameWidth = 240, SourceWidth = 200, OnWidth = 110, SwapWidth = 142;

    /// <summary>
    /// What the swap button does, for everyone and for one couple.
    /// </summary>
    static readonly string SwapEveryone = ModText.Mark("Click to give the sire's clip to the partner who births and the birth clip to the one who sires, for everyone."),
        SwapCouple = ModText.Mark("Click to give the sire's clip to the partner who births and the birth clip to the one who sires, for this couple.");

    /// <summary>
    /// An animation's name (marked when a clip is missing), a button that shows its furniture in the panel, and its mod, each with the details
    /// as its tooltip.
    /// </summary>
    static Cell[] AboutCells(CoupleAnimation animation, bool swapped, Func<string, bool> clipExists, string source, string details, bool picked)
    {
        bool missing = !clipExists(animation.SireClip) || !clipExists(animation.BirthClip);
        string name = (missing ? ModText.Format("{1} (clip missing)", animation.Name) : animation.Name) + (swapped ? ModText.Get(", swapped") : "");
        return
        [
            new Cell(name, NameWidth, $"afor|{animation.Id}", Tooltip: details + "\n" + ModText.Get("Click to see the furniture it can use.")) { Pick = true, Picked = picked },
            new Cell(ModText.Format("from {1}", source), SourceWidth, Tooltip: details),
        ];
    }

    /// <summary>
    /// An animation's details for its tooltips: name, mod, id, which clip each partner plays (as swapped), what is missing and whether it picks
    /// clips per bed.
    /// </summary>
    public static string Details(CoupleAnimation animation, bool swapped, Func<string, bool> clipExists, string source)
    {
        var (sire, birth) = swapped ? (animation.BirthClip, animation.SireClip) : (animation.SireClip, animation.BirthClip);
        var lines = new List<string>
        {
            animation.Name,
            ModText.Format("From {1} ({2})", source, animation.Id),
            ModText.Format("The one who sires plays {1}", sire) + Missing(sire, clipExists),
            ModText.Format("The one who births plays {1}", birth) + Missing(birth, clipExists),
        };
        if (swapped) lines.Add(ModText.Get("Parts swapped from how the mod set them"));
        if (animation.Place is not null) lines.Add(ModText.Get("It can pick other clips for each bed and pair"));

        return string.Join("\n", lines);
    }

    static string Missing(string clip, Func<string, bool> clipExists) => clipExists(clip) ? "" : ModText.Get(" (missing from the game)");

    /// <summary>
    /// One couple's animations: a header with Back, then each animation with its mod, its clips by part as swapped for them, and buttons to turn
    /// it off or on and swap its parts for this couple. One turned off in the settings stays off whatever the couple's choice.
    /// </summary>
    public static List<Row> CoupleAnimationRows(AnimationBook book, AnimationChoices choices, Func<string, bool> clipExists,
        Func<CoupleAnimation, string> source, CharacterId who, string name, CoupleView couple, string? picked = null)
    {
        var rows = new List<Row>
        {
            new([new Cell(ModText.Format("{1} and {2}: animations in a Double Bed, one picked each night", name, couple.Partner.Name),
                    ListWidth - 140),
                new Cell(ModText.Get("Back"), 140, "back")]),
        };
        var off = couple.AnimationsOff ?? new HashSet<string>();
        var swapped = couple.AnimationsSwapped ?? new HashSet<string>();
        foreach (var animation in book.All)
        {
            bool settingsOff = choices.Off.Contains(animation.Id), on = !settingsOff && !off.Contains(animation.Id);
            bool swap = animation.AllowSwap && (choices.Swapped.Contains(animation.Id) ^ swapped.Contains(animation.Id));
            string details = Details(animation, swap, clipExists, source(animation));
            string arg = $"canim|{Arg(who)}|{Arg(couple.Partner.Character)}|{animation.Id}";
            rows.Add(new Row(
            [
                .. AboutCells(animation, swap, clipExists, source(animation), details, animation.Id == picked),
                new Cell(settingsOff ? ModText.Get("Off in settings") : on ? ModText.Get("On") : ModText.Get("Off"), OnWidth, $"{arg}|0", !settingsOff,
                    (settingsOff ? ModText.Get("Turned off for everyone in the settings.") : ModText.Get("Click to let this couple use it or not."))
                    + $"\n{details}"),
                SwapCell(animation, swapped.Contains(animation.Id), $"{arg}|1", SwapCouple, details),
            ]));
        }

        return rows;
    }

    /// <summary>
    /// The mod a couple animation comes from: its own <see cref="CoupleAnimation.Source"/>, else the mod file of its sire clip's record.
    /// </summary>
    string SourceOf(CoupleAnimation animation)
    {
        if (animation.Source is { Length: > 0 } named) return named;

        var record = context.Data.OfType(Meitou.Data.Fcs.FcsRecordType.Animation).FirstOrDefault(r => r.BaseName == animation.SireClip);
        string id = record?.StringId ?? "";
        int dash = id.LastIndexOf('-');
        return dash >= 0 && id.EndsWith(".mod", StringComparison.OrdinalIgnoreCase) ? id[(dash + 1)..^4] : ModText.Get("an unknown mod");
    }

    /// <summary>
    /// Turns an animation on or off, or swaps its parts, and keeps the choice in the settings.
    /// </summary>
    void Choose(string what, string id)
    {
        if (what == "aswap" && families()?.Animations.Find(id) is not { AllowSwap: true }) return;
        var choices = FamilySettings.Current.Choices;
        var changed = what == "aoff" ? choices.Toggled(id) : choices.SwappedOver(id);
        if (FamilySettings.SaveChoices is { } save) save(changed.Format());
        else FamilySettings.Current.AnimationChoices = changed.Format();
    }

    #endregion

    #region Races tab

    /// <summary>
    /// The widths of a race row's cells: name, mod, children and the four roles (<see cref="Width"/> less the margins together).
    /// </summary>
    const float RaceNameWidth = 200, RaceModWidth = 168, RaceCellWidth = 144;

    /// <summary>
    /// The Races tab's header row: what each column is.
    /// </summary>
    static Row RaceHeader() => new(
    [
        new Cell(ModText.Get("Race"), RaceNameWidth) { Dim = true },
        new Cell(ModText.Get("Mod"), RaceModWidth) { Dim = true },
        new Cell(ModText.Get("Children"), RaceCellWidth) { Dim = true },
        new Cell(ModText.Get("Men sire"), RaceCellWidth) { Dim = true },
        new Cell(ModText.Get("Men carry"), RaceCellWidth) { Dim = true },
        new Cell(ModText.Get("Women sire"), RaceCellWidth) { Dim = true },
        new Cell(ModText.Get("Women carry"), RaceCellWidth) { Dim = true },
    ]);

    /// <summary>
    /// One row per listed race, by name: the mod that adds it, and whether it has children and who can sire or carry, each the player's choice
    /// or the default and cycled by a click. A child race shows never, and nothing to change.
    /// </summary>
    public static List<Row> RaceRows(RaceBook races, RaceChoices choices)
    {
        var rows = new List<Row>();
        foreach (var race in races.Listed)
        {
            var cells = new List<Cell> { new(race.Name, RaceNameWidth), new(ModName(race.DefinedBy), RaceModWidth) { Dim = true } };
            if (races.IsChildRace(race.Id))
            {
                cells.Add(new Cell(ModText.Get("never"), RaceCellWidth, Tooltip: ModText.Get("A child race never has children.")) { Dim = true });
                rows.Add(new Row(cells));
                continue;
            }

            var choice = choices.Of(race.Id);
            var basis = races.Default(race.Id);
            var roles = races.Find(race.Id, choices.With(race.Id, choice with { Children = true })) ?? basis;
            cells.Add(RaceCell(choice.Children, basis is not null, "children", race.Id));
            cells.Add(RaceCell(choice.MaleSires, Has(roles?.Male, OffspringRole.Sire), "msire", race.Id));
            cells.Add(RaceCell(choice.MaleBirths, Has(roles?.Male, OffspringRole.Birth), "mbirth", race.Id));
            cells.Add(RaceCell(choice.FemaleSires, Has(roles?.Female, OffspringRole.Sire), "fsire", race.Id));
            cells.Add(RaceCell(choice.FemaleBirths, Has(roles?.Female, OffspringRole.Birth), "fbirth", race.Id));
            rows.Add(new Row(cells));
        }

        return rows;
    }

    /// <summary>
    /// Whether <paramref name="role"/> holds <paramref name="flag"/>.
    /// </summary>
    static bool Has(OffspringRole? role, OffspringRole flag) => role is { } r && r.HasFlag(flag);

    /// <summary>
    /// A race's choice button: yes or no when chosen, else the default and what it comes to.
    /// </summary>
    static Cell RaceCell(bool? chosen, bool fallback, string field, string race) => new(
        chosen switch
        {
            true => ModText.Get("yes"),
            false => ModText.Get("no"),
            _ => fallback ? ModText.Get("default: yes") : ModText.Get("default: no"),
        },
        RaceCellWidth,
        $"race|{field}|{race}",
        Tooltip: ModText.Get("Click to cycle the default, yes and no."));

    /// <summary>
    /// The name a race's file shows: Kenshi for the base game's, else the mod's file name.
    /// </summary>
    static string ModName(string definedBy) =>
        Meitou.Data.LoadOrder.BaseFiles.Contains(definedBy) ? "Kenshi" : Path.GetFileNameWithoutExtension(definedBy);

    /// <summary>
    /// Cycles one of a race's choices and keeps it in the settings, for every save.
    /// </summary>
    static void ChooseRace(string field, string race)
    {
        var choices = FamilySettings.Current.Races;
        var choice = choices.Of(race);
        choice = field switch
        {
            "children" => choice with { Children = Next(choice.Children) },
            "msire" => choice with { MaleSires = Next(choice.MaleSires) },
            "mbirth" => choice with { MaleBirths = Next(choice.MaleBirths) },
            "fsire" => choice with { FemaleSires = Next(choice.FemaleSires) },
            "fbirth" => choice with { FemaleBirths = Next(choice.FemaleBirths) },
            _ => choice,
        };
        string text = choices.With(race, choice).Format();
        if (FamilySettings.SaveRaceChoices is { } save) save(text);
        else FamilySettings.Current.RaceChoices = text;
    }

    #endregion

    #region Furniture panel

    /// <summary>
    /// A piece of furniture couples lie together on: its BUILDING string id, the name it shows, the surface its bed frame names (mattress when
    /// it has none) and whether the loaded game has its record.
    /// </summary>
    public sealed record Furniture(string Building, string Name, string Surface, bool Loaded);

    /// <summary>
    /// The width of the panel's rows (its scroll bar beside them), and of a furniture row's cells: its name and the button with what the
    /// animation does there.
    /// </summary>
    const float PanelRowWidth = PanelWidth - 18, FurnitureNameWidth = 190, FurnitureStateWidth = PanelRowWidth - FurnitureNameWidth;

    /// <summary>
    /// Whether the furniture panel shows beside the list: on the Animations tab and on one couple's animations.
    /// </summary>
    bool ShowsFurniture => _tab == Tab.Animations || (_tab == Tab.Couples && !_couple.Who.IsNone);

    /// <summary>
    /// The animation the panel shows: the one picked, else the first.
    /// </summary>
    CoupleAnimation? FurnitureFor(AnimationBook book) => book.Find(_furnitureFor) ?? book.All.FirstOrDefault();

    /// <summary>
    /// The panel right of the list: every double bed and other furniture the loaded mods add, with whether the picked animation plays there.
    /// </summary>
    void FurniturePanel(UiNode panel, FamilySystem family)
    {
        if (FurnitureFor(family.Animations) is not { } animation) return;

        var list = new UiNode("rtw-board-furniture", UiNodeKind.ScrollView)
        {
            Placement = _zoom.At(PanelLeft, ListTop, PanelWidth, Height - ListTop - Margin),
            ScrollStep = RowHeight * _zoom.Scale,
        };
        var rows = FurnitureRows(animation, FurnitureOf(family), family.Animations.Choices(),
            family.ClipExists(animation.SireClip) && family.ClipExists(animation.BirthClip));
        for (int i = 0; i < rows.Count; i++) AddRow(list, rows[i], 0, i * RowHeight);
        panel.Children.Add(list);
    }

    /// <summary>
    /// The furniture couples lie together on, by name: every BUILDING counted as a double bed, with its frame's surface.
    /// </summary>
    List<Furniture> FurnitureOf(FamilySystem family) =>
    [
        .. family.Beds.All
            .Select(building => (building, record: context.Data.Find(building)))
            .Select(b => new Furniture(b.building, b.record?.Name is { Length: > 0 } name ? name : b.building,
                family.Frames.Find(b.building)?.Surface ?? "mattress", b.record is not null))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ThenBy(f => f.Building, StringComparer.Ordinal),
    ];

    /// <summary>
    /// The panel's rows for <paramref name="animation"/>: a heading, what it is made for, then each piece of furniture with what the animation
    /// does there and a button to turn it on or off there whatever its surface says (<see cref="AnimationChoices.Furniture"/>).
    /// </summary>
    public static List<Row> FurnitureRows(CoupleAnimation animation, IReadOnlyList<Furniture> furniture, AnimationChoices choices, bool clipsLoaded)
    {
        var rows = new List<Row>
        {
            new([new Cell(ModText.Format("Furniture for {1}", animation.Name), PanelRowWidth)]),
            new([new Cell(animation.Surface is { } made ? ModText.Format("Made for: {1}", SurfaceName(made)) : ModText.Get("Made for: any furniture"),
                PanelRowWidth, Tooltip: ModText.Get("Click a piece's state to let this animation try it, or keep it off. Furniture it is not made for may look wrong or not play.")) { Dim = true }]),
        };
        if (!clipsLoaded) rows.Add(new Row([new Cell(ModText.Get("Its clips are missing, so it plays nowhere."), PanelRowWidth) { Dim = true }]));
        if (furniture.Count == 0) rows.Add(new Row([new Cell(ModText.Get("No double beds are loaded."), PanelRowWidth) { Dim = true }]));

        foreach (var piece in furniture) rows.Add(FurnitureRow(animation, piece, choices));
        return rows;
    }

    /// <summary>
    /// One piece of furniture's row: its name, and the animation's state there as a button that flips it.
    /// </summary>
    static Row FurnitureRow(CoupleAnimation animation, Furniture piece, AnimationChoices choices)
    {
        bool made = AnimationBook.MadeFor(animation, piece.Surface);
        bool? pick = choices.Furniture(animation.Id, piece.Building);
        bool on = pick ?? made;
        string state = (pick, on) switch
        {
            (not null, true) => ModText.Get("On (your pick)"),
            (not null, false) => ModText.Get("Off (your pick)"),
            (null, true) => ModText.Get("Works"),
            _ => ModText.Get("Not made for it"),
        };
        string about = ModText.Format("{1} ({2}), surface: {3}", piece.Name, piece.Building, SurfaceName(piece.Surface));
        string name = piece.Loaded ? piece.Name : ModText.Format("{1} (not loaded)", piece.Name);
        string hint = on
            ? ModText.Get("Click to keep this animation off this furniture.")
            : ModText.Get("Click to let this animation try this furniture. It may look wrong or not play.");
        return new Row(
        [
            new Cell(name, FurnitureNameWidth, Tooltip: about),
            new Cell(state, FurnitureStateWidth, $"fpick|{animation.Id}|{piece.Building}", piece.Loaded, $"{hint}\n{about}")
                { Pick = true, Picked = on },
        ]);
    }

    /// <summary>
    /// A surface's name for the panel: the last part of its id (rtw.extensions.couch: couch).
    /// </summary>
    public static string SurfaceName(string surface)
    {
        string last = surface[(surface.LastIndexOf('.') + 1)..];
        return last.Length > 0 ? last : surface;
    }

    /// <summary>
    /// Flips whether <paramref name="id"/> plays on <paramref name="building"/> and keeps the choice in the settings: back to what its surface says
    /// when that is what the player now wants.
    /// </summary>
    void PickFurniture(string id, string building)
    {
        if (families() is not { } family || family.Animations.Find(id) is not { } animation) return;

        string surface = family.Frames.Find(building)?.Surface ?? "mattress";
        var choices = FamilySettings.Current.Choices;
        bool wanted = !family.Animations.Fits(animation, building, surface);
        var changed = choices.WithFurniture(id, building, wanted == AnimationBook.MadeFor(animation, surface) ? null : wanted);
        if (FamilySettings.SaveChoices is { } save) save(changed.Format());
        else FamilySettings.Current.AnimationChoices = changed.Format();
    }

    /// <summary>
    /// Keeps the player's window size in the settings.
    /// </summary>
    static void SaveSize(int percent)
    {
        if (FamilySettings.SaveWindowSize is { } save) save(percent);
        else FamilySettings.Current.WindowSize = percent;
    }

    #endregion

    #region Family rows

    /// <summary>
    /// The pregnancies and the growing children, a child with a button to name it.
    /// </summary>
    public static List<Row> FamilyRows(FamilyView view)
    {
        var rows = new List<Row>();
        foreach (var (who, p) in view.People.OrderBy(p => p.Value.Name, StringComparer.Ordinal))
        {
            if (p.DaysLeft is { } days) rows.Add(new Row([new Cell(ModText.Format("{1}: pregnant, {2} ({3})", p.Name, Words.DaysLeft(days), Words.StageName(p.Stage)), 740)]));
            if (p.GrowingDaysLeft is not { } grow) continue;

            string parents = ModText.Format("{1} and {2}", p.BirthParent?.Name ?? ModText.Get("unknown"), p.OtherParent?.Name ?? ModText.Get("unknown"));
            rows.Add(new Row(
            [
                new Cell(ModText.Format("{1}: growing up, {2}. Parents: {3}", p.Name, Words.DaysLeft(grow), parents), 620),
                new Cell(ModText.Get("Name"), 120, $"name|{Arg(who)}", Tooltip: ModText.Get("Open the character editor on this child.")),
            ]));
        }

        return rows;
    }

    static string Role(bool? own, OffspringRole? race, OffspringRole flag) => own switch
    {
        true => ModText.Get("yes"),
        false => ModText.Get("no"),
        _ => race is { } r ? r.HasFlag(flag) ? ModText.Get("race (yes)") : ModText.Get("race (no)") : ModText.Get("race (none)"),
    };

    static string Source(BondSource source) => ModText.Get(source switch
    {
        BondSource.Fight => ModText.Mark("Last: fought side by side"),
        BondSource.FirstAid => ModText.Mark("Last: first aid"),
        BondSource.Training => ModText.Mark("Last: trained together"),
        BondSource.Bath => ModText.Mark("Last: bathed together"),
        BondSource.Rest => ModText.Mark("Last: rested side by side"),
        BondSource.Town => ModText.Mark("Last: came into town together"),
        BondSource.Meal => ModText.Mark("Last: shared a meal"),
        _ => "",
    });

    #endregion

    #region Actions

    /// <summary>
    /// A character's id as an action's argument.
    /// </summary>
    static string Arg(CharacterId id) => $"{id.Slot}.{id.Generation}";

    /// <summary>
    /// The couple's "In bed" choice, marked when it could not play the last time they lay together (the tooltip says why).
    /// </summary>
    static string InBed(AnimationBook animations, CoupleView couple) =>
        animations.Find(couple.Animation)?.Name is { } name
            ? couple.AnimationNote is null ? ModText.Format("In bed: {1}", name) : ModText.Format("In bed: {1} (unavailable)", name)
            : ModText.Get("Animations");

    /// <summary>
    /// The character an argument names.
    /// </summary>
    static CharacterId Character(string arg)
    {
        string[] parts = arg.Split('.');
        return new CharacterId(int.Parse(parts[0]), int.Parse(parts[1]));
    }

    /// <summary>
    /// Does what a button's argument says.
    /// </summary>
    void Dispatch(UiActionContext action)
    {
        string[] parts = action.Argument.Split('|');
        switch (parts[0])
        {
            case "close":
                Close();
                break;
            case "guide":
                OpenGuide?.Invoke(Guide.GuideText.IndexOf(GuidePage(_tab)));
                break;
            case "tab":
                (_tab, _page, _couple) = (Enum.Parse<Tab>(parts[1]), 0, NoCouple);
                break;
            case "couple" when parts.Length >= 3:
                (_couple, _page) = ((Character(parts[1]), Character(parts[2])), 0);
                break;
            case "back":
                (_couple, _page) = (NoCouple, 0);
                break;
            case "page":
                _page += int.Parse(parts[1]);
                break;
            case "search" when parts.Length >= 2:
                Search(parts[1], action.Text);
                break;
            case "open":
                _open = _open == int.Parse(parts[1]) ? -1 : int.Parse(parts[1]);
                break;
            case "squad":
                Choose(int.Parse(parts[1]), int.Parse(parts[2]));
                break;
            case "pick":
                _pick[int.Parse(parts[1])] = Character(parts[2]);
                break;
            case "aoff" or "aswap":
                Choose(parts[0], parts[1]);
                break;
            case "afor":
                _furnitureFor = parts[1];
                break;
            case "fpick" when parts.Length >= 3:
                PickFurniture(parts[1], parts[2]);
                break;
            case "race" when parts.Length >= 3:
                ChooseRace(parts[1], string.Join('|', parts[2..]));
                break;
            case "size" when int.TryParse(parts[1], out int step):
                SaveSize(WindowZoom.Stepped(_zoom.Percent, step));
                break;
            default:
                Act(parts);
                break;
        }
    }

    /// <summary>
    /// The English title of the guide's page for a tab: the page on the tab's subject, else the planning window's.
    /// </summary>
    public static string GuidePage(Tab tab) => tab switch
    {
        Tab.Bonds => "Bonds",
        Tab.Couples => "Couples and pregnancy",
        Tab.Family => "Babies",
        _ => "The planning window",
    };

    /// <summary>
    /// A button that changes the world.
    /// </summary>
    void Act(string[] parts)
    {
        var who = Character(parts[1]);
        var person = families()?.View.Of(who);
        switch (parts[0])
        {
            case "pair":
                Send(new PairCommand(who, Character(parts[2])) { Tick = context.Tick });
                break;
            case "encourage":
                Send(new EncourageCommand(who, Character(parts[2]), parts[3] == "1") { Tick = context.Tick });
                break;
            case "unpair" when parts.Length >= 3:
                Send(new UnpairCommand(who, Character(parts[2])) { Tick = context.Tick });
                break;
            case "try" when parts.Length >= 4:
                Send(new TryingCommand(who, Character(parts[2]), parts[3] == "1") { Tick = context.Tick });
                break;
            case "canim" when parts.Length >= 5:
                Send(new CoupleAnimationCommand(who, Character(parts[2]), parts[3], parts[4] == "1") { Tick = context.Tick });
                break;
            case "sire" when person is not null:
                Send(new RolesCommand(who, Next(person.Override.Sire), person.Override.Birth) { Tick = context.Tick });
                break;
            case "birth" when person is not null:
                Send(new RolesCommand(who, person.Override.Sire, Next(person.Override.Birth)) { Tick = context.Tick });
                break;
            case "name":
                context.Interface.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(who));
                break;
        }
    }

    /// <summary>
    /// The next of the race's default, yes and no.
    /// </summary>
    public static bool? Next(bool? value) => value switch { null => true, true => false, false => null };

    /// <summary>
    /// Queues a command at the tick now.
    /// </summary>
    void Send(SimCommand command) => context.Enqueue(command);

    #endregion

    #region Nodes

    void Styles(UiRegistration r)
    {
        _window = r.RegisterStyle("rtw-board-window", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.96f) });
        _title = Style(r, "rtw-board-title", Text(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f));
        _text = Style(r, "rtw-board-text", Text(new Vector4(0.92f, 0.92f, 0.88f, 1), 0.95f));
        _dim = Style(r, "rtw-board-dim", Text(new Vector4(0.68f, 0.68f, 0.64f, 1), 0.9f));
        _button = Style(r, "rtw-board-button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1)));
        _active = Style(r, "rtw-board-active", ButtonStyle(new Vector4(0.42f, 0.35f, 0.22f, 1)));
        _row = Style(r, "rtw-board-row", ButtonStyle(new Vector4(0.12f, 0.11f, 0.09f, 1)) with { TextAlign = "Left VCenter" });
        _rowOn = Style(r, "rtw-board-row-on", ButtonStyle(new Vector4(0.42f, 0.35f, 0.22f, 1)) with { TextAlign = "Left VCenter" });
        // A search box's fill: the buttons' brown a step brighter, so it reads as a place to type (the Storage mod's field).
        _field = Style(r, "rtw-board-field", new UiStyle
        {
            Background = new Vector4(0.3f, 0.27f, 0.2f, 1),
            Text = new Vector4(0.95f, 0.95f, 0.9f, 1),
            TextScale = 0.95f,
        });
        _action = r.RegisterAction("rtw-board-act", Dispatch);
    }

    /// <summary>
    /// Registers a style and keeps its text scale for the player's size (<see cref="TextScale"/>).
    /// </summary>
    string Style(UiRegistration r, string name, UiStyle style)
    {
        string key = r.RegisterStyle(name, style);
        _textScales[key] = style.TextScale;
        return key;
    }

    /// <summary>
    /// A node's text scale at the player's size: null at 100% (the style's own), else the style's times the size.
    /// </summary>
    float? TextScale(string style) => _zoom.Size == 1 ? null : _textScales.GetValueOrDefault(style, 1) * _zoom.Size;

    static UiStyle Text(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    static UiStyle ButtonStyle(Vector4 background) => new()
    {
        Background = background,
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Disabled = new Vector4(0.14f, 0.13f, 0.12f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
        TextScale = 0.9f,
    };

    UiNode Label(string text, float x, float y, float w, float h, string style, string tooltip = "") => new($"rtw-board-l{_made++}", UiNodeKind.Label)
    {
        Placement = _zoom.At(x, y, w, h),
        Text = text,
        Style = style,
        TextScale = TextScale(style),
        Tooltip = tooltip,
        Pickable = tooltip.Length > 0,
    };

    UiNode Button(string text, string argument, float x, float y, float w, bool enabled = true, string tooltip = "", string? style = null) =>
        new($"rtw-board-b{_made++}", UiNodeKind.Button)
        {
            Placement = _zoom.At(x, y, w, 28),
            Text = text,
            Style = style ?? _button,
            TextScale = TextScale(style ?? _button),
            Action = _action,
            Argument = argument,
            Enabled = enabled,
            Tooltip = tooltip,
        };

    #endregion
}
