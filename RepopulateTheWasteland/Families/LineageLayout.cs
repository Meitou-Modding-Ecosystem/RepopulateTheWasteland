using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A portrait of the tree where the layout put it: its top left corner in design units (zoom 1), whether it stands beside a person as the
/// other parent of their children (a partner), whether a branch hangs under it (the +/- button) and whether that branch is folded away.
/// </summary>
public sealed record LineageCard(LastingId Person, float X, float Y, bool Partner, bool HasBranch, bool Collapsed);

/// <summary>
/// A straight line of the tree, design units.
/// </summary>
public readonly record struct LineageLine(float X1, float Y1, float X2, float Y2);

/// <summary>
/// A note on a branch whose other parent stands elsewhere in the tree ("with ..."): the other parent and the note's centre, design units.
/// </summary>
public readonly record struct LineageTag(LastingId Partner, float X, float Y);

/// <summary>
/// The family tree of one character laid out for the My Lineage screen (docs/repopulate-the-wasteland.md "My Lineage"): every relative once,
/// each generation a row, children under the parent whose line they continue and grouped by their other parent, who stands beside that parent
/// unless they belong to the tree elsewhere. A folded branch is left out with everything under it; nothing else moves between folds but the
/// spacing. Pure: design units at zoom 1, no interface types.
/// </summary>
public sealed class LineageLayout
{
    #region Sizes

    /// <summary>
    /// A card's width; the title line over the portrait, the portrait, the name line and the button row under it.
    /// </summary>
    public const float CardWidth = 120, TitleHeight = 20, PortraitSize = 96, NameHeight = 22, ButtonsHeight = 22;

    /// <summary>
    /// The portrait's top and the button row's top inside a card, and a card's height.
    /// </summary>
    public const float PortraitTop = TitleHeight, NameTop = PortraitTop + PortraitSize, ButtonsTop = NameTop + NameHeight,
        CardHeight = ButtonsTop + ButtonsHeight;

    /// <summary>
    /// The room between a person and a partner beside them (their couple line crosses it), between two branches, and under a generation for the lines to the next.
    /// </summary>
    public const float CoupleGap = 40, BranchGap = 28, LinesHeight = 64;

    /// <summary>
    /// How much higher each step out a partner's couple line runs over the cards, how far from the person's middle the first such line leaves
    /// their card and the least it may (the +/- button sits in the middle), and the room between the lowest couple line and the children's bars.
    /// </summary>
    const float CoupleStep = 7, CoupleOffset = 46, MinCoupleOffset = 18, BarGap = 12;

    /// <summary>
    /// The room over a row kept for its outer couple lines (three steps out; further ones share the highest).
    /// </summary>
    const float OverCards = CoupleStep * 3 + 4;

    /// <summary>
    /// How far apart two generations' rows are.
    /// </summary>
    public const float RowHeight = CardHeight + LinesHeight;

    /// <summary>
    /// The margin round the whole tree.
    /// </summary>
    public const float Margin = 24;

    /// <summary>
    /// How far a second and further group's line from the same person is lowered, so their lines don't run on top of each other.
    /// </summary>
    const float GroupStagger = 8;

    #endregion

    #region Result

    /// <summary>
    /// The portraits, in the order laid out.
    /// </summary>
    public List<LineageCard> Cards { get; } = [];

    /// <summary>
    /// The lines from parents to children.
    /// </summary>
    public List<LineageLine> Lines { get; } = [];

    /// <summary>
    /// The "with ..." notes.
    /// </summary>
    public List<LineageTag> Tags { get; } = [];

    /// <summary>
    /// The whole tree's width and height, design units, margins included.
    /// </summary>
    public float Width { get; private set; }

    /// <inheritdoc cref="Width"/>
    public float Height { get; private set; }

    /// <summary>
    /// The card of <paramref name="id"/>, null when not shown (folded away or not in the tree).
    /// </summary>
    public LineageCard? CardOf(LastingId id) => Cards.FirstOrDefault(c => c.Person == id);

