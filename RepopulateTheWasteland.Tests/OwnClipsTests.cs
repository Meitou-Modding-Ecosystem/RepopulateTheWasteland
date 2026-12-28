using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Ogre;
using Meitou.Simulation;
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
    static readonly string[] Clips =
    [
        OwnClips.BigSpoon, OwnClips.LittleSpoon, OwnClips.Labor,
        OwnClips.BigSpoonNear, OwnClips.BigSpoonFar, OwnClips.LittleSpoonNear, OwnClips.LittleSpoonFar,
    ];

    /// <summary>
    /// The Double Bed's use nodes on the floor beside it, in ground units from the mattress middle toward a lying body's front (+X of the
    /// model): the Double Bed's frame centre lies 12.15 to that side, its nodes 4.2 either side of it (Records/BedRecords.cs).
    /// </summary>
    const float NearNode = 7.95f, FarNode = 16.35f;

    /// <summary>
    /// The Double Bed's frame as RTW registers it: centred between the nodes, 12.15 toward -Z of the building, pillows toward -X.
    /// </summary>
    static readonly BedFrame DoubleBedFrame = new(Ids.DoubleBed, new Vector3(0, 0, -12.15f), -Vector3.UnitX, Vector3.UnitY);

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
    /// A placement on the Double Bed with the siring partner at the node <paramref name="sireNear"/> or the far one.
    /// </summary>
    static CouplePlacement OnDoubleBed(bool sireNear, string building = Ids.DoubleBed)
    {
        // The frame's +X (across) points from the far node toward the mattress middle: the near node is at +4.2.
        var near = new PlacedPartner(CharacterId.None, new LastingId(1), "human", default, 0, new Vector3(4.2f, 0, 0), Vector3.UnitZ);
        var far = new PlacedPartner(CharacterId.None, new LastingId(2), "human", default, 0, new Vector3(-4.2f, 0, 0), Vector3.UnitZ);
        return new CouplePlacement(building, DoubleBedFrame with { Building = building }, sireNear ? near : far, sireNear ? far : near, _ => true);
    }

    /// <summary>
    /// On the Double Bed the big spoon plays the variant for its node and the little spoon the other's, swapped parts included; other beds get
    /// the plain spoons.
    /// </summary>
    [Fact]
    public void SpooningPicksTheDoubleBedVariantByNode()
    {
        var spooning = OwnClips.Spooning;

        Assert.Equal(new CouplePlay(OwnClips.BigSpoonNear, OwnClips.LittleSpoonFar), CoupleStaging.Resolve(spooning, OnDoubleBed(true)).Play);
        Assert.Equal(new CouplePlay(OwnClips.BigSpoonFar, OwnClips.LittleSpoonNear), CoupleStaging.Resolve(spooning, OnDoubleBed(false)).Play);

        // Swapped: the one who births is the big spoon; with the sire at the near node she lies at the far one.
        Assert.Equal(new CouplePlay(OwnClips.LittleSpoonNear, OwnClips.BigSpoonFar), CoupleStaging.Resolve(spooning, OnDoubleBed(true), true).Play);
        Assert.Equal(new CouplePlay(OwnClips.LittleSpoonFar, OwnClips.BigSpoonNear), CoupleStaging.Resolve(spooning, OnDoubleBed(false), true).Play);

        Assert.Equal(new CouplePlay(OwnClips.BigSpoon, OwnClips.LittleSpoon), CoupleStaging.Resolve(spooning, OnDoubleBed(true, "1-bed.mod")).Play);
    }

    /// <summary>
    /// Played from their nodes, the Double Bed variants put the big spoon behind the mattress middle and the little spoon in front of it, both
    /// on the mattress (its top 5.3 units up), from either node; the plain spoons lie 5.3 lower and 1.5 nearer the feet.
    /// </summary>
    [Theory]
    [InlineData("rtw_couple_male.skeleton")]
    [InlineData("rtw_couple_female.skeleton")]
    public void DoubleBedVariantsLieOnTheMattress(string name)
    {
        string path = Path.Combine(RepoRoot(), "RepopulateTheWasteland", "items", "animations", name);
        var skeleton = OgreSkeletonReader.Read(File.ReadAllBytes(path));

        var plainBig = Root(skeleton, OwnClips.BigSpoon);
        var plainLittle = Root(skeleton, OwnClips.LittleSpoon);
        foreach (var (clip, node, plain, side) in (ReadOnlySpan<(string, float, Vector3, float)>)
        [
            (OwnClips.BigSpoonNear, NearNode, plainBig, -1), (OwnClips.BigSpoonFar, FarNode, plainBig, -1),
            (OwnClips.LittleSpoonNear, NearNode, plainLittle, 1), (OwnClips.LittleSpoonFar, FarNode, plainLittle, 1),
        ])
        {
            var onBed = Root(skeleton, clip) + new Vector3(node, 0, 0);
            Assert.InRange(onBed.X * side, 0.5f, 3f);
            Assert.InRange(onBed.Y, 5.3f, 9f);
            var moved = Root(skeleton, clip) - plain;
            Assert.Equal(5.3f, moved.Y, 0.01f);
            Assert.Equal(-1.5f, moved.Z, 0.01f);
        }
    }

    /// <summary>
    /// The root bone's place in the model at the first key of <paramref name="clip"/>.
    /// </summary>
    static Vector3 Root(OgreSkeleton skeleton, string clip)
    {
        var root = skeleton.Bones.Single(b => b.Parent is null);
        var track = skeleton.Animations.Single(a => a.Name == clip).Tracks.Single(t => t.Bone == root.Handle);
        return root.Position + track.KeyFrames[0].Translation;
    }

    /// <summary>
    /// The repository's root folder.
    /// </summary>
    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
