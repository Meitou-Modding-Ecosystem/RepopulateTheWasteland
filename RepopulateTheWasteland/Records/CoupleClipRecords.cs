using Meitou.Data.Fcs;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The mod's own clips, from the Kenshi Animations library under RTW names so no other mod's file can hide them: the animation file
/// (<c>items/animations/rtw_couple_male.skeleton</c> and <c>_female</c>, each with every clip on its skeleton), marked for
/// <see cref="CoupleClipLinks"/> to link to every race, and an ANIMATION record per clip so a character can hold it (docs/repopulate-the-wasteland.md
/// "Couple animations"; tools/copy-clips.py makes the files).
/// </summary>
public static class CoupleClipRecords
{
    /// <summary>
    /// The mod's folder under the game's <c>mods</c>.
    /// </summary>
    public const string Folder = "RepopulateTheWasteland";

    /// <summary>
    /// The clip files' names, for the game's male and female skeletons.
    /// </summary>
    public const string MaleName = "rtw_couple_male.skeleton", FemaleName = "rtw_couple_female.skeleton";

    /// <summary>
    /// The clip files for the game's male and female skeletons.
    /// </summary>
    public const string MaleFile = $@".\mods\{Folder}\items\animations\{MaleName}",
        FemaleFile = $@".\mods\{Folder}\items\animations\{FemaleName}";

    /// <summary>
    /// The clip files missing from the installed mod at <paramref name="modFolder"/>: the game skips a missing animation file without a word, and
    /// the couple then sleeps as usual.
    /// </summary>
    public static IReadOnlyList<string> Missing(string modFolder) =>
        [.. ((string[])[MaleName, FemaleName]).Where(name => !System.IO.File.Exists(Path.Combine(modFolder, "items", "animations", name)))];

    /// <summary>
    /// The animation file and the clips' ANIMATION records.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build() =>
    [
        File(),
        Clip(Ids.BigSpoonAnimation, OwnClips.BigSpoon),
        Clip(Ids.LittleSpoonAnimation, OwnClips.LittleSpoon),
        Clip(Ids.LaborAnimation, OwnClips.Labor),
        Clip(Ids.BigSpoonNearAnimation, OwnClips.BigSpoonNear),
        Clip(Ids.BigSpoonFarAnimation, OwnClips.BigSpoonFar),
        Clip(Ids.LittleSpoonNearAnimation, OwnClips.LittleSpoonNear),
        Clip(Ids.LittleSpoonFarAnimation, OwnClips.LittleSpoonFar),
    ];

    /// <summary>
    /// The animation file, marked for linking to every race.
    /// </summary>
    static FcsRecord File()
    {
        var file = new FcsRecord { StringId = Ids.CoupleClipFile, Flags = 0x10, Name = "RTW couple clips", RecordType = FcsRecordType.AnimationFile };
        file.Filenames["male animation"] = MaleFile;
        file.Filenames["female animation"] = FemaleFile;
        file.Bools[CoupleClipLinks.Key] = true;
        return file;
    }

    /// <summary>
    /// A clip a character holds whole-body and looped, never picked as an idle or a movement (category 0).
    /// </summary>
    static FcsRecord Clip(string id, string clip)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = clip, RecordType = FcsRecordType.Animation };
        record.Strings["anim name"] = clip;
        record.Strings["layer"] = "all";
        record.Bools["loop"] = true;
        record.Floats["play speed"] = 1;
        record.Ints["category"] = 0;
        return record;
    }
}
