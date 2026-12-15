using System.Globalization;
using Meitou.Modding;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// A debug row's request: add <paramref name="Points"/> bond days between <paramref name="Who"/> and the squadmate called
/// <paramref name="Name"/>.
/// </summary>
public sealed record BondDebugCommand(CharacterId Who, int Points, string Name) : SimCommand;

/// <summary>
/// The bonds' debug row (F10, docs/repopulate-the-wasteland.md "Debug rows"): "Bonds: add points (points name)".
/// </summary>
public static class BondDebug
{
    /// <summary>
    /// Adds the row.
    /// </summary>
    public static void Add(ModContext context) =>
        context.AddDebugCommand("Bonds: add points (points name)", Run, hasField: true);

    /// <summary>
    /// Queues the command for the first selected character.
    /// </summary>
    static string Run(DebugCommandContext c)
    {
        if (c.Selected.Count == 0) return "Select a character first.";
        if (Parse(c.Field) is not { } args) return "Type the points and a squadmate's name, e.g. 3 Ana.";

        c.Enqueue(new BondDebugCommand(c.Selected[0], args.Points, args.Name) { Tick = c.Tick });
        return "Sent.";
    }

    /// <summary>
    /// The field's points and name, the number first or last ("3 Ana", "Ana 3"); null without a whole number other than 0 or a name.
    /// </summary>
    public static (int Points, string Name)? Parse(string field)
    {
        string[] words = field.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length < 2) return null;

        if (Number(words[0]) is { } first) return (first, string.Join(' ', words[1..]));
        if (Number(words[^1]) is { } last) return (last, string.Join(' ', words[..^1]));

        return null;
    }

    /// <summary>
    /// The first of <paramref name="members"/> (in squad order) other than <paramref name="who"/> whose name is <paramref name="name"/>, ignoring
    /// case; null for none.
    /// </summary>
    public static CharacterId? FirstNamed(IEnumerable<(CharacterId Id, string Name)> members, CharacterId who, string name)
    {
        foreach (var (id, own) in members)
        {
            if (id != who && string.Equals(own.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) return id;
        }

        return null;
    }

    static int? Number(string word) =>
        int.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && n != 0 ? n : null;
}
