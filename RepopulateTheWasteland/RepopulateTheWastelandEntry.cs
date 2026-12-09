using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json: adds its records in the data phase and registers what the mod runs (engine docs/modding.md
/// "Registration surface").
/// </summary>
public sealed class RepopulateTheWastelandEntry : IMod, IModDataPhase, IRepopulateApi
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "repopulate.the.wasteland";

    /// <summary>
    /// The registered races: the data's, then code mods'.
    /// </summary>
    RaceBook _races = new();

    /// <summary>
    /// The couple animations other mods added.
    /// </summary>
    readonly AnimationBook _animations = new();

    /// <summary>
    /// The system of the latest world.
    /// </summary>
    FamilySystem? _latest;

    /// <summary>
    /// Adds the Double Bed and registers the base game's playable races.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var bed = BedRecords.Build(context.Data);
        foreach (var record in bed) context.Apply(record);
        foreach (var record in RaceRecords.RegisterVanilla(context.Data)) context.Apply(record);

        context.Log(bed.Count > 0 ? "double bed added" : "double bed skipped: its model or the game Bed is missing");
    }

    /// <summary>
    /// Once every mod has registered its races in the data: a child record for each.
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var children = RaceRecords.Children(context.Data);
        foreach (var record in children) context.Apply(record);

        context.Log($"{children.Count} races can have children");
    }

    public void Initialize(ModContext context)
    {
        FamilySettings.Current = new FamilySettings();
        context.AddSettings(FamilySettings.Current);
        _races = RaceBook.FromData(context.Data);
        foreach (var effect in (Meitou.Simulation.Bodies.StatusEffect[])[FamilySystem.Pregnant, FamilySystem.PregnantMiddle, FamilySystem.PregnantLate])
            context.AddStatusEffect(effect);

        var purpose = context.RngPurpose;
        context.AddSystem("families", build => _latest = new FamilySystem(build.Data, build.Find<PopulationSystem>(), _races, _animations, purpose,
            context.Log), SystemAnchor.End);
        context.AddUi(new FamilyUi(() => _latest, context));
        context.AddDebugCommand("Families: couples and pregnancies", _ => _latest?.Describe() ?? "no world yet");
    }

    public void RegisterRace(RaceOffspring race) => _races.Register(race);

    public void AddCoupleAnimation(CoupleAnimation animation) => _animations.Register(animation);
}
