using Meitou.Data;
using Meitou.Data.Fcs;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Kenshi Animations' clips found by name in the data, and spooning as the animation new couples start with.
/// </summary>
public sealed class KenshiClipsTests
{
    /// <summary>
    /// Data holding Kenshi Animations' disabled techniques for <paramref name="clips"/>.
    /// </summary>
    static GameDatabase With(params string[] clips)
    {
        var db = new GameDatabase();
        var file = new FcsFile();
        for (int i = 0; i < clips.Length; i++)
        {
            var record = new FcsRecord { StringId = $"{526 + i}-KenshiRaces.mod", Flags = 0x10, Name = clips[i], RecordType = FcsRecordType.CombatTechnique };
            record.Strings["anim name"] = clips[i];
            record.Bools["disabled"] = true;
            file.Records.Add(record);
        }

        db.Apply(file, "test.mod");
        var late = new FcsFile();
        late.Records.AddRange(Records.HeldClipRecords.Build(db));
        db.Apply(late, "RepopulateTheWasteland.mod");
        return db;
    }

    /// <summary>
    /// A clip is found by its technique's anim name; without Kenshi Animations none is.
    /// </summary>
    [Fact]
    public void FindsClipsByName()
    {
        var db = With(KenshiClips.BigSpoon, KenshiClips.LittleSpoon, KenshiClips.Labor);
        Assert.True(KenshiClips.Has(db, KenshiClips.BigSpoon));
        Assert.True(KenshiClips.Has(db, KenshiClips.Labor));

        var bare = With();
        Assert.False(KenshiClips.Has(bare, KenshiClips.Labor));
        Assert.False(KenshiClips.Has(With(KenshiClips.BigSpoon), KenshiClips.LittleSpoon));
    }

    /// <summary>
    /// Spooning puts the big spoon on the one who sires and the little spoon on the one who births, and the book cycles through it.
    /// </summary>
    [Fact]
    public void SpooningIsACoupleAnimation()
    {
        Assert.Equal((KenshiClips.BigSpoon, KenshiClips.LittleSpoon), (KenshiClips.Spooning.SireClip, KenshiClips.Spooning.BirthClip));

        var book = new AnimationBook();
        Assert.Null(book.Default);
        book.Register(KenshiClips.Spooning);
        book.Default = KenshiClips.Spooning.Id;
        Assert.Same(KenshiClips.Spooning, book.Find(book.Default));
        Assert.Equal(KenshiClips.Spooning.Id, book.Next(null));
        Assert.Null(book.Next(KenshiClips.Spooning.Id));
    }
}
