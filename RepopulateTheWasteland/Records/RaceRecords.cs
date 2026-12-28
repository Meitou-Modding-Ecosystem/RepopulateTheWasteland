using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The races' part in the data (docs/repopulate-the-wasteland.md "Races"): the base game's playable races registered for children, and one child
/// CHARACTER record per registered race.
/// </summary>
public static class RaceRecords
{
    /// <summary>
    /// The game's Hive RACE_GROUP (rebirth.mod): the playable Hive Prince, Soldier Drone and Worker Drone.
    /// </summary>
    public const string HiveGroup = "42901-rebirth.mod";

    /// <summary>
    /// The base game's Hive races outside the editor's group (the South Hive, the queen, the tall head and the deadhive), marked restricted too
    /// so a recruited one stays behind the setting.
    /// </summary>
    public static readonly IReadOnlyList<string> OtherHiveRaces =
    [
        "57335-Newwworld.mod", "57770-Newwworld.mod", "57771-Newwworld.mod", "57772-Newwworld.mod", "18917-small_changes_otto.mod",
        "18915-small_changes_otto.mod", "42027-rebirth.mod", "42031-rebirth.mod",
    ];

    /// <summary>
    /// A change to each playable RACE the base game files define, setting <see cref="OffspringKeys.Registered"/>, and to each base-game Hive
    /// race, setting <see cref="OffspringKeys.Restricted"/>; a race some mod registered already keeps its own keys.
    /// </summary>
    public static IReadOnlyList<FcsRecord> RegisterVanilla(GameDatabase game)
    {
        var hive = HiveRaces(game);
        var playable = PlayableRaces.Of(game)
            .SelectMany(g => g.Races)
            .Where(r => LoadOrder.BaseFiles.Contains(r.DefinedBy) && !r.Bools.ContainsKey(OffspringKeys.Registered));
        var restricted = hive.Where(r => !r.Bools.ContainsKey(OffspringKeys.Registered) || !r.Bools.ContainsKey(OffspringKeys.Restricted));
        return
        [
            .. playable.Concat(restricted)
                .DistinctBy(r => r.StringId)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .Select(r => Registered(r, hive.Contains(r))),
        ];
    }

    /// <summary>
    /// The base game's Hive races in the data: <see cref="HiveGroup"/>'s members and <see cref="OtherHiveRaces"/>.
    /// </summary>
    static HashSet<GameRecord> HiveRaces(GameDatabase game)
    {
        var ids = (game.Find(HiveGroup)?.GetReferences("races") ?? []).Select(r => r.TargetStringId).Concat(OtherHiveRaces);
        return [.. ids.Select(game.Find).OfType<GameRecord>().Where(r => r.Type == FcsRecordType.Race && LoadOrder.BaseFiles.Contains(r.DefinedBy))];
    }

    /// <summary>
    /// One child CHARACTER per registered race without one of its own (<see cref="RaceBook.ChildRecordOf"/>): that race only, half girls.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Children(GameDatabase game) =>
    [
        .. RaceBook.FromData(game).All
            .Where(r => r.ChildRecord is null && game.Find(r.Race) is { Type: FcsRecordType.Race })
            .Select(r => Child(game.Find(r.Race)!)),
    ];

    /// <summary>
    /// One child RACE per registered race (<see cref="ToddlerBody"/>): the race copied whole, under its own name, without editor limits (a
    /// growing child's body is the mod's to shape), without the mod's keys (a child can't have children), and naming the race it grows into.
    /// </summary>
    public static IReadOnlyList<FcsRecord> ChildRaces(GameDatabase game) =>
    [
        .. RaceBook.FromData(game).All
            .Select(r => game.Find(r.Race))
            .OfType<GameRecord>()
            .Where(r => r.Type == FcsRecordType.Race)
            .Select(ChildRace),
    ];

    /// <summary>
    /// The child copy of <paramref name="race"/>.
    /// </summary>
    static FcsRecord ChildRace(GameRecord race)
    {
        var record = BedRecords.Copy(race, ToddlerBody.ChildRacePrefix + race.StringId, race.Name);
        record.Strings.Remove(EditorLimits);
        record.Filenames.Remove(EditorLimits);
        foreach (string key in record.Bools.Keys.Where(k => k.StartsWith("rtw ", StringComparison.Ordinal)).ToArray()) record.Bools.Remove(key);
        foreach (string key in record.Strings.Keys.Where(k => k.StartsWith("rtw ", StringComparison.Ordinal)).ToArray()) record.Strings.Remove(key);
        record.Strings[ToddlerBody.GrowsInto] = race.StringId;
        return record;
    }

    /// <summary>
    /// The RACE field naming its character editor's slider limits.
    /// </summary>
    const string EditorLimits = "editor limits";

    /// <summary>
    /// The change that registers <paramref name="race"/>.
    /// </summary>
    static FcsRecord Registered(GameRecord race, bool hive)
    {
        var record = new FcsRecord { StringId = race.StringId, Flags = 0x11, Name = race.Name, RecordType = FcsRecordType.Race };
        if (!race.Bools.ContainsKey(OffspringKeys.Registered)) record.Bools[OffspringKeys.Registered] = true;
        if (hive) record.Bools[OffspringKeys.Restricted] = true;
        return record;
    }

    /// <summary>
    /// The child CHARACTER of <paramref name="race"/>: of its child race (<see cref="ChildRaces"/>, made in the same pass).
    /// </summary>
    static FcsRecord Child(GameRecord race)
    {
        var record = new FcsRecord
        {
            StringId = RaceBook.ChildPrefix + race.StringId,
            Flags = 0x10,
            Name = $"{race.Name} child",
            RecordType = FcsRecordType.Character,
        };
        record.References["race"] = [new FcsReference(ToddlerBody.ChildRacePrefix + race.StringId, 1, 0, 0)];
        record.Ints["female chance"] = 50;
        return record;
    }
}
