using System.Collections.Frozen;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The mod's world system (docs/repopulate-the-wasteland.md): couples, conception in the mod's double beds, pregnancy, birth, growing up and the
/// child's learning bonus. Its serial step (<see cref="Inputs"/>) does all the work a few times a game minute; the filters read only what that
/// step published.
/// </summary>
public sealed class FamilySystem(PopulationData data, PopulationSystem? population, RaceBook races, AnimationBook animations, RngPurpose purpose, Action<string> log)
    : ITickSystem, IModSaveData, IWorldReady, IExperienceFilter, IPartMaxFilter, ICombatSpeedFilter, IStateHashed,
    Meitou.Simulation.Ai.IChooserOwner
{
    /// <summary>
    /// Ticks between the family checks (one second of game time at 30 ticks a second).
    /// </summary>
    public const int CheckTicks = 30;

    /// <summary>
    /// World units (0.1 m) within which a child learns faster near a parent (decided: 400 m).
    /// </summary>
    public const float LearningReach = 4000;

    /// <summary>
    /// The learning bonus near a parent until grown (decided: +50%).
    /// </summary>
    public const float LearningBonus = 1.5f;

    /// <summary>
    /// Ground units beside the birth parent the child appears.
    /// </summary>
    const float BirthOffset = 12;

    /// <summary>
    /// Salts of the mod's rolls.
    /// </summary>
    const ulong ChanceSalt = 0x5254_5743_4841_4E43, CoinSalt = 0x5254_5743_4F49_4E00, MixSalt = 0x5254_574D_4958_0000,
        LeanSalt = 0x5254_574C_4541_4E00, FavourSalt = 0x5254_5746_4156_0000, NameSalt = 0x5254_574E_414D_4500,
        ChildLookSalt = 0x5254_5743_4C4F_4F4B;

    /// <summary>
    /// Everything kept per game.
    /// </summary>
    public FamilyBook Book { get; } = new();

    /// <summary>
    /// The babies' first stage: carriers and cribs.
    /// </summary>
    public Nursery Nursery => _nursery ??= new Nursery(Book, population, log);

    /// <summary>
    /// The nursery's last published view, null before the nursery is made: a read that makes nothing, for other threads.
    /// </summary>
    public NurseryView? NurseryView => _nursery?.View;

    /// <summary>
    /// <see cref="Nursery"/>'s value, made on first use.
    /// </summary>
    Nursery? _nursery;

    /// <summary>
    /// The Feed babies job at cribs.
    /// </summary>
    public FeedJob Feeders => _feeders ??= new FeedJob(() => Book.Babies);

    /// <summary>
    /// <see cref="Feeders"/>'s value, made on first use.
    /// </summary>
    FeedJob? _feeders;

    /// <inheritdoc />
    public void Register(Meitou.Simulation.Ai.ChooserRegistry chooser) => chooser.Jobs(FeedJob.Type, Feeders);

    /// <summary>
    /// The registered races.
    /// </summary>
    public RaceBook Races => races;

    /// <summary>
    /// Children born whose naming pop-up has not been shown (the interface takes them).
    /// </summary>
    public System.Collections.Concurrent.ConcurrentQueue<CharacterId> Births { get; } = new();

    /// <summary>
    /// The children who just grew up, for the interface's pop-up that offers the character editor (any thread).
    /// </summary>
    public System.Collections.Concurrent.ConcurrentQueue<CharacterId> GrewUp { get; } = new();

    /// <summary>
    /// The children within reach of a parent, published each check for the experience filter (any thread).
    /// </summary>
    FrozenSet<CharacterId> _learning = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// The children's body-part health factor, published each check for the part filter (any thread).
    /// </summary>
    FrozenDictionary<CharacterId, float> _frail = FrozenDictionary<CharacterId, float>.Empty;

    /// <summary>
    /// The health factor each growing child's part health was last scaled to (<see cref="Growing.FleshAfter"/>); not saved, so a loaded game
    /// starts by holding each child's health to its maximum.
    /// </summary>
    readonly Dictionary<CharacterId, float> _scaled = [];

    /// <summary>
    /// The characters with <see cref="Postpartum.Effect"/>, published each check for the combat speed filter (any thread).
    /// </summary>
    FrozenSet<CharacterId> _postpartum = FrozenSet<CharacterId>.Empty;

    /// <summary>
    /// The characters the mod's postpartum speed cap is on (not saved: the engine does not save caps, and the next check sets them again).
    /// </summary>
    readonly HashSet<CharacterId> _capped = [];

    /// <summary>
    /// The families as the interface shows them, published each check (any thread).
    /// </summary>
    public FamilyView View { get; private set; } = FamilyView.Empty;


    /// <summary>
    /// Births waiting for room, so the "no room" notice is posted once.
    /// </summary>
    readonly HashSet<LastingId> _noRoom = [];

    /// <summary>
    /// The carriers in labor and the tick their labor ends (not saved: a labor cut by a load starts again).
    /// </summary>
    readonly Dictionary<LastingId, long> _labor = [];

    /// <summary>
    /// The names of the characters in labor now, published each check for the interface's notice (any thread).
    /// </summary>
    public IReadOnlyList<string> InLabor { get; private set; } = [];

    /// <summary>
    /// Grown carriers rocking their babies when they stand idle (<see cref="Families.Cradling"/>).
    /// </summary>
    public Cradling Cradling => _cradling ??= new Cradling(Book);

    /// <summary>
    /// The cradling, made on first use.
    /// </summary>
    Cradling? _cradling;

    /// <summary>
    /// The babies shown in worn Baby Carriers (<see cref="Families.CarrierBaby"/>).
    /// </summary>
    public CarrierBaby CarrierBaby { get; } = new();

    /// <summary>
    /// Draws the partners of a couple animation and the carriers in labor without the weapons on their back and hip.
    /// </summary>
    public Sheaths Sheaths { get; } = new(data, cold => CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment));

    /// <summary>
    /// Who plays one of the mod's lying clips this check (a couple animation, labor): <see cref="Sheaths"/> hides their weapons.
    /// </summary>
    readonly HashSet<CharacterId> _lying = [];

    /// <summary>
    /// The pregnancy effects by stage, with and without penalties.
    /// </summary>
    public static readonly StatusEffect Pregnant = Effect("rtw.pregnant", ModText.Get("Pregnant"), 1),
        PregnantMiddle = Effect("rtw.pregnant.middle", ModText.Get("Pregnant (middle)"), Stages.MiddleFactor),
        PregnantLate = Effect("rtw.pregnant.late", ModText.Get("Pregnant (late)"), Stages.LateFactor);

    /// <summary>
    /// The couple animations players can choose from.
    /// </summary>
    public AnimationBook Animations => animations;

    /// <summary>
    /// The buildings that count as double beds (<see cref="BedBook"/>); the mod's own Double Bed when none is given.
    /// </summary>
    public BedBook Beds { get; init; } = Single(Ids.DoubleBed);

    /// <summary>
    /// A book of one bed.
    /// </summary>
    static BedBook Single(string building)
    {
        var book = new BedBook();
        book.Add(building);
        return book;
    }

    /// <summary>
    /// The registered mattress frames (<see cref="BedFrameBook"/>).
    /// </summary>
    public BedFrameBook Frames { get; init; } = new();

    /// <summary>
    /// A BUILDING's <c>scale</c> (1 without one).
    /// </summary>
    public Func<string, float> BuildingScale { get; init; } = _ => 1;

    /// <summary>
    /// Whether the loaded game has a clip of that name.
    /// </summary>
    public Func<string, bool> ClipExists { get; init; } = _ => true;

    /// <summary>
    /// The lowest Height a race's character editor allows a grown man (false) or woman (true), by race id; null when it isn't known. A body
    /// far under it counts as a child's (<see cref="OutsideChildren.Reason.SmallBody"/>).
    /// </summary>
    public Func<string, bool, float?> AdultMinHeight { get; init; } = (_, _) => null;

    /// <summary>
    /// A race's character editor limits for a man (false) or woman (true), by race id; null when they aren't known (<see cref="EditorLimits"/>).
    /// </summary>
    public Func<string, bool, Meitou.Data.Characters.AppearanceLimits?> RaceLimits { get; init; } = (_, _) => null;

    /// <summary>
    /// Why each couple's chosen animation did not play the last time they lay together (by the couple's lasting ids); none while it plays.
    /// </summary>
    readonly Dictionary<(ulong, ulong), string?> _staging = [];

    /// <summary>
    /// The clip a carrier plays through labor (<see cref="OwnClips.Labor"/> when the data has it); null: the knocked-out placeholder.
    /// </summary>
    public string? LaborClip { get; init; }

    /// <summary>
    /// Plays a couple animation's sound at a world point, returning what stops it by fade seconds (null: nothing queued). Null: no sounds (the
    /// tests).
    /// </summary>
    public Func<AnimationSounds, string, Vector3, Action<float>?>? PostSound { get; init; }

    /// <summary>
    /// The couple animations' sounds playing now.
    /// </summary>
    public AnimationSoundPlayer Sounds => _sounds ??= new AnimationSoundPlayer(PostSound, SoundRoll, log);

    /// <summary>
    /// <see cref="Sounds"/>' value, made on first use.
    /// </summary>
    AnimationSoundPlayer? _sounds;

    /// <summary>
    /// The salt of <see cref="SoundRoll"/>.
    /// </summary>
    const ulong SoundSalt = 0x5254_5753_4F55_4E44;

    /// <summary>
    /// The world <see cref="SoundRoll"/> rolls in, set each step.
    /// </summary>
    World? _soundWorld;

    /// <summary>
    /// A number for a couple and its count of sounds played: which clip a random order plays next.
    /// </summary>
    ulong SoundRoll((ulong A, ulong B) couple, int count) =>
        Rng.Hash(_soundWorld?.Seed ?? 0, couple.A ^ (couple.B * 31), purpose, SoundSalt ^ (ulong)count);

    /// <summary>
    /// Whether two characters may be paired (the bond system's: Courting or better); null lets any pair.
    /// </summary>
    public Func<LastingId, LastingId, bool>? PairGate { get; set; }

    #region Serial step

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands) Handle(world, command);
        if (world.Tick % CheckTicks == 0) Check(world);
        Cradling.Step(world);
        CarrierBaby.Step(world);
        StepSounds(world);
    }

    /// <summary>
    /// Plays the couple animations' sounds due this tick, each at its partners' places now.
    /// </summary>
    void StepSounds(World world)
    {
        if (Sounds.Count == 0) return;

        _soundWorld = world;
        Sounds.Step(world.Tick, who => world.Characters.IsAlive(who) ? world.Characters.Next[who.Slot].Position : null);
    }

    /// <summary>
    /// The family checks, once every <see cref="CheckTicks"/>.
    /// </summary>
    void Check(World world)
    {
        Feeders.Step(world);
        _lying.Clear();

        SeeOutsideChildren(world);
        var settings = FamilySettings.Current;
        double now = world.GameHours;
        Nights(world, settings, now);
        Pregnancies(world, settings, now);
        Recovery(world, settings, now);
        ChildRegistry.Hold(Book, now);
        Growth(world, settings, now);
        Reshape(world);
        Toddlers(world, settings, now);
        Nursery.Check(world, settings, now, AgeUp);
        Publish(world, settings, now);
        Sheaths.Keep(world, _lying);
        Cradling.Refresh(world);
        CarrierBaby.Refresh(world);
        BabyPlaces.Arms(world);
    }

    /// <summary>
    /// Applies one of the interface's commands.
    /// </summary>
    void Handle(World world, SimCommand command)
    {
        switch (command)
        {
            case PairCommand pair:
                Pair(world, pair.A, pair.B);
                break;
            case UnpairCommand unpair when Id(world, unpair.Who) is { IsNone: false } who:
                Book.Unpair(who, Id(world, unpair.Partner));
                break;
            case TryingCommand trying when Book.CoupleOf(Id(world, trying.Who), Id(world, trying.Partner)) is { } couple:
                couple.Trying = trying.On;
                break;
            case RolesCommand roles when Id(world, roles.Who) is { IsNone: false } who:
                SetRoles(who, roles.Sire, roles.Birth);
                break;
            case CoupleAnimationCommand choice when Book.CoupleOf(Id(world, choice.Who), Id(world, choice.Partner)) is { } couple:
                if (!choice.Swap || animations.Find(choice.Animation) is { AllowSwap: true })
                    Toggle(choice.Swap ? couple.Swapped : couple.Off, choice.Animation);
                break;
            case EditCharacter { Appearance: not null } edit when Id(world, edit.Character) is { IsNone: false } edited
                && Book.Lineages.GetValueOrDefault(edited) is { Grown: false }:
                _edited.Add(edited);
                break;
            case CribCommand crib:
                Nursery.Handle(world, crib, FamilySettings.Current, AgeUp);
                break;
            case DebugCommand debug when Id(world, debug.Who) is { Value: > 0 } who:
                world.Post(Debug(world, FamilySettings.Current, who, debug));
                break;
        }
    }

    #endregion

    #region Debug

    /// <summary>
    /// Does what a debug row asked for <paramref name="who"/>, returning what happened for the player.
    /// </summary>
    string Debug(World world, FamilySettings settings, LastingId who, DebugCommand debug)
    {
        string name = NameOf(world, world.LastingIds.Find(who));
        double now = world.GameHours;
        return debug.Action switch
        {
            DebugAction.Conceive => DebugConceive(world, who, name, now),
            DebugAction.Grow => DebugGrow(who, name, debug.Days),
            DebugAction.EndWait => DebugEndWait(who, name),
            DebugAction.NewNight => NewNight(Book, who) ? $"{name}'s couples get a new night: they roll at the next check in bed." : $"{name} has no couple.",
            DebugAction.Belly => DebugBelly(world, who, name),
            DebugAction.BabyReady => DebugBabyReady(settings, who, name, now),
            _ => DebugMove(settings, who, name, debug, now),
        };
    }

    /// <summary>
    /// Starts a pregnancy for one of the character's couples now, by the usual rules for who carries (roles, race, kin, children) but none of
    /// the timing ones: the first couple, by partner id, whose partner is in the world and whose rules allow one.
    /// </summary>
    string DebugConceive(World world, LastingId who, string name, double now)
    {
        var couples = Book.CouplesOf(who).ToList();
        if (couples.Count == 0) return $"{name} has no partner. Pair them on the Family Planning Board first.";

        string answer = $"{name}'s partner is not in the world.";
        foreach (var couple in couples)
        {
            answer = DebugConceive(world, couple, name, now, out bool conceived);
            if (conceived) return answer;
        }

        return answer;
    }

    /// <summary>
    /// Starts a pregnancy for <paramref name="couple"/> now (<see cref="DebugConceive(World, LastingId, string, double)"/>).
    /// </summary>
    string DebugConceive(World world, Couple couple, string name, double now, out bool conceived)
    {
        conceived = false;
        if (Resolve(world, couple.A) is not { } a || Resolve(world, couple.B) is not { } b) return $"{name}'s partner is not in the world.";

        Book.RestUntil.Remove(couple.A);
        Book.RestUntil.Remove(couple.B);
        SeeOutsideChild(world, a, couple.A);
        SeeOutsideChild(world, b, couple.B);
        bool trying = couple.Trying;
        couple.Trying = true;
        var (refusal, carrier, other) = Conception.Check(Book, races, couple, PartnerOf(world, a, couple.A), PartnerOf(world, b, couple.B), now,
            Roll(world, couple, CoinSalt), true);
        couple.Trying = trying;
        if (refusal != Refusal.None) return $"No pregnancy for {name}'s couple: {refusal}.";

        if (!Book.Conceive(new Expecting(carrier.Id, other.Id, now))) return $"No pregnancy for {name}'s couple: a partner counts as a child.";
        conceived = true;
        log($"debug conceived: {LogName.Of(world, carrier.Id)} with {LogName.Of(world, other.Id)}");
        return $"{NameOf(world, world.LastingIds.Find(carrier.Id))} is pregnant (debug).";
    }

    /// <summary>
    /// Moves the pregnancy of <paramref name="who"/> or their partner on by the row's days, or to its due time.
    /// </summary>
    string DebugMove(FamilySettings settings, LastingId who, string name, DebugCommand debug, double now)
    {
        if (PregnancyOf(who) is not { } p) return $"Neither {name} nor a partner is pregnant.";

        double conceived = Moved(p.Conceived, debug.Action, debug.Days, now, settings.PregnancyDays);
        if (!Book.Reschedule(p.Carrier, conceived)) return "That pregnancy can't be moved: a parent counts as a child.";
        if (debug.Action == DebugAction.Birth) return "Labor starts within a moment.";

        int left = Stages.DaysLeft(conceived, now, settings.PregnancyDays);
        return $"Pregnancy moved on {debug.Days:0.#} days: {left} days left.";
    }

    /// <summary>
    /// The conception time (game hours) after a debug move: <paramref name="days"/> earlier, or for a birth so the pregnancy is due at
    /// <paramref name="now"/>.
    /// </summary>
    public static double Moved(double conceived, DebugAction action, double days, double now, int pregnancyDays) =>
        action == DebugAction.Birth ? now - Math.Max(1, pregnancyDays) * 24.0 : conceived - days * 24.0;

    /// <summary>
    /// The pregnancy <paramref name="who"/> carries, else the first partner's (by partner id).
    /// </summary>
    Expecting? PregnancyOf(LastingId who)
    {
        if (Book.Pregnancies.GetValueOrDefault(who) is { } own) return own;

        return Book.PartnersOf(who).Select(p => Book.Pregnancies.GetValueOrDefault(p)).FirstOrDefault(p => p is not null);
    }

    /// <summary>
    /// Moves a growing child on by <paramref name="days"/>.
    /// </summary>
    string DebugGrow(LastingId who, string name, double days)
    {
        if (Book.Lineages.GetValueOrDefault(who) is not { Grown: false } line) return $"{name} is not a growing child.";

        line.Born -= days * 24.0;
        return $"{name} grew {days:0.#} days.";
    }

    /// <summary>
    /// Makes the babies of <paramref name="who"/> ready for a crib now.
    /// </summary>
    string DebugBabyReady(FamilySettings settings, LastingId who, string name, double now)
    {
        var babies = Book.Babies.Values.Where(b => b.BirthParent == who || b.OtherParent == who).ToArray();
        if (babies.Length == 0) return $"{name} has no baby in a carrier or crib.";

        foreach (var baby in babies)
        {
            baby.Unfed = 0;
            baby.Born = Math.Min(baby.Born, now - Babies.ReadyAt(0, settings.CarrierDays));
        }
        return $"{name}'s babies are ready for a crib.";
    }

    /// <summary>
    /// Shows a full-term belly on <paramref name="who"/>.
    /// </summary>
    string DebugBelly(World world, LastingId who, string name)
    {
        if (!Belly.Available) return "This Meitou has no look bulges, so no belly can show.";
        if (Resolve(world, who) is not { } id || world.Characters.Cold(id.Slot) is not { } cold) return $"{name} is not in the world.";

        Belly.Show(cold, Belly.Steps);
        return Book.Pregnancies.ContainsKey(who)
            ? $"Full belly shown on {name}; the pregnancy sets its own size again in a moment."
            : $"Full belly shown on {name} until the game is loaded.";
    }

    /// <summary>
    /// Gives each of <paramref name="who"/>'s couples today's chance again (<see cref="DebugAction.NewNight"/>); false when they have none.
    /// </summary>
    public static bool NewNight(FamilyBook book, LastingId who)
    {
        var couples = book.CouplesOf(who).ToList();
        foreach (var couple in couples) couple.RolledDay = -1;
        return couples.Count > 0;
    }

    /// <summary>
    /// Ends the wait after a birth for <paramref name="who"/> and each of their partners.
    /// </summary>
    string DebugEndWait(LastingId who, string name)
    {
        Book.RestUntil.Remove(who);
        foreach (var partner in Book.PartnersOf(who)) Book.RestUntil.Remove(partner);

        return $"{name}'s couple can try for a child again.";
    }

    #endregion

    #region Commands

    /// <summary>
    /// Pairs two living player characters, telling the player when the rules refuse.
    /// </summary>
    void Pair(World world, CharacterId a, CharacterId b)
    {
        if (!IsPlayerAlive(world, a) || !IsPlayerAlive(world, b)) return;

        var la = world.LastingIds.GetOrGive(a);
        var lb = world.LastingIds.GetOrGive(b);
        SeeOutsideChild(world, a, la);
        SeeOutsideChild(world, b, lb);
        if (PairGate?.Invoke(la, lb) == false)
        {
            world.Post(ModText.Get("They aren't close enough yet. A pair can be paired once they are courting."));
            return;
        }

        if (!Book.Pair(la, lb))
        {
            world.Post(ModText.Get("They can't be a couple: one is a child, or they are close kin."));
            return;
        }

    }

    /// <summary>
    /// Adds <paramref name="id"/> to <paramref name="set"/>, or takes it out.
    /// </summary>
    static void Toggle(HashSet<string> set, string id)
    {
        if (!set.Remove(id)) set.Add(id);
    }

    /// <summary>
    /// Keeps an override, dropping it when it names neither role.
    /// </summary>
    void SetRoles(LastingId who, bool? sire, bool? birth)
    {
        if (sire is null && birth is null) Book.Overrides.Remove(who);
        else Book.Overrides[who] = new RoleOverride(sire, birth);
    }

    #endregion

    #region Conception

    /// <summary>
    /// Rolls each trying couple's night once a game day, while both lie in a bed that counts as a double bed, or with
    /// <see cref="FamilySettings.AnyBedInBuilding"/> in any beds of one building. Only a shared double bed plays the couple's animation. A couple
    /// with a growing child in it (one registered as a child after they paired) does nothing: no animation, no sounds, no chance.
    /// </summary>
    void Nights(World world, FamilySettings settings, double now)
    {
        long day = Conception.Day(now);
        foreach (var couple in Book.Couples)
        {
            if (!Book.BothGrown(couple) || Resolve(world, couple.A) is not { } a || Resolve(world, couple.B) is not { } b)
            {
                _together.Remove((couple.A.Value, couple.B.Value));
                Sounds.Drop((couple.A.Value, couple.B.Value));
                continue;
            }

            bool shared = SharedDoubleBed(world, a, b);
            if (shared) Cuddle(world, couple, a, b);
            else _together.Remove((couple.A.Value, couple.B.Value));

            var key = (couple.A.Value, couple.B.Value);
            if (!shared && !(settings.AnyBedInBuilding && BedsInOneBuilding(world, a, b)))
            {
                _triedToday.Remove(key);
                continue;
            }

            if (!couple.Trying) continue;
            if (couple.RolledDay == day)
            {
                if (_triedToday.Add(key)) world.Post(ModText.Format(TriedToday, NameOf(world, a), NameOf(world, b)));
                continue;
            }

            _triedToday.Remove(key);

            couple.RolledDay = day;
            Night(world, settings, couple, a, b, now);
        }
    }

    /// <summary>
    /// Couples told while they lie together that today's chance is spent (<see cref="TriedToday"/>), so it is told once each time they lie down.
    /// </summary>
    readonly HashSet<(ulong, ulong)> _triedToday = [];

    /// <summary>
    /// The notice for a couple lying down on a day already rolled: the next chance comes after midnight.
    /// </summary>
    public static readonly string TriedToday = ModText.Mark("{1} and {2} already had their chance today. The next one comes after midnight.");

    /// <summary>
    /// The salt of <see cref="NightRoll"/>.
    /// </summary>
    const ulong NightSalt = 0x4E49474854;

    /// <summary>
    /// A number fixed for the couple and the night (a night runs noon to noon, so one does not change at midnight): which of their animations
    /// they lie together with.
    /// </summary>
    ulong NightRoll(World world, Couple couple) =>
        Rng.Hash(world.Seed, couple.A.Value ^ (couple.B.Value * 31), purpose, NightSalt ^ (ulong)Conception.Day(world.GameHours - 12));

    /// <summary>
    /// Plays the couple's chosen animation on both until the next check and a little past it (each clip set again every check while they lie
    /// together, so it stops on its own once they get up): the clips its placement picks for this bed and pair (<see cref="CoupleStaging"/>),
    /// the sire clip on the one who sires and the birth clip on the one who births (<see cref="Conception.BirthClipFirst"/>). Both or neither:
    /// when it can't play, both sleep as usual and the board shows why.
    /// </summary>
    void Cuddle(World world, Couple couple, CharacterId a, CharacterId b)
    {
        var key = (couple.A.Value, couple.B.Value);
        _staging.Remove(key);
        if (!Book.BothGrown(couple))
        {
            _together.Remove(key);
            Sounds.Drop(key);
            return;
        }

        var pa = PartnerOf(world, a, couple.A);
        var pb = PartnerOf(world, b, couple.B);
        bool aBirths = Conception.BirthClipFirst(Book, races, pa, pb);
        var placement = PlacementOf(world, a, b, pa, pb, aBirths);
        string surface = placement?.Frame?.Surface ?? "mattress";
        var animation = animations.Tonight(couple, NightRoll(world, couple), surface, placement?.Building);
        couple.Animation = animation?.Id;
        if (animation is null)
        {
            _together.Remove(key);
            Sounds.Drop(key);
            return;
        }

        var (play, why) = placement is null ? (null, ModText.Get("no bed found")) : CoupleStaging.Resolve(animation, placement,
            animations.IsSwapped(couple, animation.Id), animations.Forced(animation, placement.Building, surface));
        if (play is null)
        {
            _staging[key] = why;
            _together.Remove(key);
            return;
        }

        var (sire, birth) = aBirths ? (b, a) : (a, b);
        if (Unplayable(world, sire, play.SireClip, birth, play.BirthClip) is { } missing)
        {
            _staging[key] = missing;
            _together.Remove(key);
            return;
        }

        Play(world, key, sire, birth, play, placement!);
    }

    /// <summary>
    /// Why the pair of clips can't play on these two bodies (<see cref="BodyClips"/>); null when both can.
    /// </summary>
    static string? Unplayable(World world, CharacterId sire, string sireClip, CharacterId birth, string birthClip) => BodyClips.Missing(
    [
        (NameOf(world, sire), sireClip, BodyClips.Plays(world, sire, sireClip)),
        (NameOf(world, birth), birthClip, BodyClips.Plays(world, birth, birthClip)),
    ]);

    /// <summary>
    /// Each couple's shared clip start and the clips it began with: kept while they go on lying together with the same clips.
    /// </summary>
    readonly Dictionary<(ulong, ulong), (long Start, CouplePlay Play)> _together = [];

    /// <summary>
    /// Sets both partners' clips, from one shared start (the tick they began this pair of clips) and, where the play gives roots, drawn at
    /// them in the bed's frame.
    /// </summary>
    void Play(World world, (ulong, ulong) key, CharacterId sire, CharacterId birth, CouplePlay play, CouplePlacement placement)
    {
        if (!_together.TryGetValue(key, out var together) || together.Play != play)
        {
            _together[key] = together = (world.Tick, play);
            log(PlayLine(key, Book.Couples.FirstOrDefault(c => (c.A.Value, c.B.Value) == key)?.Animation, play));
        }

        long until = world.Tick + CheckTicks + 1;
        var (sireDrawn, birthDrawn) = Drawn(world, sire, placement.Frame, play);
        world.Characters.Cold(sire.Slot)!.ModClip = ModClips.Make(play.SireClip, until, together.Start, play.Rate, sireDrawn);
        world.Characters.Cold(birth.Slot)!.ModClip = ModClips.Make(play.BirthClip, until, together.Start, play.Rate, birthDrawn);
        _lying.Add(sire);
        _lying.Add(birth);
        Sounds.Keep(key, play.Sounds, sire, birth, until);
    }

    /// <summary>
    /// The log line when a couple starts a pair of clips: which animation, which clips, and its sounds (none, or the clips that will play).
    /// </summary>
    public static string PlayLine((ulong A, ulong B) couple, string? animation, CouplePlay play) =>
        $"couple {couple.A}+{couple.B} plays {animation ?? "?"} ({play.SireClip}, {play.BirthClip}), sounds: "
        + (play.Sounds is { } sounds ? string.Join(", ", sounds.Clips.Select(c => c.Name)) : "none");

    /// <summary>
    /// Where the play's roots are drawn in the world (null: where each lies): the bed's frame placed as the bed is.
    /// </summary>
    ((Vector3, Quaternion)?, (Vector3, Quaternion)?) Drawn(World world, CharacterId inBed, BedFrame? frame, CouplePlay play)
    {
        if (frame is null || play.SireRoot is null && play.BirthRoot is null) return (null, null);
        if (world.Characters.Cold(inBed.Slot)?.InWhat is not { } bedId || world.Fixtures.Find(bedId) is not { } bed) return (null, null);

        var turn = bed.Rotation ?? Quaternion.CreateFromAxisAngle(Vector3.UnitY, bed.Yaw);
        float scale = BuildingScale(bed.RecordId);
        (Vector3, Quaternion)? At(FramePose? root) => root is { } r ? CoupleStaging.ToWorld(frame, scale, bed.Position, turn, r) : null;
        return (At(play.SireRoot), At(play.BirthRoot));
    }

    /// <summary>
    /// The placement a couple animation is asked for: the bed they share, its frame, and both partners by role where they lie.
    /// </summary>
    CouplePlacement? PlacementOf(World world, CharacterId a, CharacterId b, Partner pa, Partner pb, bool aBirths)
    {
        if (world.Characters.Cold(a.Slot)?.InWhat is not { } bedId || world.Fixtures.Find(bedId) is not { } bed) return null;

        var frame = Frames.Find(bed.RecordId);
        var turn = bed.Rotation ?? Quaternion.CreateFromAxisAngle(Vector3.UnitY, bed.Yaw);
        float scale = BuildingScale(bed.RecordId);
        var placedA = Placed(world, a, pa, frame, scale, bed.Position, turn);
        var placedB = Placed(world, b, pb, frame, scale, bed.Position, turn);
        if (aBirths) (placedA, placedB) = (placedB, placedA);
        return new CouplePlacement(bed.RecordId, frame, placedA, placedB, ClipExists) { BuildingScale = scale };
    }

    /// <summary>
    /// One partner where they lie, in the bed's frame when it has one.
    /// </summary>
    static PlacedPartner Placed(World world, CharacterId who, Partner partner, BedFrame? frame, float scale, Vector3 at, Quaternion turn)
    {
        var next = world.Characters.Next[who.Slot];
        var cold = world.Characters.Cold(who.Slot)!;
        var spot = frame is null ? ((Vector3 Point, Vector3 Facing)?)null
            : CoupleStaging.InFrame(frame, scale, at, turn, next.Position, next.Yaw);
        return new PlacedPartner(who, partner.Id, partner.Race, next.Position, next.Yaw, spot?.Point, spot?.Facing)
        {
            Appearance = cold.Appearance,
            LeavingBed = cold.LeavingBed,
        };
    }

    /// <summary>
    /// One night together: the rules, the room for a child, then the chance.
    /// </summary>
    void Night(World world, FamilySettings settings, Couple couple, CharacterId a, CharacterId b, double now)
    {
        // Both are looked at again just before the roll: another mod may have made one a child since the last check.
        SeeOutsideChild(world, a, couple.A);
        SeeOutsideChild(world, b, couple.B);
        double coin = Roll(world, couple, CoinSalt);
        var (refusal, carrier, other) = Conception.Check(Book, races, couple, PartnerOf(world, a, couple.A), PartnerOf(world, b, couple.B), now,
            coin, settings.Conception);
        var carrierNow = carrier.Id == couple.A ? a : b;
        if (refusal == Refusal.None && OutsideChildren.ChildrenOfKenshiPregnant(world, carrierNow)) refusal = Refusal.Pregnant;
        if (refusal == Refusal.None && !HasRoom(world, carrierNow)) refusal = Refusal.Full;
        bool missed = refusal == Refusal.None && Roll(world, couple, ChanceSalt) >= settings.ConceptionPercent / 100.0;
        if (refusal != Refusal.None || missed)
        {
            Tell(world, couple, a, b, refusal);
            return;
        }

        if (!Book.Conceive(new Expecting(carrier.Id, other.Id, now))) return;
        var carrierId = world.LastingIds.Find(carrier.Id);
        world.Post(ModText.Format("{1} is pregnant.", NameOf(world, carrierId)));
        log($"conceived: {LogName.Of(world, carrier.Id)} with {LogName.Of(world, other.Id)}");
    }

    /// <summary>
    /// Whether both lie in the same bed and it counts as a double bed (<see cref="Beds"/>).
    /// </summary>
    bool SharedDoubleBed(World world, CharacterId a, CharacterId b)
    {
        var ca = world.Characters.Cold(a.Slot);
        var cb = world.Characters.Cold(b.Slot);
        if (ca is not { InSomething: HeldState.Bed, InWhat: { } bed } || cb is not { InSomething: HeldState.Bed } || cb.InWhat != bed) return false;

        return Beds.Has(world.Fixtures.Find(bed)?.RecordId);
    }

    /// <summary>
    /// Whether both lie in beds of one building (<see cref="Conception.SameBuilding"/>): any beds, shared or not.
    /// </summary>
    bool BedsInOneBuilding(World world, CharacterId a, CharacterId b)
    {
        if (BedOf(world, a) is not { } bedA || BedOf(world, b) is not { } bedB) return false;

        return Conception.SameBuilding(bedA.Id, bedA.Floor?.Building, bedB.Id, bedB.Floor?.Building);
    }

    /// <summary>
    /// The bed a character lies in; null when they are not in one.
    /// </summary>
    static Fixture? BedOf(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot) is { InSomething: HeldState.Bed, InWhat: { } bed } ? world.Fixtures.Find(bed) : null;

    /// <summary>
    /// Whether the carrier's squad and faction have room for a child (<see cref="ChildRoom.Has"/>).
    /// </summary>
    bool HasRoom(World world, CharacterId parent)
    {
        return ChildRoom.Has(world, data.Bodies.MaxSquadSize, data.Bodies.MaxFactionSize, parent);
    }

    /// <summary>
    /// Tells the player why a couple's night brought no child (<see cref="Conception.NoChild"/>, <see cref="Refusal.None"/> when the chance
    /// missed) and logs it: every night, so a night skipped ahead with the debug tools is told too.
    /// </summary>
    void Tell(World world, Couple couple, CharacterId a, CharacterId b, Refusal refusal)
    {
        world.Post(ModText.Format(Conception.NoChild(refusal), NameOf(world, a), NameOf(world, b)));
        log($"no child tonight for {LogName.Of(world, couple.A)} and {LogName.Of(world, couple.B)}: {(refusal == Refusal.None ? "chance" : refusal)}");
    }

    /// <summary>
    /// A roll 0 to 1 for the couple's night.
    /// </summary>
    double Roll(World world, Couple couple, ulong salt) =>
        Rng.Float(Rng.Hash(world.Seed, couple.A.Value ^ (couple.B.Value * 31), purpose, salt ^ (ulong)couple.RolledDay));

    #endregion

    #region Pregnancy and birth

    /// <summary>
    /// Finds again which characters may be children from outside this mod (<see cref="OutsideChildren"/>): every living player character, and
    /// every partner and parent-to-be the book holds wherever they are.
    /// </summary>
    void SeeOutsideChildren(World world)
    {
        Book.Outside.Clear();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (table.Next[s].Alive && table.Cold(s) is { IsPlayer: true }) SeeOutsideChild(world, table.IdOf(s), default);
        }

        var known = Book.Couples.SelectMany(c => (LastingId[])[c.A, c.B])
            .Concat(Book.Pregnancies.Values.SelectMany(p => (LastingId[])[p.Carrier, p.Other]));
        foreach (var id in known.Distinct().ToArray())
        {
            if (Resolve(world, id) is { } who) SeeOutsideChild(world, who, id);
        }
    }

    /// <summary>
    /// Adds <paramref name="who"/> to the book's children from outside when any sign says it may be one, logging the first time it is seen
    /// as one. <paramref name="id"/> is its lasting id, or none to give it one only when it is such a child.
    /// </summary>
    void SeeOutsideChild(World world, CharacterId who, LastingId id)
    {
        var reason = OutsideChildren.Of(world, who, TemplateName, AdultMinHeight);
        if (reason == OutsideChildren.Reason.None) return;

        if (id.IsNone) id = world.LastingIds.GetOrGive(who);
        if (Book.Outside.Add(id) && _outsideLogged.Add(id)) log($"{NameOf(world, who)} ({id.Value}) counts as a child ({reason}): no couple, animation or child");
    }

    /// <summary>
    /// The name of a CHARACTER record, null when the data has none.
    /// </summary>
    string? TemplateName(string recordId) => recordId.Length == 0 ? null : data.Db.Find(recordId)?.Name;

    readonly HashSet<LastingId> _outsideLogged = [];

    /// <summary>
    /// Keeps each carrier's stage effect current and births the due ones.
    /// </summary>
    void Pregnancies(World world, FamilySettings settings, double now)
    {
        EndChildPregnancies(world);
        foreach (var p in Book.Pregnancies.Values.OrderBy(p => p.Carrier.Value).ToArray())
        {
            if (world.LastingIds.Find(p.Carrier) is not { IsNone: false } carrier || !world.Characters.IsAlive(carrier)) continue;

            double progress = Stages.Progress(p.Conceived, now, settings.PregnancyDays);
            ShowStage(world, carrier, Stages.StageAt(progress), settings.Penalties);
            Belly.Show(world.Characters.Cold(carrier.Slot)!, settings.ShowBelly ? Belly.Step(progress) : 0);
            if (Stages.Due(p.Conceived, now, settings.PregnancyDays)) Deliver(world, settings, p, carrier, now);
        }
    }

    /// <summary>
    /// Ends every pregnancy one of whose parents counts as a child (only a save from before they counted can hold one), wherever the carrier
    /// is: no birth, and the carrier's stage effect and belly come off.
    /// </summary>
    void EndChildPregnancies(World world)
    {
        foreach (var p in Book.ChildPregnancies().ToArray())
        {
            Book.EndPregnancy(p.Carrier);
            if (world.LastingIds.Find(p.Carrier) is { IsNone: false } carrier) ClearStage(world, carrier);

            log($"pregnancy of {LogName.Of(world, p.Carrier)} with {LogName.Of(world, p.Other)} ended: a parent counts as a child");
        }
    }

    /// <summary>
    /// Puts the stage's effect on the carrier and takes the others off.
    /// </summary>
    public static void ShowStage(World world, CharacterId carrier, Stage stage, bool penalties)
    {
        var shown = !penalties ? Pregnant : stage switch { Stage.Late => PregnantLate, Stage.Middle => PregnantMiddle, _ => Pregnant };
        foreach (var effect in (StatusEffect[])[Pregnant, PregnantMiddle, PregnantLate])
        {
            if (effect != shown) effect.Remove(world, carrier);
        }

        if (shown.On(world, carrier) is null) shown.Apply(world, carrier, double.PositiveInfinity);
    }

    /// <summary>
    /// Takes every pregnancy effect off.
    /// </summary>
    public static void ClearStage(World world, CharacterId carrier)
    {
        foreach (var effect in (StatusEffect[])[Pregnant, PregnantMiddle, PregnantLate]) effect.Remove(world, carrier);
        if (world.Characters.Cold(carrier.Slot) is { } cold) Belly.Show(cold, 0);
    }

    /// <summary>
    /// A due pregnancy: labor first (once there is room for the child), then the birth when it ends.
    /// </summary>
    void Deliver(World world, FamilySettings settings, Expecting p, CharacterId carrier, double now)
    {
        if (!_labor.TryGetValue(p.Carrier, out long end))
        {
            if (!Nursery.Carries && !HasRoom(world, carrier))
            {
                if (_noRoom.Add(p.Carrier)) world.Post(ModText.Format("{1} is ready to give birth, but there is no room in the squad.", NameOf(world, carrier)));
                return;
            }

            end = StartLabor(world, settings, p.Carrier, carrier);
        }

        if (world.Tick < end) return;
        if (Birth(world, settings, p, carrier, now)) _labor.Remove(p.Carrier);
    }

    /// <summary>
    /// Starts the carrier's labor: down on the ground until it ends (<see cref="Labor"/>), with a notice. Returns the tick it ends.
    /// </summary>
    long StartLabor(World world, FamilySettings settings, LastingId id, CharacterId carrier)
    {
        long end = world.Tick + Labor.Ticks(settings.LaborSeconds, world.TickSeconds);
        _labor[id] = end;
        if (settings.LaborSeconds <= 0) return end;

        var cold = world.Characters.Cold(carrier.Slot)!;
        LieDown(world, carrier, cold, settings.LaborSeconds, end);
        world.Post(ModText.Format("{1} is going into labor!", cold.Name));
        log($"labor: {LogName.Of(world, id)} until tick {end}");
        return end;
    }

    /// <summary>
    /// Lays the carrier down for the labor: with <see cref="LaborClip"/> her body can play (<see cref="BodyClips"/>), stopped where she stands (a
    /// move order to her own spot, as the player's move would) playing it until <paramref name="end"/>; else knocked out for the labor
    /// (<see cref="Labor"/>), the engine's lying pose.
    /// </summary>
    void LieDown(World world, CharacterId carrier, CharacterCold cold, int seconds, long end)
    {
        if (LaborClip is null || !BodyClips.Plays(world, carrier, LaborClip))
        {
            cold.Medical?.KnockOut(seconds + Labor.KoMargin);
            return;
        }

        world.GiveOrder(carrier, Meitou.Data.Gameplay.Ai.TaskType.MoveCusOrdered, point: world.Characters.Next[carrier.Slot].Position);
        cold.ModClip = new Meitou.Simulation.Carriers.ModClip(LaborClip, end);
    }

    /// <summary>
    /// The birth: the baby is a Baby item the carrier holds (<see cref="Nursery"/>), or, without the Baby item in the data, stands up
    /// beside the carrier in its squad at once; both parents wait before conceiving again. A child that can't stand up for want of room waits,
    /// telling the player once.
    /// </summary>
    bool Birth(World world, FamilySettings settings, Expecting p, CharacterId carrier, double now)
    {
        var cold = world.Characters.Cold(carrier.Slot)!;
        var baby = new Baby(Book.NextBaby, p.Carrier, p.Other, now, cold.Race?.StringId ?? cold.Appearance?.Race.StringId ?? "");
        bool born = Nursery.Carries
            ? Nursery.Give(world, carrier, baby)
            : Stand(world, baby, carrier, world.Characters.Next[carrier.Slot].Position + new Vector3(BirthOffset, 0, 0), now) is not null;
        if (!born)
        {
            if (_noRoom.Add(p.Carrier)) world.Post(ModText.Format("{1} is ready to give birth, but there is no room in the squad.", cold.Name));
            return false;
        }

        Book.NextBaby++;
        _noRoom.Remove(p.Carrier);
        Book.EndPregnancy(p.Carrier);
        ClearStage(world, carrier);
        foreach (var parent in (LastingId[])[p.Carrier, p.Other]) Book.RestUntil[parent] = now + settings.WaitDays * 24.0;

        if (settings.PostpartumHours > 0) Postpartum.Effect.Apply(world, carrier, settings.PostpartumHours);
        world.Post(ModText.Format("{1} has given birth.", cold.Name));
        return true;
    }

    /// <summary>
    /// Ages a baby up at a crib (<see cref="Nursery.AgeUp"/>): the child stands up in <paramref name="who"/>'s squad at the first of
    /// <paramref name="spots"/> with ground to stand on, or the player is told what stops it: no room in the squad, or no ground.
    /// </summary>
    bool AgeUp(World world, Baby baby, CharacterId who, IReadOnlyList<Vector3> spots)
    {
        if (!HasRoom(world, who))
        {
            world.Post(ModText.Format("There is no room in {1}'s squad for the child.", NameOf(world, who)));
            return false;
        }

        if (FirstWalkable(spots, (x, z) => world.Walkability.IsWalkable(x, z)) is { } at && Stand(world, baby, who, at, world.GameHours) is not null)
            return true;

        world.Post(ModText.Format("There is no open ground beside the crib for {1}'s child to stand on.", NameOf(world, who)));
        return false;
    }

    /// <summary>
    /// The first of <paramref name="spots"/> where <paramref name="walkable"/> says a character can stand; null for none.
    /// </summary>
    public static Vector3? FirstWalkable(IReadOnlyList<Vector3> spots, Func<float, float, bool> walkable)
    {
        foreach (var spot in spots)
        {
            if (walkable(spot.X, spot.Z)) return spot;
        }

        return null;
    }

    /// <summary>
    /// The child of <paramref name="baby"/> as a character at <paramref name="at"/> in <paramref name="squadOf"/>'s squad, as its race's child
    /// record: its line starts growing up now, it takes its looks and skills from both parents and the naming pop-up is queued. Null without room
    /// or a place to stand.
    /// </summary>
    CharacterId? Stand(World world, Baby baby, CharacterId squadOf, Vector3 at, double now)
    {
        if (world.Characters.Cold(squadOf.Slot) is not { } cold) return null;

        string record = races.ChildRecordOf(baby.Race);
        var child = population?.SpawnIntoPlayerSquad(world, cold.SquadId, record, new Vector2(at.X, at.Z)) ?? CharacterId.None;
        if (child.IsNone) return null;

        var childId = world.LastingIds.GetOrGive(child);
        var line = new Lineage(childId, baby.BirthParent, baby.OtherParent, now) { Delivered = baby.Born };
        Book.Lineages[childId] = line;
        var birth = world.LastingIds.Find(baby.BirthParent);
        var other = world.LastingIds.Find(baby.OtherParent);
        InheritSkills(world, child, birth, other);
        InheritLooks(world, child, birth, other, line);
        GiveName(world, child, childId);
        Births.Enqueue(child);
        log($"child {LogName.Of(world, childId)} of {LogName.Of(world, baby.BirthParent)} and {LogName.Of(world, baby.OtherParent)} stands up");
        return child;
    }

    /// <summary>
    /// The child's stats: a share of each parent's stored level (a parent gone counts 0), Athletics none.
    /// </summary>
    static void InheritSkills(World world, CharacterId child, CharacterId birthParent, CharacterId otherParent)
    {
        if (world.Characters.Cold(child.Slot)?.Stats is not { } stats) return;

        var a = StatsOf(world, birthParent);
        var b = StatsOf(world, otherParent);
        foreach (var stat in Inheritance.Stats()) stats[stat] = Inheritance.SkillOf(stat, a?.Stored(stat) ?? 0, b?.Stored(stat) ?? 0);
    }

    /// <summary>
    /// The child's look leaning toward the parent it favours, with that parent's head and hair where they fit and no beard, then the toddler's
    /// body (<see cref="ToddlerBody"/>), keeping where each slider starts and ends for growing up.
    /// </summary>
    void InheritLooks(World world, CharacterId child, CharacterId birthParent, CharacterId otherParent, Lineage line)
    {
        if (LookOf(world, child) is not { } own) return;

        ulong key = line.Child.Value;
        FcsRecord? a = LookOf(world, birthParent), b = LookOf(world, otherParent);
        var lean = Favoured(world, key);
        var leaning = Inheritance.Leaning(Inheritance.MixCount(own), i => Roll(world, key, LeanSalt, i));
        var blended = Inheritance.Blend(own, a, b, i => Inheritance.Mix(lean, leaning.Contains(i), Roll(world, key, MixSalt, i)));
        if (world.Characters.Cold(child.Slot)?.Appearance?.Race is { } race)
            blended = Inheritance.Pick(blended, a, b, lean, (look, field, id) => Fits(look, field, id, race));
        Edit(world, child, Inheritance.Beardless(blended));
        if (LookOf(world, child) is { } inherited && Childlike(world, child, line, inherited)) Edit(world, child, inherited);
        line.AdultHeight = HeightOf(world, child);

        if (LookOf(world, child) is not { } adult) return;
        var growing = ToddlerBody.Growing(adult, ToddlerBody.ShortestHorns(LimitsOf(world, child)));
        var toddler = Meitou.Data.Characters.CharacterDraft.Copy(adult);
        foreach (var (slider, (value, _)) in growing) toddler.Floats[slider] = value;
        Give(world, child, toddler);
        line.StartHeight = HeightOf(world, child);

        if (LookOf(world, child) is not { } start) return;
        foreach (var (slider, (_, end)) in growing)
            if (slider != Inheritance.HeightSlider && start.Floats.TryGetValue(slider, out float from)) line.Body[slider] = (from, end);
    }

    /// <summary>
    /// The editor limits of <paramref name="who"/>'s race and sex, null when they aren't known.
    /// </summary>
    Meitou.Data.Characters.AppearanceLimits? LimitsOf(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot)?.Appearance is { } look ? RaceLimits(look.Race.StringId, look.Female) : null;

    /// <summary>
    /// Gives a growing child <paramref name="look"/> past the editor's limits where the engine can (a toddler is smaller than any grown body),
    /// else as an edit, within them.
    /// </summary>
    void Give(World world, CharacterId child, FcsRecord look)
    {
        if (world.Characters.Cold(child.Slot) is { } cold && ToddlerBody.Apply(data, cold, look)) return;
        Edit(world, child, look);
    }

    #endregion

    #region Children from other mods

    /// <summary>
    /// <see cref="ChildRegistry.Register"/> now (<see cref="RepopulateApi.RegisterChild"/>).
    /// </summary>
    public bool RegisterChild(World world, CharacterId child, double ageDays, bool hold, string source)
    {
        if (!ChildRegistry.Register(Book, world, child, ageDays, hold, source, world.GameHours)) return false;

        log($"{source} registered child {child.Slot} at {ageDays:0.##} days{(hold ? ", held" : "")}");
        return true;
    }

    /// <summary>
    /// <see cref="ChildRegistry.RegisterFamily"/> from JSON now (<see cref="RepopulateApi.RegisterFamily"/>): null when registered, else why not.
    /// </summary>
    public string? RegisterFamily(World world, string source, string json)
    {
        var (tree, error) = FamilyTree.Parse(json);
        if (tree is null) return error;

        error = ChildRegistry.RegisterFamily(Book, world, source, tree, FamilySettings.Current.GrowthDays, world.GameHours);
        log(error is null ? $"{source} registered a family tree of {tree.People.Count}" : $"{source}'s family tree refused: {error}");
        return error;
    }

    /// <summary>
    /// <see cref="ChildRegistry.SetParents"/> (<see cref="RepopulateApi.SetChildParents"/>).
    /// </summary>
    public bool SetChildParents(World world, CharacterId child, CharacterId birthParent, CharacterId otherParent) =>
        ChildRegistry.SetParents(Book, world, child, birthParent, otherParent);

    /// <summary>
    /// <see cref="ChildRegistry.GrowUp"/> with the setting's growing days (<see cref="RepopulateApi.GrowUp"/>).
    /// </summary>
    public bool GrowUp(World world, CharacterId child) =>
        ChildRegistry.GrowUp(Book, world, child, FamilySettings.Current.GrowthDays, world.GameHours);

    /// <summary>
    /// <see cref="ChildRegistry.AgeDays"/> now (<see cref="RepopulateApi.ChildAgeDays"/>).
    /// </summary>
    public double? ChildAgeDays(World world, CharacterId child) => ChildRegistry.AgeDays(Book, world, child, world.GameHours);

    /// <summary>
    /// Whether <paramref name="who"/> carries a child of this mod now (<see cref="RepopulateApi.IsPregnant"/>): read from the lasting id the
    /// character already has, never giving one, so it is safe to ask from any serial step.
    /// </summary>
    public bool IsPregnant(World world, CharacterId who) => Carries(Book, world, who);

    /// <summary>
    /// Whether <paramref name="book"/> has <paramref name="who"/> carrying a child, by the lasting id the character already has.
    /// </summary>
    public static bool Carries(FamilyBook book, World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { LastingId.IsNone: false } cold
        && book.Pregnancies.ContainsKey(cold.LastingId);

    #endregion

    #region Growing up

    /// <summary>
    /// Moves each child's height toward its adult height and marks it grown at the end. A child still named as its child record (one from a game
    /// saved before children got names) gets a random name.
    /// </summary>
    void Growth(World world, FamilySettings settings, double now)
    {
        foreach (var line in Book.Lineages.Values)
        {
            if (line.Grown || world.LastingIds.Find(line.Child) is not { IsNone: false } child || !world.Characters.IsAlive(child)) continue;

            GiveName(world, child, line.Child);
            float progress = (float)Math.Clamp((now - line.Born) / (Math.Max(1, settings.GrowthDays) * 24.0), 0, 1);
            if (progress >= 1 && !line.Grown)
            {
                line.Grown = true;
                Rename(world, child);
                GrewUp.Enqueue(child);
            }

            if (line.Body.Count > 0 && world.Characters.Cold(child.Slot) is { } cold) ChildHead.Show(cold, line.Grown ? 1 : progress);
            bool older = !line.Grown && ToddlerBody.Older(line) && Upgrade(world, child, line);
            if (!older && !line.Grown && progress - line.Shown < GrowthStep) continue;

            line.Shown = progress;
            SetHeight(world, child, line, progress);
        }
    }

    /// <summary>
    /// Moves a child growing from an older toddler body onto the current one (<see cref="ToddlerBody.Upgrade"/>); whether it could.
    /// </summary>
    bool Upgrade(World world, CharacterId child, Lineage line)
    {
        if (LookOf(world, child) is not { } look) return false;

        ToddlerBody.Upgrade(line, look);
        log($"{LogName.Of(world, line.Child)} grows from the newer toddler look");
        return true;
    }

    /// <summary>
    /// Growing children the character editor changed since the last check (<see cref="ToddlerEdits"/>); not saved: a load gives every child its
    /// grown look's size for its progress anyway.
    /// </summary>
    readonly HashSet<LastingId> _edited = [];

    /// <summary>
    /// Brings each growing child the editor changed back to its size for how far it has grown, taking what the player moved in the growing
    /// sliders as the look it grows up to.
    /// </summary>
    void Reshape(World world)
    {
        foreach (var id in _edited.OrderBy(i => i.Value).ToArray())
        {
            if (Book.Lineages.GetValueOrDefault(id) is not { Grown: false } line || Resolve(world, id) is not { } child) continue;
            if (LookOf(world, child) is not { } edited) continue;

            var race = world.Characters.Cold(child.Slot)?.Appearance?.Race;
            var shown = race is not null ? data.Appearances?.Sanitize(ToddlerEdits.Now(line, edited), race) : null;
            ToddlerEdits.Retarget(line, edited, shown);
            SetHeight(world, child, line, line.Shown);
            log($"{LogName.Of(world, id)} was edited: kept at its growing size");
        }

        _edited.Clear();
    }

    /// <summary>
    /// Gives a child who just stood up a random name from the game's lists for its sex, as a named recruit gets, instead of its child record's
    /// ("Shek child").
    /// </summary>
    void GiveName(World world, CharacterId child, LastingId id)
    {
        if (world.Characters.Cold(child.Slot) is not { } cold || data.Db.Find(cold.RecordId) is not { } record) return;

        bool female = cold.Appearance?.Female ?? false;
        ulong roll = Rng.Hash(world.Seed, id.Value, purpose, NameSalt);
        if (ChildName(cold.Name, record.Name, data.Appearances is { } looks ? n => looks.RandomName(female, n) : _ => null, roll) is { } name)
            cold.Name = name;
    }

    /// <summary>
    /// The name a child who just stood up takes: one <paramref name="pick"/> gives by <paramref name="roll"/> while it still has its child record's
    /// (<paramref name="record"/>), else null (it has a name already, or the game has no names).
    /// </summary>
    public static string? ChildName(string name, string record, Func<ulong, string?> pick, ulong roll) =>
        string.Equals(name, record, StringComparison.Ordinal) && pick(roll) is { Length: > 0 } picked ? picked : null;

    /// <summary>
    /// Gives a grown child its race's name when it still has its child record's ("Wolfkin child"); a name the player gave stays.
    /// </summary>
    void Rename(World world, CharacterId child)
    {
        if (world.Characters.Cold(child.Slot) is not { } cold || data.Db.Find(cold.RecordId) is not { } record) return;

        string race = record.GetReferences("race") is [var first, ..] ? data.Db.Find(first.TargetStringId)?.Name ?? "" : "";
        if (GrownName(cold.Name, record.Name, race) is not { } name) return;

        log($"{LogName.Of(world, world.LastingIds.GetOrGive(child))} grew up: now {name}");
        cold.Name = name;
    }

    /// <summary>
    /// The name a grown child takes: its race's (<paramref name="race"/>) while it still has its child record's (<paramref name="record"/>),
    /// else null (the player named it, or there is no race name).
    /// </summary>
    public static string? GrownName(string name, string record, string race) =>
        race.Length > 0 && string.Equals(name, record, StringComparison.Ordinal) ? race : null;

    /// <summary>
    /// How far growing up moves between two look edits (a twentieth: about every day and a half of thirty).
    /// </summary>
    const float GrowthStep = 0.05f;

    /// <summary>
    /// Sets the child's height and body for <paramref name="progress"/>: past the editor's limits while it grows, as an edit once grown.
    /// </summary>
    void SetHeight(World world, CharacterId child, Lineage line, float progress)
    {
        if (float.IsNaN(line.StartHeight) || float.IsNaN(line.AdultHeight) || LookOf(world, child) is not { } look) return;

        look.Floats[Inheritance.HeightSlider] = Inheritance.Height(line.StartHeight, line.AdultHeight, progress);
        foreach (var (slider, (start, adult)) in line.Body) look.Floats[slider] = ToddlerBody.At(start, adult, progress);
        if (progress >= 1) GrownLook(world, child, line, look);
        else Childlike(world, child, line, look);
        if (progress >= 1) Edit(world, child, look);
        else if (line.Body.Count > 0) Give(world, child, Inheritance.Beardless(look));
        else Edit(world, child, Inheritance.Beardless(look));
    }

    #endregion

    #region Toddlers

    /// <summary>
    /// The salt of a first steps stumble's rolls.
    /// </summary>
    const ulong StumbleSalt = 0x5254_5753_5455_4D42;

    /// <summary>
    /// The children the first steps speed cap is on (not saved: the engine does not save caps, and the next check sets them again).
    /// </summary>
    readonly HashSet<CharacterId> _firstSteps = [];

    /// <summary>
    /// The tick each child in its first steps stumbles next, once walking (not saved: a load rolls it again).
    /// </summary>
    readonly Dictionary<CharacterId, long> _nextStumble = [];

    /// <summary>
    /// The tick each stumbling child's stumble clip ends.
    /// </summary>
    readonly Dictionary<CharacterId, long> _stumbleUntil = [];

    /// <summary>
    /// The children whose fixed speed the mod holds at <see cref="Toddler.StumbleHold"/> for a stumble (not saved: the engine does not save it).
    /// </summary>
    readonly HashSet<CharacterId> _heldStill = [];

    /// <summary>
    /// The races as their records have them, before any modifier, by RACE string id: a child's own running value is read from these.
    /// </summary>
    readonly Dictionary<string, Meitou.Data.Gameplay.Bodies.RaceData?> _ownRaces = new(StringComparer.Ordinal);

    /// <summary>
    /// Keeps the Toddler effect on each growing child and First steps on each still walking up to speed or stumbling after standing up, then
    /// caps their speed and trips them up (docs/repopulate-the-wasteland.md "Growing up").
    /// </summary>
    void Toddlers(World world, FamilySettings settings, double now)
    {
        var stepping = new SortedDictionary<int, (CharacterId Child, LastingId Id, double Hours, bool Stumbles)>();
        foreach (var line in Book.Lineages.Values)
        {
            if (world.LastingIds.Find(line.Child) is not { IsNone: false } child || !world.Characters.IsAlive(child)) continue;

            float athletics = world.Characters.Cold(child.Slot)?.Stats?.Athletics ?? 0;
            bool stumbles = !line.Grown && Toddler.Stumbles(line.Born, now, settings.FirstStepsDays, athletics);
            double walkUp = line.Grown ? 0 : Toddler.WalkUpLeft(line.Born, now, settings.WalkUpDays);
            double first = Math.Max(walkUp, stumbles ? Toddler.FirstStepsLeft(line.Born, now, settings.FirstStepsDays) : 0);
            Keep(world, child, Toddler.Effect, line.Grown ? 0 : Toddler.GrowingLeft(line.Born, now, settings.GrowthDays));
            Keep(world, child, Toddler.FirstSteps, first);
            if (first > 0) stepping[child.Slot] = (child, line.Child, now - line.Born, stumbles);
        }

        var steppingNow = stepping.Values.Select(s => s.Child).ToHashSet();
        foreach (var who in _firstSteps.Where(c => !steppingNow.Contains(c)).ToArray()) StopSteps(world, who);
        foreach (var (child, id, hours, stumbles) in stepping.Values) Step(world, settings, child, id, hours, stumbles);
    }

    /// <summary>
    /// Puts <paramref name="effect"/> on for the hours left, or takes it off with none left.
    /// </summary>
    static void Keep(World world, CharacterId who, StatusEffect effect, double hours)
    {
        bool on = effect.On(world, who) is not null;
        if (hours > 0 && !on) effect.Apply(world, who, hours);
        else if (hours <= 0 && on) effect.Remove(world, who);
    }

    /// <summary>
    /// One check of a child's first steps: a stumble when one is due, it still stumbles and it walks, and its speed cap (none at all while it
    /// stumbles), <paramref name="hours"/> after it stood up. The cap is put on twice: as an engine speed cap, which holds at once but only out
    /// of a fight, and as a cap on the running speed range, which holds the top speed itself, running at a foe included.
    /// </summary>
    void Step(World world, FamilySettings settings, CharacterId who, LastingId id, double hours, bool stumbles)
    {
        var cold = world.Characters.Cold(who.Slot)!;
        long tick = world.Tick;
        _firstSteps.Add(who);

        bool stumbling = _stumbleUntil.TryGetValue(who, out long until) && tick <= until;
        if (!stumbling) _stumbleUntil.Remove(who);
        if (!stumbles) _nextStumble.Remove(who);
        else if (!_nextStumble.ContainsKey(who)) _nextStumble[who] = NextStumble(world, id, tick);
        if (stumbles && !stumbling && tick >= _nextStumble[who] && Stumble(world, who, id, cold, tick))
        {
            stumbling = true;
            _nextStumble[who] = NextStumble(world, id, tick);
        }

        float cap = Toddler.Cap(OwnRunValue(cold), hours, settings.WalkUpDays);
        cold.SpeedCaps.Set(Toddler.CapKey, stumbling ? 0 : cap);
        HoldStill(who, cold, stumbling);
        if (cold.Stats is { } stats)
            world.Modifiers.ForCharacter(who).Set(Toddler.CapKey, RunSpeed, ModifierOp.Cap, Toddler.RangeCap(cap, stats.Scale));
    }

    /// <summary>
    /// Holds a stumbling child still in a fight too, where the engine's speed caps do not reach: its fixed speed (<c>SpeedOverride</c>) at
    /// <see cref="Toddler.StumbleHold"/>, so it stops and the stumble clip plays and throws it forwards (the engine plays a held clip only on a
    /// character standing still). Gives the fixed speed back once the stumble is over; never takes one the mod did not set.
    /// </summary>
    void HoldStill(CharacterId who, CharacterCold cold, bool stumbling)
    {
        bool ours = _heldStill.Contains(who);
        cold.SpeedOverride = Toddler.HeldSpeed(cold.SpeedOverride, stumbling, ours);
        if (stumbling && cold.SpeedOverride == Toddler.StumbleHold) _heldStill.Add(who);
        else _heldStill.Remove(who);
    }

    /// <summary>
    /// The target of the first steps cap on the running speed range.
    /// </summary>
    static ModifierTarget RunSpeed => ModifierTarget.Of(BodyNumber.RunSpeed);

    /// <summary>
    /// The character's running value (its top speed unhurt, fed and unladen) from its race's own record, so the mod's cap on the range does not
    /// feed back into it; its mover's top speed when the race is not a record.
    /// </summary>
    float OwnRunValue(CharacterCold cold)
    {
        var race = cold.Race is { StringId.Length: > 0 } now ? OwnRace(now.StringId) : null;
        return race is not null && cold.Stats is { } stats ? Speed.RunValue(race, stats) : cold.MoverTopSpeed ?? TopSpeedDelay.NewMoverSpeed;
    }

    /// <summary>
    /// The race of RACE string id <paramref name="raceId"/> as its record has it, read once; null when the id is not a race.
    /// </summary>
    Meitou.Data.Gameplay.Bodies.RaceData? OwnRace(string raceId)
    {
        if (_ownRaces.TryGetValue(raceId, out var known)) return known;

        var race = data.Db.Find(raceId) is { Type: FcsRecordType.Race } record ? Meitou.Data.Gameplay.Bodies.RaceData.From(record, data.Db) : null;
        _ownRaces[raceId] = race;
        return race;
    }

    /// <summary>
    /// The tick of the stumble after <paramref name="tick"/>: 10 to 30 seconds on, rolled from the child and the tick.
    /// </summary>
    long NextStumble(World world, LastingId id, long tick)
    {
        float seconds = Toddler.SecondsToStumble(Roll(world, id.Value, StumbleSalt, (int)(tick & int.MaxValue)));
        return tick + Math.Max(1, (long)MathF.Ceiling(seconds / world.TickSeconds));
    }

    /// <summary>
    /// Trips the child up when it may stumble: the engine's light hit reaction from the front, played as a mod clip for its length while the
    /// speed cap stops it. False when it may not, or no clip fits.
    /// </summary>
    bool Stumble(World world, CharacterId who, LastingId id, CharacterCold cold, long tick)
    {
        float speed = world.Characters.Next[who.Slot].Velocity.Length();
        bool standing = cold.Medical is { Standing: true };
        bool held = cold.InSomething != HeldState.None;
        bool charging = Toddler.Charging(cold.CombatRunning, cold.Steer?.ChaseTarget ?? -1);
        if (!Toddler.MayStumble(standing, held, !cold.CarriedBy.IsNone, cold.InCombat, charging, speed)) return false;
        if (cold.ModClip is { } playing && playing.Until >= tick) return false;
        if (world.SystemOf<CombatSystem>()?.StumbleChooser is not { } choose || world.SystemOf<Meitou.Simulation.Movement.AnimationSystem>()?.Library is not { } library)
            return false;

        var parts = cold.Medical!.Parts.Select(p => p.Template.StringId).ToArray();
        if (parts.Length == 0) return false;
        var legs = cold.Medical.Parts.Where(p => p.Template.Type == Meitou.Data.Gameplay.Bodies.BodyPartType.Leg).Select(p => p.Template.StringId).ToArray();
        int start = (int)(Roll(world, id.Value, StumbleSalt + 1, (int)(tick & int.MaxValue)) * parts.Length) % parts.Length;
        float roll = Roll(world, id.Value, StumbleSalt + 2, (int)(tick & int.MaxValue));
        var stumble = Toddler.Stumble(legs, parts, start, (part, big) => choose(cold, part, big, Toddler.StumbleFromBehind, roll));
        if (stumble is not { } clip) return false;

        long end = tick + Math.Max(1, (long)MathF.Ceiling(clip.Seconds / world.TickSeconds));
        cold.ModClip = new Meitou.Simulation.Carriers.ModClip(library.Definitions[clip.Clip].Name, end);
        _stumbleUntil[who] = end;
        return true;
    }

    /// <summary>
    /// Ends a child's first steps: its speed cap and stumble clock go.
    /// </summary>
    void StopSteps(World world, CharacterId who)
    {
        _firstSteps.Remove(who);
        _nextStumble.Remove(who);
        _stumbleUntil.Remove(who);
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold)
        {
            _heldStill.Remove(who);
            return;
        }

        HoldStill(who, cold, false);
        cold.SpeedCaps.Remove(Toddler.CapKey);
        if (cold.Stats is not null) world.Modifiers.ForCharacter(who).Remove(Toddler.CapKey, RunSpeed, ModifierOp.Cap);
    }

    #endregion

    #region Postpartum

    /// <summary>
    /// Keeps each birth parent's Postpartum effect for the setting's hours after the birth, putting it back when something took it off early
    /// (a bathhouse soak) unless the setting lets baths clear it; then holds everyone who has it at <see cref="Postpartum.MoveFactor"/> of their
    /// top speed.
    /// </summary>
    void Recovery(World world, FamilySettings settings, double now)
    {
        if (!settings.BathsClearPostpartum)
        {
            foreach (var (parent, left) in Postpartum.Recovering(Book.Deliveries(), now, settings.PostpartumHours).Values)
            {
                if (Resolve(world, parent) is { } who && Postpartum.Effect.On(world, who) is null) Postpartum.Effect.Apply(world, who, left);
            }
        }

        var recovering = new HashSet<CharacterId>();
        foreach (var birth in Book.Deliveries())
        {
            if (Resolve(world, birth.BirthParent) is { } who && world.Characters.Cold(who.Slot) is { } cold && Postpartum.On(cold))
                recovering.Add(who);
        }

        foreach (var who in _capped.Where(c => !recovering.Contains(c)).ToArray()) Uncap(world, who);
        foreach (var who in recovering.OrderBy(c => c.Slot))
        {
            float top = world.Characters.Next[who.Slot].MaxSpeed;
            world.Characters.Cold(who.Slot)!.SpeedCaps.Set(Postpartum.CapKey, Postpartum.Cap(top));
            _capped.Add(who);
        }

        _postpartum = recovering.ToFrozenSet();
    }

    /// <summary>
    /// Takes the postpartum speed cap off <paramref name="who"/>.
    /// </summary>
    void Uncap(World world, CharacterId who)
    {
        _capped.Remove(who);
        if (world.Characters.TryResolveNext(who, out int slot)) world.Characters.Cold(slot)?.SpeedCaps.Remove(Postpartum.CapKey);
    }

    public float Rate(World world, in CombatSpeedAsk ask) => Postpartum.Rate(ask.Kind, ask.Rate, _postpartum.Contains(ask.Character));

    #endregion

    #region Published views

    /// <summary>
    /// Keeps a growing child's part health in step with its maximum (<see cref="Growing.FleshAfter"/>): the part filter lowers the maximum,
    /// but the health a child stood up with is an adult's.
    /// </summary>
    void ScaleHealth(World world, CharacterId child, float factor)
    {
        if (world.Characters.Cold(child.Slot)?.Medical is not { } medical) return;

        float? was = _scaled.TryGetValue(child, out float f) ? f : null;
        if (was == factor) return;

        foreach (var part in medical.Parts) part.Flesh = Growing.FleshAfter(part.Flesh, part.StoredMaxHp, was, factor);
        if (factor >= 1) _scaled.Remove(child);
        else _scaled[child] = factor;
    }

    /// <summary>
    /// Publishes the learners and the children's health factors for the filters.
    /// </summary>
    void Publish(World world, FamilySettings settings, double now)
    {
        var learning = new HashSet<CharacterId>();
        var frail = new Dictionary<CharacterId, float>();
        foreach (var line in Book.Lineages.Values)
        {
            if (line.Grown || world.LastingIds.Find(line.Child) is not { IsNone: false } child || !world.Characters.IsAlive(child)) continue;

            if (NearParent(world, child, line)) learning.Add(child);
            float progress = (float)Math.Clamp((now - line.Born) / (Math.Max(1, settings.GrowthDays) * 24.0), 0, 1);
            float factor = Growing.HealthFactor(settings.NewbornHealthPercent, progress);
            if (factor < 1) frail[child] = factor;
            ScaleHealth(world, child, factor);
        }

        _learning = learning.ToFrozenSet();
        _frail = frail.ToFrozenDictionary();
        View = Views(world, settings, now);
        InLabor = Laboring(world);
    }

    /// <summary>
    /// The names of the living carriers whose labor runs now; a labor whose pregnancy is gone is dropped.
    /// </summary>
    List<string> Laboring(World world)
    {
        foreach (var gone in _labor.Keys.Where(id => !Book.Pregnancies.ContainsKey(id)).ToArray()) _labor.Remove(gone);

        var names = new List<string>();
        foreach (var (id, end) in _labor.OrderBy(l => l.Key.Value))
        {
            if (world.Tick >= end || Resolve(world, id) is not { } who) continue;

            names.Add(NameOf(world, who));
            _lying.Add(who);
        }

        return names;
    }

    /// <summary>
    /// The family view of every living character the book names and every living player character (the editor's tick boxes need their roles).
    /// </summary>
    FamilyView Views(World world, FamilySettings settings, double now)
    {
        var people = new Dictionary<CharacterId, PersonView>();
        foreach (var id in Mentioned())
        {
            if (Resolve(world, id) is not { } who) continue;

            people[who] = PersonOf(world, settings, id, who, now);
        }

        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Medical.Dead: false } cold) continue;

            var who = table.IdOf(s);
            if (!people.ContainsKey(who)) people[who] = PersonOf(world, settings, cold.LastingId, who, now);
        }

        return new FamilyView(people.ToFrozenDictionary());
    }

    /// <summary>
    /// Every lasting id the book names.
    /// </summary>
    IEnumerable<LastingId> Mentioned() => Book.Couples.SelectMany(c => (LastingId[])[c.A, c.B])
        .Concat(Book.Pregnancies.Keys)
        .Concat(Book.Lineages.Values.SelectMany(l => (LastingId[])[l.Child, l.BirthParent, l.OtherParent]))
        .Concat(Book.Overrides.Keys)
        .Where(id => !id.IsNone)
        .Distinct();

    /// <summary>
    /// One character's family view.
    /// </summary>
    PersonView PersonOf(World world, FamilySettings settings, LastingId id, CharacterId who, double now)
    {
        var pregnancy = Book.Pregnancies.GetValueOrDefault(id);
        var line = Book.Lineages.GetValueOrDefault(id);
        int? growing = line is { Grown: false }
            ? (int)Math.Ceiling(Math.Max(0, line.Born + Math.Max(1, settings.GrowthDays) * 24.0 - now) / 24)
            : null;
        return new PersonView(
            [.. Book.CouplesOf(id).Select(c => CoupleViewOf(world, c, id))],
            pregnancy is null ? null : Stages.DaysLeft(pregnancy.Conceived, now, settings.PregnancyDays),
            pregnancy is null ? null : Stages.StageAt(Stages.Progress(pregnancy.Conceived, now, settings.PregnancyDays)),
            growing,
            line is null ? null : RelativeOf(world, line.BirthParent),
            line is null ? null : RelativeOf(world, line.OtherParent),
            [.. Kinship.Children(Book, id).Select(c => RelativeOf(world, c))],
            [.. Kinship.Siblings(Book, id).Select(c => RelativeOf(world, c))],
            Book.Overrides.GetValueOrDefault(id),
            Conception.RoleOf(Book, races, PartnerOf(world, who, id)),
            NameOf(world, who),
            RaceName(world, who));
    }

    /// <summary>
    /// One of <paramref name="id"/>'s couples as the interface shows it.
    /// </summary>
    CoupleView CoupleViewOf(World world, Couple couple, LastingId id) => new(
        RelativeOf(world, couple.Other(id)),
        couple.Trying,
        animations.Find(couple.Animation)?.Id,
        _staging.GetValueOrDefault((couple.A.Value, couple.B.Value)),
        couple.Off.ToFrozenSet(StringComparer.Ordinal),
        couple.Swapped.ToFrozenSet(StringComparer.Ordinal));

    /// <summary>
    /// A relative by lasting id: name and whether alive, as far as the world still knows them.
    /// </summary>
    Relative RelativeOf(World world, LastingId id)
    {
        var who = world.LastingIds.Find(id);
        string name = who.IsNone ? Book.Names.GetValueOrDefault(id) ?? "" : NameOf(world, who);
        return new Relative(id, who, name, !who.IsNone && world.Characters.IsAlive(who));
    }

    /// <summary>
    /// The debug row's text: couples, pregnancies and children.
    /// </summary>
    public string Describe()
    {
        var view = View;
        if (view.People.Count == 0) return "No couples, pregnancies or children yet.";

        return string.Join("; ", view.People.Values
            .Where(p => p.Couples.Count > 0 || p.DaysLeft is not null || p.GrowingDaysLeft is not null)
            .Select(Line));
    }

    static string Line(PersonView p) => string.Join(", ", new[]
    {
        p.Couples.Count > 0 ? string.Join(", ", p.Couples.Select(c => $"partner {c.Partner.Name}{(c.Trying ? " (trying)" : "")}")) : null,
        p.DaysLeft is { } days ? $"pregnant, {days} days left" : null,
        p.GrowingDaysLeft is { } grow ? $"growing up, {grow} days left" : null,
    }.Where(s => s is not null));

    /// <summary>
    /// A text's FNV-1a hash (the same on every machine, unlike <see cref="string.GetHashCode()"/>).
    /// </summary>
    internal static ulong Fnv(string text)
    {
        ulong h = 0xcbf29ce484222325;
        foreach (char ch in text) h = (h ^ ch) * 0x100000001b3;
        return h;
    }

    /// <summary>
    /// Whether a living parent stands within <see cref="LearningReach"/> of the child.
    /// </summary>
    static bool NearParent(World world, CharacterId child, Lineage line)
    {
        var at = world.Characters.Next[child.Slot].Position;
        foreach (var parent in (LastingId[])[line.BirthParent, line.OtherParent])
        {
            if (world.LastingIds.Find(parent) is not { IsNone: false } p || !world.Characters.IsAlive(p)) continue;
            if (Vector3.DistanceSquared(world.Characters.Next[p.Slot].Position, at) <= LearningReach * LearningReach) return true;
        }

        return false;
    }

    public float Gain(World world, in ExperienceGain gain) => _learning.Contains(gain.Character) ? gain.Amount * LearningBonus : gain.Amount;

    public float Max(World world, in PartMaxAsk ask) => _frail.TryGetValue(ask.Character, out float f) ? ask.Max * f : ask.Max;

    #endregion

    #region World and saving

    public void Ready(World world, bool fromSave)
    {
        var settings = FamilySettings.Current;

        // A save may hold a pregnancy whose parent counts as a child now: it ends before anything of it is shown.
        SeeOutsideChildren(world);
        EndChildPregnancies(world);
        foreach (var p in Book.Pregnancies.Values)
        {
            if (world.LastingIds.Find(p.Carrier) is { IsNone: false } carrier)
                ShowStage(world, carrier, Stages.StageAt(Stages.Progress(p.Conceived, world.GameHours, settings.PregnancyDays)), settings.Penalties);
        }

        _capped.Clear();
        _scaled.Clear();
        _firstSteps.Clear();
        _nextStumble.Clear();
        _stumbleUntil.Clear();
        _heldStill.Clear();
        Nursery.Loaded();
        Recovery(world, settings, world.GameHours);
        Publish(world, settings, world.GameHours);
    }

    public void Write(Stream stream) => Book.Write(stream);

    public void Read(Stream stream) => Book.Read(stream);

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Couples.Count);
        foreach (var c in Book.Couples)
        {
            hasher.Add((long)c.A.Value);
            hasher.Add((long)c.B.Value);
            hasher.Add(c.Trying);
            hasher.Add(c.RolledDay);
            foreach (string id in c.Off.Order(StringComparer.Ordinal)) hasher.Add(Fnv(id));
            hasher.Add(c.Off.Count);
            foreach (string id in c.Swapped.Order(StringComparer.Ordinal)) hasher.Add(Fnv(id));
            hasher.Add(c.Swapped.Count);
        }

        hasher.Add(Book.Pregnancies.Count);
        hasher.Add(Book.Lineages.Count);
        hasher.Add(Book.Babies.Count);
        foreach (var b in Book.Babies.Values.OrderBy(b => b.Key))
        {
            hasher.Add(b.Crib is null ? 0UL : Fnv(b.Crib));
            hasher.Add(b.Health);
            hasher.Add(b.SafeUntil);
        }
    }

    #endregion

    #region Bed clothes

    /// <summary>
    /// Each grown partner living in the world once, with their half of a bed (<see cref="Conception.BirthClipFirst"/>, as their couple animation
    /// places them): the partners bed clothes are for (<see cref="BedClothesSystem"/>). One with several partners takes the half of the couple
    /// whose partner shares their bed, else of their first couple by partner id. A growing child is never one.
    /// </summary>
    public IEnumerable<(LastingId Id, CharacterId Who, BedRole Role)> BedPartners(World world)
    {
        var roles = new SortedDictionary<ulong, (LastingId Id, CharacterId Who, BedRole Role, bool Shared)>();
        foreach (var couple in Book.Couples.OrderBy(c => c.A.Value).ThenBy(c => c.B.Value))
        {
            if (Book.IsChild(couple.A) || Book.IsChild(couple.B)) continue;
            if (Resolve(world, couple.A) is not { } a || Resolve(world, couple.B) is not { } b) continue;

            bool aBirths = Conception.BirthClipFirst(Book, races, PartnerOf(world, a, couple.A), PartnerOf(world, b, couple.B));
            bool shared = InOneBed(world, a, b);
            Keep(roles, couple.A, a, aBirths ? BedRole.Birth : BedRole.Sire, shared);
            Keep(roles, couple.B, b, aBirths ? BedRole.Sire : BedRole.Birth, shared);
        }

        return roles.Values.Select(r => (r.Id, r.Who, r.Role));
    }

    /// <summary>
    /// Keeps a partner's bed half: the first one seen, unless a later couple shares their bed and the kept one does not.
    /// </summary>
    static void Keep(SortedDictionary<ulong, (LastingId, CharacterId, BedRole, bool Shared)> roles, LastingId id, CharacterId who, BedRole role,
        bool shared)
    {
        if (roles.TryGetValue(id.Value, out var kept) && (kept.Shared || !shared)) return;

        roles[id.Value] = (id, who, role, shared);
    }

    /// <summary>
    /// Whether both lie in the same bed, whatever it is.
    /// </summary>
    static bool InOneBed(World world, CharacterId a, CharacterId b) =>
        world.Characters.Cold(a.Slot) is { InSomething: HeldState.Bed, InWhat: { } bed }
        && world.Characters.Cold(b.Slot) is { InSomething: HeldState.Bed } cb && cb.InWhat == bed;

    #endregion

    #region Helpers

    /// <summary>
    /// A pregnancy effect: its name, and athletics and strength times <paramref name="factor"/> (none at 1).
    /// </summary>
    static StatusEffect Effect(string id, string name, float factor) => new(id, name)
    {
        Description = ModText.Get("Expecting a child. The family window shows the days left."),
        Terms = factor >= 1
            ? []
            :
            [
                new StatusEffectTerm(ModifierTarget.Of(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Athletics), ModifierOp.Multiply, factor),
                new StatusEffectTerm(ModifierTarget.Of(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Strength), ModifierOp.Multiply, factor),
            ],
    };

    /// <summary>
    /// The character's lasting id, given if needed; none for one not in the world.
    /// </summary>
    static LastingId Id(World world, CharacterId who) => world.Characters.TryResolveNext(who, out _) ? world.LastingIds.GetOrGive(who) : default;

    /// <summary>
    /// The living character with <paramref name="id"/>, null when gone or dead.
    /// </summary>
    static CharacterId? Resolve(World world, LastingId id) =>
        world.LastingIds.Find(id) is { IsNone: false } c && world.Characters.IsAlive(c) ? c : null;

    /// <summary>
    /// Whether <paramref name="who"/> is a living player character.
    /// </summary>
    static bool IsPlayerAlive(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int s) && world.Characters.IsAlive(who) && world.Characters.Cold(s) is { IsPlayer: true };

    /// <summary>
    /// A partner as conception sees them.
    /// </summary>
    static Partner PartnerOf(World world, CharacterId who, LastingId id)
    {
        var cold = world.Characters.Cold(who.Slot)!;
        return new Partner(id, cold.Race?.StringId ?? cold.Appearance?.Race.StringId ?? "", cold.Appearance?.Female ?? false);
    }

    /// <summary>
    /// The character's name, or "Someone".
    /// </summary>
    static string NameOf(World world, CharacterId who) =>
        !who.IsNone && world.Characters.TryResolveNext(who, out int s) && world.Characters.Cold(s) is { Name.Length: > 0 } c ? c.Name : ModText.Get("Someone");

    /// <summary>
    /// The name of the character's race, or "".
    /// </summary>
    static string RaceName(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot) is { } c ? c.Race?.Name ?? c.Appearance?.Race.Name ?? "" : "";

    static CharacterStats? StatsOf(World world, CharacterId who) =>
        !who.IsNone && world.Characters.TryResolveNext(who, out int s) ? world.Characters.Cold(s)?.Stats : null;

    /// <summary>
    /// A copy of the character's look record, null without one.
    /// </summary>
    static FcsRecord? LookOf(World world, CharacterId who) =>
        !who.IsNone && world.Characters.TryResolveNext(who, out int s) && world.Characters.Cold(s)?.Appearance?.Body?.Record is { } look
            ? Meitou.Data.Characters.CharacterDraft.Copy(look)
            : null;

    /// <summary>
    /// The parent the child <paramref name="key"/> favours, rolled once per child.
    /// </summary>
    Parent Favoured(World world, ulong key) => Roll(world, key, FavourSalt, 0) < 0.5f ? Parent.Birth : Parent.Other;

    /// <summary>
    /// A roll in [0, 1) for the child <paramref name="key"/>, the salt and the index.
    /// </summary>
    float Roll(World world, ulong key, ulong salt, int i) => Rng.Float(Rng.Hash(world.Seed, key, purpose, salt ^ (ulong)i));

    /// <summary>
    /// Whether <paramref name="id"/> under <paramref name="key"/> survives the engine's look check for <paramref name="race"/> and the look's sex
    /// (a head or hair the race doesn't offer would become its first head or none); false without the install's looks.
    /// </summary>
    bool Fits(FcsRecord look, string key, string id, GameRecord race)
    {
        var proposed = Meitou.Data.Characters.CharacterDraft.Copy(look);
        proposed.Strings[key] = id;
        return data.Appearances?.Sanitize(proposed, race)?.Strings.GetValueOrDefault(key) == id;
    }

    /// <summary>
    /// Keeps a growing child's <paramref name="look"/> to a child's head and hair (<see cref="ChildLooks.Childlike"/>), picked from what its race
    /// offers its sex by rolls of its own; whether it changed the look. Nothing without the child's race.
    /// </summary>
    bool Childlike(World world, CharacterId child, Lineage line, FcsRecord look)
    {
        if (world.Characters.Cold(child.Slot)?.Appearance?.Race is not { } race) return false;

        bool female = look.Bools.TryGetValue("sex female", out bool f) && f;
        return ChildLooks.Childlike(look, line, key => Offered(race, key, female), (key, id) => Fits(look, key, id, race),
            i => Roll(world, line.Child.Value, ChildLookSalt, i));
    }

    /// <summary>
    /// Gives a grown child's <paramref name="look"/> back the head and hair it inherited (<see cref="ChildLooks.Grown"/>).
    /// </summary>
    void GrownLook(World world, CharacterId child, Lineage line, FcsRecord look)
    {
        if (world.Characters.Cold(child.Slot)?.Appearance?.Race is not { } race) return;

        ChildLooks.Grown(look, line, (key, id) => Fits(look, key, id, race));
    }

    /// <summary>
    /// The heads <paramref name="race"/> offers the sex, or its hair styles, by string id.
    /// </summary>
    static IEnumerable<string> Offered(GameRecord race, string key, bool female) =>
        race.GetReferences(key == ChildLooks.HeadKey ? female ? "heads female" : "heads male" : "hairs").Select(r => r.TargetStringId);

    static float HeightOf(World world, CharacterId who) =>
        LookOf(world, who)?.Floats.TryGetValue(Inheritance.HeightSlider, out float h) == true ? h : float.NaN;

    /// <summary>
    /// Applies a look to the character as a recruit's edit (race, sex and name kept).
    /// </summary>
    void Edit(World world, CharacterId who, FcsRecord look)
    {
        string name = world.Characters.Cold(who.Slot)?.Name ?? "";
        CharacterEditing.Apply(world, data, new EditCharacter(who, look, name, EditKind.Recruit) { Tick = world.Tick, AnyCharacter = true });
    }

    #endregion
}
