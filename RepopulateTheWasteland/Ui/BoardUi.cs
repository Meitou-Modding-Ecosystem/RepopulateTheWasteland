using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The Family Planning Board's interface (docs/repopulate-the-wasteland.md "Family Planning Board"): its building panel button, which opens or
/// closes the board's window, and Esc to close it.
/// </summary>
public sealed class BoardUi(Func<FamilySystem?> families, Func<BondSystem?> bonds, ModContext context, GuideWindow guide) : IUiExtension
{
    /// <summary>
    /// The board's panel button's place among all mods' buttons (<c>UiBuildingAction.Priority</c>, higher shows higher up): above other mods'.
    /// </summary>
    const int PanelPriority = 10;

    /// <summary>
    /// The board's window.
    /// </summary>
    readonly BoardWindow _window = new(families, bonds, context) { OpenGuide = guide.Open };

    public string Id => RepopulateTheWastelandEntry.Id + ".board";

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Actions);
        registration.AddKeyInput(Key);
        _window.Register(registration);
        FamilySettings.OpenAnimationsList = () => _window.Open(BoardWindow.Tab.Animations);
        FamilySettings.OpenRacesList = () => _window.Open(BoardWindow.Tab.Races);
    }

    /// <summary>
    /// The board's panel button: none for another building or one the player does not own.
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record is not { } record || !Ids.Boards.Contains(record) || families() is null) return [];

        string caption = _window.IsOpen ? ModText.Get("Close family planning") : ModText.Get("Family planning");
        return [new UiBuildingAction(caption, ModText.Get("Who has grown close, the couples, and the family."), _window.Toggle) { Priority = PanelPriority }];
    }

    /// <summary>
    /// Esc closes the window.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !_window.IsOpen || guide.IsOpen) return false;

        _window.Close();
        return true;
    }
}
