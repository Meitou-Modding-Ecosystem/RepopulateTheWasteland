using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Ogre;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The clips the mod ships: their files hold every clip on both skeletons, their records let a character hold them, the file reaches every race
/// on the human skeletons, and spooning is the animation new couples start with.
/// </summary>
public sealed class OwnClipsTests
{
    /// <summary>
    /// Every clip the mod ships.
    /// </summary>
    static readonly string[] Clips = [OwnClips.BigSpoon, OwnClips.LittleSpoon, OwnClips.Labor];

    /// <summary>
    /// Data with the mod's records and a race from another mod loaded after it.
    /// </summary>
    static GameDatabase Data()
    {
        var db = new GameDatabase();
        var own = new FcsFile();
        own.Records.AddRange(CoupleClipRecords.Build());
        db.Apply(own, Ids.FileName);

        var races = new FcsFile();
        var race = new FcsRecord { StringId = "1-races.mod", Flags = 0x10, Name = "Folk", RecordType = FcsRecordType.Race };
        race.Filenames["male mesh"] = "man.mesh";
        race.Filenames["female mesh"] = "woman.mesh";
        races.Records.Add(race);
        db.Apply(races, "Races.mod");
        return db;
    }

    /// <summary>
    /// Each shipped file is a skeleton file of the game's serializer whose clips are all three, each with a track per bone.
    /// </summary>
    [Theory]
    [InlineData("rtw_couple_male.skeleton")]
    [InlineData("rtw_couple_female.skeleton")]
    public void FilesHoldEveryClip(string name)
    {
        string path = Path.Combine(RepoRoot(), "RepopulateTheWasteland", "items", "animations", name);
        var skeleton = OgreSkeletonReader.Read(File.ReadAllBytes(path));

        Assert.Equal(0, skeleton.ChunkLengthMismatches);
        Assert.Equal(Clips.Order(StringComparer.Ordinal), skeleton.Animations.Select(a => a.Name).Order(StringComparer.Ordinal));
        Assert.All(skeleton.Animations, a => Assert.Equal(skeleton.Bones.Count, a.Tracks.Count));
        Assert.All(skeleton.Animations, a => Assert.True(a.Length > 1));
    }

    /// <summary>
    /// An installed mod without its items folder misses both clip files; the repository's mod folder has them.
    /// </summary>
    [Fact]
    public void FindsMissingClipFiles()
    {
        string empty = Directory.CreateTempSubdirectory("rtw-mod").FullName;
        try
        {
            Assert.Equal([CoupleClipRecords.MaleName, CoupleClipRecords.FemaleName], CoupleClipRecords.Missing(empty));
            Assert.Empty(CoupleClipRecords.Missing(Path.Combine(RepoRoot(), "RepopulateTheWasteland")));
        }
        finally
        {
            Directory.Delete(empty, true);
        }
    }

    /// <summary>
    /// The records point at the shipped files by their bare names, and a character can hold each clip.
    /// </summary>
    [Fact]
    public void RecordsMakeEveryClipHoldable()
    {
        var db = Data();

        Assert.All(Clips, clip => Assert.True(OwnClips.Has(db, clip)));
        Assert.All(Clips, clip => Assert.NotEqual(-1, AnimationLibrary.FromDatabase(db).IndexOf(clip)));
        Assert.Equal("rtw_couple_male.skeleton", AnimationFiles.BareName(CoupleClipRecords.MaleFile));
        Assert.Equal("rtw_couple_female.skeleton", AnimationFiles.BareName(CoupleClipRecords.FemaleFile));
    }

    /// <summary>
    /// The late pass links the mod's own file to a race another mod adds, each body to its skeleton's file.
    /// </summary>
    [Fact]
    public void FileReachesOtherModsRaces()
    {
        var db = Data();
        var skeletons = new Dictionary<string, string> { ["man.mesh"] = "male_skeleton.skeleton", ["woman.mesh"] = "female_skeleton.skeleton" };
        var late = new FcsFile();
        late.Records.AddRange(CoupleClipLinks.Build(db, mesh => skeletons.GetValueOrDefault(mesh)));
        db.Apply(late, Ids.FileName);

        var race = db.Find("1-races.mod")!;
        Assert.Contains(CoupleClipRecords.MaleFile, AnimationFiles.Of(db, race, null, false));
        Assert.Contains(CoupleClipRecords.FemaleFile, AnimationFiles.Of(db, race, null, true));
    }

    /// <summary>
    /// Spooning keeps Kenshi Animations' id (saved choices still apply), puts the big spoon on the one who sires and the little spoon on the
    /// one who births, and the book cycles through it.
    /// </summary>
    [Fact]
    public void SpooningIsACoupleAnimation()
    {
        Assert.Equal("rtw.spooning", OwnClips.Spooning.Id);
        Assert.Equal((OwnClips.BigSpoon, OwnClips.LittleSpoon), (OwnClips.Spooning.SireClip, OwnClips.Spooning.BirthClip));

        var book = new AnimationBook();
        Assert.Null(book.Default);
        book.Register(OwnClips.Spooning);
        book.Default = OwnClips.Spooning.Id;
        Assert.Same(OwnClips.Spooning, book.Find(book.Default));
        Assert.Equal(OwnClips.Spooning.Id, book.Next(null));
        Assert.Null(book.Next(OwnClips.Spooning.Id));
    }

    /// <summary>
    /// The repository's root folder.
    /// </summary>
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
