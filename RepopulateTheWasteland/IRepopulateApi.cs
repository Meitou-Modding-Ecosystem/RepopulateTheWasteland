using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland;

/// <summary>
/// What other code mods register with Repopulate The Wasteland (docs/depending-on-repopulate-the-wasteland.md): reach it with
/// <c>c.Dependency&lt;IRepopulateApi&gt;("repopulate.the.wasteland")</c> in <c>Initialize</c>. A data mod registers a race through its RACE
/// record's <see cref="OffspringKeys"/> instead, with no code.
/// It never pairs characters or starts a pregnancy, and gets no call that does: only this mod's own rules start one, and never for a child.
/// </summary>
public interface IRepopulateApi
{
    /// <summary>
    /// Registers a race for children, or replaces its registration: what its men and women can do, and optionally the CHARACTER record its children
    /// are made from (a race registered here after the data phase has no child record of the mod's own: give one).
    /// </summary>
    void RegisterRace(RaceOffspring race);

    /// <summary>
    /// Adds a couple animation players can choose for a couple (or replaces one with the same id): two clips that fit together, the sire clip
    /// for the partner who sires and the birth clip for the one who births, played while they lie together in a bed that counts as a double bed.
    /// Each clip plays at its partner's use node, which on the Double Bed lies on the floor beside the mattress: a clip lines up with the mattress
    /// only when it carries the move onto it itself, or when its placement sets roots (on a Meitou that draws them). Measurements and a worked
    /// example: docs/depending-on-repopulate-the-wasteland.md "Lining clips up with the Double Bed". Its optional
    /// <see cref="CoupleAnimation.Sounds"/> play while it plays (docs "Sounds"); sounds that can't play are dropped with an error in the log.
    /// </summary>
    void AddCoupleAnimation(CoupleAnimation animation);

    /// <summary>
    /// Makes a bed count as a double bed by its BUILDING string id: a couple lying in it together tries for a child and plays its couple
    /// animation. A data mod sets <see cref="BedKeys.DoubleBed"/> on the record instead. The bed must hold two (<c>max operators</c> 2 and a
    /// use node per sleeper). Beds with the key are registered as shared furniture by this mod, so each sleeper takes a node of their own; a bed
    /// added here is not (this mod's <c>Initialize</c> has ended), so the caller registers it with <c>ModContext.SetFurnitureUse</c> itself.
    /// </summary>
    void AddDoubleBed(string building);

    /// <summary>
    /// Registers a bed's mattress frame (replacing its earlier one): a couple animation's placement gets both partners' spots in it
    /// (<see cref="CouplePlacement"/>). The Double Bed has one already, centred between its use nodes on the floor beside the mattress (not on
    /// the mattress: docs/depending-on-repopulate-the-wasteland.md "Bed frames").
    /// </summary>
    void AddBedFrame(BedFrame frame);

    /// <summary>
    /// Adds what a character may say to a partner who is courting someone else (or replaces one with the same id): once a game day each partner
    /// of a couple has a 1 in 2 chance to remark on it at their next moment together, picking one of this mod's own remark and those added here.
    /// In its lines <c>{1}</c> is the third character's name, <c>{2}</c> the partner's and <c>{3}</c> the one who noticed; give
    /// <see cref="CloseRemark.Translate"/> to put them in the game's language. It only speaks: it never pairs anyone or changes a bond.
    /// A remark with no id, no lines or a blank line is refused with an error in the log. docs/depending-on-repopulate-the-wasteland.md
    /// "Close remarks".
    /// </summary>
    void AddCloseRemark(CloseRemark remark);
}