    #endregion

    #region Tree

    /// <summary>
    /// A children's group: the other parent (none: unknown), whether that parent stands beside this one, and the children's branches.
    /// </summary>
    sealed record Group(LastingId Other, bool Beside, List<Branch> Children);

    /// <summary>
    /// A person with the partners who stand beside them and the groups of children under them; <see cref="Width"/> is worked out when laid out.
    /// </summary>
    sealed class Branch(LastingId person, bool folded)
    {
        public LastingId Person { get; } = person;

        public bool Folded { get; } = folded;

        public List<LastingId> Partners { get; } = [];

        public List<Group> Groups { get; } = [];

        public float Width { get; set; }

        public bool HasChildren => Groups.Any(g => g.Children.Count > 0);

        public IEnumerable<Group> Shown => Folded ? [] : Groups.Where(g => g.Children.Count > 0);

        /// <summary>
        /// Where the person's card, each partner's card and the children's row start, from the branch's left edge; set by <see cref="Measure"/>.
        /// </summary>
        public float PersonX { get; set; }

        /// <inheritdoc cref="PersonX"/>
        public List<float> PartnerX { get; } = [];

        /// <inheritdoc cref="PersonX"/>
        public float ChildrenX { get; set; }

        /// <summary>
        /// Which side partner <paramref name="index"/> stands on (-1 left, 1 right): one partner on the right, several alternating from the left.
        /// </summary>
        public int Side(int index) => Partners.Count == 1 || index % 2 == 1 ? 1 : -1;

        /// <summary>
        /// How many places out from the person partner <paramref name="index"/> stands, 0 next to them.
        /// </summary>
        public int Level(int index) => Partners.Count == 1 ? 0 : index / 2;

    }

    /// <summary>
    /// A group whose other parent stands elsewhere, joined up once every card stands: the person's card, and the children's lines when shown
    /// (null when folded away).
    /// </summary>
    sealed record Elsewhere(Group Group, LineageCard Person, (float Bar, float To, List<float> Centres)? Lines);

    #endregion

    #region Build

    /// <summary>
    /// The tree of <paramref name="focus"/> in <paramref name="graph"/>, with the branches under the people in <paramref name="folded"/> left out.
    /// A character with no family is a tree of one.
    /// </summary>
    public static LineageLayout Of(LineageGraph graph, LastingId focus, IReadOnlySet<LastingId> folded)
    {
        var family = graph.Family(focus);
        var placed = new HashSet<LastingId>();
        var roots = new List<Branch>();
        foreach (var root in Roots(graph, family, focus))
        {
            if (placed.Add(root)) roots.Add(Build(graph, family, folded, placed, root));
        }

        foreach (var left in family.Where(id => !placed.Contains(id)).OrderBy(id => id.Value).ToList())
        {
            if (placed.Add(left)) roots.Add(Build(graph, family, folded, placed, left));
        }

        var layout = new LineageLayout();
        layout.Place(roots);
        return layout;
    }

    /// <summary>
    /// The tree's founders (no parent in it): the focus's own ancestors first, then those with more descendants, then by id.
    /// </summary>
    static IEnumerable<LastingId> Roots(LineageGraph graph, HashSet<LastingId> family, LastingId focus) =>
        family.Where(id => !graph.ParentsOf(id).Any(family.Contains))
            .OrderByDescending(id => id == focus || graph.IsAncestor(id, focus))
            .ThenByDescending(id => Descendants(graph, id))
            .ThenBy(id => id.Value);

    /// <summary>
    /// How many descendants <paramref name="id"/> has.
    /// </summary>
    static int Descendants(LineageGraph graph, LastingId id)
    {
        var seen = new HashSet<LastingId>();
        var open = new Stack<LastingId>(graph.ChildrenOf(id));
        while (open.TryPop(out var next))
        {
            if (seen.Add(next)) foreach (var child in graph.ChildrenOf(next)) open.Push(child);
        }

        return seen.Count;
    }

