using GutenStructure.Localisation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Labor before a birth (docs/repopulate-the-wasteland.md "Birth"): the carrier lies down for the setting's seconds of game time while the
/// interface flashes a gold notice, then the child comes. The lying pose is a placeholder: the engine's knocked-out pose (<c>sleeponfloor</c>),
/// kept by a knock-out that lasts the labor and <see cref="KoMargin"/>.
/// </summary>
public static class Labor
{
    /// <summary>
    /// Game seconds the knock-out outlasts the labor, so the carrier is still down at the check that brings the birth.
    /// </summary>
    public const float KoMargin = 3;

    /// <summary>
    /// Milliseconds of one flash of the notice, and how many of them it shows.
    /// </summary>
    public const long FlashMs = 1000, LitMs = 650;

    /// <summary>
    /// The ticks a labor of <paramref name="seconds"/> lasts at <paramref name="tickSeconds"/> a tick (0 for none).
    /// </summary>
    public static long Ticks(int seconds, float tickSeconds) =>
        seconds <= 0 || tickSeconds <= 0 ? 0 : (long)Math.Ceiling(seconds / (double)tickSeconds);

    /// <summary>
    /// Whether the flashing notice shows at <paramref name="ms"/> (any steady clock).
    /// </summary>
    public static bool Lit(long ms) => ((ms % FlashMs) + FlashMs) % FlashMs < LitMs;

    /// <summary>
    /// The notice for the characters in labor: "Miu is going into labor!", "Miu and Ana are going into labor!".
    /// </summary>
    public static string Notice(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => ModText.Format("{1} is going into labor!", names[0]),
        _ => ModText.Format("{1} and {2} are going into labor!", string.Join(", ", names.Take(names.Count - 1)), names[^1]),
    };
}
