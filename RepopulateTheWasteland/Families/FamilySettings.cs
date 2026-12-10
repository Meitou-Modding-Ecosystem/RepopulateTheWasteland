using Meitou.Modding;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The player's settings (docs/repopulate-the-wasteland.md "Settings"), on the mod's row of the Settings screen. Defaults are the decided
/// numbers; systems read <see cref="Current"/>.
/// </summary>
public sealed class FamilySettings
{
    /// <summary>
    /// The settings in force: the registered object once the mod has loaded, defaults before (and in tests).
    /// </summary>
    public static FamilySettings Current { get; internal set; } = new();

    /// <summary>
    /// Whether couples conceive at all; pregnancies and children already under way go on either way.
    /// </summary>
    [Setting("Conception", Hint = "Off: no new pregnancies. Pregnancies and children already under way go on.")]
    public bool Conception { get; set; } = true;

    /// <summary>
    /// Whether Skeleton and Hive characters can have children (off by default).
    /// </summary>
    [Setting("Skeletons and Hive can have children", Hint = "Off: robots and hivers never have children.")]
    public bool SkeletonsAndHive { get; set; }

    /// <summary>
    /// Game days from conception to birth.
    /// </summary>
    [Setting("Pregnancy length (days)", Min = 1, Max = 90, Step = 1)]
    public int PregnancyDays { get; set; } = 18;

    /// <summary>
    /// Game days from birth to grown.
    /// </summary>
    [Setting("Growing up (days)", Min = 1, Max = 180, Step = 1)]
    public int GrowthDays { get; set; } = 30;

    /// <summary>
    /// Chance, in percent, that a trying couple conceives on a night they share a double bed.
    /// </summary>
    [Setting("Conception chance per night (%)", Min = 0, Max = 100, Step = 1)]
    public int ConceptionPercent { get; set; } = 10;

    /// <summary>
    /// Game days after a birth before either parent can conceive again.
    /// </summary>
    [Setting("Wait after a birth (days)", Min = 0, Max = 60, Step = 1)]
    public int WaitDays { get; set; } = 6;

    /// <summary>
    /// Whether pregnancy lowers athletics and strength (<see cref="Pregnancy"/> stages).
    /// </summary>
    [Setting("Pregnancy penalties", Hint = "Athletics and strength drop 20% from a third of the way in and 40% from two thirds.")]
    public bool Penalties { get; set; } = true;

    /// <summary>
    /// Whether a pregnant character shows a growing belly (<see cref="Families.Belly"/>).
    /// </summary>
    [Setting("Show the belly", Hint = "A growing belly from a sixth of the way in. Needs a Meitou with look bulges; otherwise nothing shows.")]
    public bool ShowBelly { get; set; } = true;

    /// <summary>
    /// A newborn's body-part health, in percent of an adult's, rising to full as it grows (100: children are as sturdy as adults).
    /// </summary>
    [Setting("Newborn health (%)", Hint = "Body-part health of a newborn, rising to full as the child grows.", Min = 10, Max = 100, Step = 5)]
    public int NewbornHealthPercent { get; set; } = 100;

    /// <summary>
    /// Game hours the birth parent rests (knocked out) after giving birth (0: none).
    /// </summary>
    [Setting("Rest after giving birth (hours)", Min = 0, Max = 24, Step = 1)]
    public int BirthRestHours { get; set; }
}
