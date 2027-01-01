using System.Collections.Frozen;
using System.Text;
using Meitou.Modding;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Folds or opens the branch under <paramref name="Person"/> (a lasting id) in <paramref name="Viewer"/>'s My Lineage screen.
/// </summary>
public sealed record LineageBranchCommand(CharacterId Viewer, ulong Person, bool Folded) : SimCommand;

/// <summary>
/// Shows the title keyed <paramref name="Title"/> first over <paramref name="Person"/>'s portrait (a lasting id; empty key: the mods' order).
/// </summary>
public sealed record LineageTitleCommand(ulong Person, string Title) : SimCommand;

/// <summary>
/// What the My Lineage screen reads: the family graph, each viewer's folded branches, each person's titles and the title they show first.
/// </summary>
public sealed record LineageView(
    LineageGraph Graph,
    FrozenDictionary<LastingId, FrozenSet<LastingId>> Folded,
    FrozenDictionary<LastingId, IReadOnlyList<LineageTitle>> Titles,
    FrozenDictionary<LastingId, string> FirstTitle,
    FrozenDictionary<CharacterId, LineagePerson> Players)
{
    /// <summary>
    /// Nothing yet.
    /// </summary>
    public static readonly LineageView Empty = new(LineageGraph.Empty, FrozenDictionary<LastingId, FrozenSet<LastingId>>.Empty,
        FrozenDictionary<LastingId, IReadOnlyList<LineageTitle>>.Empty, FrozenDictionary<LastingId, string>.Empty,
        FrozenDictionary<CharacterId, LineagePerson>.Empty);

    /// <summary>
    /// The person of the tree whose character is <paramref name="who"/>: from the family graph, else a living player character with no family yet;
    /// null for neither.
    /// </summary>
    public LineagePerson? Of(CharacterId who) =>
        Graph.People.Values.FirstOrDefault(p => p.Character == who) ?? Players.GetValueOrDefault(who);

    /// <summary>
    /// The person with lasting id <paramref name="id"/>, from the graph or the player characters; null for neither.
    /// </summary>
    public LineagePerson? Person(LastingId id) =>
        Graph.People.GetValueOrDefault(id) ?? Players.Values.FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// The branches <paramref name="viewer"/> folded.
    /// </summary>
    public IReadOnlySet<LastingId> FoldedBy(LastingId viewer) => Folded.GetValueOrDefault(viewer) ?? FrozenSet<LastingId>.Empty;

    /// <summary>
    /// <paramref name="person"/>'s titles, the chosen one first.
    /// </summary>
    public IReadOnlyList<LineageTitle> TitlesOf(LastingId person) =>
        LineageTitles.Ordered(Titles.GetValueOrDefault(person) ?? [], FirstTitle.GetValueOrDefault(person));
}

/// <summary>
/// The My Lineage screen's saved choices and its published view (docs/repopulate-the-wasteland.md "My Lineage"): which branches each character
/// folded in their own tree, and which title each person shows first. Kept apart from the family book so its save layout stays the book's; the
/// choices change nothing in the world and are not hashed. Publishes the family graph, the living player characters and the titles a few times a
/// minute.
/// </summary>
public sealed class LineageSystem(Func<FamilySystem?> families, Action<string>? log = null) : IWorldReady, IModSaveData
{
    #region State

    /// <summary>
    /// The save layout's version.
    /// </summary>
    public const int SaveVersion = 1;

    /// <summary>
    /// Ticks between two publishes of the view.
    /// </summary>
    public const int PublishTicks = 100;

    /// <summary>
    /// Each viewer's folded branches, by the viewer's lasting id.
    /// </summary>
    public Dictionary<LastingId, HashSet<LastingId>> Folded { get; } = [];

    /// <summary>
    /// The title each person shows first, by the person's lasting id.
    /// </summary>
    public Dictionary<LastingId, string> FirstTitle { get; } = [];

    /// <summary>
    /// The view the interface reads; replaced whole.
    /// </summary>
    public LineageView View { get; private set; } = LineageView.Empty;

    /// <summary>
    /// The titles of the last publish, kept for the publishes in between that only change choices.
    /// </summary>
    FrozenDictionary<LastingId, IReadOnlyList<LineageTitle>> _titles = FrozenDictionary<LastingId, IReadOnlyList<LineageTitle>>.Empty;

    #endregion

    #region Steps

    public void Ready(World world, bool fromSave) => Publish(world);

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        bool changed = false;
        foreach (var command in commands) changed |= Handle(world, command);

