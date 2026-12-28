using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The babies' interface (docs/repopulate-the-wasteland.md "Babies"): a crib's right-click rows and panel buttons (put a carried baby in, take
/// the baby out, age it up), the crib panel's bars with the baby's details, a Baby item's tooltip lines, and the baby drawn lying in its crib.
/// Host thread; reads only the nursery's published <see cref="NurseryView"/>.
/// </summary>
public sealed class CribUi(Func<FamilySystem?> system) : IUiExtension
{
    public string Id => "families-cribs";

    /// <summary>
    /// The Baby item's mesh, drawn in a crib that holds a baby (null: none is drawn).
    /// </summary>
    public string? BabyMesh { get; init; }

    public void Register(UiRegistration registration)
    {
        registration.AddMenuVerbs(Verbs);
        registration.AddBuildingActions(Actions);
        registration.AddBuildingRows(Rows);
        registration.AddItemTooltipLines(Tooltip);
    }

    /// <summary>
    /// What the interface reads now.
    /// </summary>
    NurseryView View => system()?.Nursery.View ?? NurseryView.Empty;

    /// <summary>
    /// A crib's right-click rows for the selection (<see cref="CribRows.For"/>).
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
    /// The selected crib's panel buttons: its right-click rows that can be done now, for the selected player characters (the first selected
    /// first).
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext ctx)
    {
        if (ctx.Building is not { Owned: true, Record: Ids.Crib, SiteId: { } site }) return [];

        var selected = ctx.Snapshot.Characters.Where(c => c.Selected).OrderByDescending(c => c.FirstSelected).Select(c => c.Id).ToArray();
        if (selected.Length == 0) return [];

        return CribRows.For(View, site, selected)
            .Where(row => !row.Unavailable)
            .Select(row => new UiBuildingAction(row.Caption, null,
                () => ctx.Enqueue(new CribCommand(row.Who, site, row.Action, row.Baby) { Tick = ctx.Tick })))
            .ToArray();
    }

    /// <summary>
    /// The selected crib's bars under its Condition: the baby's details, or that it is empty.
    /// </summary>
    IEnumerable<UiBuildingRow> Rows(UiBuildingContext ctx)
    {
        if (ctx.Building is not { Record: Ids.Crib, SiteId: { } site }) return [];

        return CribRows.Panel(View.Cribs.GetValueOrDefault(site)).Select(bar => new UiBuildingRow(bar.Name, bar.Fraction, bar.Value));
    }

    /// <summary>
    /// A Baby item's lines: whose baby it is and when it can stand up.
    /// </summary>
    IEnumerable<UiItemTooltipLine> Tooltip(UiItemTooltipContext item)
    {
        if (!Babies.Holds(item.Record) || Babies.Key(item.ModTag) is not { } key || !View.All.TryGetValue(key, out var baby)) return [];

        return CribRows.Tooltip(baby).Select(line => new UiItemTooltipLine(line.Label, line.Value));
    }

    /// <summary>
    /// Draws each crib's baby lying on its mattress, unless the crib stands on a floor above the one the interior view shows (once a frame).
    /// </summary>
    public void Draw(ModFrame frame, ModMeshes meshes)
    {
        if (BabyMesh is null) return;

        foreach (var (site, place) in View.Places)
        {
            if (frame.InteriorAt(place.At) is { } inside && frame.ShownFloors.TryGetValue(inside.Building, out int shown) && inside.Floor > shown) continue;

            meshes.Draw("crib-baby." + site, [new ModMesh(BabyMesh, CribRows.Lying(place))]);
        }
    }
}

/// <summary>
/// A crib row before it becomes a menu row: its caption, who does it, what and for which baby, and whether it can be done now.
/// </summary>
public sealed record CribRow(string Caption, Meitou.Simulation.CharacterId Who, CribAction Action, ulong Baby, bool Unavailable);

/// <summary>
/// What the crib's rows, its panel and the Baby item's tooltip say, from the published view alone (so tests can check them without the
/// interface), and where a crib's baby lies.
/// </summary>
public static class CribRows
{
    /// <summary>
    /// World units (0.1 m) from a crib's floor to the top of its mattress, where its baby lies (the crib model's mattress, 0.56 m up).
    /// </summary>
    public const float Mattress = 5.7f;

    /// <summary>
    /// The rows of crib <paramref name="site"/> for the selection: with a baby in it, age up (unavailable until the baby is old enough) then take
    /// out (the first selected character does them); empty, a put-in row per baby the first selected character who carries one has, at any age.
    /// </summary>
    public static IReadOnlyList<CribRow> For(NurseryView view, string site, IReadOnlyList<Meitou.Simulation.CharacterId> selected)
    {
        if (view.Cribs.TryGetValue(site, out var inCrib))
        {
            string ageUp = ModText.Get("Age up the baby");
            return
            [
                new CribRow(inCrib.Ready ? ageUp : ModText.Format("{1} ({2})", ageUp, Words.DaysLeft(inCrib.DaysLeft)), selected[0], CribAction.AgeUp,
                    inCrib.Key, !inCrib.Ready),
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
    static string PutInCaption(BabyView baby, bool named) =>
        named
            ? ModText.Format("Put the baby of {1} and {2} in the crib", baby.BirthParent, baby.OtherParent)
            : ModText.Get("Put the baby in the crib");

    /// <summary>
    /// The Baby item's tooltip lines (label, value): the parents, and yes or the days left until it can stand up.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> Tooltip(BabyView baby) =>
    [
        (ModText.Get("Baby of"), ModText.Format("{1} and {2}", baby.BirthParent, baby.OtherParent)),
        (ModText.Get("Ready to stand up"), baby.Ready ? Words.YesNo(true) : Words.DaysLeft(baby.DaysLeft)),
    ];

    /// <summary>
    /// The crib panel's bars (name, fill, value) for the baby in it: its parents, its race, its age and how far it is toward standing up, each
    /// said in the bar's name (the value column is too narrow for words); one empty bar for an empty crib.
    /// </summary>
    public static IReadOnlyList<(string Name, float Fraction, string Value)> Panel(BabyView? baby)
    {
        if (baby is null) return [(ModText.Get("No baby"), 0, "")];

        var bars = new List<(string, float, string)> { (ModText.Format("Baby of {1} and {2}", baby.BirthParent, baby.OtherParent), 1, "") };
        if (baby.Race.Length > 0) bars.Add((baby.Race, 1, ""));
        bars.Add((ModText.Format("Age: {1}", Days(baby.Days)), baby.Grown, ""));
        bars.Add((baby.Ready ? ModText.Get("Ready to stand up") : ModText.Format("Stands up in {1}", Days(baby.DaysLeft)), baby.Grown, ""));
        return bars;
    }

    /// <summary>
    /// A number of days in words.
    /// </summary>
    static string Days(int days) => days == 1 ? ModText.Get("1 day") : ModText.Format("{1} days", days);

    /// <summary>
    /// Where a crib's baby is drawn: on the mattress, turned with the crib.
    /// </summary>
    public static Matrix4x4 Lying(CribPlace crib) =>
        Matrix4x4.CreateFromQuaternion(crib.Turn) * Matrix4x4.CreateTranslation(crib.At + Vector3.Transform(new Vector3(0, Mattress, 0), crib.Turn));
}
