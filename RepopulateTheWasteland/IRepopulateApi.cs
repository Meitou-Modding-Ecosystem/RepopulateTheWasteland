using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland;

/// <summary>
/// What other code mods register with Repopulate The Wasteland (docs/depending-on-repopulate-the-wasteland.md): reach it with
/// <c>c.Dependency&lt;IRepopulateApi&gt;("repopulate.the.wasteland")</c> in <c>Initialize</c>. A data mod registers a race through its RACE
/// record's <see cref="OffspringKeys"/> instead, with no code.
/// </summary>
public interface IRepopulateApi
{
    /// <summary>
    /// Registers a race for children, or replaces its registration: what its men and women can do, and optionally the CHARACTER record its children
    /// are made from (a race registered here after the data phase has no child record of the mod's own: give one).
    /// </summary>
    void RegisterRace(RaceOffspring race);

    /// <summary>
    /// Adds a couple animation players can choose for a couple (or replaces one with the same id): two clips, one per partner, played while they
    /// lie together in a Double Bed.
    /// </summary>
    void AddCoupleAnimation(CoupleAnimation animation);
}
