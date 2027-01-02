using Meitou.Data.Characters;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The lowest Height each race's character editor allows a grown man or woman (its <c>editor limits</c> file).
/// </summary>
public static class AdultHeights
{
    /// <summary>
    /// The lowest editor Height by race id and whether female, null when the race's limits can't be read (<see cref="EditorLimits"/>): then no
    /// body counts as small.
    /// </summary>
    public static Func<string, bool, float?> Of(Func<string, bool, AppearanceLimits?> limits) =>
        (raceId, female) => limits(raceId, female)?.Ranges.FirstOrDefault(r => r.Target is null && r.Name == Inheritance.HeightSlider)?.Min;
}
