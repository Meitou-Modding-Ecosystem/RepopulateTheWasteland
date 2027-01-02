using System.Collections.Concurrent;
using Meitou.Data;
using Meitou.Data.Characters;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Each race's character editor limits (its <c>editor limits</c> file) for a man and a woman, read once per race and sex.
/// </summary>
public static class EditorLimits
{
    /// <summary>
    /// The limits by race id and whether female, null when the race or its limits can't be read (no install found, a race without limits, a
    /// broken file).
    /// </summary>
    public static Func<string, bool, AppearanceLimits?> Of(GameDatabase data, string modFolder)
    {
        if (CoupleClipLinks.InstallOf(modFolder) is not { } install) return (_, _) => null;

        var read = new ConcurrentDictionary<(string, bool), AppearanceLimits?>();
        return (raceId, female) => read.GetOrAdd((raceId, female), key => Read(data, install.Root, key.Item1, key.Item2));
    }

    /// <summary>
    /// The race's limits for the sex, null when there are none.
    /// </summary>
    static AppearanceLimits? Read(GameDatabase data, string installRoot, string raceId, bool female)
    {
        if (data.Find(raceId) is not { } race) return null;

        try
        {
            return CharacterDraft.ReadLimits(data, installRoot, race, female);
        }
        catch (Exception)
        {
            // A broken limits file is no reason to stop a family check.
            return null;
        }
    }
}
