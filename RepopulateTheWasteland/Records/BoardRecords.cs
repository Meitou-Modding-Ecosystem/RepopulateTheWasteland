using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The Family Planning Board's texts (docs/repopulate-the-wasteland.md "Family Planning Board"): the boards are the imported buildings
/// (<c>Structures/*-board.json</c>: 2 building materials each, decided), taught by <see cref="FamilyResearch"/>.
/// </summary>
public static class BoardRecords
{
    /// <summary>
    /// The imported boards' build menu names and texts (<c>Structures/*-board.json</c>), for the catalogues.
    /// </summary>
    public static readonly string[] BoardTexts =
    [
        ModText.Mark("Family Planning Board (Wasteland)"), ModText.Mark("Family Planning Board (Independent)"),
        ModText.Mark("Family Planning Board (Spring)"),
        ModText.Mark("A board where the squad plans its days, training and travels. Open it to see who has grown close."),
    ];

    /// <summary>
    /// Each imported board renamed into the game's language, its build menu text too; none in English or without the boards.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Translated(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        foreach (string id in Ids.Boards)
        {
            if (game.Find(id) is not { Type: FcsRecordType.Building } board) continue;

            string name = ModText.Get(board.Name), text = ModText.Get(board.GetString("Description"));
            if (name == board.Name && text == board.GetString("Description")) continue;

            var record = new FcsRecord { StringId = id, Flags = Renamed, Name = name, RecordType = FcsRecordType.Building };
            if (text.Length > 0) record.Strings["Description"] = text;
            records.Add(record);
        }

        return records;
    }

    /// <summary>
    /// A record's flags that change a loaded record and give it a new name (MODIFIED, RENAMED; save counter 1).
    /// </summary>
    const uint Renamed = 0x13;
}
