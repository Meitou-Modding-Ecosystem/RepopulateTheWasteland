using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A clip only a disabled technique names gets an ANIMATION record named after it, which the engine's mod clip finds by name.
/// </summary>
public sealed class HeldClipRecordsTests
{
    /// <summary>
    /// Data with a technique per clip (<paramref name="disabled"/> as Kenshi Animations has them) and a game ANIMATION record named "stand".
    /// </summary>
    static GameDatabase Data(bool disabled, params string[] clips)
    {
        var db = new GameDatabase();
        var file = new FcsFile();
        for (int i = 0; i < clips.Length; i++)
        {
            var technique = new FcsRecord { StringId = $"{526 + i}-KenshiRaces.mod", Flags = 0x10, Name = clips[i], RecordType = FcsRecordType.CombatTechnique };
            technique.Strings["anim name"] = clips[i];
            technique.Bools["disabled"] = disabled;
            file.Records.Add(technique);
        }

        var stand = new FcsRecord { StringId = "1-gamedata.base", Flags = 0x10, Name = "stand", RecordType = FcsRecordType.Animation };
        stand.Strings["anim name"] = "stand";
        file.Records.Add(stand);
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// Applies the records the late data phase adds.
    /// </summary>
    static GameDatabase Late(GameDatabase db)
    {
        var late = new FcsFile();
        late.Records.AddRange(HeldClipRecords.Build(db));
        db.Apply(late, "RepopulateTheWasteland.mod");
        return db;
    }

    /// <summary>
    /// The engine's library finds no technique-only clip by name (why the clips never played), and finds each one once the records are in, as
    /// a whole-body loop no idle or movement pick takes.
    /// </summary>
    [Fact]
    public void TechniqueClipsBecomeHeldClips()
    {
        var db = Data(true, KenshiClips.BigSpoon, KenshiClips.LittleSpoon, KenshiClips.Labor);
        Assert.Equal(-1, AnimationLibrary.FromDatabase(db).IndexOf(KenshiClips.Labor));
        Assert.False(KenshiClips.Has(db, KenshiClips.Labor));

        var library = AnimationLibrary.FromDatabase(Late(db));
        foreach (string clip in (string[])[KenshiClips.BigSpoon, KenshiClips.LittleSpoon, KenshiClips.Labor])
        {
            int index = library.IndexOf(clip);
            Assert.True(index >= 0, clip);
            var held = library.Definitions[index];
            Assert.Equal((clip, AnimationArea.All, true, false, 0f, 1f), (held.Clip, held.Area, held.Loop, held.Idle, held.MoveSpeed, held.PlaySpeed));
            Assert.True(KenshiClips.Has(db, clip));
        }
    }

    /// <summary>
    /// Only disabled techniques count (an enabled one is a fight move), and a clip an ANIMATION record already carries the name of gets none.
    /// </summary>
    [Fact]
    public void SkipsEnabledTechniquesAndNamedClips()
    {
        Assert.Empty(HeldClipRecords.Build(Data(false, KenshiClips.Labor)));
        Assert.Empty(HeldClipRecords.Build(Data(true, "stand")));

        var records = HeldClipRecords.Build(Data(true, KenshiClips.Labor, KenshiClips.BigSpoon, KenshiClips.Labor));
        Assert.Equal([KenshiClips.BigSpoon, KenshiClips.Labor], records.Select(r => r.Name));
        Assert.All(records, r => Assert.StartsWith(HeldClipRecords.Prefix, r.StringId));
    }
}