    /// <summary>
    /// <paramref name="person"/>'s branch: their children not placed yet, grouped by the other parent, who stands beside them when they have no
    /// parent in the tree and stand nowhere else yet.
    /// </summary>
    static Branch Build(LineageGraph graph, HashSet<LastingId> family, IReadOnlySet<LastingId> folded, HashSet<LastingId> placed, LastingId person)
    {
        var branch = new Branch(person, folded.Contains(person));
        var children = graph.ChildrenOf(person).Where(c => family.Contains(c) && placed.Add(c)).ToList();
        foreach (var byOther in children.GroupBy(c => graph.OtherParentOf(c, person)))
        {
            bool beside = Beside(graph, family, placed, byOther.Key);
            if (beside) branch.Partners.Add(byOther.Key);
            branch.Groups.Add(new Group(byOther.Key, beside, []));
        }

        foreach (var group in branch.Groups)
        {
            foreach (var child in children.Where(c => graph.OtherParentOf(c, person) == group.Other))
                group.Children.Add(Build(graph, family, folded, placed, child));
        }

        branch.Groups.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        return branch;
    }

    /// <summary>
    /// Whether the other parent <paramref name="other"/> stands beside the person (and is placed there now): known, in the tree, not placed yet
    /// and with no parent in the tree (their own place would be under their parents).
    /// </summary>
    static bool Beside(LineageGraph graph, HashSet<LastingId> family, HashSet<LastingId> placed, LastingId other) =>
        !other.IsNone && family.Contains(other) && !graph.ParentsOf(other).Any(family.Contains) && placed.Add(other);

    /// <summary>
    /// A group's place among its person's: beside partners first, then those whose other parent stands elsewhere, then the unknown.
    /// </summary>
    static int Rank(Group group) => group.Beside ? 0 : group.Other.IsNone ? 2 : 1;

    #endregion

    #region Place

    /// <summary>
    /// Lays the founders' trees out side by side.
    /// </summary>
    void Place(List<Branch> roots)
    {
        int deepest = 0;
        float x = Margin;
        foreach (var root in roots)
        {
            Measure(root);
            deepest = Math.Max(deepest, Place(root, x, 0));
            x += root.Width + BranchGap;
        }

        Width = Math.Max(CardWidth, x - BranchGap) + Margin;
        Height = Margin * 2 + deepest * RowHeight + CardHeight;
        foreach (var elsewhere in _elsewhere) Join(elsewhere);
    }

    /// <summary>
    /// The groups whose other parent stands elsewhere, waiting for every card to stand.
    /// </summary>
    readonly List<Elsewhere> _elsewhere = [];

    /// <summary>
    /// Joins a group's parents when the other stands elsewhere: next to the person in the same row (no card between), by a couple line straight
    /// across, the children's line dropping from its middle, folded or not (unjoined, the two read as siblings); anywhere else, the children's
    /// line drops from under the person and its bar names the other parent.
    /// </summary>
    void Join(Elsewhere elsewhere)
    {
        var (group, person, lines) = elsewhere;
        var other = CardOf(group.Other);
        bool next = other is not null && other.Y == person.Y
            && !Cards.Any(c => c.Y == person.Y && c.X > Math.Min(person.X, other.X) && c.X < Math.Max(person.X, other.X));
        (float X, float Y) drop = (person.X + CardWidth / 2, person.Y + CardHeight);
        if (next)
        {
            float y = person.Y + PortraitTop + PortraitSize / 2;
            float from = Math.Min(person.X, other!.X) + CardWidth, to = Math.Max(person.X, other.X);
            Lines.Add(new LineageLine(from, y, to, y));
            drop = ((from + to) / 2, y);
        }

        if (lines is { } l) Connect(group, 1, drop, l.Bar, l.To, l.Centres, named: !next);
    }

