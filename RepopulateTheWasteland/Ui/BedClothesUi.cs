using GutenStructure.Localisation;
using Meitou.Game.Ui;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// A double bed's bed clothes buttons (docs/repopulate-the-wasteland.md "Bed clothes"): one opens or closes its bed clothes window, the other
/// switches whether its sleepers take everything off in bed. Esc closes the window.
/// </summary>
public sealed class BedClothesUi(Func<BedClothesSystem?> clothes, BedBook beds, BedClothesWindow window) : IUiExtension
{
    /// <summary>
    /// The buttons' place among the mods' building buttons: under the family planning board's.
    /// </summary>
    const int PanelPriority = 5;

    public string Id => RepopulateTheWastelandEntry.Id + ".bed-clothes";

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Actions);
        registration.AddKeyInput(Key);
    }

    /// <summary>
    /// The two buttons: none for another building or a bed the player does not own.
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.SiteId is not { } site || !beds.Has(building.Record) || clothes() is not { } system) return [];

        string open = window.Site == site ? ModText.Get("Close bed clothes") : ModText.Get("Bed clothes");
        bool underwear = system.View.Underwear.Contains(site);
        string toggle = underwear ? ModText.Get("Underwear in bed: on") : ModText.Get("Underwear in bed: off");
        return
        [
            new UiBuildingAction(open, ModText.Get("What each partner changes into in this bed."), () => window.Toggle(site)) { Priority = PanelPriority },
            new UiBuildingAction(toggle, ModText.Get("When on, partners take off everything the bed has no clothes for, down to their underwear."),
                () => context.Enqueue(new BedUnderwearCommand(site, !underwear) { Tick = context.Tick })) { Priority = PanelPriority },
        ];
    }

    /// <summary>
    /// Esc closes the window.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !window.IsOpen) return false;

        window.Close();
        return true;
    }
}
