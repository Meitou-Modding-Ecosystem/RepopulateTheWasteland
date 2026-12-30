namespace RepopulateTheWasteland.Families;

/// <summary>
/// The player's choice for one race (docs/repopulate-the-wasteland.md "Races"): whether it has children and what its men and women can do, each
/// null for what the race's keys, a code mod or the default say.
/// </summary>
public sealed record RaceChoice(bool? Children, bool? MaleSires, bool? MaleBirths, bool? FemaleSires, bool? FemaleBirths)
{
    /// <summary>
    /// No choice: everything as the race says.
    /// </summary>
    public static readonly RaceChoice None = new(null, null, null, null, null);

    /// <summary>
    /// Whether nothing is chosen.
    /// </summary>
    public bool IsNone => this == None;

    /// <summary>
    /// <paramref name="race"/> with the chosen roles on top.
    /// </summary>
    public RaceOffspring Apply(RaceOffspring race) => race with
    {
        Male = Role(race.Male, MaleSires, MaleBirths),
        Female = Role(race.Female, FemaleSires, FemaleBirths),
    };

    /// <summary>
    /// <paramref name="role"/> with each chosen flag set or cleared.
    /// </summary>
    static OffspringRole Role(OffspringRole role, bool? sires, bool? births)
    {
        if (sires is { } s) role = s ? role | OffspringRole.Sire : role & ~OffspringRole.Sire;
        if (births is { } b) role = b ? role | OffspringRole.Birth : role & ~OffspringRole.Birth;
        return role;
    }
}

/// <summary>
/// The player's choices for races, kept as text in <see cref="FamilySettings.RaceChoices"/> so they hold in every save: one entry per race,
/// <c>&lt;race id&gt;=&lt;children&gt;&lt;men sire&gt;&lt;men carry&gt;&lt;women sire&gt;&lt;women carry&gt;</c>, each <c>d</c> (as the race
/// says), <c>y</c> or <c>n</c>, entries split by <c>;</c>.
/// </summary>
public sealed class RaceChoices
{
    /// <summary>
    /// The choices by RACE string id; races with no choice are left out.
    /// </summary>
    readonly Dictionary<string, RaceChoice> _choices;

    RaceChoices(Dictionary<string, RaceChoice> choices) => _choices = choices;

    /// <summary>
    /// No choices.
    /// </summary>
    public static readonly RaceChoices None = new(new Dictionary<string, RaceChoice>(StringComparer.Ordinal));

    /// <summary>
    /// The choice for <paramref name="race"/>.
    /// </summary>
    public RaceChoice Of(string race) => _choices.GetValueOrDefault(race) ?? RaceChoice.None;

    /// <summary>
    /// The races with a choice.
    /// </summary>
    public int Count => _choices.Count;

    /// <summary>
    /// These choices with <paramref name="race"/>'s set to <paramref name="choice"/>.
    /// </summary>
    public RaceChoices With(string race, RaceChoice choice)
    {
        var copy = new Dictionary<string, RaceChoice>(_choices, StringComparer.Ordinal);
        if (choice.IsNone) copy.Remove(race);
        else copy[race] = choice;
        return new RaceChoices(copy);
    }

    /// <summary>
    /// The choices in <paramref name="text"/>; an entry it can't read is ignored.
    /// </summary>
    public static RaceChoices Parse(string? text)
    {
        var choices = new Dictionary<string, RaceChoice>(StringComparer.Ordinal);
        foreach (string part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int at = part.LastIndexOf('=');
            if (at <= 0 || part.Length - at - 1 != 5) continue;

            string flags = part[(at + 1)..];
            if (flags.Any(c => c is not ('d' or 'y' or 'n'))) continue;

            var choice = new RaceChoice(Flag(flags[0]), Flag(flags[1]), Flag(flags[2]), Flag(flags[3]), Flag(flags[4]));
            if (!choice.IsNone) choices[part[..at]] = choice;
        }

        return new RaceChoices(choices);
    }

    /// <summary>
    /// These choices as text, by race id.
    /// </summary>
    public string Format() => string.Join(';', _choices
        .OrderBy(c => c.Key, StringComparer.Ordinal)
        .Select(c => c.Key + "=" + Letter(c.Value.Children) + Letter(c.Value.MaleSires) + Letter(c.Value.MaleBirths)
            + Letter(c.Value.FemaleSires) + Letter(c.Value.FemaleBirths)));

    static bool? Flag(char letter) => letter switch { 'y' => true, 'n' => false, _ => null };

    static char Letter(bool? flag) => flag switch { true => 'y', false => 'n', null => 'd' };
}
