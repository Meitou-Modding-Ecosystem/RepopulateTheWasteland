using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation.Production;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The Feed babies job (docs/repopulate-the-wasteland.md "Baby food"), given at a crib: while the crib's baby has eaten half its belly
/// (<see cref="BabyFood.Belly"/>), the worker takes a jar of baby food from a store of the crib's outpost when it carries none, walks to the crib
/// and feeds the baby there (<see cref="BabyFood.Eat"/>). <c>babies</c> gives the book's babies.
/// </summary>
public sealed class FeedJob(Func<IReadOnlyDictionary<ulong, Baby>> babies) : IJobSource
{
    #region State

    /// <summary>
    /// The job's type (README "Numbers"), also its act-out's row.
    /// </summary>
    public const int Number = 5600;

    /// <summary>
    /// The job's type.
    /// </summary>
    public static TaskType Type => (TaskType)Number;

    /// <summary>
    /// The job's name in the jobs panel.
    /// </summary>
    public static readonly string Name = ModText.Mark("Feed babies");

    /// <summary>
    /// The offer on the crib's menu.
    /// </summary>
    public static ModJobOffer Offer() => new(Type, [.. Ids.Cribs.Select(c => c.Crib)], ModText.Mark("Work as: Feed babies"), ModJobTakers.People);

    /// <summary>
    /// How near a stop counts as reached, in world units (0.1 m), on the ground plane.
    /// </summary>
    public const float Reach = 25;

    /// <summary>
    /// How near a store's middle counts as reached, in world units: a walk to a building stops at its edge (my choice: 6 m).
    /// </summary>
    public const float StoreReach = 60;

    /// <summary>
    /// How far a crib in no outpost looks for stores, in world units: the 125 m a new outpost starts with.
    /// </summary>
    public const float NoOutpostReach = 1250;

    /// <summary>
    /// Each worker's errand: the job's index in its list, the crib, and the store it fetches a jar from first (null: it carries one).
    /// </summary>
    readonly Dictionary<CharacterId, (int Job, string Crib, string? Store)> _errands = [];

    /// <summary>
    /// The errands under way.
    /// </summary>
    public int Busy => _errands.Count;

    #endregion

    #region Chooser

    /// <inheritdoc />
    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (CribOf(world, slot, k) is not { } crib) return DecisionCheck.No(null);
        if (_errands.TryGetValue(world.Characters.IdOf(slot), out var errand) && errand.Job == k) return DecisionCheck.Runs;
        if (Due(crib) is null) return DecisionCheck.No(null);

