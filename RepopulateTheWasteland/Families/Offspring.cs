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
/// A race the Races tab lists (docs/repopulate-the-wasteland.md "Races"): its RACE string id, name and the file that defines it.
/// </summary>
public sealed record ListedRace(string Id, string Name, string DefinedBy);

/// <summary>
/// Which races are people: the ones the character editor offers, less any an animal is made of.
/// </summary>
public static class RaceLists
{
    /// <summary>
    /// The races the character editor offers, as the engine's <c>PlayableRaces.Of</c> finds them, read afresh: the engine keeps its list per
    /// database for good, so asked during the data phases it would miss races mods add after this one, for itself and for the editor.
    /// </summary>
    public static IEnumerable<GameRecord> Playable(GameDatabase game) =>
        game.OfType(FcsRecordType.RaceGroup)
            .SelectMany(g => g.GetReferences("races"))
            .Select(r => game.Find(r.TargetStringId))
            .OfType<GameRecord>()
            .Where(r => r.Type == FcsRecordType.Race && r.GetBool("playable", true) && r.GetPath("editor limits").Length > 0)
            .DistinctBy(r => r.StringId);

    /// <summary>
    /// The RACE string ids an ANIMAL_CHARACTER names: animals, never people, whatever else their records say.
    /// </summary>
    public static HashSet<string> AnimalRaces(GameDatabase game) =>
        [.. game.OfType(FcsRecordType.AnimalCharacter).SelectMany(a => a.GetReferences("race")).Select(r => r.TargetStringId)];

    /// <summary>
    /// The playable races that are people: <see cref="Playable"/> less <see cref="AnimalRaces"/>.
    /// </summary>
    public static IEnumerable<GameRecord> People(GameDatabase game)
    {
        var animals = AnimalRaces(game);
        return Playable(game).Where(r => !animals.Contains(r.StringId));
    }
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
    /// The races the Races tab lists: every playable race that is people and every race registered in the data, by name.
    /// </summary>
    readonly List<ListedRace> _listed = [];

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

        var animals = RaceLists.AnimalRaces(db);
        var listed = RaceLists.People(db)
            .Concat(db.OfType(FcsRecordType.Race).Where(r => book._races.ContainsKey(r.StringId) && !animals.Contains(r.StringId)))
            .DistinctBy(r => r.StringId)
            .Select(r => new ListedRace(r.StringId, r.Name.Length > 0 ? r.Name : r.StringId, r.DefinedBy))
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Id, StringComparer.Ordinal);
        book._listed.AddRange(listed);
        return book;
    }

    /// <summary>
    /// The races the Races tab lists, by name.
    /// </summary>
    public IReadOnlyList<ListedRace> Listed => _listed;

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
    /// What a race can do with the player's choices (<see cref="FamilySettings.Races"/>) on top: null when it has no children.
    /// </summary>
    public RaceOffspring? Find(string race) => Find(race, FamilySettings.Current.Races);

    /// <summary>
    /// What a race can do with <paramref name="choices"/> on top, null when it has no children: a child race never; a race the player turned
    /// on, with the default roles unless registered; a race the player turned off, never; else as <see cref="Default"/> says.
    /// </summary>
    public RaceOffspring? Find(string race, RaceChoices choices)
    {
        if (IsChildRace(race)) return null;

        var choice = choices.Of(race);
        var basis = choice.Children switch
        {
            true => _races.GetValueOrDefault(race) ?? new RaceOffspring(race, OffspringRole.Sire, OffspringRole.Birth),
            false => null,
            null => Default(race),
        };
        return basis is null ? null : choice.Apply(basis);
    }

    /// <summary>
    /// The race's registration without the player's choices, null when it is not registered or is a Skeleton or Hive race while the setting is
    /// off.
    /// </summary>
    public RaceOffspring? Default(string race)
    {
        if (IsChildRace(race)) return null;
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
