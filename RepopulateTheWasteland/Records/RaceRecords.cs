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
    /// A change to each playable RACE the base game files define, setting <see cref="OffspringKeys.Registered"/>, robots (the Skeleton) left
    /// out; a race some mod registered already keeps its own keys.
    /// </summary>
    public static IReadOnlyList<FcsRecord> RegisterVanilla(GameDatabase game) =>
    [
        .. PlayableRaces.Of(game)
            .SelectMany(g => g.Races)
            .Where(r => LoadOrder.BaseFiles.Contains(r.DefinedBy) && !r.Bools.ContainsKey(OffspringKeys.Registered)
                && !r.GetBool(OffspringKeys.Robot))
            .DistinctBy(r => r.StringId)
            .OrderBy(r => r.StringId, StringComparer.Ordinal)
            .Select(Registered),
    ];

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
    static FcsRecord Registered(GameRecord race)
    {
        var record = new FcsRecord { StringId = race.StringId, Flags = 0x11, Name = race.Name, RecordType = FcsRecordType.Race };
        record.Bools[OffspringKeys.Registered] = true;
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
