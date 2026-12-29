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
/// a child). It reads only the systems' published views and changes the world only through commands.
/// </summary>
public sealed class BoardWindow(Func<FamilySystem?> families, Func<BondSystem?> bonds, ModContext context)
{
    #region Layout

    /// <summary>
    /// The window's size, pixels.
    /// </summary>
    public const float Width = 900, Height = 600;

    /// <summary>
    /// The margin, the tabs' top, the list's top and a row's height.
    /// </summary>
    const float Margin = 16, TabsTop = 52, ListTop = 100, RowHeight = 32;

    /// <summary>
    /// The window's top edge, in pixels from the top of the screen: centred, its bottom row (Encourage them, Pair as a couple) lay under the
    /// game's message strip above the command bar on a 900 pixel screen.
    /// </summary>
    public const float WindowTop = 40;

    /// <summary>
    /// Rows a page holds.
    /// </summary>
    public const int PageRows = 13;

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
    string _window = "", _title = "", _text = "", _dim = "", _button = "", _active = "", _action = "";

    /// <summary>
    /// Nodes made this frame, for unique ids.
    /// </summary>
    int _made;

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
    public void Open(Tab tab) => (IsOpen, _tab, _page, _couple) = (true, tab, 0, CharacterId.None);

    /// <summary>
    /// The partner whose couple's animations the Couples tab shows (none: the list of couples).
    /// </summary>
    CharacterId _couple = CharacterId.None;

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
        var rows = Rows(family, bonds()?.View ?? BondView.Empty);
        int pages = Math.Max(1, (rows.Count + PageRows - 1) / PageRows);
        _page = Math.Clamp(_page, 0, pages - 1);

