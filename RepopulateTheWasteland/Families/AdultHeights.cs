using System.Collections.Concurrent;
using Meitou.Data;
using Meitou.Data.Characters;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The lowest Height each race's character editor allows a grown man or woman (its <c>editor limits</c> file), read once per race and sex.
/// </summary>
public static class AdultHeights
{
    /// <summary>
    /// The lowest editor Height by race id and whether female, null when the race or its limits can't be read (no install found, a race
    /// without limits): then no body counts as small.
    /// </summary>
    public static Func<string, bool, float?> Of(GameDatabase data, string modFolder)
    {
        if (CoupleClipLinks.InstallOf(modFolder) is not { } install) return (_, _) => null;

        var read = new ConcurrentDictionary<(string, bool), float?>();
        return (raceId, female) => read.GetOrAdd((raceId, female), key => Lowest(data, install.Root, key.Item1, key.Item2));
    }

    /// <summary>
    /// The <c>min</c> of the race's Height slider for the sex, null when there is none.
    /// </summary>
    static float? Lowest(GameDatabase data, string installRoot, string raceId, bool female)
    {
        if (data.Find(raceId) is not { } race) return null;

        try
        {
            var limits = CharacterDraft.ReadLimits(data, installRoot, race, female);
            return limits?.Ranges.FirstOrDefault(r => r.Target is null && r.Name == Inheritance.HeightSlider)?.Min;
        }
        catch (Exception)
        {
            // A broken limits file is no reason to stop a family check.
            return null;
        }
    }
}