    /// <summary>
    /// Works out the width of <paramref name="branch"/> and everything shown under it, and where its cards and children's row stand in it: each
    /// partner as near over their own children as the couple line lets, the person over the children they have with no partner beside them.
    /// </summary>
    static float Measure(Branch branch)
    {
        foreach (var child in branch.Shown.SelectMany(g => g.Children)) Measure(child);

        var targets = Targets(branch, out float row);
        var own = targets.GetValueOrDefault(LastingId.None, float.NaN);
        branch.PersonX = PersonTarget(branch, targets, own) - CardWidth / 2;
        branch.PartnerX.Clear();
        branch.PartnerX.AddRange(branch.Partners.Select(_ => 0f));
        foreach (int side in (int[])[-1, 1]) PlaceSide(branch, targets, side);

        float min = Math.Min(0, branch.PartnerX.Append(branch.PersonX).Min());
        float max = Math.Max(row, branch.PartnerX.Append(branch.PersonX).Max() + CardWidth);
        branch.PersonX -= min;
        for (int i = 0; i < branch.PartnerX.Count; i++) branch.PartnerX[i] -= min;
        branch.ChildrenX = -min;
        branch.Width = max - min;
        return branch.Width;
    }

    /// <summary>
    /// The middle of each group's children in the children's row (from its start), by partner (none: the person's own groups together), and
    /// the row's width.
    /// </summary>
    static Dictionary<LastingId, float> Targets(Branch branch, out float row)
    {
        var spans = new Dictionary<LastingId, (float Min, float Max)>();
        float x = 0;
        foreach (var group in Ordered(branch))
        {
            var key = group.Beside ? group.Other : LastingId.None;
            foreach (var child in group.Children)
            {
                float centre = x + child.PersonX + CardWidth / 2;
                spans[key] = spans.TryGetValue(key, out var s) ? (Math.Min(s.Min, centre), Math.Max(s.Max, centre)) : (centre, centre);
                x += child.Width + BranchGap;
            }
        }

        row = Math.Max(0, x - BranchGap);
        return spans.ToDictionary(s => s.Key, s => (s.Value.Min + s.Value.Max) / 2);
    }

    /// <summary>
    /// Where the person's card's middle goes: over their own children, else midway between the drops wanted by the partners next to them, else
    /// a couple's gap left of the one partner's, else at the row's start.
    /// </summary>
    static float PersonTarget(Branch branch, Dictionary<LastingId, float> targets, float own)
    {
        if (!float.IsNaN(own)) return own;

        float? left = Next(branch, targets, -1), right = Next(branch, targets, 1);
        if (left is { } l && right is { } r) return (l + r) / 2;
        if (right is { } only) return only - CoupleGap / 2 - CardWidth / 2;
        if (left is { } lone) return lone + CoupleGap / 2 + CardWidth / 2;
        return CardWidth / 2;
    }

    /// <summary>
    /// The drop wanted by the partner next to the person on <paramref name="side"/>, if they have children shown.
    /// </summary>
    static float? Next(Branch branch, Dictionary<LastingId, float> targets, int side)
    {
        for (int i = 0; i < branch.Partners.Count; i++)
        {
            if (branch.Side(i) == side && branch.Level(i) == 0 && targets.TryGetValue(branch.Partners[i], out float t)) return t;
        }

        return null;
    }

    /// <summary>
    /// Places the partners on one side, nearest first: each where their couple line's drop falls over their children, but never nearer the
    /// person or the partner before them than a couple's gap.
    /// </summary>
    static void PlaceSide(Branch branch, Dictionary<LastingId, float> targets, int side)
    {
        float edge = side > 0 ? branch.PersonX + CardWidth : branch.PersonX;
        foreach (int i in Enumerable.Range(0, branch.Partners.Count).Where(i => branch.Side(i) == side).OrderBy(branch.Level))
        {
            float least = side > 0 ? edge + CoupleGap : edge - CoupleGap - CardWidth;
            float x = targets.TryGetValue(branch.Partners[i], out float t) ? PartnerFor(branch, i, t) : least;
            x = side > 0 ? Math.Max(x, least) : Math.Min(x, least);
            branch.PartnerX[i] = x;
            edge = side > 0 ? x + CardWidth : x;
        }
    }

