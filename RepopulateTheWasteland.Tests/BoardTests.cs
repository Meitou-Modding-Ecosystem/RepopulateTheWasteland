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
    /// The Family Planning research costs no books and 2 hours at level 1 (any bench), and teaches whichever boards the import made with the
    /// buildings and jars the mod made; none with nothing to teach.
    /// </summary>
    [Fact]
    public void TheFamilyPlanningResearchIsFreeAtAnyBenchAndTeachesEverything()
    {
        var db = new GameDatabase();
        Assert.Empty(FamilyResearch.Build(db, []));

        var file = new FcsFile();
        foreach (var board in Ids.Boards)
            file.Records.Add(new FcsRecord { StringId = board, Flags = 0x10, Name = "Board", RecordType = FcsRecordType.Building });
        db.Apply(file, "test.mod");
        FcsRecord[] made =
        [
            new() { StringId = Ids.DoubleBed, Flags = 0x10, Name = "Double Bed", RecordType = FcsRecordType.Building },
            new() { StringId = Ids.Crib, Flags = 0x10, Name = "Crib", RecordType = FcsRecordType.Building },
            new() { StringId = Ids.BabyFoodCactus, Flags = 0x10, Name = "Jar", RecordType = FcsRecordType.Item },
            new() { StringId = Ids.Newborn, Flags = 0x10, Name = "Baby", RecordType = FcsRecordType.Item },
            new() { StringId = Ids.CribFunction, Flags = 0x10, Name = "Crib", RecordType = FcsRecordType.BuildingFunctionality },
        ];

        var research = Assert.Single(FamilyResearch.Build(db, made));

        Assert.Equal((Ids.FamilyResearch, FcsRecordType.Research, "Family Planning"), (research.StringId, research.RecordType, research.Name));
        Assert.Equal((1, 2), (research.Ints["level"], research.Ints["time"]));
        Assert.False(research.References.ContainsKey("cost"));
        Assert.Equal([.. Ids.Boards, Ids.DoubleBed, Ids.Crib], research.References["enable buildings"].Select(r => r.TargetStringId));
        Assert.Equal([Ids.BabyFoodCactus], research.References["enable item"].Select(r => r.TargetStringId));
    }

    /// <summary>
    /// The research keeps the boards' research id, so a game that finished that knows everything at once.
    /// </summary>
    [Fact]
    public void TheFamilyPlanningResearchKeepsTheBoardsResearchId() => Assert.Equal("10-" + Ids.FileName, Ids.FamilyResearch);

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
    internal static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland", "meitou.json"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repository root");
    }

    /// <summary>
    /// The pair panel names both, their personalities and races and how they take to each other, the bond days and what courting needs.
    /// </summary>
    [Fact]
    public void PairPanelDescribesThePair()
    {
        var ana = new BondPerson(new CharacterId(1, 0), "Ana", Temper.Honorable, Kin.Greenlander, "Greenlander");
        var bo = new BondPerson(new CharacterId(2, 0), "Bo", Temper.Brave, Kin.Scorchlander, "Scorchlander");
        var row = new BondRow(ana.Id, bo.Id, "Ana", "Bo", BondLevel.Close, 7, 10, BondSource.Fight, false);

        var lines = BoardWindow.PairLines(ana, bo, row, 10, null, "Cy");

        Assert.Equal("Ana and Bo", lines[0]);
        Assert.Contains("Ana: Honorable, Greenlander", lines);
        Assert.Contains("Personalities: They get on well", lines);
        Assert.Contains("Ana likes Scorchlanders", lines);
        Assert.Contains("Bonding for 7 days", lines);
        Assert.Contains("Courting in 3 more bond days", lines);
        Assert.Contains("Bo is already with Cy", lines);
    }

    /// <summary>
    /// A pair with no bond yet reads as strangers; the same person on both sides asks for two people.
    /// </summary>
    [Fact]
    public void PairPanelWithoutABond()
    {
        var ana = new BondPerson(new CharacterId(1, 0), "Ana", Temper.Smart, Kin.Shek, "Shek");
        var bo = new BondPerson(new CharacterId(2, 0), "Bo", Temper.Dumb, Kin.Other, "Hound");

        var lines = BoardWindow.PairLines(ana, bo, null, 10, null, null);

        Assert.Contains("Personalities: They clash", lines);
        Assert.Contains("Races: nothing special either way", lines);
        Assert.Contains("Bond: Strangers", lines);
        Assert.Contains("Bonding for 0 days", lines);
        Assert.Equal("Pick two different people.", BoardWindow.PairLines(ana, ana, null, 10, null, null)[^1]);
    }

    /// <summary>
    /// A side's people show their level with the person picked across, and only their name with nobody picked.
    /// </summary>
    [Fact]
    public void PeopleShowTheirLevelWithThePickAcross()
    {
        var ana = new BondPerson(new CharacterId(1, 0), "Ana", Temper.Smart, Kin.Shek, "Shek");
        var bo = new CharacterId(2, 0);
        var view = new BondView([new BondRow(ana.Id, bo, "Ana", "Bo", BondLevel.Courting, 10, 10, BondSource.Bath, false)]);

        Assert.Equal("Ana", BoardWindow.PersonText(view, ana, CharacterId.None));
        Assert.Equal("Ana: Courting", BoardWindow.PersonText(view, ana, bo));
        Assert.Equal("Ana: Strangers", BoardWindow.PersonText(view, ana, new CharacterId(3, 0)));
        Assert.True(view.Find(bo, ana.Id)!.CanPair);
    }

    /// <summary>
    /// With the setting off only a Courting pair can be paired; with it on any two people can, strangers too, but never a couple again.
    /// </summary>
    [Fact]
    public void PairAnyLevelLetsTheBoardPairStrangers()
    {
        var ana = new CharacterId(1, 0);
        var bo = new CharacterId(2, 0);
        var cy = new CharacterId(3, 0);
        var dee = new CharacterId(4, 0);
        BondRow[] rows =
        [
            new(ana, bo, "Ana", "Bo", BondLevel.Friendly, 4, 10, BondSource.Fight, false),
            new(cy, dee, "Cy", "Dee", BondLevel.Partners, 12, 10, BondSource.Bath, true),
        ];
        var off = new BondView(rows);
        var on = new BondView(rows) { PairAnyLevel = true };

        Assert.False(off.CanPair(ana, bo));
        Assert.False(off.CanPair(ana, cy));
        Assert.True(on.CanPair(ana, bo));
        Assert.True(on.CanPair(ana, cy));
        Assert.False(on.CanPair(cy, dee));
    }

    /// <summary>
    /// The courting line says the pair can pair now when the setting lets them before courting.
    /// </summary>
    [Fact]
    public void CourtingLineNamesTheSetting()
    {
        Assert.Equal("Courting: ready to pair", BoardWindow.CourtingLine(10, 10, false));
        Assert.Equal("Courting: ready to pair", BoardWindow.CourtingLine(12, 10, true));
        Assert.Equal("Courting in 6 more bond days", BoardWindow.CourtingLine(4, 10, false));
        Assert.Equal("Courting in 6 more bond days, but they can pair now", BoardWindow.CourtingLine(4, 10, true));
    }

    /// <summary>
    /// The pair rule: Courting's days, or any days with the setting on; off by default.
    /// </summary>
    [Fact]
    public void MayPairAtCourtingOrWithTheSetting()
    {
        Assert.False(BondRules.MayPair(0, 10, false));
        Assert.False(BondRules.MayPair(9, 10, false));
        Assert.True(BondRules.MayPair(10, 10, false));
        Assert.True(BondRules.MayPair(0, 10, true));
        Assert.False(new FamilySettings().PairAnyLevel);
    }

    /// <summary>
    /// The squads keep their order and only the members who can bond; a squad with nobody is left out, an unnamed one is numbered.
    /// </summary>
    [Fact]
    public void SquadsKeepOnlyBondingMembers()
    {
        var a = new CharacterId(1, 0);
        var b = new CharacterId(2, 0);
        var dog = new CharacterId(3, 0);
        var members = new List<BondMember>
        {
            new(a, new LastingId(1), "Ana", default, true, false, false, false, false, false, CharacterId.None, Temper.Smart, Kin.Shek, "Shek"),
            new(b, new LastingId(2), "Bo", default, true, false, false, false, false, false, CharacterId.None, Temper.Brave, Kin.Hive, "Hive"),
        };

        var squads = BondView.SquadsOf(
        [
            (5, "", (IReadOnlyList<CharacterId>)[dog]),
            (7, "", [b, a]),
            (9, "Scouts", [a]),
        ], members);

        Assert.Equal([7, 9], squads.Select(q => q.Id));
        Assert.Equal("Squad 1", squads[0].Name);
        Assert.Equal(["Bo", "Ana"], squads[0].People.Select(p => p.Name));
        Assert.Equal("Scouts", squads[1].Name);
    }

    /// <summary>
    /// The personality matrix: liked pairs, clashing pairs, the rest, and two of a kind.
    /// </summary>
    [Theory]
    [InlineData(Temper.Brave, Temper.Honorable, "They get on well")]
    [InlineData(Temper.Fearful, Temper.Smart, "They get on well")]
    [InlineData(Temper.Dumb, Temper.Traitorous, "They get on well")]
    [InlineData(Temper.Traitorous, Temper.Honorable, "They clash")]
    [InlineData(Temper.Fearful, Temper.Brave, "They clash")]
    [InlineData(Temper.Smart, Temper.Brave, "Nothing special either way")]
    [InlineData(Temper.Dumb, Temper.Dumb, "Two of a kind")]
    public void TemperFeelFollowsTheMatrix(Temper a, Temper b, string feel) => Assert.Equal(feel, BondCast.TemperFeel(a, b));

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

    /// <summary>
    /// The search matches any part of any text, ignoring case and outer spaces, and an empty search matches everything.
    /// </summary>
    [Fact]
    public void SearchMatchesAnyPartIgnoringCase()
    {
        Assert.True(BoardWindow.Matches("", "Ana"));
        Assert.True(BoardWindow.Matches("   ", (string?)null));
        Assert.True(BoardWindow.Matches(" NA ", "Ana"));
        Assert.True(BoardWindow.Matches("shek", "Ana", "Shek"));
        Assert.False(BoardWindow.Matches("bo", "Ana", null, "Shek"));
    }

    /// <summary>
    /// The Search label keeps its least width at full size and widens as the window shrinks under it, since the engine keeps its text at the
    /// screen's size.
    /// </summary>
    [Fact]
    public void SearchLabelWidensAtSmallSizes()
    {
        float full = BoardWindow.SearchLabelWidth("Search", 1);
        float smallest = BoardWindow.SearchLabelWidth("Search", 0.5f);
        Assert.Equal(76, full);
        Assert.True(smallest * 0.5f >= "Search".Length * BoardWindow.CharWidth * 0.9f, $"{smallest}");
        Assert.True(BoardWindow.SearchLabelWidth("Recherche", 0.5f) > smallest);
    }

    /// <summary>
    /// The People tab's search keeps those whose name, race or partner holds it.
    /// </summary>
    [Fact]
    public void PeopleSearchKeepsNameRaceOrPartner()
    {
        var view = new FamilyView(new Dictionary<CharacterId, PersonView>
        {
            [new(1, 0)] = Person("Zed", null, null) with { Race = "Shek" },
            [new(2, 0)] = Person("Ana", null, null),
            [new(3, 0)] = Person("Bo", null, null),
        }.ToFrozenDictionary());

        Assert.Equal(["Ana", "Bo", "Zed"], BoardWindow.People(view, "").Select(r => r.Cells[0].Text));
        Assert.Equal(["Zed"], BoardWindow.People(view, "sHe").Select(r => r.Cells[0].Text));
        Assert.Equal(["Ana"], BoardWindow.People(view, "ANA").Select(r => r.Cells[0].Text));
        Assert.Equal(["Ana", "Bo"], BoardWindow.People(view, "green").Select(r => r.Cells[0].Text));
        Assert.Empty(BoardWindow.People(view, "Cy"));
    }

    /// <summary>
    /// A Bonds side's search keeps the squad's people whose name or race holds it, in the squad's order, and an open squad list keeps the squads
    /// named so or holding such a person.
    /// </summary>
    [Fact]
    public void BondsSideSearchFiltersPeopleAndSquads()
    {
        var ana = new BondPerson(new CharacterId(1, 0), "Ana", Temper.Honorable, Kin.Greenlander, "Greenlander");
        var bo = new BondPerson(new CharacterId(2, 0), "Bo", Temper.Brave, Kin.Scorchlander, "Scorchlander");
        var cy = new BondPerson(new CharacterId(3, 0), "Cy", Temper.Smart, Kin.Shek, "Shek");
        var first = new BondSquad(1, "Diggers", [ana, bo]);
        var second = new BondSquad(2, "Guards", [cy]);
        var view = BondView.Empty with { Squads = [first, second] };

        Assert.Equal([ana, bo], BoardWindow.PeopleFound(first, ""));
        Assert.Equal([bo], BoardWindow.PeopleFound(first, "scorch"));
        Assert.Empty(BoardWindow.PeopleFound(first, "Cy"));

        Assert.Equal([first, second], BoardWindow.SquadsFound(view, ""));
        Assert.Equal([second], BoardWindow.SquadsFound(view, "cy"));
        Assert.Equal([first], BoardWindow.SquadsFound(view, "dig"));
        Assert.Empty(BoardWindow.SquadsFound(view, "zzz"));
    }

    static PersonView Person(string name, int? daysLeft, int? growing) =>
        new([], daysLeft, daysLeft is null ? null : Stage.Early, growing, null, null, [], [], default, null, name, "Greenlander");
}
