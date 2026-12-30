using System.Globalization;
using Meitou.Modding;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The debug rows (F10) that speed up testing pregnancies and children (docs/repopulate-the-wasteland.md "Debug rows"). Each acts on the selected
/// characters; the family system posts what happened.
/// </summary>
public static class DebugRows
{
    /// <summary>
    /// Days a row with a field moves on when the field is empty.
    /// </summary>
    public const double DefaultDays = 1;

    /// <summary>
    /// Adds the rows.
    /// </summary>
    public static void Add(ModContext context)
    {
        context.AddDebugCommand("Families: make pregnant", c => Send(c, DebugAction.Conceive, 0));
        context.AddDebugCommand("Families: new night now", c => Send(c, DebugAction.NewNight, 0));
        context.AddDebugCommand("Families: advance pregnancy (days)", c => Send(c, DebugAction.Advance, Days(c.Field)), hasField: true);
        context.AddDebugCommand("Families: give birth now", c => Send(c, DebugAction.Birth, 0));
        context.AddDebugCommand("Families: baby ready for a crib", c => Send(c, DebugAction.BabyReady, 0));
        context.AddDebugCommand("Families: grow child (days)", c => Send(c, DebugAction.Grow, Days(c.Field)), hasField: true);
        context.AddDebugCommand("Families: end wait after birth", c => Send(c, DebugAction.EndWait, 0));
        context.AddDebugCommand("Families: show full belly (test)", c => Send(c, DebugAction.Belly, 0));
        context.AddDebugCommand("Families: look experiment (variant@progress)", c => Send(c, DebugAction.Experiment, 0, c.Field), hasField: true);
        context.AddDebugCommand("Families: look experiment off", c => Send(c, DebugAction.ExperimentOff, 0));
        context.AddDebugCommand("Families: look experiment (log sliders)", c => Send(c, DebugAction.ExperimentDump, 0));
    }

    /// <summary>
    /// Queues the row's command for each selected character.
    /// </summary>
    static string Send(DebugCommandContext c, DebugAction action, double days, string text = "")
    {
        if (c.Selected.Count == 0) return "Select a character first.";

        foreach (var who in c.Selected) c.Enqueue(new DebugCommand(who, action, days, text) { Tick = c.Tick });
        return action is DebugAction.Advance or DebugAction.Grow ? $"Sent: {days:0.#} days." : "Sent.";
    }

    /// <summary>
    /// The field's days: a positive number, else <see cref="DefaultDays"/>.
    /// </summary>
    public static double Days(string field) =>
        double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out double days) && days > 0 ? days : DefaultDays;
}
