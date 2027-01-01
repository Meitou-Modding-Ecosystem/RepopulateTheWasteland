using Meitou.Modding;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The tee-up debug row's request: the next time <paramref name="Source"/> happens between <paramref name="Who"/> and the squadmate called
/// <paramref name="Name"/> (<see cref="BondSource.None"/>: any trigger), they get its bond day and talk at once. With <paramref name="Remark"/>
/// the pair is a couple readied for the close remark instead (<see cref="BondTeeUp"/>).
/// </summary>
public sealed record BondTeeUpCommand(CharacterId Who, BondSource Source, string Name, bool Remark = false) : SimCommand;

/// <summary>
/// Forgets every tee-up (the clear row).
/// </summary>
public sealed record BondTeeUpClearCommand : SimCommand;

/// <summary>
/// Teed-up pairs (docs/repopulate-the-wasteland.md "Debug rows"): a pair armed for one trigger gets its bond day the next time the trigger really
/// happens between them, whatever the pace (the day's ready roll, one bond day a day), and then talks as soon as both are near and calm: a
/// couple's next beat when its trigger matches (<see cref="BeatTrigger"/>), else a chat that suits their level, skipping the hours between chats,
/// the day's count, the Together wait and encouragement's held slots. Nothing is faked: the trigger must happen. A couple can instead be readied
/// for the close remark (<see cref="CloseRemarks"/>): one of them says it at their next Together moment whatever the daily chance, as long as
/// the other is courting someone. Debug only, not saved.
/// </summary>
public sealed class BondTeeUp
{
    /// <summary>
    /// The trigger each armed pair waits for (<see cref="BondSource.None"/>: any).
    /// </summary>
    readonly SortedDictionary<(ulong, ulong), BondSource> _armed = [];

    /// <summary>
    /// The armed pairs and their triggers, in pair order.
    /// </summary>
    public IReadOnlyDictionary<(ulong, ulong), BondSource> Armed => _armed;

    /// <summary>
    /// Arms the pair for <paramref name="source"/>, replacing what it waited for.
    /// </summary>
    public void Arm(LastingId a, LastingId b, BondSource source) => _armed[BondBook.Key(a, b)] = source;

    /// <summary>
    /// Forgets every tee-up.
    /// </summary>
    public void Clear() => _armed.Clear();

    /// <summary>
    /// The armed pairs among <paramref name="happened"/> (this check's triggers, each pair with what happened between them), each once with the
    /// first trigger it waited for, disarming them.
    /// </summary>
    public List<(LastingId A, LastingId B, BondSource Source)> Fire(IEnumerable<(LastingId A, LastingId B, BondSource Source)> happened)
    {
        var fired = new List<(LastingId, LastingId, BondSource)>();
        foreach (var (a, b, source) in happened)
        {
            var key = BondBook.Key(a, b);
            if (!_armed.TryGetValue(key, out var wanted) || wanted != BondSource.None && wanted != source) continue;

            _armed.Remove(key);
            fired.Add((a, b, source));
        }

        return fired;
    }

    /// <summary>
    /// The arc beat trigger a bond trigger readies for a couple: a fight its Fight beat, first aid its Downed beat, resting or sleeping its Bed
    /// beat, arriving in a town its Town beat; null for the rest (they ready a chat).
    /// </summary>
    public static string? BeatTrigger(BondSource source) => source switch
    {
        BondSource.Fight => "Fight",
        BondSource.FirstAid => "Downed",
        BondSource.Rest => "Bed",
        BondSource.Town => "Town",
        _ => null,
    };

    /// <summary>
    /// The trigger a word names (any case): fight or combat, aid or firstaid (first aid), train or training, rest, sleep or sleeping, town, bath,
    /// meal or eat, any; null for none.
    /// </summary>
    public static BondSource? TriggerOf(string word) => word.Trim().ToLowerInvariant() switch
    {
        "fight" or "combat" => BondSource.Fight,
        "aid" or "firstaid" or "first-aid" or "heal" => BondSource.FirstAid,
        "train" or "training" => BondSource.Training,
        "rest" or "sleep" or "sleeping" => BondSource.Rest,
        "town" => BondSource.Town,
        "bath" => BondSource.Bath,
        "meal" or "eat" => BondSource.Meal,
        "any" => BondSource.None,
        _ => null,
    };

    /// <summary>
    /// The tee-up row's field: a trigger and a squadmate's name, the trigger first or last ("fight Ana", "Ana first aid"); null without both.
    /// "first aid" may be two words. The trigger <c>close</c> (or <c>remark</c>) readies the close remark: its source is null.
    /// </summary>
    public static (BondSource? Source, string Name)? Parse(string field)
    {
        string[] words = field.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length < 2 || words.Length == 2 && IsFirstAid(words[0], words[1])) return null;

        if (IsRemark(words[0])) return (null, string.Join(' ', words[1..]));
        if (IsRemark(words[^1])) return (null, string.Join(' ', words[..^1]));

        if (words.Length >= 3 && IsFirstAid(words[0], words[1])) return (BondSource.FirstAid, string.Join(' ', words[2..]));
        if (words.Length >= 3 && IsFirstAid(words[^2], words[^1])) return (BondSource.FirstAid, string.Join(' ', words[..^2]));
        if (TriggerOf(words[0]) is { } first) return (first, string.Join(' ', words[1..]));
        if (TriggerOf(words[^1]) is { } last) return (last, string.Join(' ', words[..^1]));

        return null;
    }

    /// <summary>
    /// What a trigger reads as in the debug rows' replies.
    /// </summary>
    public static string Name(BondSource source) => source switch
    {
        BondSource.None => "any trigger",
        BondSource.FirstAid => "first aid",
        BondSource.Rest => "rest or sleep",
        BondSource.Town => "arriving in a town",
        _ => source.ToString().ToLowerInvariant(),
    };

    static bool IsRemark(string word) =>
        string.Equals(word, "close", StringComparison.OrdinalIgnoreCase) || string.Equals(word, "remark", StringComparison.OrdinalIgnoreCase);

    static bool IsFirstAid(string a, string b) =>
        string.Equals(a, "first", StringComparison.OrdinalIgnoreCase) && string.Equals(b, "aid", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// The tee-up rows (F10, docs/repopulate-the-wasteland.md "Debug rows"): "Bonds: tee up (trigger name)" and "Bonds: clear tee-ups".
/// </summary>
public static class BondTeeUpDebug
{
    /// <summary>
    /// Adds the rows.
    /// </summary>
    public static void Add(ModContext context)
    {
        context.AddDebugCommand("Bonds: tee up (trigger name)", Run, hasField: true);
        context.AddDebugCommand("Bonds: clear tee-ups", c =>
        {
            c.Enqueue(new BondTeeUpClearCommand { Tick = c.Tick });
            return "Sent.";
        });
    }

    /// <summary>
    /// Queues the tee-up for the first selected character.
    /// </summary>
    static string Run(DebugCommandContext c)
    {
        if (c.Selected.Count == 0) return "Select a character first.";
        if (BondTeeUp.Parse(c.Field) is not { } args)
            return "Type a trigger and a squadmate's name, e.g. fight Ana. Triggers: fight, first aid, training, sleep, town, bath, meal, any, close.";

        var command = new BondTeeUpCommand(c.Selected[0], args.Source ?? BondSource.None, args.Name, args.Source is null) { Tick = c.Tick };
        c.Enqueue(command);
        return "Sent.";
    }
}
