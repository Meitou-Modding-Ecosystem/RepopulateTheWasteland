using System.Collections.Frozen;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A relative as the family window shows them: lasting id, name (blank: unknown) and whether they are alive.
/// </summary>
public sealed record Relative(LastingId Id, CharacterId Character, string Name, bool Alive);

/// <summary>
/// One of a character's couples as the interface shows it: the partner, whether they are trying, the couple animation they lie together with
/// tonight or last did (null: none yet), why it could not play the last time (null: it did), and the animations turned off and swapped for them.
/// </summary>
public sealed record CoupleView(
    Relative Partner,
    bool Trying,
    string? Animation = null,
    string? AnimationNote = null,
    IReadOnlySet<string>? AnimationsOff = null,
    IReadOnlySet<string>? AnimationsSwapped = null);

/// <summary>
/// One character's family as the interface shows it, made in the system's serial step (read on any thread). A character may be in several
/// couples (<see cref="Couples"/>, by partner id).
/// </summary>
public sealed record PersonView(
    IReadOnlyList<CoupleView> Couples,
    int? DaysLeft,
    Stage? Stage,
    int? GrowingDaysLeft,
    Relative? BirthParent,
    Relative? OtherParent,
    IReadOnlyList<Relative> Children,
    IReadOnlyList<Relative> Siblings,
    RoleOverride Override,
    OffspringRole? Role,
    string Name = "",
    string Race = "")
{
    /// <summary>
    /// The couple with <paramref name="partner"/>, null when they are not one.
    /// </summary>
    public CoupleView? With(CharacterId partner) => Couples.FirstOrDefault(c => c.Partner.Character == partner && !partner.IsNone);

    /// <summary>
    /// The partners' names joined for one line ("Bo, Cy"); empty for none.
    /// </summary>
    public string PartnerNames => string.Join(", ", Couples.Select(c => c.Partner.Name).Where(n => n.Length > 0));
}

/// <summary>
/// Every character with family in this world, by character id; replaced whole at each check.
/// </summary>
public sealed record FamilyView(FrozenDictionary<CharacterId, PersonView> People)
{
    /// <summary>
    /// No families yet.
    /// </summary>
    public static readonly FamilyView Empty = new(FrozenDictionary<CharacterId, PersonView>.Empty);

    /// <summary>
    /// The family of <paramref name="who"/>, null for none.
    /// </summary>
    public PersonView? Of(CharacterId who) => People.GetValueOrDefault(who);
}
