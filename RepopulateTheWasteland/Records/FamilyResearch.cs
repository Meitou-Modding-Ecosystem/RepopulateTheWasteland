using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The Family Planning research (docs/repopulate-the-wasteland.md "Family Planning research"): one topic that teaches everything the mod lets
/// the player build or cook, at any research bench (level 1), in 2 hours, for no books (decided). Nothing of the mod is taught by the game's
/// start researches, so a game whose start was changed by another mod still learns it all.
/// </summary>
public static class FamilyResearch
{
    /// <summary>
    /// The research window's category.
    /// </summary>
    public static readonly string Category = ModText.Mark("Families");

    /// <summary>
    /// The topic's bench level and hours (decided: any bench, 2 hours, no books).
    /// </summary>
    public const int Level = 1, Hours = 2;

    /// <summary>
    /// The research topic, enabling whichever boards the structure import made and the buildings and baby food jars among
    /// <paramref name="added"/> (the mod's other data-phase records); none when there is nothing to teach.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game, IEnumerable<FcsRecord> added)
    {
        var made = added.ToList();
        var buildings = Ids.Boards
            .Where(b => game.Find(b) is { Type: FcsRecordType.Building })
            .Concat(made.Where(r => r.RecordType == FcsRecordType.Building).Select(r => r.StringId))
            .ToList();
        var items = made.Where(r => Ids.BabyFoods.Any(f => f.Jar == r.StringId)).Select(r => r.StringId).ToList();
        if (buildings.Count == 0 && items.Count == 0) return [];

        return [Research(buildings, items)];
    }

    /// <summary>
    /// The RESEARCH record enabling <paramref name="buildings"/> and <paramref name="items"/>, with no cost.
    /// </summary>
    static FcsRecord Research(IReadOnlyList<string> buildings, IReadOnlyList<string> items)
    {
        var record = new FcsRecord
        {
            Id = Ids.FamilyResearchNumber, StringId = Ids.FamilyResearch, Flags = 0x10, Name = ModText.Get("Family Planning"),
            RecordType = FcsRecordType.Research,
        };
        record.Strings["category"] = ModText.Get(Category);
        record.Strings["description"] = ModText.Get("Double beds, cribs, the Family Planning Board, and cooking baby food at a fire or a stove.");
        record.Ints["level"] = Level;
        record.Ints["time"] = Hours;
        if (buildings.Count > 0) record.References["enable buildings"] = [.. buildings.Select(b => new FcsReference(b, 0, 0, 0))];
        if (items.Count > 0) record.References["enable item"] = [.. items.Select(i => new FcsReference(i, 0, 0, 0))];
        return record;
    }
}
