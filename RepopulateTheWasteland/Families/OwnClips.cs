using System.Numerics;
using GutenStructure.Localisation;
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
    /// The spoons moved from the Double Bed's use nodes onto its mattress (tools/make-couple-clips.sh): played from the node nearer the mattress
    /// middle, and from the farther one. The nodes lie on the floor beside the bed, 7.95 and 16.35 units from the mattress middle toward a lying
    /// body's front; each variant lifts the body 5.3 onto the mattress, 1.5 toward the pillows, and across to 1.75 behind the mattress middle
    /// (the big spoon) or 1.75 in front of it (the little spoon).
    /// </summary>
    public const string BigSpoonNear = "rtw_big_spoon_near", BigSpoonFar = "rtw_big_spoon_far",
        LittleSpoonNear = "rtw_little_spoon_near", LittleSpoonFar = "rtw_little_spoon_far";

    /// <summary>
    /// Lying on the back in labor, a seamless loop.
    /// </summary>
    public const string Labor = "rtw_labor";

    /// <summary>
    /// The spooning couple animation, the one new couples start with: the one who sires is the big spoon, the one who births the little spoon.
    /// Its id is the one Kenshi Animations' spooning had, so couples' saved choices keep applying. On the Double Bed it plays the variants moved
    /// onto the mattress (<see cref="Place"/>); on other beds the spoons as they lie, at each partner's use node.
    /// </summary>
    public static readonly CoupleAnimation Spooning = new("rtw.spooning", ModText.Get("Spooning"), BigSpoon, LittleSpoon)
    {
        Source = "Repopulate The Wasteland",
        Place = Place,
    };

    /// <summary>
    /// Spooning's clips for a bed and pair: on the Double Bed with its frame, each spoon's variant for the node its player lies at, so the big
    /// spoon lies behind the little one on the mattress whichever node each took (the frame's centre lies between the nodes, so the node nearer
    /// the mattress middle is the one toward the frame's middle-ward side); elsewhere the plain spoons. With the parts swapped the big spoon goes
    /// to the one who births: the play names it first either way, as RTW trades the clips after placement.
    /// </summary>
    public static CouplePlay Place(CouplePlacement placement)
    {
        var plain = new CouplePlay(BigSpoon, LittleSpoon);
        if (placement.Building != Records.Ids.DoubleBed || placement.Frame is not { } frame) return plain;

        var (big, little) = placement.Swapped ? (placement.Birth, placement.Sire) : (placement.Sire, placement.Birth);
        if (big.InFrame is not { } bigSpot || little.InFrame is not { } littleSpot) return plain;

        float towardMiddle = Vector3.Dot(-frame.Centre, frame.Axes().Across);
        bool bigNear = (bigSpot.X - littleSpot.X) * towardMiddle > 0;
        return bigNear ? new CouplePlay(BigSpoonNear, LittleSpoonFar) : new CouplePlay(BigSpoonFar, LittleSpoonNear);
    }

    /// <summary>
    /// Whether a character can hold the clip <paramref name="clip"/>: an ANIMATION record named after it that the game's library keeps (category
    /// 0, not disabled). A clip only a technique names has one once the late data phase ran (<see cref="Records.HeldClipRecords"/>).
    /// </summary>
    public static bool Has(GameDatabase data, string clip) =>
        data.OfType(FcsRecordType.Animation).Any(r => r.BaseName == clip && !r.GetBool("disabled") && r.GetInt("category") == 0);
}