    /// <summary>
    /// Where partner <paramref name="index"/>'s card goes for their couple line to drop at <paramref name="drop"/>.
    /// </summary>
    static float PartnerFor(Branch branch, int index, float drop)
    {
        int side = branch.Side(index), level = branch.Level(index);
        if (level == 0) return side > 0 ? 2 * drop - (branch.PersonX + CardWidth) : 2 * drop - branch.PersonX - CardWidth;

        return side > 0 ? drop + CoupleGap / 2 : drop - CoupleGap / 2 - CardWidth;
    }

    /// <summary>
    /// Where an outer couple's children's line drops: from their couple line at the gap on the person's side of the partner, as a partner next to
    /// the person's does (from the middle of a long line, the partner stood far out).
    /// </summary>
    static float OuterDrop(float partnerX, int side) => side > 0 ? partnerX - CoupleGap / 2 : partnerX + CardWidth + CoupleGap / 2;

    /// <summary>
    /// Where an outer couple line leaves the person's card (<paramref name="personX"/>): off its middle on the partner's side, nearer it the
    /// further out the partner stands.
    /// </summary>
    static float OwnEnd(float personX, int side, int level) =>
        personX + CardWidth / 2 + side * Math.Max(MinCoupleOffset, CoupleOffset - CoupleStep * 1.5f * (level - 1));

    /// <summary>
    /// The groups of children shown, left to right: the outermost left partner's first, in to the person's own groups, then out to the right.
    /// </summary>
    static IEnumerable<Group> Ordered(Branch branch)
    {
        int Key(Group g)
        {
            int i = g.Beside ? branch.Partners.IndexOf(g.Other) : -1;
            return i < 0 ? 0 : branch.Side(i) * (branch.Level(i) + 1) * 10;
        }

        return branch.Shown.OrderBy(Key).ThenBy(Rank);
    }

    /// <summary>
    /// Places <paramref name="branch"/> with its left edge at <paramref name="left"/> in generation <paramref name="depth"/>; returns the deepest
    /// generation it reaches.
    /// </summary>
    int Place(Branch branch, float left, int depth)
    {
        float top = Margin + depth * RowHeight;
        float personX = left + branch.PersonX;
        Cards.Add(new LineageCard(branch.Person, personX, top, false, branch.HasChildren, branch.Folded));

        var drops = new Dictionary<LastingId, (float X, float Y)>();
        for (int i = 0; i < branch.Partners.Count; i++)
        {
            Cards.Add(new LineageCard(branch.Partners[i], left + branch.PartnerX[i], top, true, false, false));
            drops[branch.Partners[i]] = Couple(branch, i, personX, left + branch.PartnerX[i], top);
        }

        if (branch.Folded)
        {
            var card = Cards[Cards.Count - 1 - branch.Partners.Count];
            foreach (var group in branch.Groups.Where(g => !g.Beside && !g.Other.IsNone && g.Children.Count > 0)) _elsewhere.Add(new Elsewhere(group, card, null));
        }

        return PlaceChildren(branch, left, depth, personX, drops);
    }

