using RepopulateTheWasteland.Families;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// One pair as the board shows it: both characters and names, level, bond days, Courting's days, what last raised it, and whether they are a
/// couple.
/// </summary>
public sealed record BondRow(CharacterId A, CharacterId B, string NameA, string NameB, BondLevel Level, int Days, int CourtingDays,
    BondSource Source, bool Couple)
{
    /// <summary>
    /// Whether the board can pair them now.
    /// </summary>
    public bool CanPair => !Couple && Level >= BondLevel.Courting;
}

/// <summary>
/// One character who can bond, as the board's squad lists show them.
/// </summary>
public sealed record BondPerson(CharacterId Id, string Name, Temper Temper, Kin Kin, string Race);

/// <summary>
/// One of the player's squads and its people who can bond, in the squad's order.
/// </summary>
public sealed record BondSquad(int Id, string Name, IReadOnlyList<BondPerson> People);

/// <summary>
/// The bonds of the people in the world, strongest first, and the player's squads, made in the bond system's serial step (read on any thread).
/// </summary>
public sealed record BondView(IReadOnlyList<BondRow> Rows)
{
    /// <summary>
    /// No bonds.
    /// </summary>
    public static readonly BondView Empty = new([]);

    /// <summary>
    /// The player's squads that hold someone who can bond, in the squads' order.
    /// </summary>
    public IReadOnlyList<BondSquad> Squads { get; init; } = [];

    /// <summary>
    /// Bond days needed to court.
    /// </summary>
    public int CourtingDays { get; init; } = 10;

    /// <summary>
    /// Whether the board pairs any two people whatever their bond (the setting).
    /// </summary>
    public bool PairAnyLevel { get; init; }

    /// <summary>
    /// Whether the board can pair <paramref name="a"/> and <paramref name="b"/> now: not a couple already, and Courting or the setting on.
    /// </summary>
    public bool CanPair(CharacterId a, CharacterId b)
    {
        var row = Find(a, b);
        if (row is { Couple: true }) return false;

        return PairAnyLevel || row?.CanPair == true;
    }

    /// <summary>
    /// Whom each encouraged character in the world is encouraged with (<see cref="Encouragement"/>).
    /// </summary>
    public IReadOnlyDictionary<CharacterId, CharacterId> Encouraged { get; init; } = new Dictionary<CharacterId, CharacterId>();

    /// <summary>
    /// Whom <paramref name="who"/> is encouraged with, none for no one.
    /// </summary>
    public CharacterId EncouragedWith(CharacterId who) => Encouraged.GetValueOrDefault(who, CharacterId.None);

    /// <summary>
    /// The encouraged pairs whose two are both in the world, both ways round.
    /// </summary>
    public static IReadOnlyDictionary<CharacterId, CharacterId> EncouragedOf(BondBook book, List<BondMember> members)
    {
        var byId = members.ToDictionary(m => m.Lasting, m => m.Id);
        var encouraged = new Dictionary<CharacterId, CharacterId>();
        foreach (var (a, b) in book.Encouraged)
        {
            if (!byId.TryGetValue(new(a), out var ca) || !byId.TryGetValue(new(b), out var cb)) continue;

            encouraged[ca] = cb;
            encouraged[cb] = ca;
        }

        return encouraged;
    }

    /// <summary>
    /// The row of the pair <paramref name="a"/> and <paramref name="b"/> either way round, null when they have no bond day and are not a couple.
    /// </summary>
    public BondRow? Find(CharacterId a, CharacterId b) => Rows.FirstOrDefault(r => (r.A == a && r.B == b) || (r.A == b && r.B == a));

    /// <summary>
    /// The squads from the player's squads (id, name, members in order), keeping only the members who can bond.
    /// </summary>
    public static IReadOnlyList<BondSquad> SquadsOf(IEnumerable<(int Id, string Name, IReadOnlyList<CharacterId> Members)> squads,
        List<BondMember> members)
    {
        var byId = members.ToDictionary(m => m.Id);
        var list = new List<BondSquad>();
        foreach (var (id, name, ids) in squads)
        {
            var people = ids.Where(byId.ContainsKey).Select(c => byId[c]).Select(m => new BondPerson(m.Id, m.Name, m.Temper, m.Kin, m.Race)).ToList();
            if (people.Count > 0) list.Add(new BondSquad(id, name.Length > 0 ? name : $"Squad {list.Count + 1}", people));
        }

        return list;
    }

    /// <summary>
    /// The rows naming <paramref name="who"/>.
    /// </summary>
    public IEnumerable<BondRow> Of(CharacterId who) => Rows.Where(r => r.A == who || r.B == who);

    /// <summary>
    /// The view of every bond with a bond day, and every couple, whose two are both in the world.
    /// </summary>
    public static BondView Of(BondBook book, FamilyBook families, List<BondMember> members, int courting)
    {
        var byId = members.ToDictionary(m => m.Lasting);
        var rows = new List<BondRow>();
        foreach (var bond in book.Bonds.Values)
        {
            bool couple = families.CoupleOf(bond.A)?.Has(bond.B) == true;
            if (bond.Days == 0 && !couple) continue;
            if (!byId.TryGetValue(bond.A, out var a) || !byId.TryGetValue(bond.B, out var b)) continue;

            var level = BondRules.LevelOf(bond.Days, courting, couple);
            rows.Add(new BondRow(a.Id, b.Id, a.Name, b.Name, level, bond.Days, courting, bond.Source, couple));
        }

        return new BondView([.. rows.OrderByDescending(r => r.Level).ThenByDescending(r => r.Days).ThenBy(r => r.NameA, StringComparer.Ordinal)]);
    }
}
