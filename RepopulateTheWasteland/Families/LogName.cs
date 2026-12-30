using System.Globalization;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// How the mod's log names a character: its name with its lasting id, so a log reads by who and still tells two of one name apart.
/// </summary>
public static class LogName
{
    /// <summary>
    /// "Name (id)" for a character in the world with a name, else the id alone (someone gone, or not loaded).
    /// </summary>
    public static string Of(World world, LastingId id)
    {
        string number = id.Value.ToString(CultureInfo.InvariantCulture);
        if (world.LastingIds.Find(id) is not { IsNone: false } who || !world.Characters.TryResolveNext(who, out int slot)) return number;

        return world.Characters.Cold(slot) is { Name.Length: > 0 } cold ? $"{cold.Name} ({number})" : number;
    }
}
