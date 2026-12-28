using GutenStructure.Localisation;
using Meitou.Game.Ui;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The babies' interface (docs/repopulate-the-wasteland.md "Babies"): a crib's right-click rows (put a carried baby in, take the baby out, age it
/// up), the bars under a crib's Condition about the baby in it, and a Baby item's tooltip lines. Host thread; reads only the nursery's published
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
    /// A crib's rows: with a baby in it, age up and take out; empty, a row per baby the first selected character who carries one has.
    /// </summary>
    IEnumerable<UiMenuVerb> Verbs(UiMenuTargetContext ctx)
    {
        if (ctx.Target is not { Kind: UiMenuTargetKind.Building, Record: Ids.Crib, Id: { } site } || ctx.Selected.Count == 0) return [];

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
        if (ctx.Building is not { Record: Ids.Crib, SiteId: { } site } || !View.Cribs.TryGetValue(site, out var crib)) return [];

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
    /// The rows of crib <paramref name="site"/> for the selection: with a baby in it, age up (unavailable until the baby is ready) then take out,
    /// both done by the first selected character; empty, a put-in row per baby the first selected character who carries one has.
    /// </summary>
    public static IReadOnlyList<CribRow> For(NurseryView view, string site, IReadOnlyList<Meitou.Simulation.CharacterId> selected)
    {
        if (view.Cribs.TryGetValue(site, out var crib))
        {
            var inCrib = crib.Baby;
            return
            [
                new CribRow(UntilReady(ModText.Get("Age up the baby"), inCrib), selected[0], CribAction.AgeUp, inCrib.Key, !inCrib.Ready),
                new CribRow(ModText.Get("Take the baby out"), selected[0], CribAction.TakeOut, inCrib.Key, false),
            ];
        }

        var who = selected.FirstOrDefault(s => view.CarriedBy(s).Count > 0);
        var babies = view.CarriedBy(who);
        return [.. babies.Select(b => new CribRow(PutInCaption(b, babies.Count > 1), who, CribAction.PutIn, b.Key, false))];
    }

    /// <summary>
    /// The put-in row's caption, naming the parents when the character carries more than one baby.
    /// </summary>
    static string PutInCaption(BabyView baby, bool named) => named
        ? ModText.Format("Put the baby of {1} and {2} in the crib", baby.BirthParent, baby.OtherParent)
        : ModText.Get("Put the baby in the crib");

    /// <summary>
    /// <paramref name="caption"/> with the days left while <paramref name="baby"/> is not ready to age up.
    /// </summary>
    static string UntilReady(string caption, BabyView baby) =>
        baby.Ready ? caption : ModText.Format("{1} ({2})", caption, Words.DaysLeft(baby.DaysLeft));

    /// <summary>
    /// The Baby item's tooltip lines (label, value): the parents, and ready or the days left.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> Tooltip(BabyView baby) =>
    [
        (ModText.Get("Baby of"), ModText.Format("{1} and {2}", baby.BirthParent, baby.OtherParent)),
        (ModText.Get("Ready to age up"), ReadyValue(baby)),
    ];

    /// <summary>
    /// A crib's bars about its baby (name, fill, value): whose baby it is, the race it will grow up as when known, its age, and whether it is
    /// ready to age up, the last two filling as it gets ready.
    /// </summary>
    public static IReadOnlyList<(string Name, float Fraction, string Value)> Bars(BabyView baby)
    {
        var bars = new List<(string, float, string)> { (ModText.Format("Baby of {1} and {2}", baby.BirthParent, baby.OtherParent), 1, "") };
        if (baby.Race.Length > 0) bars.Add((ModText.Format("Race: {1}", baby.Race), 1, ""));
        bars.Add((ModText.Get("Age"), baby.Grown, Words.Days(baby.DaysOld)));
        bars.Add((ModText.Get("Ready to age up"), baby.Grown, ReadyValue(baby)));
        return bars;
    }

    /// <summary>
    /// "yes" once the baby is ready to age up, else the days left.
    /// </summary>
    static string ReadyValue(BabyView baby) => baby.Ready ? Words.YesNo(true) : Words.DaysLeft(baby.DaysLeft);
}