        if (changed) View = View with { Folded = FoldedView(), FirstTitle = FirstTitle.ToFrozenDictionary() };
    }

    public void SlowWorld(World world)
    {
        if (world.Tick % PublishTicks == 0) Publish(world);
    }

    /// <summary>
    /// Applies one command; returns whether it changed a choice.
    /// </summary>
    bool Handle(World world, SimCommand command)
    {
        switch (command)
        {
            case LineageBranchCommand branch when LastingOf(world, branch.Viewer) is { IsNone: false } viewer:
                return Fold(viewer, new LastingId(branch.Person), branch.Folded);
            case LineageTitleCommand title when title.Person != 0:
                return ChooseTitle(new LastingId(title.Person), title.Title);
            default:
                return false;
        }
    }

    /// <summary>
    /// The lasting id of the character <paramref name="who"/>; none for a character the world doesn't have.
    /// </summary>
    static LastingId LastingOf(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int s) && world.Characters.Cold(s) is { } cold ? cold.LastingId : LastingId.None;

    /// <summary>
    /// Folds or opens <paramref name="person"/>'s branch for <paramref name="viewer"/>.
    /// </summary>
    public bool Fold(LastingId viewer, LastingId person, bool folded)
    {
        if (person.IsNone) return false;

        if (!Folded.TryGetValue(viewer, out var set)) Folded[viewer] = set = [];
        bool changed = folded ? set.Add(person) : set.Remove(person);
        if (set.Count == 0) Folded.Remove(viewer);
        return changed;
    }

    /// <summary>
    /// Shows <paramref name="title"/> first for <paramref name="person"/> (empty: the mods' order).
    /// </summary>
    public bool ChooseTitle(LastingId person, string title)
    {
        if (string.IsNullOrEmpty(title)) return FirstTitle.Remove(person);
        if (FirstTitle.GetValueOrDefault(person) == title) return false;

        FirstTitle[person] = title;
        return true;
    }

    #endregion

    #region Publish

    /// <summary>
    /// Publishes the family graph, the titles and the choices.
    /// </summary>
    void Publish(World world)
    {
        if (families() is not { } family) return;

        var graph = LineageGraph.Of(family.Book, id => PersonOf(world, family.Book, id));
        var read = LineageTitles.Reader(log);
        _titles = graph.People.Keys
            .Select(id => (id, Titles: read(id.Value)))
            .Where(t => t.Titles.Count > 0)
            .ToFrozenDictionary(t => t.id, t => t.Titles);
        View = new LineageView(graph, FoldedView(), _titles, FirstTitle.ToFrozenDictionary(), Players(world));
    }

    /// <summary>
    /// Every living player character with a lasting id, by character: anyone the window may be opened on.
    /// </summary>
    static FrozenDictionary<CharacterId, LineagePerson> Players(World world)
    {
        var players = new Dictionary<CharacterId, LineagePerson>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Medical.Dead: false } cold || cold.LastingId.IsNone) continue;

            var who = table.IdOf(s);
            players[who] = new LineagePerson(cold.LastingId, who, cold.Name ?? "", true);
        }

        return players.ToFrozenDictionary();
    }

    /// <summary>
    /// A person of the tree as the world knows them now: their character, name and whether they are alive; an absent relative by the name the book
    /// keeps.
    /// </summary>
    static LineagePerson PersonOf(World world, FamilyBook book, LastingId id)
    {
        var who = world.LastingIds.Find(id);
        if (who.IsNone) return new LineagePerson(id, CharacterId.None, book.Names.GetValueOrDefault(id) ?? "", false);

        if (!world.Characters.TryResolveNext(who, out int s)) return new LineagePerson(id, who, book.Names.GetValueOrDefault(id) ?? "", false);

        var cold = world.Characters.Cold(s);
        string name = cold is { Name.Length: > 0 } ? cold.Name : book.Names.GetValueOrDefault(id) ?? "";
        return new LineagePerson(id, who, name, Living(world.Characters.Next[s].Alive, cold is not { Medical.Dead: false }));
    }

    /// <summary>
    /// Whether a person counts as alive: their body is in the world and the game has not marked them dead (a body lies in the world for a while
    /// after death).
    /// </summary>
    public static bool Living(bool bodyAlive, bool dead) => bodyAlive && !dead;

    /// <summary>
    /// The folded branches as the view holds them.
    /// </summary>
    FrozenDictionary<LastingId, FrozenSet<LastingId>> FoldedView() => Folded.ToFrozenDictionary(f => f.Key, f => f.Value.ToFrozenSet());

    #endregion

    #region Save

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(Folded.Count);
        foreach (var (viewer, set) in Folded.OrderBy(f => f.Key.Value))
        {
            w.Write(viewer.Value);
            w.Write(set.Count);
            foreach (var person in set.OrderBy(p => p.Value)) w.Write(person.Value);
        }

        w.Write(FirstTitle.Count);
        foreach (var (person, title) in FirstTitle.OrderBy(f => f.Key.Value))
        {
            w.Write(person.Value);
            w.Write(title);
        }
    }

    public void Read(Stream stream)
    {
        Folded.Clear();
        FirstTitle.Clear();
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (r.ReadInt32() is < 1 or > SaveVersion) return;

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var viewer = new LastingId(r.ReadUInt64());
            for (int m = r.ReadInt32(); m > 0; m--) Fold(viewer, new LastingId(r.ReadUInt64()), true);
        }

        for (int n = r.ReadInt32(); n > 0; n--) ChooseTitle(new LastingId(r.ReadUInt64()), r.ReadString());
    }

    #endregion
}
