using Meitou.Data;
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
        var playable = Playable(game)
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
    /// A change to each playable RACE any mod defines that no key has decided on (<see cref="OffspringKeys.Registered"/> unset), registering
    /// it with the default roles; robots (<see cref="OffspringKeys.Robot"/>), child races (<see cref="OffspringKeys.IsChildRace"/>) and animal
    /// races (<see cref="AnimalRaces"/>) are left out. Made in the late data pass, once every mod has added its races.
    /// </summary>
    public static IReadOnlyList<FcsRecord> RegisterDefaults(GameDatabase game)
    {
        var animals = AnimalRaces(game);
        return
        [
            .. Playable(game)
                .Where(r => !r.Bools.ContainsKey(OffspringKeys.Registered) && !r.GetBool(OffspringKeys.Robot))
                .Where(r => !OffspringKeys.IsChildRace(r) && !animals.Contains(r.StringId))
                .DistinctBy(r => r.StringId)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .Select(r => Registered(r, false)),
        ];
    }

    /// <summary>
    /// The races the character editor offers, as <see cref="PlayableRaces.Of(GameDatabase)"/> finds them, read afresh: the engine keeps its list
    /// per database for good, so asked during the data phases it would miss races mods add after this one, for itself and for the editor.
    /// </summary>
    static IEnumerable<GameRecord> Playable(GameDatabase game) =>
        game.OfType(FcsRecordType.RaceGroup)
            .SelectMany(g => g.GetReferences("races"))
            .Select(r => game.Find(r.TargetStringId))
            .OfType<GameRecord>()
            .Where(r => r.Type == FcsRecordType.Race && r.GetBool("playable", true) && r.GetPath("editor limits").Length > 0);

    /// <summary>
    /// The RACE string ids an ANIMAL_CHARACTER names: animals, never people, whatever else their records say.
    /// </summary>
    public static HashSet<string> AnimalRaces(GameDatabase game) =>
        [.. game.OfType(FcsRecordType.AnimalCharacter).SelectMany(a => a.GetReferences("race")).Select(r => r.TargetStringId)];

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
    /// The child CHARACTER of <paramref name="race"/>.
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
        record.References["race"] = [new FcsReference(race.StringId, 1, 0, 0)];
        record.Ints["female chance"] = 50;
        return record;
    }
}
