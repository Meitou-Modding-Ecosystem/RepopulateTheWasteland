using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The ANIMATION records that let a character hold a clip only a disabled COMBAT_TECHNIQUE names (docs/repopulate-the-wasteland.md "Couple
/// animations"). A clip a mod has a character play (the engine's <c>ModClip</c>) is found by the name of an ANIMATION record; Kenshi Animations
/// names each clip by a disabled technique only, so without these the couple and labor clips never play. Each record is named after its clip,
/// plays it on the whole body, loops, and is neither an idle nor a movement clip, so no selector of the game picks it.
/// </summary>
public static class HeldClipRecords
{
    /// <summary>
    /// The string id prefix of the records, before the technique's string id.
    /// </summary>
    public const string Prefix = "rtw held ";

    /// <summary>
    /// One record per clip of a disabled technique that no ANIMATION record is named after, in clip order.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var named = game.OfType(FcsRecordType.Animation).Select(r => r.BaseName).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. game.OfType(FcsRecordType.CombatTechnique)
                .Where(t => t.GetBool("disabled"))
                .Select(t => (Technique: t, Clip: t.GetString("anim name", "")))
                .Where(c => c.Clip.Length > 0 && !named.Contains(c.Clip))
                .DistinctBy(c => c.Clip, StringComparer.Ordinal)
                .OrderBy(c => c.Clip, StringComparer.Ordinal)
                .Select(c => Held(c.Technique, c.Clip)),
        ];
    }

    /// <summary>
    /// The ANIMATION record holding <paramref name="clip"/>.
    /// </summary>
    static FcsRecord Held(GameRecord technique, string clip)
    {
        var record = new FcsRecord { StringId = Prefix + technique.StringId, Flags = 0x10, Name = clip, RecordType = FcsRecordType.Animation };
        record.Strings["anim name"] = clip;
        record.Strings["layer"] = "all";
        record.Bools["loop"] = true;
        record.Floats["play speed"] = 1;
        record.Ints["category"] = 0;
        return record;
    }
}
