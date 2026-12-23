using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The research that unlocks the Family Planning Board (docs/repopulate-the-wasteland.md "Family Planning Board"): one topic, level 1, 2 hours,
/// one science book (decided), enabling whichever board looks the structure import made. The boards themselves are the imported buildings
/// (<c>Structures/*-board.json</c>: 2 building materials each, decided).
/// </summary>
public static class BoardRecords
{
    /// <summary>
    /// The research window's category.
    /// </summary>
    public static readonly string Category = ModText.Mark("Families");

    /// <summary>
    /// The topic's bench level, hours and books (decided).
    /// </summary>
    public const int Level = 1, Hours = 2, Books = 1;

    /// <summary>
    /// The research topic; none when the data holds neither board (tests and tools without the deployed mod).
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var boards = Ids.Boards.Where(b => game.Find(b) is { Type: FcsRecordType.Building }).ToList();
        if (boards.Count == 0) return [];

        return [Research(boards, Book(game))];
    }

    /// <summary>
    /// The game's science book: its id when the game has it, else the first ITEM named "Book"; none in a game without books.
    /// </summary>
    static string? Book(GameDatabase game) =>
        game.Find(Ids.ScienceBook) is { } book ? book.StringId : game.OfType(FcsRecordType.Item).FirstOrDefault(i => i.Name == "Book")?.StringId;

    /// <summary>
    /// The RESEARCH record enabling <paramref name="boards"/>.
    /// </summary>
    static FcsRecord Research(IEnumerable<string> boards, string? book)
    {
        var record = new FcsRecord
        {
            Id = Ids.BoardResearchNumber, StringId = Ids.BoardResearch, Flags = 0x10, Name = ModText.Get("Family Planning Board"),
            RecordType = FcsRecordType.Research,
        };
        record.Strings["category"] = ModText.Get(Category);
        record.Strings["description"] = ModText.Get("A board where the squad plans its days, its training and its travels, and sees who has grown close.");
        record.Ints["level"] = Level;
        record.Ints["time"] = Hours;
        record.References["enable buildings"] = [.. boards.Select(b => new FcsReference(b, 0, 0, 0))];
        if (book is not null) record.References["cost"] = [new FcsReference(book, Books, 0, 0)];
        return record;
    }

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
