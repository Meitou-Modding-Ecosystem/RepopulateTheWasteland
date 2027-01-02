using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The Family Planning Board's interface (docs/repopulate-the-wasteland.md "Family Planning Board"): its building panel buttons, one opening or
/// closing the board's window and under it My Lineage (the selected character's family tree), and Esc to close them.
/// </summary>
public sealed class BoardUi(Func<FamilySystem?> families, Func<BondSystem?> bonds, Func<LineageSystem?> lineage, ModContext context, GuideWindow guide)
    : IUiExtension
{
    /// <summary>
    /// The board's panel button's place among all mods' buttons (<c>UiBuildingAction.Priority</c>, higher shows higher up): above other mods'.
    /// </summary>
    const int PanelPriority = 10;

    /// <summary>
    /// The board's window.
    /// </summary>
    readonly BoardWindow _window = new(families, bonds, context) { OpenGuide = guide.Open };

    /// <summary>
    /// The My Lineage window.
    /// </summary>
    readonly LineageWindow _lineage = new(lineage, context);

    public string Id => RepopulateTheWastelandEntry.Id + ".board";

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Actions);
        registration.AddKeyInput(Key);
        _window.Register(registration);
        _lineage.Register(registration);
        FamilySettings.OpenAnimationsList = () => _window.Open(BoardWindow.Tab.Animations);
        FamilySettings.OpenRacesList = () => _window.Open(BoardWindow.Tab.Races);
    }

    /// <summary>
    /// The board's panel buttons: none for another building or one the player does not own.
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record is not { } record || !Ids.Boards.Contains(record) || families() is null) return [];

        string caption = _window.IsOpen ? ModText.Get("Close family planning") : ModText.Get("Family planning");
        var viewer = Selected(context.Snapshot);
        return
        [
            new UiBuildingAction(caption, ModText.Get("Who has grown close, the couples, and the family."), _window.Toggle) { Priority = PanelPriority },
            new UiBuildingAction(ModText.Get("My Lineage"), ModText.Get("The family tree of the selected character."), () => _lineage.Open(viewer))
            {
                Priority = PanelPriority - 1,
            },
        ];
    }

    /// <summary>
    /// The player character the player selected first, else any selected; none for none.
    /// </summary>
    static CharacterId Selected(WorldSnapshot snapshot)
    {
        var chosen = snapshot.Characters.Where(c => c.IsPlayer && c.Selected).ToList();
        return (chosen.FirstOrDefault(c => c.FirstSelected) ?? chosen.FirstOrDefault())?.Id ?? CharacterId.None;
    }

    /// <summary>
    /// Esc closes the lineage's title menu, else the lineage window, else the board's window.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || guide.IsOpen) return false;

        if (_lineage.IsOpen)
        {
            if (!_lineage.CloseMenu()) _lineage.Close();
            return true;
        }

        if (!_window.IsOpen) return false;

        _window.Close();
        return true;
    }
}