    /// <summary>
    /// Draws the couple line joining <paramref name="branch"/>'s person to partner <paramref name="index"/> and returns the point on it their
    /// children's line drops from. A partner next to the person is joined straight across the gap at the portraits' middle, the line dropping
    /// from its middle; one further out by a line just over the cards, higher for each step out, which leaves the person's card nearer its middle
    /// the further out it goes (their parents' line comes down to the very middle), the children's line dropping from it through the gap beside
    /// the partner. Under the cards, those lines crossed the drops of the partners nearer in; over them, no two lines cross.
    /// </summary>
    (float X, float Y) Couple(Branch branch, int index, float personX, float partnerX, float top)
    {
        int side = branch.Side(index), level = branch.Level(index);
        if (level == 0)
        {
            float y0 = top + PortraitTop + PortraitSize / 2;
            float from = side > 0 ? personX + CardWidth : personX, to = side > 0 ? partnerX : partnerX + CardWidth;
            Lines.Add(new LineageLine(Math.Min(from, to), y0, Math.Max(from, to), y0));
            return ((from + to) / 2, y0);
        }

        float y = top - CoupleStep * Math.Min(level, 3);
        float own = OwnEnd(personX, side, level), theirs = partnerX + CardWidth / 2;
        Lines.Add(new LineageLine(own, y, own, top));
        Lines.Add(new LineageLine(Math.Min(own, theirs), y, Math.Max(own, theirs), y));
        Lines.Add(new LineageLine(theirs, y, theirs, top));
        return (OuterDrop(partnerX, side), y);
    }

    /// <summary>
    /// Places the children shown under <paramref name="branch"/> in the row below and draws the lines to them, each group under the couple line
    /// it drops from (<paramref name="drops"/>, by partner) or under the person; returns the deepest generation.
    /// </summary>
    int PlaceChildren(Branch branch, float left, int depth, float personX, Dictionary<LastingId, (float X, float Y)> drops)
    {
        float top = Margin + depth * RowHeight;
        var from = (X: personX + CardWidth / 2, Y: top + CardHeight);
        var groups = Ordered(branch).ToList();
        float x = left + branch.ChildrenX;
        float barTop = top + CardHeight + BarGap;
        float room = LinesHeight - BarGap - OverCards;
        float stagger = groups.Count > 1 ? Math.Min(GroupStagger, room / (groups.Count - 1)) : 0;
        int deepest = depth;
        for (int i = 0; i < groups.Count; i++)
        {
            var centres = new List<float>();
            foreach (var child in groups[i].Children)
            {
                centres.Add(x + child.PersonX + CardWidth / 2);
                deepest = Math.Max(deepest, Place(child, x, depth + 1));
                x += child.Width + BranchGap;
            }

            if (!groups[i].Beside && !groups[i].Other.IsNone)
            {
                _elsewhere.Add(new Elsewhere(groups[i], CardOf(branch.Person)!, (barTop + i * stagger, top + RowHeight, centres)));
                continue;
            }

            var drop = groups[i].Beside && drops.TryGetValue(groups[i].Other, out var d) ? d : from;
            Connect(groups[i], branch.Partners.Count, drop, barTop + i * stagger, top + RowHeight, centres);
        }

        return deepest;
    }

    /// <summary>
    /// The lines of one group: down from its couple line (or its person) to a bar over the children, along the bar, and down to each child; a note
    /// names the other parent when they stand elsewhere or are one of several partners.
    /// </summary>
    void Connect(Group group, int partners, (float X, float Y) drop, float bar, float to, List<float> centres, bool named = true)
    {
        Lines.Add(new LineageLine(drop.X, drop.Y, drop.X, bar));
        Lines.Add(new LineageLine(Math.Min(drop.X, centres.Min()), bar, Math.Max(drop.X, centres.Max()), bar));
        foreach (float centre in centres) Lines.Add(new LineageLine(centre, bar, centre, to));

        if (named && Named(group, partners)) Tags.Add(new LineageTag(group.Other, (centres.Min() + centres.Max()) / 2, bar));
    }

    /// <summary>
    /// Whether a group's bar names its other parent: one who stands elsewhere, or any of several partners beside the person.
    /// </summary>
    static bool Named(Group group, int partners) => !group.Other.IsNone && (!group.Beside || partners > 1);

    #endregion
}
