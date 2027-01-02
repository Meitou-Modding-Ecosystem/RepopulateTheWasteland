using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// One person of the family book as the My Lineage screen shows them: lasting id (an absent relative's own, <see cref="FamilyBook.Absent"/>), the
/// character while the world has one, the name (blank: unknown) and whether they are alive in this world. A baby not yet aged up has no character and
/// an id of its own (<see cref="LineageGraph.BabyId"/>) and the Baby item it is (<paramref name="Look"/>, one of <see cref="Records.Ids.Newborns"/>).
/// </summary>
public sealed record LineagePerson(LastingId Id, CharacterId Character, string Name, bool Alive, bool Baby = false, string Look = "");

/// <summary>
/// A child's parents as the book has them (<see cref="Lineage"/>), and when the child was born (game hours) for the order of siblings.
/// </summary>
public readonly record struct LineageLink(LastingId Child, LastingId BirthParent, LastingId OtherParent, double Born);

/// <summary>
/// Everyone the family book links by birth, and who is whose child (docs/repopulate-the-wasteland.md "My Lineage"). Immutable once made; read on
/// any thread.
/// </summary>
public sealed class LineageGraph
{
    /// <summary>
    /// No families yet.
    /// </summary>
    public static readonly LineageGraph Empty = new([], []);

    /// <summary>
    /// Everyone the links name, by lasting id.
    /// </summary>
    public IReadOnlyDictionary<LastingId, LineagePerson> People { get; }

    /// <summary>
    /// Each child's parents, by the child's lasting id.
    /// </summary>
    public IReadOnlyDictionary<LastingId, LineageLink> Links { get; }

    /// <summary>
    /// Each parent's children, oldest first.
    /// </summary>
    readonly Dictionary<LastingId, List<LastingId>> _children = [];

    /// <summary>
    /// The graph of <paramref name="people"/> and <paramref name="links"/>; a person a link names who is not in <paramref name="people"/> is added
    /// with no name.
    /// </summary>
    public LineageGraph(IEnumerable<LineagePerson> people, IEnumerable<LineageLink> links)
    {
        var known = people.Where(p => !p.Id.IsNone).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var byChild = new Dictionary<LastingId, LineageLink>();
        foreach (var link in links.Where(l => !l.Child.IsNone)) byChild[link.Child] = link;

        foreach (var link in byChild.Values.OrderBy(l => l.Born).ThenBy(l => l.Child.Value))
        {
            foreach (var id in (LastingId[])[link.Child, link.BirthParent, link.OtherParent])
            {
                if (!id.IsNone) known.TryAdd(id, new LineagePerson(id, CharacterId.None, "", false));
            }

            AddChild(link.BirthParent, link.Child);
            if (link.OtherParent != link.BirthParent) AddChild(link.OtherParent, link.Child);
        }

        People = known;
        Links = byChild;
    }

    /// <summary>
    /// Records <paramref name="child"/> under <paramref name="parent"/> (none: nothing).
    /// </summary>
    void AddChild(LastingId parent, LastingId child)
    {
        if (parent.IsNone || parent == child) return;

        if (!_children.TryGetValue(parent, out var list)) _children[parent] = list = [];
        list.Add(child);
    }

    /// <summary>
    /// <paramref name="id"/>'s children, oldest first.
    /// </summary>
    public IReadOnlyList<LastingId> ChildrenOf(LastingId id) => _children.GetValueOrDefault(id) ?? (IReadOnlyList<LastingId>)[];

    /// <summary>
    /// <paramref name="id"/>'s known parents (none, one or two).
    /// </summary>
    public IEnumerable<LastingId> ParentsOf(LastingId id)
    {
        if (!Links.TryGetValue(id, out var link)) yield break;

        if (!link.BirthParent.IsNone && link.BirthParent != id) yield return link.BirthParent;
        if (!link.OtherParent.IsNone && link.OtherParent != id && link.OtherParent != link.BirthParent) yield return link.OtherParent;
    }

    /// <summary>
    /// The other parent of <paramref name="child"/> than <paramref name="parent"/>; none when unknown.
    /// </summary>
    public LastingId OtherParentOf(LastingId child, LastingId parent)
    {
        if (!Links.TryGetValue(child, out var link)) return LastingId.None;

        return link.BirthParent == parent ? link.OtherParent : link.BirthParent;
    }

    /// <summary>
    /// Everyone linked to <paramref name="id"/> by birth however far (parents, children, their parents and children...), <paramref name="id"/>
    /// included: the whole family tree.
    /// </summary>
    public HashSet<LastingId> Family(LastingId id)
    {
        var family = new HashSet<LastingId> { id };
        var open = new Stack<LastingId>([id]);
        while (open.TryPop(out var next))
        {
            foreach (var kin in ParentsOf(next).Concat(ChildrenOf(next)))
            {
                if (family.Add(kin)) open.Push(kin);
            }
        }

        return family;
    }

    /// <summary>
    /// Whether <paramref name="ancestor"/> is a parent, grandparent or further of <paramref name="id"/>.
    /// </summary>
    public bool IsAncestor(LastingId ancestor, LastingId id)
    {
        var seen = new HashSet<LastingId>();
        var open = new Stack<LastingId>(ParentsOf(id));
        while (open.TryPop(out var next))
        {
            if (next == ancestor) return true;
            if (!seen.Add(next)) continue;

            foreach (var parent in ParentsOf(next)) open.Push(parent);
        }

        return false;
    }

    /// <summary>
    /// The graph of <paramref name="book"/>: every line's child and parents, named by <paramref name="person"/> (the world's character, name and
    /// life for a lasting id).
    /// </summary>
    public static LineageGraph Of(FamilyBook book, Func<LastingId, LineagePerson> person)
    {
        var links = book.Lineages.Values.Select(l => new LineageLink(l.Child, l.BirthParent, l.OtherParent, l.Born)).ToList();
        var babies = book.Babies.Values.OrderBy(b => b.Key).ToList();
        links.AddRange(babies.Select(b => new LineageLink(BabyId(b.Key), b.BirthParent, b.OtherParent, b.Born)));

        var ids = links.SelectMany(l => (LastingId[])[l.BirthParent, l.OtherParent]).Concat(book.Lineages.Values.Select(l => l.Child))
            .Where(id => !id.IsNone)
            .Distinct();
        var people = ids.Select(person).Concat(babies.Select(b => new LineagePerson(BabyId(b.Key), CharacterId.None, "", true, Baby: true, Look: Babies.ItemOf(b.Key, b.BirthParent))));
        return new LineageGraph(people, links);
    }

    /// <summary>
    /// The high bits of a baby's id in the tree, apart from lasting ids and from absent relatives' (<see cref="ChildRegistry.AbsentHigh"/>).
    /// </summary>
    public const ulong BabyHigh = 0xFFFF_FFFD_0000_0000;

    /// <summary>
    /// The id a baby not yet aged up has in the tree, from its key in the book (<see cref="Baby.Key"/>).
    /// </summary>
    public static LastingId BabyId(ulong key) => new(BabyHigh | key);
}
