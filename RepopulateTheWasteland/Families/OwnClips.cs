using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The clips the mod ships (<see cref="Records.CoupleClipRecords"/>, from the Kenshi Animations library under RTW names) and the couple animation
/// they make (docs/repopulate-the-wasteland.md "Couple animations", "Birth").
/// </summary>
public static class OwnClips
{
    /// <summary>
    /// Lying on the side holding the partner from behind, and lying on the side held from behind.
    /// </summary>
    public const string BigSpoon = "rtw_big_spoon", LittleSpoon = "rtw_little_spoon";

    /// <summary>
    /// Lying on the back in labor, a seamless loop.
    /// </summary>
    public const string Labor = "rtw_labor";

    /// <summary>
    /// The spooning couple animation, the one new couples start with: the one who sires is the big spoon, the one who births the little spoon.
    /// Its id is the one Kenshi Animations' spooning had, so couples' saved choices keep applying.
    /// </summary>
    public static readonly CoupleAnimation Spooning = new("rtw.spooning", "Spooning", BigSpoon, LittleSpoon) { Source = "Repopulate The Wasteland" };

    /// <summary>
    /// Whether a character can hold the clip <paramref name="clip"/>: an ANIMATION record named after it that the game's library keeps (category
    /// 0, not disabled). A clip only a technique names has one once the late data phase ran (<see cref="Records.HeldClipRecords"/>).
    /// </summary>
    public static bool Has(GameDatabase data, string clip) =>
        data.OfType(FcsRecordType.Animation).Any(r => r.BaseName == clip && !r.GetBool("disabled") && r.GetInt("category") == 0);
}
