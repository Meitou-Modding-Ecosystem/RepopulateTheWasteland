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
    public const string Category = "Families";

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
            Id = Ids.BoardResearchNumber, StringId = Ids.BoardResearch, Flags = 0x10, Name = "Family Planning Board", RecordType = FcsRecordType.Research,
        };
        record.Strings["category"] = Category;
        record.Strings["description"] = "A board where the squad plans its days, its training and its travels, and sees who has grown close.";
        record.Ints["level"] = Level;
        record.Ints["time"] = Hours;
        record.References["enable buildings"] = [.. boards.Select(b => new FcsReference(b, 0, 0, 0))];
        if (book is not null) record.References["cost"] = [new FcsReference(book, Books, 0, 0)];
        return record;
    }
}