        var panel = new UiNode("rtw-board-window")
        {
            Placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(WindowTop, 0)),
            Style = _window,
        };
        panel.Children.Add(Label(ModText.Get("Family planning"), Margin, 12, 400, 30, _title));
        panel.Children.Add(Button("×", "close", Width - Margin - 32, 12, 32));
        Tabs(panel);
        if (_tab == Tab.Bonds) BondsTab(panel, bonds()?.View ?? BondView.Empty, family.View);
        else Page(panel, rows, pages);

        var root = new UiNode("rtw-board") { Pickable = false };
        root.Children.Add(panel);
        return root;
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
        if (rows.Count == 0) panel.Children.Add(Label(Empty(_tab), Margin, ListTop, Width - Margin * 2, RowHeight, _dim));

        var shown = rows.Skip(_page * PageRows).Take(PageRows).ToList();
        for (int i = 0; i < shown.Count; i++) AddRow(panel, shown[i], ListTop + i * RowHeight);
        if (pages <= 1) return;

        float y = Height - Margin - 30;
        panel.Children.Add(Button(ModText.Get("Previous"), "page|-1", Margin, y, 110, _page > 0));
        panel.Children.Add(Label(ModText.Format("Page {1} of {2}", _page + 1, pages), Margin + 124, y, 140, 30, _dim));
        panel.Children.Add(Button(ModText.Get("Next"), "page|1", Margin + 270, y, 110, _page < pages - 1));
    }

    /// <summary>
    /// One row's cells.
    /// </summary>
    void AddRow(UiNode panel, Row row, float y)
    {
        float x = Margin;
        foreach (var cell in row.Cells)
        {
            var (text, tooltip) = Fitted(cell);
            panel.Children.Add(cell.Argument is { } argument
                ? Button(text, argument, x, y + 2, cell.Width - 8, cell.Enabled, tooltip)
                : Label(text, x, y, cell.Width - 8, RowHeight, _text, tooltip));
            x += cell.Width;
        }
    }

    /// <summary>
    /// A text's width estimate per character, pixels (the HUD font at the board's size, measured on its rows), and the room a cell keeps.
    /// </summary>
    const float CharWidth = 8, CellRoom = 16;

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
        _ => ModText.Mark("Animations"),
    });

    #endregion

    #region Bonds tab

    /// <summary>
    /// The width of a side's squad list and of the pair panel between them, pixels.
    /// </summary>
    const float SideWidth = 270, CentreLeft = Margin + SideWidth + 16, CentreWidth = Width - 2 * (Margin + SideWidth + 16);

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

        var list = new UiNode($"rtw-board-side{side}", UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(SideWidth, Height - ListTop - 40 - Margin, Left: x, Top: ListTop + 40),
            ScrollStep = RowHeight,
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
        for (int i = 0; i < view.Squads.Count; i++)
        {
            var squad = view.Squads[i];
            list.Children.Add(Button($"{squad.Name} ({squad.People.Count})", $"squad|{side}|{squad.Id}", 0, i * RowHeight, SideWidth - 18));
        }
    }

    /// <summary>
    /// The squad's people, the picked one highlighted.
    /// </summary>
    void PeopleButtons(UiNode list, BondView view, BondSquad squad, int side)
    {
        var other = _pick[1 - side];
        for (int i = 0; i < squad.People.Count; i++)
        {
            var person = squad.People[i];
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
            : [.. PairLines(a, b, view.Find(a.Id, b.Id), view.CourtingDays, families.Of(a.Id)?.Partner?.Name, families.Of(b.Id)?.Partner?.Name,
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
    /// Shows squad <paramref name="id"/> on <paramref name="side"/>, closing its list and clearing that side's pick.
    /// </summary>
    void Choose(int side, int id)
    {
        _squad[side] = id;
        _pick[side] = CharacterId.None;
        _open = -1;
    }

    #endregion

    #region Rows

    /// <summary>
    /// A cell: its text and width, and for a button its action's argument, whether it is enabled and its tooltip.
    /// </summary>
    public sealed record Cell(string Text, float Width, string? Argument = null, bool Enabled = true, string Tooltip = "");

    /// <summary>
    /// A row of cells.
    /// </summary>
    public sealed record Row(IReadOnlyList<Cell> Cells);

    /// <summary>
    /// The shown tab's rows.
    /// </summary>
    List<Row> Rows(FamilySystem family, BondView view) => _tab switch
    {
        Tab.People => People(family.View),
        Tab.Bonds => [],
        Tab.Couples when !_couple.IsNone && family.View.Of(_couple) is { Partner: { } partner } person =>
            CoupleAnimationRows(family.Animations, family.Animations.Choices(), family.ClipExists, SourceOf, _couple, person, partner.Name),
        Tab.Couples => Couples(family),
        Tab.Animations => AnimationRows(family.Animations, family.Animations.Choices(), family.ClipExists, SourceOf),
        _ => FamilyRows(family.View),
    };

    /// <summary>
    /// Every living player character with their race, roles and partner, by name.
    /// </summary>
    public static List<Row> People(FamilyView view) =>
    [
        .. view.People
            .Where(p => p.Value.Name.Length > 0 && p.Value.GrowingDaysLeft is null)
            .OrderBy(p => p.Value.Name, StringComparer.Ordinal)
            .Select(p => new Row(
            [
                new Cell(p.Value.Name, 220),
                new Cell(p.Value.Race, 170),
                new Cell(ModText.Format("Sire: {1}", Role(p.Value.Override.Sire, p.Value.Role, OffspringRole.Sire)), 150, $"sire|{Arg(p.Key)}",
                    Tooltip: ModText.Get("Click to cycle the race's default, yes and no.")),
                new Cell(ModText.Format("Birth: {1}", Role(p.Value.Override.Birth, p.Value.Role, OffspringRole.Birth)), 150, $"birth|{Arg(p.Key)}",
                    Tooltip: ModText.Get("Click to cycle the race's default, yes and no.")),
                new Cell(p.Value.Partner is { } partner ? ModText.Format("Partner: {1}", partner.Name) : "", 180),
            ])),
    ];

    /// <summary>
    /// The couples, each once: trying, bed animation and unpair.
    /// </summary>
    List<Row> Couples(FamilySystem family)
    {
        var rows = new List<Row>();
        foreach (var (who, person) in family.View.People.OrderBy(p => p.Value.Name, StringComparer.Ordinal))
        {
            if (person.Partner is not { } partner || partner.Character.IsNone || string.CompareOrdinal(person.Name, partner.Name) > 0) continue;

            var cells = new List<Cell>
            {
                new(ModText.Format("{1} and {2}", person.Name, partner.Name), 300),
                new(person.Trying ? ModText.Get("Trying for a child") : ModText.Get("Not trying"), 190, $"try|{Arg(who)}|{(person.Trying ? 0 : 1)}",
                    Tooltip: ModText.Get("Click to switch. A trying couple may conceive on a night in a Double Bed.")),
            };
            if (family.Animations is { All.Count: > 0 } animations)
                cells.Add(new Cell(InBed(animations, person), 200, $"couple|{Arg(who)}",
                    Tooltip: person.AnimationNote is { } why
                        ? ModText.Format("They sleep as usual: {1}. Click to choose their animations.", why)
                        : ModText.Get("Click to choose which animations this couple lies together with in a Double Bed.")));
            else cells.Add(new Cell("", 200));
            cells.Add(new Cell(ModText.Get("Unpair"), 120, $"unpair|{Arg(who)}"));
            rows.Add(new Row(cells));
        }

        return rows;
    }

    /// <summary>
    /// One row per couple animation: its name, the mod it comes from, its clips by part (as swapped), and buttons to turn it on or off and to swap.
    /// </summary>
    public static List<Row> AnimationRows(AnimationBook book, AnimationChoices choices, Func<string, bool> clipExists,
        Func<CoupleAnimation, string> source)
    {
        var rows = new List<Row>();
        foreach (var animation in book.All)
        {
            bool on = !choices.Off.Contains(animation.Id), swapped = animation.AllowSwap && choices.Swapped.Contains(animation.Id);
            string details = Details(animation, swapped, clipExists, source(animation));
            rows.Add(new Row(
            [
                .. AboutCells(animation, swapped, clipExists, source(animation), details),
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
    /// The widths of an animation row's cells: name, mod, on/off and swap (868 together, the list's width).
    /// </summary>
    const float NameWidth = 290, SourceWidth = 250, OnWidth = 150, SwapWidth = 178;

    /// <summary>
    /// What the swap button does, for everyone and for one couple.
    /// </summary>
    static readonly string SwapEveryone = ModText.Mark("Click to give the sire's clip to the partner who births and the birth clip to the one who sires, for everyone."),
        SwapCouple = ModText.Mark("Click to give the sire's clip to the partner who births and the birth clip to the one who sires, for this couple.");

    /// <summary>
    /// An animation's name (marked when a clip is missing) and mod, each with the details as its tooltip.
    /// </summary>
    static Cell[] AboutCells(CoupleAnimation animation, bool swapped, Func<string, bool> clipExists, string source, string details)
    {
        bool missing = !clipExists(animation.SireClip) || !clipExists(animation.BirthClip);
        string name = (missing ? ModText.Format("{1} (clip missing)", animation.Name) : animation.Name) + (swapped ? ModText.Get(", swapped") : "");
        return [new Cell(name, NameWidth, Tooltip: details), new Cell(ModText.Format("from {1}", source), SourceWidth, Tooltip: details)];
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
        Func<CoupleAnimation, string> source, CharacterId who, PersonView person, string partner)
    {
        var rows = new List<Row>
        {
            new([new Cell(ModText.Format("{1} and {2}: animations in a Double Bed, one picked each night", person.Name, partner), 728),
                new Cell(ModText.Get("Back"), 140, "back")]),
        };
        var off = person.AnimationsOff ?? new HashSet<string>();
        var swapped = person.AnimationsSwapped ?? new HashSet<string>();
        foreach (var animation in book.All)
        {
            bool settingsOff = choices.Off.Contains(animation.Id), on = !settingsOff && !off.Contains(animation.Id);
            bool swap = animation.AllowSwap && (choices.Swapped.Contains(animation.Id) ^ swapped.Contains(animation.Id));
            string details = Details(animation, swap, clipExists, source(animation));
            string arg = $"canim|{Arg(who)}|{animation.Id}";
            rows.Add(new Row(
            [
                .. AboutCells(animation, swap, clipExists, source(animation), details),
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
    static string InBed(AnimationBook animations, PersonView person) =>
        animations.Find(person.Animation)?.Name is { } name
            ? person.AnimationNote is null ? ModText.Format("In bed: {1}", name) : ModText.Format("In bed: {1} (unavailable)", name)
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
            case "tab":
                (_tab, _page, _couple) = (Enum.Parse<Tab>(parts[1]), 0, CharacterId.None);
                break;
            case "couple":
                (_couple, _page) = (Character(parts[1]), 0);
                break;
            case "back":
                (_couple, _page) = (CharacterId.None, 0);
                break;
            case "page":
                _page += int.Parse(parts[1]);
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
            default:
                Act(parts);
                break;
        }
    }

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
            case "unpair":
                Send(new UnpairCommand(who) { Tick = context.Tick });
                break;
            case "try":
                Send(new TryingCommand(who, parts[2] == "1") { Tick = context.Tick });
                break;
            case "canim":
                Send(new CoupleAnimationCommand(who, parts[2], parts[3] == "1") { Tick = context.Tick });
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
        _title = r.RegisterStyle("rtw-board-title", Text(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f));
        _text = r.RegisterStyle("rtw-board-text", Text(new Vector4(0.92f, 0.92f, 0.88f, 1), 0.95f));
        _dim = r.RegisterStyle("rtw-board-dim", Text(new Vector4(0.68f, 0.68f, 0.64f, 1), 0.9f));
        _button = r.RegisterStyle("rtw-board-button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1)));
        _active = r.RegisterStyle("rtw-board-active", ButtonStyle(new Vector4(0.42f, 0.35f, 0.22f, 1)));
        _action = r.RegisterAction("rtw-board-act", Dispatch);
    }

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
        Placement = new UiPlacement(w, h, Left: x, Top: y),
        Text = text,
        Style = style,
        Tooltip = tooltip,
        Pickable = tooltip.Length > 0,
    };

    UiNode Button(string text, string argument, float x, float y, float w, bool enabled = true, string tooltip = "", string? style = null) =>
        new($"rtw-board-b{_made++}", UiNodeKind.Button)
        {
            Placement = new UiPlacement(w, 28, Left: x, Top: y),
            Text = text,
            Style = style ?? _button,
            Action = _action,
            Argument = argument,
            Enabled = enabled,
            Tooltip = tooltip,
        };

    #endregion
}
