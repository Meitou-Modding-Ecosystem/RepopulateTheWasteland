using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Guide;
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
    /// Logs an error to this mod's log, once <see cref="Initialize"/> has run.
    /// </summary>
    Action<string>? _log;

    /// <summary>
    /// The buildings that count as double beds: the data's, then code mods'.
    /// </summary>
    BedBook _beds = new();

    /// <summary>
    /// The latest world's bed clothes.
    /// </summary>
    BedClothesSystem? _clothes;

    /// <summary>
    /// The registered mattress frames: the Double Bed's, then code mods'.
    /// </summary>
    readonly BedFrameBook _frames = new();

    /// <summary>
    /// The system of the latest world.
    /// </summary>
    FamilySystem? _latest;

    /// <summary>
    /// The bond system of the latest world.
    /// </summary>
    BondSystem? _bonds;

    /// <summary>
    /// The My Lineage system of the latest world.
    /// </summary>
    LineageSystem? _lineage;

    /// <summary>
    /// What pairs say, read once.
    /// </summary>
    readonly BondLines _lines = BondLines.Embedded();

    /// <summary>
    /// What partners say of each other courting someone else: this mod's own and those other mods add.
    /// </summary>
    readonly RemarkBook _remarks = new();

    /// <summary>
    /// Adds the Double Bed, the board, the baby carrier and crib, the mod's own clips and registers the base game's playable races.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var bed = BedRecords.Build(context.Data);
        foreach (var record in bed) context.Apply(record);
        foreach (var record in BoardRecords.Translated(context.Data)) context.Apply(record);
        var childhood = ChildhoodRecords.Build(context.Data);
        foreach (var record in childhood) context.Apply(record);
        var food = FoodRecords.Build(context.Data);
        foreach (var record in food) context.Apply(record);
        var research = FamilyResearch.Build(context.Data, [.. bed, .. childhood, .. food]);
        foreach (var record in research) context.Apply(record);
        foreach (var record in RaceRecords.RegisterVanilla(context.Data)) context.Apply(record);
        foreach (var record in CoupleClipRecords.Build()) context.Apply(record);

        context.Log(bed.Count > 0 ? "double bed added" : "double bed skipped: its model or the game Bed is missing");
        context.Log(research.Count > 0
            ? $"family planning research teaches {string.Join(", ", research[0].References.Values.SelectMany(r => r).Select(r => r.TargetStringId))}"
            : "family planning research skipped: nothing to teach");
        context.Log($"childhood records: {string.Join(", ", childhood.Where(r => r.Flags == 0x10).Select(r => r.Name))}");
        context.Log($"baby food records: {string.Join(", ", food.Select(r => r.Flags == 0x10 ? r.Name : "+" + r.StringId))}");
    }

    /// <summary>
    /// Once every mod has added its races to the data: every playable race no key decided on registered (<see cref="RaceRecords.RegisterDefaults"/>),
    /// a child record for each registered race, an ANIMATION record for each clip only a disabled
    /// technique names, so couple and labor clips play (<see cref="HeldClipRecords"/>), and every couple animation file linked to every race on
    /// the game's human skeletons (<see cref="CoupleClipLinks"/>).
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var defaults = RaceRecords.RegisterDefaults(context.Data);
        foreach (var record in defaults) context.Apply(record);
        var children = RaceRecords.Children(context.Data);
        foreach (var record in children) context.Apply(record);
        var held = HeldClipRecords.Build(context.Data);
        foreach (var record in held) context.Apply(record);
        var links = CoupleClipLinks.Build(context.Data, CoupleClipLinks.MeshSkeletons(context.Folder));
        foreach (var record in links) context.Apply(record);

        context.Log($"{defaults.Count} modded races registered by default, {children.Count} races can have children");
        context.Log($"{held.Count} technique clips can be held");
        context.Log($"{links.Count(r => r.RecordType == Meitou.Data.Fcs.FcsRecordType.Race)} races linked to couple animation files");
    }

    public void Initialize(ModContext context)
    {
        ModText.Register(context);
        _log = context.LogError;
        FamilySettings.Current = new FamilySettings();
        Belly.Register(context);
        ChildHead.Register(context);
        var settings = context.AddSettings(FamilySettings.Current);
        WhatsNewWindow.Add(context, settings);
        var choices = settings.Settings.FirstOrDefault(s => s.Key == nameof(FamilySettings.AnimationChoices));
        FamilySettings.SaveChoices = text =>
        {
            if (choices is not null) choices.Set(text);
            else FamilySettings.Current.AnimationChoices = text;
        };
        var raceChoices = settings.Settings.FirstOrDefault(s => s.Key == nameof(FamilySettings.RaceChoices));
        FamilySettings.SaveRaceChoices = text =>
        {
            if (raceChoices is not null) raceChoices.Set(text);
            else FamilySettings.Current.RaceChoices = text;
        };
        var guideShown = settings.Settings.FirstOrDefault(s => s.Key == nameof(FamilySettings.GuideShown));
        FamilySettings.SaveGuideShown = () =>
        {
            if (guideShown is not null) guideShown.Set(true);
            else FamilySettings.Current.GuideShown = true;
        };
        var windowSize = settings.Settings.FirstOrDefault(s => s.Key == nameof(FamilySettings.WindowSize));
        FamilySettings.SaveWindowSize = size =>
        {
            if (windowSize is not null) windowSize.Set(size);
            else FamilySettings.Current.WindowSize = size;
        };
        _races = RaceBook.FromData(context.Data);
        _beds = BedBook.FromData(context.Data);
        int shared = SharedBeds.Register(context, _beds.All, context.LogError);
        context.Log($"{shared} of {_beds.All.Count} double beds give each sleeper a spot of their own");
        if (BedRecords.Frame(context.Data) is { } frame) _frames.Add(frame);
        var data = context.Data;
        var limits = EditorLimits.Of(data, context.Folder);
        var clips = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        string? laborClip = OwnAnimations(context);
        foreach (var effect in (Meitou.Simulation.Bodies.StatusEffect[])[FamilySystem.Pregnant, FamilySystem.PregnantMiddle, FamilySystem.PregnantLate,
            Postpartum.Effect, Toddler.Effect, Toddler.FirstSteps, BabyPlaces.InArms])
            context.AddStatusEffect(effect);
        PostpartumWork.Register(context);
        context.AddJobType(FeedJob.Type, FeedJob.Name);
        context.AddJobOffer(FeedJob.Offer());

        var purpose = context.RngPurpose;
        context.AddSystem("families", build => _latest = new FamilySystem(build.Data, build.Find<PopulationSystem>(), _races, _animations, purpose,
            context.Log) {
            LaborClip = laborClip, Beds = _beds, Frames = _frames,
            BuildingScale = id => data.Find(id)?.GetFloat("scale", 1) is > 0 and var s ? s : 1,
            ClipExists = name => clips.GetOrAdd(name, n => OwnClips.Has(data, n)),
            AdultMinHeight = AdultHeights.Of(limits), RaceLimits = limits,
            PostSound = (sounds, name, at) => PostSound(sounds.Mod ?? context, name, at, sounds.Volume),
        }, SystemAnchor.End);
        context.AddSystem("bonds", build => _bonds = Bonds(build, purpose, context), SystemAnchor.End);
        context.AddSystem("lineage", _ => _lineage = new LineageSystem(() => _latest, context.Log), SystemAnchor.End);
        context.AddSystem("baby-stores", _ => new BabyStores(() => _latest?.NurseryView), SystemAnchor.End);
        if (JarKeeper.Filter() is not null) context.AddSystem("jar-keeper", _ => JarKeeper.Filter()!, SystemAnchor.End);
        var sizes = BedClothes.Sizes(data);
        context.AddSystem("bed-clothes", build => _clothes = new BedClothesSystem(build.Data, BedClothesWorld.Of(_latest!, build.Data), sizes, context.Log),
            SystemAnchor.End);
        var clothesWindow = new BedClothesWindow(context, sizes);
        clothesWindow.Register();
        context.AddUi(new BedClothesUi(() => _clothes, _beds, clothesWindow));
        var family = new FamilyUi(() => _latest, context);
        context.AddUi(family);

        // Key actions register only during Initialize; an extension's Register runs later, so this one is added here.
        context.AddKeyAction("families.window", ModText.Mark("Family window"), key => family.Toggle(key.Selected.FirstOrDefault()));
        var guide = new GuideWindow(context);
        if (GuideTutorials.Register(context) is { } tutorials) guide.OpenElsewhere = page => tutorials.Open(context, page);
        context.AddUi(guide);
        context.AddKeyAction("families.guide", ModText.Mark("Families: guide"), _ => guide.Toggle());
        context.AddUi(new BoardUi(() => _latest, () => _bonds, () => _lineage, context, guide));
        context.AddUi(new CribUi(() => _latest));
        var cribs = new CribDrawing(() => _latest, CribDrawing.MeshesOf(data));
        context.AddFrame(frame => cribs.Draw(frame, context.Meshes));
        new DangerBanner(() => _latest, context).Register();
        var (arcs, chats, race) = _lines.Counts;
        context.Log($"bond talk: {arcs} arcs, {chats} small talks, {race} race exchanges");
        foreach (string error in _lines.Errors) context.LogError($"bond talk file skipped: {error}");
        context.AddDebugCommand("Families: couples and pregnancies", _ => _latest?.Describe() ?? "no world yet");
        context.AddDebugCommand("Families: bed clothes", _ => _clothes?.Describe() ?? "no world yet");
        DebugRows.Add(context);
        BondDebug.Add(context);
        BondTeeUpDebug.Add(context);
    }

    /// <summary>
    /// The mod's own clips: spooning as the couple animation new couples start with, and the labor clip it returns (null when its record is
    /// missing from the data).
    /// </summary>
    string? OwnAnimations(ModContext context)
    {
        _animations.Register(OwnClips.Spooning);
        _animations.Default = OwnClips.Spooning.Id;

        bool labor = OwnClips.Has(context.Data, OwnClips.Labor);
        bool spooning = OwnClips.Has(context.Data, OwnClips.BigSpoon) && OwnClips.Has(context.Data, OwnClips.LittleSpoon);
        context.Log($"own clips: spooning {(spooning ? "in" : "missing")}, labor {(labor ? "in" : "missing")}");
        var missing = CoupleClipRecords.Missing(context.Folder);
        if (missing.Count > 0)
            context.LogError($"clip files missing from items/animations ({string.Join(", ", missing)}): couples sleep as usual; reinstall the mod");
        return labor ? OwnClips.Labor : null;
    }

    /// <summary>
    /// Plays a couple animation's sound at <paramref name="at"/> through <paramref name="mod"/>'s context (a <c>.wav</c> is a path under its
    /// folder), returning what stops it by fade seconds; null when nothing was queued.
    /// </summary>
    static Action<float>? PostSound(ModContext mod, string name, System.Numerics.Vector3 at, float volume)
    {
        if (!mod.PostSound(name, EffectAnchor.At(at), out var handle, volume) || !handle.Queued) return null;
        return fade => handle.Stop(fade);
    }

    /// <summary>
    /// The bond system of a world being built, over the family system just built for it, gating its pairing.
    /// </summary>
    BondSystem Bonds(SystemBuildContext build, RngPurpose purpose, ModContext context)
    {
        var families = _latest!;
        var bonds = new BondSystem(build.Data, families, build.Find<Meitou.Simulation.Dialogue.DialogueSystem>(), _lines, purpose, context.Log,
            _remarks);
        families.PairGate = bonds.CanPair;
        return bonds;
    }

    public void RegisterRace(RaceOffspring race) => _races.Register(race);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void AddCoupleAnimation(CoupleAnimation animation)
    {
        var source = animation.Source is { Length: > 0 } ? animation.Source : ModSource.Of(System.Reflection.Assembly.GetCallingAssembly());
        var sounds = animation.Sounds;
        if (sounds?.Problem() is { } problem)
        {
            _log?.Invoke($"couple animation {animation.Id} from {source}: {problem}; it plays without sounds");
            sounds = null;
        }

        _animations.Register(animation with { Source = source, Sounds = sounds });
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void AddCloseRemark(CloseRemark remark)
    {
        var source = remark.Source is { Length: > 0 } ? remark.Source : ModSource.Of(System.Reflection.Assembly.GetCallingAssembly());
        if (_remarks.Register(remark with { Source = source }) is { } problem) _log?.Invoke($"close remark {remark.Id} from {source} refused: {problem}");
    }

    public void AddDoubleBed(string building) => _beds.Add(building);

    public void AddBedFrame(BedFrame frame) => _frames.Add(frame);
}
