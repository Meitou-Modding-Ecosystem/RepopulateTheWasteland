using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Couple animation files reach every race on the game's human skeletons in the late data pass, each body getting the file of the skeleton it
/// uses, whatever the character's sex and whichever mod loaded first.
/// </summary>
public sealed class CoupleClipLinksTests
{
    /// <summary>
    /// The skeleton each test mesh links.
    /// </summary>
    static readonly Dictionary<string, string> Skeletons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["man.mesh"] = "male_skeleton.skeleton",
        ["woman.mesh"] = "female_skeleton.skeleton",
        ["catlady.mesh"] = "male_skeleton.skeleton",
        ["queen.mesh"] = "hive_queen.skeleton",
    };

    /// <summary>
    /// The extension's files: the male skeleton's clips and the female skeleton's.
    /// </summary>
    const string MaleFile = @".\mods\Ext\items\animations\ext_m.skeleton", FemaleFile = @".\mods\Ext\items\animations\ext_f.skeleton";

    /// <summary>
    /// The marked file's id.
    /// </summary>
    const string Source = "1-Ext.mod";

    /// <summary>
    /// A race with these meshes (an empty female mesh: the male one).
    /// </summary>
    static FcsRecord Race(string id, string male, string female = "")
    {
        var race = new FcsRecord { StringId = id, Flags = 0x10, Name = id, RecordType = FcsRecordType.Race };
        race.Filenames["male mesh"] = male;
        if (female.Length > 0) race.Filenames["female mesh"] = female;
        return race;
    }

    /// <summary>
    /// Data with the four kinds of race and the extension's marked file, the races from a mod loaded after the extension.
    /// </summary>
    static GameDatabase Data(bool marked = true)
    {
        var db = new GameDatabase();
        var ext = new FcsFile();
        var file = new FcsRecord { StringId = Source, Flags = 0x10, Name = "Ext clips", RecordType = FcsRecordType.AnimationFile };
        file.Filenames["male animation"] = MaleFile;
        file.Filenames["female animation"] = FemaleFile;
        if (marked) file.Bools[CoupleClipLinks.Key] = true;
        ext.Records.Add(file);
        db.Apply(ext, "Ext.mod");

        var races = new FcsFile();
        races.Records.Add(Race("1-races.mod", "man.mesh", "woman.mesh"));
        races.Records.Add(Race("2-races.mod", "catlady.mesh", "catlady.mesh"));
        races.Records.Add(Race("3-races.mod", "queen.mesh"));
        races.Records.Add(Race("4-races.mod", "man.mesh"));
        db.Apply(races, "Races.mod");
        return db;
    }

    /// <summary>
    /// Applies what the late pass adds.
    /// </summary>
    static IReadOnlyList<FcsRecord> Late(GameDatabase db)
    {
        var records = CoupleClipLinks.Build(db, mesh => Skeletons.GetValueOrDefault(mesh));
        var late = new FcsFile();
        late.Records.AddRange(records);
        db.Apply(late, "RepopulateTheWasteland.mod");
        return records;
    }

    /// <summary>
    /// The files the engine links for a body of <paramref name="race"/>.
    /// </summary>
    static IReadOnlyList<string> Files(GameDatabase db, string race, bool female) => AnimationFiles.Of(db, db.Find(race)!, null, female);

    /// <summary>
    /// Men and women get their own skeleton's file; a woman on the male skeleton gets the male skeleton's file; a race with no female mesh uses
    /// the male one's skeleton; a creature skeleton gets nothing.
    /// </summary>
    [Fact]
    public void EachBodyGetsItsSkeletonsFile()
    {
        var db = Data();
        Late(db);

        Assert.Equal([MaleFile], Files(db, "1-races.mod", female: false));
        Assert.Equal([FemaleFile], Files(db, "1-races.mod", female: true));
        Assert.Equal([MaleFile], Files(db, "2-races.mod", female: false));
        Assert.Equal([MaleFile], Files(db, "2-races.mod", female: true));
        Assert.Equal([MaleFile], Files(db, "4-races.mod", female: true));
        Assert.Empty(Files(db, "3-races.mod", female: false));
        Assert.Empty(Files(db, "3-races.mod", female: true));
    }

    /// <summary>
    /// Running the pass again adds nothing, and a race that links the file itself, where it suits the race, gets no copy.
    /// </summary>
    [Fact]
    public void LinksOnce()
    {
        var db = Data();
        var own = new FcsFile();
        var edit = new FcsRecord { StringId = "1-races.mod", Flags = 0x11, Name = "1-races.mod", RecordType = FcsRecordType.Race };
        edit.References["animation files"] = [new FcsReference(Source, 0, 0, 0)];
        own.Records.Add(edit);
        db.Apply(own, "Ext2.mod");

        var first = Late(db);
        Assert.DoesNotContain(first, r => r.StringId == "1-races.mod");
        Assert.Contains(first, r => r.StringId == CoupleClipLinks.CopyId(Source, CoupleClipLinks.Skeleton.Male, CoupleClipLinks.Skeleton.Male));
        Assert.Empty(Late(db));
    }

    /// <summary>
    /// A file without the key is left to its own mod.
    /// </summary>
    [Fact]
    public void UnmarkedFilesAreLeftAlone()
    {
        Assert.Empty(CoupleClipLinks.Build(Data(marked: false), mesh => Skeletons.GetValueOrDefault(mesh)));
    }

    /// <summary>
    /// Only the game's two human skeletons count, by file name.
    /// </summary>
    [Fact]
    public void KnowsTheGameSkeletons()
    {
        Assert.Equal(CoupleClipLinks.Skeleton.Male, CoupleClipLinks.SkeletonOf(@"data\character\male_skeleton.skeleton"));
        Assert.Equal(CoupleClipLinks.Skeleton.Female, CoupleClipLinks.SkeletonOf("FEMALE_SKELETON.skeleton"));
        Assert.Null(CoupleClipLinks.SkeletonOf("hive_queen.skeleton"));
        Assert.Null(CoupleClipLinks.SkeletonOf(null));
    }
}
