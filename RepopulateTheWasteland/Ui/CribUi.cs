using GutenStructure.Localisation;
using Meitou.Game.Ui;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The babies' interface (docs/repopulate-the-wasteland.md "Babies"): a crib's right-click rows (put a carried baby in, take the baby out, age it
/// up) and a Baby Carrier's tooltip lines. Host thread; reads only the nursery's published <see cref="NurseryView"/>.
/// </summary>
public sealed class CribUi(Func<FamilySystem?> system) : IUiExtension
{
    public string Id => "families-cribs";

    public void Register(UiRegistration registration)
    {
        registration.AddMenuVerbs(Verbs);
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
    /// A Baby Carrier's or a set-down baby's lines: whose baby it is and when it is ready for a crib.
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
/// What the crib's rows and the carrier's tooltip say, from the published view alone (so tests can check them without the interface).
/// </summary>
public static class CribRows
{
    /// <summary>
    /// The rows of crib <paramref name="site"/> for the selection: with a baby in it, age up then take out (the first selected character does
    /// them); empty, a put-in row per baby the first selected character who carries one has, unavailable until the baby is ready.
    /// </summary>
    public static IReadOnlyList<CribRow> For(NurseryView view, string site, IReadOnlyList<Meitou.Simulation.CharacterId> selected)
    {
        if (view.Cribs.TryGetValue(site, out var inCrib))
        {
            return
            [
                new CribRow(ModText.Get("Age up the baby"), selected[0], CribAction.AgeUp, inCrib.Key, false),
                new CribRow(ModText.Get("Take the baby out"), selected[0], CribAction.TakeOut, inCrib.Key, false),
            ];
        }

        var who = selected.FirstOrDefault(s => view.CarriedBy(s).Count > 0);
        var babies = view.CarriedBy(who);
        return [.. babies.Select(b => new CribRow(PutInCaption(b, babies.Count > 1), who, CribAction.PutIn, b.Key, !b.Ready))];
    }

    /// <summary>
    /// The put-in row's caption: naming the parents when the character carries more than one baby, and the days left while it is not ready.
    /// </summary>
    static string PutInCaption(BabyView baby, bool named)
    {
        string caption = named
            ? ModText.Format("Put the baby of {1} and {2} in the crib", baby.BirthParent, baby.OtherParent)
            : ModText.Get("Put the baby in the crib");
        return baby.Ready ? caption : ModText.Format("{1} ({2})", caption, Words.DaysLeft(baby.DaysLeft));
    }

    /// <summary>
    /// The carrier's tooltip lines (label, value): the parents, and ready or the days left.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> Tooltip(BabyView baby) =>
    [
        (ModText.Get("Baby of"), ModText.Format("{1} and {2}", baby.BirthParent, baby.OtherParent)),
        (ModText.Get("Ready for a crib"), baby.Ready ? Words.YesNo(true) : Words.DaysLeft(baby.DaysLeft)),
    ];
}
