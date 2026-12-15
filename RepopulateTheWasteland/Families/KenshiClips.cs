using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Clips of Kenshi Animations (KenshiRaces' <c>kenshi.animations</c>, 0.22.6 and later) the mod plays when they are in the data
/// (docs/repopulate-the-wasteland.md "Couple animations", "Birth"). Found by name: the mod never depends on Kenshi Animations, and without it
/// the couple sleeps as the game has them and labor keeps its lying-down placeholder.
/// </summary>
public static class KenshiClips
{
    /// <summary>
    /// Lying on the side holding the partner from behind, and lying on the side held from behind.
    /// </summary>
    public const string BigSpoon = "kr_big_spoon", LittleSpoon = "kr_little_spoon";

    /// <summary>
    /// Lying on the back in labor, a seamless loop.
    /// </summary>
    public const string Labor = "kr_labor";

    /// <summary>
    /// The spooning couple animation: the one who sires is the big spoon, the one who births the little spoon.
    /// </summary>
    public static readonly CoupleAnimation Spooning = new("rtw.spooning", "Spooning", BigSpoon, LittleSpoon);

    /// <summary>
    /// Whether the data has a clip named <paramref name="clip"/>: a COMBAT_TECHNIQUE or ANIMATION record playing it (Kenshi Animations names each
    /// clip by a disabled technique).
    /// </summary>
    public static bool Has(GameDatabase data, string clip) =>
        data.OfType(FcsRecordType.CombatTechnique).Any(r => r.GetString("anim name", "") == clip)
        || data.OfType(FcsRecordType.Animation).Any(r => r.GetString("anim name", "") == clip);
}
