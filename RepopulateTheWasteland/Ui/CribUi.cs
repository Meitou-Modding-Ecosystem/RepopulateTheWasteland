using GutenStructure.Localisation;
using Meitou.Game.Ui;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The babies' interface (docs/repopulate-the-wasteland.md "Babies"): a crib's right-click row (age its baby up), the bars under a crib's Condition about the baby in it, and a Baby item's tooltip lines. Host thread; reads only the nursery's published
/// <see cref="NurseryView"/>.
/// </summary>
public sealed class CribUi(Func<FamilySystem?> system) : IUiExtension
{
    public string Id => "families-cribs";

    public void Register(UiRegistration registration)
    {
        registration.AddMenuVerbs(Verbs);
        registration.AddBuildingRows(Bars);
        registration.AddItemTooltipLines(Tooltip);
    }

    /// <summary>
    /// What the interface reads now.
    /// </summary>
    NurseryView View => system()?.Nursery.View ?? NurseryView.Empty;

    /// <summary>
    /// A crib's row: with a baby in it, age up.
    /// </summary>
    IEnumerable<UiMenuVerb> Verbs(UiMenuTargetContext ctx)
    {
        if (ctx.Target is not { Kind: UiMenuTargetKind.Building, Id: { } site } || !Ids.IsCrib(ctx.Target.Record) || ctx.Selected.Count == 0) return [];

        return CribRows.For(View, site, ctx.Selected)
            .Select(row => new UiMenuVerb(row.Caption, () => ctx.Enqueue(new CribCommand(row.Who, site, row.Action, row.Baby) { Tick = ctx.Tick }))
            {
                Unavailable = row.Unavailable,
            })
            .ToArray();
    }

    /// <summary>
    /// A crib's bars about the baby in it (none while it is empty).
    /// </summary>
    IEnumerable<UiBuildingRow> Bars(UiBuildingContext ctx)
    {
        if (ctx.Building is not { SiteId: { } site } || !Ids.IsCrib(ctx.Building.Record) || !View.Cribs.TryGetValue(site, out var crib)) return [];

        return CribRows.Bars(crib.Baby).Select(bar => new UiBuildingRow(bar.Name, bar.Fraction, bar.Value));
    }

    /// <summary>
    /// A Baby item's lines: whose baby it is and when it is ready to age up.
    /// </summary>
    IEnumerable<UiItemTooltipLine> Tooltip(UiItemTooltipContext item)
    {
        if (!Babies.Holds(item.Record) || Babies.Key(item.ModTag) is not { } key || !View.All.TryGetValue(key, out var baby)) return [];

        return CribRows.Tooltip(baby).Select(line => new UiItemTooltipLine(line.Label, line.Value));
    }
}

/// <summary>
/// A crib row before it becomes a menu row: its caption, who does it, what and for which baby, and whether it can be done now.
/// </summary>
public sealed record CribRow(string Caption, Meitou.Simulation.CharacterId Who, CribAction Action, ulong Baby, bool Unavailable);

/// <summary>
/// What the crib's rows and the Baby item's tooltip say, from the published view alone (so tests can check them without the interface).
/// </summary>
public static class CribRows
{
    /// <summary>
    /// The rows of crib <paramref name="site"/> for the selection: with a baby in it, Age up (unavailable until the baby is ready), done by the
    /// first selected character; none while it is empty. The baby goes in and out through the crib's inventory window.
    /// </summary>
    public static IReadOnlyList<CribRow> For(NurseryView view, string site, IReadOnlyList<Meitou.Simulation.CharacterId> selected)
    {
        if (!view.Cribs.TryGetValue(site, out var crib)) return [];

        var baby = crib.Baby;
        return [new CribRow(UntilReady(ModText.Get("Age up the baby"), baby), selected[0], CribAction.AgeUp, baby.Key, !baby.Ready)];
    }

    /// <summary>
    /// <paramref name="caption"/> with the days left while <paramref name="baby"/> is not ready to age up.
    /// </summary>
    static string UntilReady(string caption, BabyView baby) =>
        baby.Ready ? caption : ModText.Format("{1} ({2})", caption, Words.DaysLeft(baby.DaysLeft));

    /// <summary>
    /// The Baby item's tooltip lines (label, value): the parents, ready or the days left, and how fed it is.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> Tooltip(BabyView baby) =>
    [
        (ModText.Get("Baby of"), ModText.Format("{1} and {2}", baby.BirthParent, baby.OtherParent)),
        (ModText.Get("Ready to age up"), ReadyValue(baby)),
        (ModText.Get("Fed"), FedValue(baby)),
    ];

    /// <summary>
    /// A crib's bars about its baby (name, fill, value): whose baby it is, the race it will grow up as when known, its age, and whether it is
    /// ready to age up, the last two filling as it gets ready, and how fed it is. Every text is in the name: the panel's value column is too narrow for words.
    /// </summary>
    public static IReadOnlyList<(string Name, float Fraction, string Value)> Bars(BabyView baby)
    {
        var bars = new List<(string, float, string)> { (ModText.Format("Baby of {1} and {2}", baby.BirthParent, baby.OtherParent), 1, "") };
        if (baby.Race.Length > 0) bars.Add((ModText.Format("Race: {1}", baby.Race), 1, ""));
        bars.Add((ModText.Format("Age: {1}", Words.Days(baby.DaysOld)), baby.Grown, ""));
        bars.Add((ModText.Format("Ready to age up: {1}", ReadyValue(baby)), baby.Grown, ""));
        bars.Add((ModText.Format("Fed: {1}", FedValue(baby)), baby.Fed, ""));
        return bars;
    }

    /// <summary>
    /// How full the baby's belly is as a percentage, or that it is hungry and not growing.
    /// </summary>
    static string FedValue(BabyView baby) =>
        baby.Hungry ? ModText.Get("hungry, not growing") : ModText.Format("{1}%", (int)Math.Round(baby.Fed * 100));

    /// <summary>
    /// "yes" once the baby is ready to age up, else the days left.
    /// </summary>
    static string ReadyValue(BabyView baby) => baby.Ready ? Words.YesNo(true) : Words.DaysLeft(baby.DaysLeft);
}
