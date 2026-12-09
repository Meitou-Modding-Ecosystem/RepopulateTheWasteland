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
    /// The game's RACE bool marking a robot (the Skeleton and every race copied from it). Robots never have children (decided), whatever the
    /// keys above say.
    /// </summary>
    public const string Robot = "is robot";

    /// <summary>
    /// The race's registration from its record, null when it is not registered.
    /// </summary>
    public static RaceOffspring? Read(GameRecord race)
    {
        if (!race.GetBool(Registered) || race.GetBool(Robot)) return null;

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
    /// The robot races in the data (<see cref="OffspringKeys.Robot"/>), which <see cref="Register"/> refuses.
    /// </summary>
    readonly HashSet<string> _robots = new(StringComparer.Ordinal);

    /// <summary>
    /// The races registered in the data; robot races are never registered.
    /// </summary>
    public static RaceBook FromData(GameDatabase db)
    {
        var book = new RaceBook();
        foreach (var race in db.OfType(FcsRecordType.Race))
        {
            if (race.GetBool(OffspringKeys.Robot)) book._robots.Add(race.StringId);
            else if (OffspringKeys.Read(race) is { } entry) book.Register(entry);
        }

        return book;
    }

    /// <summary>
    /// Registers or replaces a race; a robot race is refused.
    /// </summary>
    public void Register(RaceOffspring race)
    {
        if (_robots.Contains(race.Race)) return;

        _races[race.Race] = race;
    }

    /// <summary>
    /// The race's registration, null when it is not registered.
    /// </summary>
    public RaceOffspring? Find(string race) => _races.GetValueOrDefault(race);

    /// <summary>
    /// Every registered race, by string id.
    /// </summary>
    public IEnumerable<RaceOffspring> All => _races.Values.OrderBy(r => r.Race, StringComparer.Ordinal);

    /// <summary>
    /// The CHARACTER record a child of <paramref name="race"/> is made from: its own when registered with one, else the mod's.
    /// </summary>
    public string ChildRecordOf(string race) => Find(race)?.ChildRecord ?? ChildPrefix + race;
}