        return Carries(world, slot) || StoreWith(world, crib) is not null ? DecisionCheck.Run : DecisionCheck.No(null);
    }

    /// <inheritdoc />
    public void Start(World world, int slot, int k)
    {
        if (CribOf(world, slot, k) is not { } crib || Due(crib) is null) return;

        string? store = Carries(world, slot) ? null : StoreWith(world, crib)?.Id;
        if (store is null && !Carries(world, slot)) return;

        _errands[world.Characters.IdOf(slot)] = (k, crib.Id, store);
        Walk(world, slot);
    }

    /// <inheritdoc />
    public void Stop(World world, int slot, int k)
    {
        var who = world.Characters.IdOf(slot);
        if (!_errands.TryGetValue(who, out var errand) || errand.Job != k) return;

        _errands.Remove(who);
        TaskStart.Stand(world.Characters, slot);
    }

    #endregion

    #region Stepping

    /// <summary>
    /// Moves every errand on: at the store the worker takes a jar, at the crib it feeds the baby and the errand ends.
    /// </summary>
    public void Step(World world)
    {
        foreach (var (who, errand) in _errands.OrderBy(e => e.Key.Slot).ToArray())
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || !world.Characters.IsAlive(who) || !OnRow(world, slot)
                || Crib(world, errand.Crib) is not { } crib)
            {
                _errands.Remove(who);
                continue;
            }

            if (!Arrived(world, slot, Stop(world, slot, errand, crib), errand.Store is null ? Reach : StoreReach)) continue;

            if (errand.Store is { } store) Fetch(world, slot, who, errand, store);
            else Feed(world, slot, who, crib);
        }
    }

    /// <summary>
    /// Takes a jar from the store into the worker's inventory and walks on to the crib; ends the errand when the store has none or there is no
    /// room.
    /// </summary>
    void Fetch(World world, int slot, CharacterId who, (int Job, string Crib, string? Store) errand, string store)
    {
        var from = world.Machines.Find(store)?.Storage;
        var jar = from?.All().FirstOrDefault(i => Babies.IsFood(i.Record));
        if (jar is null || world.Characters.Cold(slot)?.Inventory is not { } inventory || !inventory.HasRoomFor(jar))
        {
            Finish(world, slot, who);
            return;
        }

        from!.Remove(jar);
        inventory.Add(jar);
        world.Machines.Touch();
        _errands[who] = errand with { Store = null };
        Walk(world, slot);
    }

    /// <summary>
    /// Feeds the crib's baby from the worker's inventory and ends the errand.
    /// </summary>
    void Feed(World world, int slot, CharacterId who, BuildSite crib)
    {
        if (BabyIn(crib) is { } baby && world.Characters.Cold(slot)?.Inventory is { } inventory && BabyFood.Eat(baby, [inventory]) > 0)
            world.Machines.Touch();
        Finish(world, slot, who);
    }

    /// <summary>
    /// Walks to the errand's next stop on the job's row.
    /// </summary>
    void Walk(World world, int slot)
    {
        var errand = _errands[world.Characters.IdOf(slot)];
        if (Crib(world, errand.Crib) is not { } crib) return;

        var point = Stop(world, slot, errand, crib);
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.GoTo, Type, TaskSource.Job) { Point = point, Job = errand.Job });
    }

    /// <summary>
    /// Where the errand's next stop is: the store's front, else the crib's carer spot nearest the worker.
    /// </summary>
    static Vector3 Stop(World world, int slot, (int Job, string Crib, string? Store) errand, BuildSite crib) =>
        errand.Store is { } store && world.Buildings.Find(store) is { } site
            ? site.Position
            : Babies.NodeNearest(crib.Position, crib.Rotation, world.Characters.Next[slot].Position);

    /// <summary>
    /// Ends the errand and lets the chooser pick the worker's next task.
    /// </summary>
    void Finish(World world, int slot, CharacterId who)
    {
        _errands.Remove(who);
        TaskStart.Stand(world.Characters, slot);
        if (world.Characters.Cold(slot) is { } cold) DecisionSystem.Request(cold);
    }

    #endregion

    #region Reading

    /// <summary>
    /// The baby lying in <paramref name="crib"/> that is due a meal: it has eaten half its belly.
    /// </summary>
    Baby? Due(BuildSite crib) => BabyIn(crib) is { } baby && baby.Fed <= BabyFood.Belly / 2 ? baby : null;

    /// <summary>
    /// The baby lying in <paramref name="crib"/> at the last family check.
    /// </summary>
    Baby? BabyIn(BuildSite crib) => babies().Values.Where(b => b.Crib == crib.Id).OrderBy(b => b.Key).FirstOrDefault();

    /// <summary>
    /// Whether the worker carries baby food.
    /// </summary>
    static bool Carries(World world, int slot) => world.Characters.Cold(slot)?.Inventory is { } inventory && BabyFood.Holds(inventory);

    /// <summary>
    /// The nearest store of the crib's outpost (within <see cref="NoOutpostReach"/> of a crib in none) holding a jar of baby food; null without.
    /// </summary>
    internal static BuildSite? StoreWith(World world, BuildSite crib) =>
        world.Buildings.All
            .Where(site => site.Complete && !site.Destroyed && site.Id != crib.Id && SameBase(crib, site))
            .Where(site => world.Machines.Find(site.Id) is { Data.IsStorage: true, Storage: { } store } && store.All().Any(i => Babies.IsFood(i.Record)))
            .OrderBy(site => Flat(site.Position, crib.Position))
            .ThenBy(site => site.Id, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// Whether <paramref name="site"/> is in the crib's outpost, or near it when the crib is in none.
    /// </summary>
    static bool SameBase(BuildSite crib, BuildSite site) =>
        crib.InNoTown ? Flat(crib.Position, site.Position) <= NoOutpostReach : !site.InNoTown && site.Town == crib.Town;

    /// <summary>
    /// The distance between two points on the ground plane.
    /// </summary>
    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    /// <summary>
    /// The crib of the worker's job <paramref name="k"/>, finished and standing; null for another job.
    /// </summary>
    static BuildSite? CribOf(World world, int slot, int k)
    {
        if (world.Characters.Cold(slot)?.Jobs is not { } jobs || (uint)k >= (uint)jobs.Count) return null;
        if (jobs[k] is not { Site: { } site } job || job.Type != Type) return null;

        return Crib(world, site);
    }

    /// <summary>
    /// The finished, standing crib <paramref name="id"/> in any look; null otherwise.
    /// </summary>
    static BuildSite? Crib(World world, string id) =>
        world.Buildings.Find(id) is { Complete: true, Destroyed: false } site && Ids.IsCrib(site.Record) ? site : null;

    /// <summary>
    /// Whether the worker still runs the job's row (another task, an order or a fight ends the errand).
    /// </summary>
    static bool OnRow(World world, int slot) => world.Characters.Cold(slot)?.Running is { Source: TaskSource.Job } run && run.Row == Type;

    /// <summary>
    /// Whether the worker stands within <paramref name="reach"/> of <paramref name="point"/> on its floor (<see cref="SameFloor"/>), still
    /// walking or not: a store's centre lies inside its mesh, so a walk to it never ends, and a worker who waited for it to end stood in the store
    /// for good. Measured flat alone, a worker on the floor below a crib fed its baby through the ceiling.
    /// </summary>
    internal static bool Arrived(World world, int slot, Vector3 point, float reach)
    {
        var at = world.Characters.Next[slot].Position;
        return Flat(at, point) <= reach && Math.Abs(at.Y - point.Y) <= SameFloor;
    }

    /// <summary>
    /// How far above or below a stop a worker may stand and still be on its floor: the engine's reach of a machine inside a building
    /// (<see cref="SiteReach.HeightLimit"/>, a storey being far taller).
    /// </summary>
    public static readonly float SameFloor = SiteReach.HeightLimit(door: false, inBuilding: true);

    #endregion
}
