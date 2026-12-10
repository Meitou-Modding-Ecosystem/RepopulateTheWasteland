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
/// The bonds of the people in the world, strongest first, made in the bond system's serial step (read on any thread).
/// </summary>
public sealed record BondView(IReadOnlyList<BondRow> Rows)
{
    /// <summary>
    /// No bonds.
    /// </summary>
    public static readonly BondView Empty = new([]);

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
