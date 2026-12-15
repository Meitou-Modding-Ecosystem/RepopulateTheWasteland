using System.Collections.Frozen;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A relative as the family window shows them: lasting id, name (blank: unknown) and whether they are alive.
/// </summary>
public sealed record Relative(LastingId Id, CharacterId Character, string Name, bool Alive);

/// <summary>
/// One character's family as the interface shows it, made in the system's serial step (read on any thread).
/// </summary>
public sealed record PersonView(
    Relative? Partner,
    bool Trying,
    int? DaysLeft,
    Stage? Stage,
    int? GrowingDaysLeft,
    Relative? BirthParent,
    Relative? OtherParent,
    IReadOnlyList<Relative> Children,
    IReadOnlyList<Relative> Siblings,
    RoleOverride Override,
    OffspringRole? Role,
    string? Animation = null,
    string Name = "",
    string Race = "",
    string? AnimationNote = null,
    IReadOnlySet<string>? AnimationsOff = null,
    IReadOnlySet<string>? AnimationsSwapped = null);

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
