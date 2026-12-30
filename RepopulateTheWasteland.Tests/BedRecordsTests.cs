using RepopulateTheWasteland.Families;
using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation.Locks;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The Double Bed record: the imported look with the game Bed's work and cost, room for two and a use node per side.
/// </summary>
public sealed class BedRecordsTests
{
    /// <summary>
    /// The game Bed's node on its -Z side, as a synthetic stand-in places it.
    /// </summary>
    static readonly Vector3 BedNode = new(2, 3, -11);

    /// <summary>
    /// A database with the use node, a bed functionality, a game Bed (scale 1, nodes at z -11 and +11, 4 Building Materials) and the look
    /// (scale 1 unless <paramref name="lookScale"/>); without the look when <paramref name="withLook"/> is false.
    /// </summary>
    static GameDatabase Game(bool withLook = true, float lookScale = 1)
    {
        static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };
        var node = Rec(Ids.UseNode, FcsRecordType.Building, "Use node");
        node.Bools["is node"] = true;
        node.Ints["node type"] = 4;
        var function = Rec("10-test", FcsRecordType.BuildingFunctionality, "Bed");
        function.Ints["function"] = TownBuildings.BedFunction;
        var bed = Rec(Ids.GameBed, FcsRecordType.Building, Ids.GameBedName);
        bed.References["functionality"] = [new FcsReference("10-test", 0, 0, 0)];
        bed.Ints["build materials"] = 4;
        bed.Floats["output rate"] = 1.5f;
        bed.Instances.Add(new FcsInstance { Id = "n1", Target = Ids.UseNode, Position = BedNode, Rotation = Quaternion.Identity });
        bed.Instances.Add(new FcsInstance { Id = "n2", Target = Ids.UseNode, Position = new Vector3(2, 3, 11), Rotation = Quaternion.Identity });
        var file = new FcsFile();
        file.Records.AddRange([node, function, bed]);
        if (withLook)
        {
            var look = Rec(Ids.DoubleBedLook, FcsRecordType.Building, "Double Bed model");
            look.Strings["building category"] = "INTERIOR";
            look.References["parts"] = [new FcsReference("900001-" + Ids.FileName, 0, 100, 0)];
            if (lookScale != 1) look.Floats["scale"] = lookScale;
            file.Records.Add(look);
        }

        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// The records applied as the data phase would.
    /// </summary>
    static GameRecord Built(GameDatabase game)
    {
        var file = new FcsFile();
        file.Records.AddRange(BedRecords.Build(game));
        game.Apply(file, Ids.FileName);
        return game.Find(Ids.DoubleBed)!;
    }

    [Fact]
    public void The_double_bed_holds_two_with_a_node_each_side()
    {
        var game = Game();

        var bed = FixtureRegistry.BedDataOf(game, Built(game))!.Value;

        Assert.Equal(BedRecords.Sleepers, bed.Operators);
        Assert.Equal(TownBuildings.BedFunction, bed.Function);
        var lift = new Vector3(0, BedRecords.LieRaise, 0);
        var across = new Vector3(0, 0, BedRecords.SideOffset);
        Assert.Equal([BedNode + lift - across, BedNode + lift + across], bed.Nodes!.Select(n => n.At));
    }

    [Fact]
    public void The_double_bed_counts_as_one_and_so_does_any_bed_marked()
    {
        var game = Game();
        Built(game);
        var file = new FcsFile();
        var other = new FcsRecord { StringId = "1-other.mod", Flags = 0x10, Name = "Hammock for two", RecordType = FcsRecordType.Building };
        other.Bools[BedKeys.DoubleBed] = true;
        file.Records.Add(other);
        file.Records.Add(new FcsRecord { StringId = "2-other.mod", Flags = 0x10, Name = "Cot", RecordType = FcsRecordType.Building });
        game.Apply(file, "other.mod");

        var beds = BedBook.FromData(game);

        Assert.True(beds.Has(Ids.DoubleBed));
        Assert.True(beds.Has("1-other.mod"));
        Assert.False(beds.Has("2-other.mod"));
        Assert.False(beds.Has(null));
        beds.Add("2-other.mod");
        Assert.True(beds.Has("2-other.mod"));
    }

    [Fact]
    public void The_double_bed_has_a_mattress_frame_between_its_nodes_pillows_at_minus_x()
    {
        var game = Game();
        Built(game);

        var frame = BedRecords.Frame(game)!;

        Assert.Equal(Ids.DoubleBed, frame.Building);
        Assert.Equal(new Vector3(0, 6, 0), frame.SurfaceCentre);
        Assert.Equal(1.68f, frame.WidthMetres);
        Assert.Equal(2f, frame.LengthMetres);
        Assert.Equal(BedNode + new Vector3(0, BedRecords.LieRaise, 0), frame.Centre);
        Assert.Equal((-Vector3.UnitX, Vector3.UnitY), (frame.Pillows, frame.Up));
    }

    [Fact]
    public void The_double_bed_keeps_its_look_and_takes_the_beds_work_and_cost()
    {
        var game = Game();

        var bed = Built(game);

        Assert.Equal("Double Bed", bed.Name);
        Assert.Equal(["900001-" + Ids.FileName], bed.GetReferences("parts").Select(r => r.TargetStringId));
        Assert.Equal(["10-test"], bed.GetReferences("functionality").Select(r => r.TargetStringId));
        Assert.Equal(4, bed.GetInt("build materials"));
        Assert.Equal(1.5f, bed.GetFloat("output rate"));
        Assert.Equal("INTERIOR", bed.GetString("building category"));
    }

    [Fact]
    public void Nodes_follow_the_looks_scale()
    {
        var game = Game(lookScale: 2);

        var bed = FixtureRegistry.BedDataOf(game, Built(game))!.Value;

        // The game multiplies node positions by the building's scale, so the placed nodes land where they do at scale 1.
        var lift = new Vector3(0, BedRecords.LieRaise, 0);
        var across = new Vector3(0, 0, BedRecords.SideOffset);
        Assert.Equal([BedNode + lift - across, BedNode + lift + across], bed.Nodes!.Select(n => n.At));
    }

    [Fact]
    public void The_double_bed_is_taught_by_the_family_planning_research()
    {
        var game = Game();
        var bed = BedRecords.Build(game);

        var research = Assert.Single(FamilyResearch.Build(game, bed));

        Assert.Equal([Ids.DoubleBed], research.References["enable buildings"].Select(r => r.TargetStringId));
        Assert.DoesNotContain(bed, r => r.RecordType == Meitou.Data.Fcs.FcsRecordType.Research);
    }

    [Fact]
    public void Nothing_is_added_without_the_deployed_look()
    {
        Assert.Empty(BedRecords.Build(Game(withLook: false)));
    }

    [Fact]
    public void The_model_is_committed_with_its_block()
    {
        string structures = Path.Combine(RepoRoot(), "RepopulateTheWasteland", "Structures");

        Assert.True(File.Exists(Path.Combine(structures, "double-bed.glb")));
        Assert.Contains("\"double-bed\": 0", File.ReadAllText(Path.Combine(structures, "ids.json")));
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
