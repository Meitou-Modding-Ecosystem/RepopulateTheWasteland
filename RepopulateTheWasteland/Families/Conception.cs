using GutenStructure.Localisation;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// One partner as conception sees them: lasting id, race string id and sex.
/// </summary>
public readonly record struct Partner(LastingId Id, string Race, bool Female);

/// <summary>
/// Why a couple's night together could not lead to a child (logged; docs/repopulate-the-wasteland.md "Conception").
/// </summary>
public enum Refusal
{
    /// <summary>
    /// None: they may conceive.
    /// </summary>
    None,

    /// <summary>
    /// "Trying for a child" is off, or conception is off in the settings.
    /// </summary>
    NotTrying,

    /// <summary>
    /// A partner's race is not registered.
    /// </summary>
    Race,

    /// <summary>
    /// Neither can birth while the other sires.
    /// </summary>
    Roles,

    /// <summary>
    /// A partner is a child not yet grown.
    /// </summary>
    Child,

    /// <summary>
    /// They are siblings, or a parent and child.
    /// </summary>
    Kin,

    /// <summary>
    /// The one who would carry is pregnant already.
    /// </summary>
    Pregnant,

    /// <summary>
    /// A partner is in the wait after a birth.
    /// </summary>
    Resting,

    /// <summary>
    /// The squad or faction has no room for a child.
    /// </summary>
    Full,
}

/// <summary>
/// The conception rules (docs/repopulate-the-wasteland.md "Conception"): who may carry, and whether a night's roll may be made.
/// </summary>
public static class Conception
{
    /// <summary>
    /// The role of <paramref name="partner"/>: the race's for their sex with the editor's override on top; null when the race is not registered
    /// and no override names both roles.
    /// </summary>
    public static OffspringRole? RoleOf(FamilyBook book, RaceBook races, Partner partner)
    {
        var over = book.Overrides.GetValueOrDefault(partner.Id);
        var race = races.Find(partner.Race)?.RoleOf(partner.Female);
        if (race is null) return null;

        bool sire = over.Sire ?? race.Value.HasFlag(OffspringRole.Sire);
        bool birth = over.Birth ?? race.Value.HasFlag(OffspringRole.Birth);
        return OffspringKeys.Role(sire, birth);
    }

    /// <summary>
    /// Who would carry a child of <paramref name="a"/> and <paramref name="b"/>: the one who can birth while the other can sire; when either
    /// way works, <paramref name="a"/> when <paramref name="coin"/> is below 0.5 (decided: random). Refusal <see cref="Refusal.Race"/> or
    /// <see cref="Refusal.Roles"/> when none can.
    /// </summary>
    public static (Refusal Refusal, Partner Carrier, Partner Other) Carrier(FamilyBook book, RaceBook races, Partner a, Partner b, double coin)
    {
        if (RoleOf(book, races, a) is not { } ra || RoleOf(book, races, b) is not { } rb) return (Refusal.Race, default, default);

        bool aCarries = ra.HasFlag(OffspringRole.Birth) && rb.HasFlag(OffspringRole.Sire);
        bool bCarries = rb.HasFlag(OffspringRole.Birth) && ra.HasFlag(OffspringRole.Sire);
        if (aCarries && bCarries) return coin < 0.5 ? (Refusal.None, a, b) : (Refusal.None, b, a);
        if (aCarries) return (Refusal.None, a, b);
        if (bCarries) return (Refusal.None, b, a);

        return (Refusal.Roles, default, default);
    }

    /// <summary>
    /// Whether <paramref name="a"/> plays a couple animation's birth clip and <paramref name="b"/> its sire clip (false: the other way round): the
    /// pregnant one births; else the one who can birth while the other can sire; when roles allow both ways or neither, <paramref name="a"/>
    /// sires, so a couple keeps its places.
    /// </summary>
    public static bool BirthClipFirst(FamilyBook book, RaceBook races, Partner a, Partner b)
    {
        if (book.Pregnancies.ContainsKey(a.Id)) return true;
        if (book.Pregnancies.ContainsKey(b.Id)) return false;
        if (RoleOf(book, races, a) is not { } ra || RoleOf(book, races, b) is not { } rb) return false;

        bool aCarries = ra.HasFlag(OffspringRole.Birth) && rb.HasFlag(OffspringRole.Sire);
        bool bCarries = rb.HasFlag(OffspringRole.Birth) && ra.HasFlag(OffspringRole.Sire);
        return aCarries && !bCarries;
    }

    /// <summary>
    /// Whether a couple's night may be rolled, and who would carry: every rule but the room for the child (the caller's) and the chance.
    /// </summary>
    public static (Refusal Refusal, Partner Carrier, Partner Other) Check(
        FamilyBook book, RaceBook races, Couple couple, Partner a, Partner b, double now, double coin, bool conceptionOn)
    {
        if (!couple.Trying || !conceptionOn) return (Refusal.NotTrying, default, default);
        if (book.IsChild(a.Id) || book.IsChild(b.Id)) return (Refusal.Child, default, default);
        if (Kinship.Close(book, a.Id, b.Id)) return (Refusal.Kin, default, default);
        if (Resting(book, a.Id, now) || Resting(book, b.Id, now)) return (Refusal.Resting, default, default);

        var who = Carrier(book, races, a, b, coin);
        if (who.Refusal != Refusal.None) return who;
        if (book.Pregnancies.ContainsKey(who.Carrier.Id)) return (Refusal.Pregnant, default, default);

        return who;
    }

    /// <summary>
    /// The notice for a night that brought no child, with the partners' names as {1} and {2}: why, or for <see cref="Refusal.None"/> that the
    /// chance missed.
    /// </summary>
    public static string NoChild(Refusal refusal) => refusal switch
    {
        Refusal.NotTrying => ModText.Mark("No child tonight for {1} and {2}. They aren't trying, or conception is off in the settings."),
        Refusal.Race => ModText.Mark("No child tonight for {1} and {2}. One of their races can't have children."),
        Refusal.Roles => ModText.Mark("No child tonight for {1} and {2}. Neither of them can carry a child for the other."),
        Refusal.Child => ModText.Mark("No child tonight for {1} and {2}. One of them is still a child."),
        Refusal.Kin => ModText.Mark("No child tonight for {1} and {2}. They are close kin."),
        Refusal.Pregnant => ModText.Mark("No child tonight for {1} and {2}. One of them is already expecting."),
        Refusal.Resting => ModText.Mark("No child tonight for {1} and {2}. One of them is still recovering from a birth."),
        Refusal.Full => ModText.Mark("No child tonight for {1} and {2}. There is no room in the squad for a child."),
        _ => ModText.Mark("No child tonight for {1} and {2}. Maybe next time."),
    };

    /// <summary>
    /// Whether <paramref name="id"/> is in the wait after a birth at <paramref name="now"/> (game hours).
    /// </summary>
    public static bool Resting(FamilyBook book, LastingId id, double now) => book.RestUntil.TryGetValue(id, out double until) && now < until;

    /// <summary>
    /// The game day of <paramref name="hours"/>: one roll per couple per day.
    /// </summary>
    public static long Day(double hours) => (long)Math.Floor(hours / 24);

    /// <summary>
    /// Whether two beds stand in one building: the same bed, or two beds whose building (the house numbering their floors, null outside any)
    /// is the same.
    /// </summary>
    public static bool SameBuilding(string bedA, string? buildingA, string bedB, string? buildingB) =>
        bedA == bedB || buildingA is not null && buildingA == buildingB;
}
