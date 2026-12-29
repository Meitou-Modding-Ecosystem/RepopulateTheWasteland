namespace RepopulateTheWasteland.Families;

/// <summary>
/// A pregnancy's stage: a third of its length each (decided).
/// </summary>
public enum Stage
{
    /// <summary>
    /// The first third.
    /// </summary>
    Early,

    /// <summary>
    /// The second third: athletics and strength -20%.
    /// </summary>
    Middle,

    /// <summary>
    /// The last third: athletics and strength -40%.
    /// </summary>
    Late,
}

/// <summary>
/// Pregnancy timing (docs/repopulate-the-wasteland.md "Pregnancy"): stages, days left and the penalties.
/// </summary>
public static class Stages
{
    /// <summary>
    /// The athletics and strength factor of each stage (decided: -20% from a third of the way in, -40% from two thirds).
    /// </summary>
    public const float MiddleFactor = 0.8f, LateFactor = 0.6f;

    /// <summary>
    /// How far along a pregnancy conceived at <paramref name="conceived"/> is at <paramref name="now"/>, 0 to 1 (game hours; length in days).
    /// </summary>
    public static double Progress(double conceived, double now, int lengthDays) =>
        Math.Clamp((now - conceived) / (Math.Max(1, lengthDays) * 24.0), 0, 1);

    /// <summary>
    /// The stage at <paramref name="progress"/>.
    /// </summary>
    public static Stage StageAt(double progress) => progress >= 2.0 / 3 ? Stage.Late : progress >= 1.0 / 3 ? Stage.Middle : Stage.Early;

    /// <summary>
    /// Whole game days left, rounded up (0 once due).
    /// </summary>
    public static int DaysLeft(double conceived, double now, int lengthDays) =>
        (int)Math.Ceiling(Math.Max(0, conceived + Math.Max(1, lengthDays) * 24.0 - now) / 24);

    /// <summary>
    /// Whether it is due.
    /// </summary>
    public static bool Due(double conceived, double now, int lengthDays) => now >= conceived + Math.Max(1, lengthDays) * 24.0;

    /// <summary>
    /// The athletics and strength factor at <paramref name="stage"/>.
    /// </summary>
    public static float Factor(Stage stage) => stage switch { Stage.Late => LateFactor, Stage.Middle => MiddleFactor, _ => 1 };
}

/// <summary>
/// Growing up (docs/repopulate-the-wasteland.md "Growing up"): body-part health from the newborn's share to full.
/// </summary>
public static class Growing
{
    /// <summary>
    /// The factor on each body part's maximum health at <paramref name="progress"/> (0 to 1) of growing up, rising evenly from
    /// <paramref name="newbornPercent"/> to 1.
    /// </summary>
    public static float HealthFactor(int newbornPercent, float progress)
    {
        float start = Math.Clamp(newbornPercent, 1, 100) / 100f;
        return start + (1 - start) * Math.Clamp(progress, 0, 1);
    }

    /// <summary>
    /// A growing child's part health after its factor goes from <paramref name="was"/> to <paramref name="now"/>, so the part keeps its share
    /// of its maximum (a wound stays the same share of it, and a healthy part grows with its maximum). With <paramref name="was"/> unknown (the
    /// child just stood up, or the game was just loaded) the health is only held to the maximum <paramref name="storedMax"/> x
    /// <paramref name="now"/>: the engine lowers a part's maximum but never its health. Health under 0 (a part down) is left as it is.
    /// </summary>
    public static float FleshAfter(float flesh, float storedMax, float? was, float now)
    {
        if (flesh <= 0) return flesh;
        if (was is not { } before || before <= 0) return Math.Min(flesh, storedMax * now);

        return flesh * (now / before);
    }
}
