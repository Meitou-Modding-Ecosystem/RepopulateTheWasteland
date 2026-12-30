using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// What a character can do toward a child (docs/repopulate-the-wasteland.md "Races"): sire one, birth one, both or neither.
/// </summary>
[Flags]
public enum OffspringRole
{
    /// <summary>
    /// Neither.
    /// </summary>
    None = 0,

    /// <summary>
    /// Can sire offspring.
    /// </summary>
    Sire = 1,

    /// <summary>
    /// Can birth offspring.
    /// </summary>
    Birth = 2,
}

/// <summary>
/// A race registered for children: what its men and its women can do, and the CHARACTER record its children are made from (null: the one the
/// mod makes for the race, <see cref="RaceBook.ChildRecordOf"/>).
/// </summary>
public sealed record RaceOffspring(string Race, OffspringRole Male, OffspringRole Female, string? ChildRecord = null)
{
    /// <summary>
    /// The role of a character of this race of the given sex.
    /// </summary>
    public OffspringRole RoleOf(bool female) => female ? Female : Male;
}

/// <summary>
/// The BUILDING record field a data or code mod sets so a bed counts as a double bed (docs/depending-on-repopulate-the-wasteland.md "Beds"):
/// a couple lying in it together tries for a child and plays its couple animation.
/// </summary>
public static class BedKeys
{
    /// <summary>
    /// Bool: the bed counts as a double bed.
    /// </summary>
    public const string DoubleBed = "rtw double bed";
}

/// <summary>
/// The RACE record fields a data or code mod sets to register a race with the mod (docs/depending-on-repopulate-the-wasteland.md), so no mod needs
/// this mod's code to take part.
/// </summary>
public static class OffspringKeys
{
    /// <summary>
    /// Bool: the race can have children. The other keys only count with it set.
    /// </summary>
    public const string Registered = "rtw offspring";

    /// <summary>
    /// Bools: whether its men sire (default true) and birth (default false), and its women sire (default false) and birth (default true).
    /// </summary>
    public const string MaleSires = "rtw male sires", MaleBirths = "rtw male births", FemaleSires = "rtw female sires",
        FemaleBirths = "rtw female births";

    /// <summary>
    /// String: the CHARACTER record its children are made from (default: the one the mod makes for the race).
    /// </summary>
    public const string ChildRecord = "rtw child";

    /// <summary>
    /// Bool: the race has children only while the setting "Skeletons and Hive can have children" is on (default off). The mod sets it on the
    /// game's Hive races; a robot race (<see cref="Robot"/>) counts as set.
    /// </summary>
    public const string Restricted = "rtw restricted";

    /// <summary>
    /// The game's RACE bool marking a robot (the Skeleton and every race copied from it).
    /// </summary>
    public const string Robot = "is robot";

    /// <summary>
    /// Whether <paramref name="race"/> has children only with the setting on: a robot, or marked <see cref="Restricted"/>.
    /// </summary>
    public static bool IsRestricted(GameRecord race) => race.GetBool(Robot) || race.GetBool(Restricted);

    /// <summary>
    /// Whether <paramref name="race"/> is a child race (its name or id names a child, <see cref="OutsideChildren.NamesAChild"/>), which never has
    /// children, whatever its keys or a code mod say.
    /// </summary>
    public static bool IsChildRace(GameRecord race) => OutsideChildren.NamesAChild(race.Name) || OutsideChildren.NamesAChild(race.StringId);

    /// <summary>
    /// The race's registration from its record, null when it is not registered.
    /// </summary>
    public static RaceOffspring? Read(GameRecord race)
    {
        if (!race.GetBool(Registered)) return null;

        var male = Role(race.GetBool(MaleSires, true), race.GetBool(MaleBirths));
        var female = Role(race.GetBool(FemaleSires), race.GetBool(FemaleBirths, true));
        return new RaceOffspring(race.StringId, male, female, race.GetString(ChildRecord) is { Length: > 0 } child ? child : null);
    }

    /// <summary>
    /// The role from the two flags.
    /// </summary>
    public static OffspringRole Role(bool sires, bool births) =>
        (sires ? OffspringRole.Sire : OffspringRole.None) | (births ? OffspringRole.Birth : OffspringRole.None);
}

/// <summary>
/// Every race registered for children: from the RACE records' <see cref="OffspringKeys"/>, then code mods' registrations
/// (<see cref="IRepopulateApi.RegisterRace"/>), a later one replacing an earlier one for the same race.
/// </summary>
public sealed class RaceBook
{
    /// <summary>
    /// The prefix of the CHARACTER records the mod makes, one per registered race: <c>rtw.child.&lt;race string id&gt;</c>.
    /// </summary>
    public const string ChildPrefix = "rtw.child.";

    /// <summary>
    /// The registered races by RACE string id.
    /// </summary>
    readonly Dictionary<string, RaceOffspring> _races = new(StringComparer.Ordinal);

    /// <summary>
    /// The Skeleton and Hive races in the data (<see cref="OffspringKeys.IsRestricted"/>), which <see cref="Find"/> answers only while
    /// <see cref="FamilySettings.SkeletonsAndHive"/> is on.
    /// </summary>
    readonly HashSet<string> _restricted = new(StringComparer.Ordinal);

    /// <summary>
    /// The child races in the data (<see cref="OffspringKeys.IsChildRace"/>), which are never registered.
    /// </summary>
    readonly HashSet<string> _childRaces = new(StringComparer.Ordinal);

    /// <summary>
    /// The races registered in the data, with the Skeleton and Hive races marked.
    /// </summary>
    public static RaceBook FromData(GameDatabase db)
    {
        var book = new RaceBook();
        foreach (var race in db.OfType(FcsRecordType.Race))
        {
            if (OffspringKeys.IsRestricted(race)) book._restricted.Add(race.StringId);
            if (OffspringKeys.IsChildRace(race)) book._childRaces.Add(race.StringId);
            if (OffspringKeys.Read(race) is { } entry) book.Register(entry);
        }

        return book;
    }

    /// <summary>
    /// Registers or replaces a race (a Skeleton or Hive race stays behind the setting); a child race is refused, since only grown characters
    /// have children.
    /// </summary>
    public void Register(RaceOffspring race)
    {
        if (IsChildRace(race.Race)) return;

        _races[race.Race] = race;
    }

    /// <summary>
    /// Whether <paramref name="race"/> is a child race: one the data names a child, or whose id does.
    /// </summary>
    public bool IsChildRace(string race) => _childRaces.Contains(race) || OutsideChildren.NamesAChild(race);

    /// <summary>
    /// Whether <paramref name="race"/> is a Skeleton or Hive race, which has children only with the setting on.
    /// </summary>
    public bool IsRestricted(string race) => _restricted.Contains(race);

    /// <summary>
    /// The race's registration, null when it is not registered or is a Skeleton or Hive race while the setting is off.
    /// </summary>
    public RaceOffspring? Find(string race)
    {
        if (IsRestricted(race) && !FamilySettings.Current.SkeletonsAndHive) return null;

        return _races.GetValueOrDefault(race);
    }

    /// <summary>
    /// Every registered race, by string id.
    /// </summary>
    public IEnumerable<RaceOffspring> All => _races.Values.OrderBy(r => r.Race, StringComparer.Ordinal);

    /// <summary>
    /// The CHARACTER record a child of <paramref name="race"/> is made from: its own when registered with one, else the mod's.
    /// </summary>
    public string ChildRecordOf(string race) => _races.GetValueOrDefault(race)?.ChildRecord ?? ChildPrefix + race;
}
