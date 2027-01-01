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
    /// The room between a person and a partner beside them, between two branches, and under a generation for the lines to the next.
    /// </summary>
    public const float PartnerGap = 10, BranchGap = 28, LinesHeight = 52;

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
    const float GroupStagger = 10;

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

        public float UnitWidth => CardWidth * (1 + Partners.Count) + PartnerGap * Partners.Count;
    }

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
    }

    /// <summary>
    /// Works out the width of <paramref name="branch"/> and everything shown under it.
    /// </summary>
    static float Measure(Branch branch)
    {
        float children = 0;
        int count = 0;
        foreach (var child in branch.Shown.SelectMany(g => g.Children))
        {
            children += Measure(child);
            count++;
        }

        if (count > 1) children += BranchGap * (count - 1);
        branch.Width = Math.Max(branch.UnitWidth, children);
        return branch.Width;
    }

    /// <summary>
    /// Places <paramref name="branch"/> with its left edge at <paramref name="left"/> in generation <paramref name="depth"/>; returns the deepest
    /// generation it reaches.
    /// </summary>
    int Place(Branch branch, float left, int depth)
    {
        float top = Margin + depth * RowHeight;
        float unitLeft = left + (branch.Width - branch.UnitWidth) / 2;
        Cards.Add(new LineageCard(branch.Person, unitLeft, top, false, branch.HasChildren, branch.Folded));
        for (int i = 0; i < branch.Partners.Count; i++)
            Cards.Add(new LineageCard(branch.Partners[i], unitLeft + (i + 1) * (CardWidth + PartnerGap), top, true, false, false));

        return PlaceChildren(branch, left, depth, unitLeft);
    }

    /// <summary>
    /// Places the children shown under <paramref name="branch"/> in the row below and draws the lines to them; returns the deepest generation.
    /// </summary>
    int PlaceChildren(Branch branch, float left, int depth, float unitLeft)
    {
        var groups = branch.Shown.ToList();
        float width = groups.SelectMany(g => g.Children).Sum(c => c.Width) + BranchGap * Math.Max(0, groups.Sum(g => g.Children.Count) - 1);
        float x = left + (branch.Width - width) / 2;
        int deepest = depth;
        for (int i = 0; i < groups.Count; i++)
        {
            var centres = new List<float>();
            foreach (var child in groups[i].Children)
            {
                centres.Add(x + (child.Width - child.UnitWidth) / 2 + CardWidth / 2);
                deepest = Math.Max(deepest, Place(child, x, depth + 1));
                x += child.Width + BranchGap;
            }

            Connect(groups[i], branch.Partners.Count, DropX(branch, groups[i], unitLeft), Margin + depth * RowHeight, centres, i);
        }

        return deepest;
    }

    /// <summary>
    /// Where a group's line leaves its parents: between the person and the one partner beside them, under that partner when several stand beside
    /// (from between them, a farther partner's line started under a nearer one), else under the person.
    /// </summary>
    static float DropX(Branch branch, Group group, float unitLeft)
    {
        float person = unitLeft + CardWidth / 2;
        int beside = group.Beside ? branch.Partners.IndexOf(group.Other) : -1;
        if (beside < 0) return person;

        float partner = unitLeft + (beside + 1) * (CardWidth + PartnerGap) + CardWidth / 2;
        return branch.Partners.Count > 1 ? partner : (person + partner) / 2;
    }

    /// <summary>
    /// The lines of one group: down from its parents to a bar over the children, along the bar, and down to each child; a note names the other
    /// parent when they stand elsewhere.
    /// </summary>
    void Connect(Group group, int partners, float dropX, float top, List<float> centres, int index)
    {
        float from = top + CardHeight;
        float bar = from + LinesHeight / 2 + index * GroupStagger;
        float to = top + RowHeight;
        Lines.Add(new LineageLine(dropX, from, dropX, bar));
        Lines.Add(new LineageLine(Math.Min(dropX, centres.Min()), bar, Math.Max(dropX, centres.Max()), bar));
        foreach (float centre in centres) Lines.Add(new LineageLine(centre, bar, centre, to));

        if (Named(group, partners)) Tags.Add(new LineageTag(group.Other, (centres.Min() + centres.Max()) / 2, bar));
    }

    /// <summary>
    /// Whether a group's bar names its other parent: one who stands elsewhere, or any of several partners beside the person.
    /// </summary>
    static bool Named(Group group, int partners) => !group.Other.IsNone && (!group.Beside || partners > 1);

    #endregion
}
