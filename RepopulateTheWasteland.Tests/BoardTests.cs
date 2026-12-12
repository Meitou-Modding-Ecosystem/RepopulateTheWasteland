using System.Collections.Frozen;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The Family Planning Board: its research and the rows its window shows.
/// </summary>
public sealed class BoardTests
{
    /// <summary>
    /// The research costs one science book and 2 hours at level 1, and unlocks whichever boards the import made; none without boards.
    /// </summary>
    [Fact]
    public void ResearchUnlocksTheBoards()
    {
        var db = new GameDatabase();
        Assert.Empty(BoardRecords.Build(db));

        var file = new FcsFile();
        file.Records.Add(new FcsRecord { StringId = Ids.WastelandBoard, Flags = 0x10, Name = "Board", RecordType = FcsRecordType.Building });
        file.Records.Add(new FcsRecord { StringId = Ids.ScienceBook, Flags = 0x10, Name = "Book", RecordType = FcsRecordType.Item });
        db.Apply(file, "test.mod");

        var research = Assert.Single(BoardRecords.Build(db));
        Assert.Equal(Ids.BoardResearch, research.StringId);
        Assert.Equal(FcsRecordType.Research, research.RecordType);
        Assert.Equal((1, 2), (research.Ints["level"], research.Ints["time"]));
        Assert.Equal(Ids.WastelandBoard, Assert.Single(research.References["enable buildings"]).TargetStringId);
        var cost = Assert.Single(research.References["cost"]);
        Assert.Equal((Ids.ScienceBook, 1), (cost.TargetStringId, cost.Value0));
    }

    /// <summary>
    /// The research enables every board the import made, the Spring one included.
    /// </summary>
    [Fact]
    public void ResearchEnablesEveryBoard()
    {
        var db = new GameDatabase();
        var file = new FcsFile();
        foreach (var board in Ids.Boards)
            file.Records.Add(new FcsRecord { StringId = board, Flags = 0x10, Name = "Board", RecordType = FcsRecordType.Building });
        file.Records.Add(new FcsRecord { StringId = Ids.ScienceBook, Flags = 0x10, Name = "Book", RecordType = FcsRecordType.Item });
        db.Apply(file, "test.mod");

        var research = Assert.Single(BoardRecords.Build(db));

        Assert.Contains(Ids.SpringBoard, Ids.Boards);
        Assert.Equal(Ids.Boards, research.References["enable buildings"].Select(r => r.TargetStringId));
    }

    /// <summary>
    /// Each board's id is the record the structure import makes from its block in <c>Structures/ids.json</c>, and its model ships, and its settings put it in the one build menu group.
    /// </summary>
    [Theory]
    [InlineData("wasteland-board", Ids.WastelandBoard)]
    [InlineData("independent-board", Ids.IndependentBoard)]
    [InlineData("spring-board", Ids.SpringBoard)]
    public void BoardIdsMatchTheirBlocks(string name, string id)
    {
        string dir = Path.Combine(Root(), "RepopulateTheWasteland", "Structures");
        using var ids = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "ids.json")));
        int block = ids.RootElement.GetProperty("blocks").GetProperty(name).GetInt32();

        Assert.Equal($"{900000 + 100 * block}-{Ids.FileName}", id);
        Assert.True(File.Exists(Path.Combine(dir, name + ".glb")));
        Assert.Contains("\"group\": \"Family Planning Board\"", File.ReadAllText(Path.Combine(dir, name + ".json")));
    }

    /// <summary>
    /// The repository root, found from the test's output folder.
    /// </summary>
    static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland", "meitou.json"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repository root");
    }

    /// <summary>
    /// The Bonds tab offers Pair only to a courting pair, and none to a couple.
    /// </summary>
    [Fact]
    public void PairOnlyWhenCourting()
    {
        var a = new CharacterId(1, 0);
        var b = new CharacterId(2, 0);
        var view = new BondView(
        [
            new BondRow(a, b, "Ana", "Bo", BondLevel.Courting, 10, 10, BondSource.Fight, false),
            new BondRow(a, b, "Ana", "Cy", BondLevel.Close, 7, 10, BondSource.Bath, false),
            new BondRow(a, b, "Ana", "Di", BondLevel.Partners, 3, 10, BondSource.None, true),
        ]);

        var rows = BoardWindow.BondRows(view);

        Assert.True(rows[0].Cells[^1] is { Argument: not null, Enabled: true });
        Assert.True(rows[1].Cells[^1] is { Argument: not null, Enabled: false });
        Assert.Null(rows[2].Cells[^1].Argument);
        Assert.Equal("7 of 10 days", rows[1].Cells[2].Text);
    }

    /// <summary>
    /// The role buttons cycle the race's default, yes and no.
    /// </summary>
    [Fact]
    public void RolesCycle()
    {
        Assert.True(BoardWindow.Next(null));
        Assert.False(BoardWindow.Next(true));
        Assert.Null(BoardWindow.Next(false));
    }

    /// <summary>
    /// People lists grown characters by name with their roles; Family lists pregnancies and growing children with a Name button.
    /// </summary>
    [Fact]
    public void PeopleAndFamilyRows()
    {
        var adult = Person("Zed", null, null) with { Race = "Shek", Override = new RoleOverride(true, null), Role = OffspringRole.Birth };
        var expecting = Person("Ana", 5, null);
        var child = Person("Kit", null, 12);
        var view = new FamilyView(new Dictionary<CharacterId, PersonView>
        {
            [new(1, 0)] = adult, [new(2, 0)] = expecting, [new(3, 0)] = child,
        }.ToFrozenDictionary());

        var people = BoardWindow.People(view);
        Assert.Equal(["Ana", "Zed"], people.Select(r => r.Cells[0].Text));
        Assert.Equal("Sire: yes", people[1].Cells[2].Text);
        Assert.Equal("Birth: race (yes)", people[1].Cells[3].Text);

        var family = BoardWindow.FamilyRows(view);
        Assert.Equal(2, family.Count);
        Assert.StartsWith("Ana: pregnant, 5 days left", family[0].Cells[0].Text);
        Assert.Equal("name|3.0", family[1].Cells[1].Argument);
    }

    static PersonView Person(string name, int? daysLeft, int? growing) =>
        new(null, false, daysLeft, daysLeft is null ? null : Stage.Early, growing, null, null, [], [], default, null, null, name, "Greenlander");
}
