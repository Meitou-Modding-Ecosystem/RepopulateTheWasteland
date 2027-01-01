using System.Collections.Frozen;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby item a newborn is, the Baby Carrier that holds one, the crib that
/// keeps one in its inventory (moved in and out by hand, as with any storage), and the walk to the crib its Age up row starts. Runs in the family system's serial step; the interface reads only
/// <see cref="View"/>. The family system ages a baby up (<see cref="AgeUp"/>). <c>make</c> makes an item of a record in place of the population's
/// item factory, and <c>storage</c> finds a crib's inventory in place of its machine's (tests).
/// </summary>
public sealed class Nursery(FamilyBook book, PopulationSystem? population, Action<string> log, Func<string, ItemInstance?>? make = null,
    Func<World, string, Inventory?>? storage = null)
{
    /// <summary>
    /// What the family system does to age a baby up: <c>(world, baby, character, at)</c> stands the child up at <c>at</c> in the character's
    /// squad and returns whether it could.
    /// </summary>
    public delegate bool AgeUp(World world, Baby baby, CharacterId who, IReadOnlyList<Vector3> spots);

    /// <summary>
    /// The babies as the interface shows them, published each check (any thread).
    /// </summary>
    public NurseryView View { get; private set; } = NurseryView.Empty;

    /// <summary>
    /// Crib rows whose character is walking to the crib, with the tick they give up (not saved: a load drops a walk under way).
    /// </summary>
    readonly Dictionary<CharacterId, (CribCommand Command, long Until)> _walking = [];

    /// <summary>
    /// The game hours of the last check, so a baby's "ready" notice is posted once, when it gets ready (NaN until the first check).
    /// </summary>
    double _checked = double.NaN;

    #region Birth

    /// <summary>
    /// Whether the data has the Baby item, so a birth gives the baby as one (else the child is born as a character).
    /// </summary>
    public bool Carries => make is not null || Ids.Newborns.All(n => population?.Data.Items.Info(n.Item) is not null);

    /// <summary>
    /// Gives the new baby to the birth parent as a Baby item (<see cref="Hold"/>), else lays it on the ground at their feet. False when the data
    /// has no Baby item (the child is born as a character instead).
    /// </summary>
    public bool Give(World world, CharacterId parent, Baby baby)
    {
        if (world.Characters.Cold(parent.Slot) is not { } cold) return false;

        book.Babies[baby.Key] = baby;
        if (Newborn(baby.Key) is not { } newborn)
        {
            book.Babies.Remove(baby.Key);
            return false;
        }

        bool held = Hold(cold, newborn);
        if (!held)
        {
            Lay(world, newborn, world.Characters.Next[parent.Slot].Position, 0);
            world.Post(ModText.Format("There was no room to carry the baby of {1} and {2}, so it was laid on the ground beside {1}. Pick it up or put it in a crib.",
                Name(world, baby.BirthParent), Name(world, baby.OtherParent)));
        }

        log($"baby {baby.Key} born to {LogName.Of(world, baby.BirthParent)} and {LogName.Of(world, baby.OtherParent)}"
            + (held ? "" : $", laid on the ground at {world.Characters.Next[parent.Slot].Position}"));
        return true;
    }

    /// <summary>
    /// A new Baby item tagged for baby <paramref name="key"/>, in the look the baby was born with (<see cref="Babies.ItemOf"/>; a baby not in the
    /// book takes the first); null without the record.
    /// </summary>
    ItemInstance? Newborn(ulong key)
    {
        string record = book.Babies.TryGetValue(key, out var baby) ? Babies.ItemOf(key, baby.BirthParent) : Ids.Newborn;
        if ((make is not null ? make(record) : population?.Data.Items.Create(record)) is not { } newborn) return null;

        newborn.ModTag = Babies.Tag(key);
        return newborn;
    }

    /// <summary>
    /// Lays baby <paramref name="key"/> on the ground at <paramref name="at"/>.
    /// </summary>
    void SetDown(World world, ulong key, Vector3 at, float yaw)
    {
        if (Newborn(key) is { } item) Lay(world, item, at, yaw);
    }

    /// <summary>
    /// The Baby items the mod itself laid on the ground since the last check: their babies are safe from predators for a while
    /// (<see cref="GroundBabies.LaidSafeHours"/>).
    /// </summary>
    readonly List<ItemInstance> _laid = [];

    /// <summary>
    /// Lays the Baby item <paramref name="item"/> on the ground at <paramref name="at"/>, noted as laid by the mod (<see cref="_laid"/>).
    /// </summary>
    void Lay(World world, ItemInstance item, Vector3 at, float yaw)
    {
        world.GroundItems.Drop(item, at, yaw);
        _laid.Add(item);
    }

    /// <summary>
    /// Babies on the ground and the predators that come for them (<see cref="GroundBabies"/>).
    /// </summary>
    public GroundBabies Ground { get; } = new(book, log);

    /// <summary>
    /// Puts the baby <paramref name="newborn"/> in the Baby Carrier on <paramref name="cold"/>'s back when it holds no baby, else in their own
    /// inventory (the main grid: never another bag, <see cref="BabyPlaces"/>); false when there is no room.
    /// </summary>
    static bool Hold(Meitou.Simulation.CharacterCold cold, ItemInstance newborn)
    {
        if (cold.Inventory is not { } inventory) return false;

        bool emptyCarrier = inventory.Backpack is { Record: Ids.BabyCarrier, Contents: { } bag } && !bag.All().Any(i => Babies.Holds(i.Record));
        return emptyCarrier && inventory.Add(newborn, mainShut: true) || BabyPlaces.Carry(inventory, newborn);
    }

    #endregion

    #region Crib rows

    /// <summary>
    /// A crib row: done at once when the character stands by the crib, else the character walks there and it is done on arrival.
    /// </summary>
    public void Handle(World world, CribCommand command, FamilySettings settings, AgeUp ageUp)
    {
        if (!world.Characters.TryResolveNext(command.Who, out int slot) || Crib(world, command.Site) is not { } site) return;

        if (Babies.InReach(world.Characters.Next[slot].Position, site.Position))
        {
            Do(world, command, settings, ageUp);
            return;
        }

        _walking[command.Who] = (command, world.Tick + Babies.WalkTicks);
        var stand = Babies.NodeNearest(site.Position, site.Rotation, world.Characters.Next[slot].Position);
        world.GiveOrder(command.Who, Meitou.Data.Gameplay.Ai.TaskType.MoveCusOrdered, point: stand);
    }

    /// <summary>
    /// Does the crib rows whose character has reached the crib, and drops those that waited too long or lost their character or crib.
    /// </summary>
    void Walks(World world, FamilySettings settings, AgeUp ageUp)
    {
        foreach (var (who, (command, until)) in _walking.OrderBy(w => w.Key.Slot).ToArray())
        {
            bool gone = !world.Characters.TryResolveNext(who, out int slot) || !world.Characters.IsAlive(who) || Crib(world, command.Site) is null;
            if (gone || world.Tick > until)
            {
                _walking.Remove(who);
                continue;
            }

            if (!Babies.InReach(world.Characters.Next[slot].Position, Crib(world, command.Site)!.Position)) continue;

            _walking.Remove(who);
            Do(world, command, settings, ageUp);
        }
    }

    /// <summary>
    /// Carries out a crib row at the crib.
    /// </summary>
    void Do(World world, CribCommand command, FamilySettings settings, AgeUp ageUp)
    {
        var site = Crib(world, command.Site)!;
        if (command.Action == CribAction.AgeUp) AgeUpAt(world, command.Who, site, settings, ageUp);
    }

    /// <summary>
    /// Ages the crib's baby up beside the crib once it is ready.
    /// </summary>
    void AgeUpAt(World world, CharacterId who, Meitou.Simulation.Construction.BuildSite site, FamilySettings settings, AgeUp ageUp)
    {
        if (InCrib(world, site.Id) is not { } hit || !Babies.Ready(hit.Baby.GrowsFrom, world.GameHours, settings.CarrierDays)) return;

        var (baby, item, bed) = hit;

        var carer = world.Characters.TryResolveNext(who, out int slot) ? world.Characters.Next[slot].Position : site.Position;
        if (!ageUp(world, baby, who, Babies.SpotsAround(site.Position, site.Rotation, carer))) return;

        bed.Remove(item);
        book.Babies.Remove(baby.Key);
        world.Machines.Touch();
    }

    /// <summary>
    /// The baby lying in crib <paramref name="site"/>, its Baby item and the crib's inventory; null for none.
    /// </summary>
    (Baby Baby, ItemInstance Item, Inventory Bed)? InCrib(World world, string site)
    {
        if (StorageOf(world, site) is not { } bed) return null;

        foreach (var item in bed.Items)
        {
            if (Babies.Holds(item.Record) && Babies.Key(item.ModTag) is { } key && book.Babies.TryGetValue(key, out var baby)) return (baby, item, bed);
        }

        return null;
    }

    /// <summary>
    /// The inventory of crib <paramref name="site"/>: its machine's storage in the game.
    /// </summary>
    Inventory? StorageOf(World world, string site) => storage is not null ? storage(world, site) : world.Machines.Find(site)?.Storage;

    /// <summary>
    /// The finished crib with site id <paramref name="id"/>, null when it is not one or is gone.
    /// </summary>
    static Meitou.Simulation.Construction.BuildSite? Crib(World world, string id) =>
        world.Buildings.Find(id) is { Complete: true, Destroyed: false } site && Ids.IsCrib(site.Record) ? site : null;

    #endregion

    #region Check

    /// <summary>
    /// The nursery's part of the family check: walks to cribs, what else carriers hold (emptied first, so an old carrier's baby goes back into
    /// it), babies an older save left in a crib with no item, which crib each baby lies in, babies in old carriers, "ready" notices and the
    /// published view. A crib taken down drops its baby where it stood, as the game drops any building's storage.
    /// </summary>
    public void Check(World world, FamilySettings settings, double now, AgeUp ageUp)
    {
        Walks(world, settings, ageUp);
        BabyPlaces.Check(world, _laid);
        CarriersHoldOnlyBabies(world);
        OldCribs(world);
        Locate(world);
        OldCarriers(world);
        Meals(world, now);
        Whereabouts(world);
        Ground.Step(world, population?.Data.Relations, now, _laid);
        _laid.Clear();
        Readied(world, settings, now);
        View = Views(world, settings, now);
    }

    /// <summary>
    /// The game hours of the last meal check (NaN until the first: a loaded game starts digesting from then).
    /// </summary>
    double _ate = double.NaN;

    /// <summary>
    /// Each baby digests the time since the last check (<see cref="BabyFood.Digest"/>) and eats where it is: carried, from its carrier's and
    /// nearby squad mates' inventories; in a crib, from whoever stands at it; on the ground, nothing. A baby that went hungry now posts a notice.
    /// </summary>
    void Meals(World world, double now)
    {
        double hours = double.IsNaN(_ate) ? 0 : now - _ate;
        _ate = now;

        var carriers = CarrierSlots(world);
        bool touched = false;
        foreach (var baby in book.Babies.Values.OrderBy(b => b.Key))
        {
            var pantries = carriers.TryGetValue(baby.Key, out int slot) ? BabyFood.Carried(world, slot)
                : baby.Crib is { } crib && Crib(world, crib) is { } site ? BabyFood.AtCrib(world, site.Position)
                : Enumerable.Empty<Inventory>();
            bool starved = BabyFood.Digest(baby, hours);
            int eaten = BabyFood.Eat(baby, pantries);
            touched |= eaten > 0;
            if (eaten > 0) GroundBabies.Heal(baby);
            if (!starved || !baby.Hungry) continue;

            world.Post(ModText.Format("The baby of {1} and {2} is hungry.", Name(world, baby.BirthParent), Name(world, baby.OtherParent)));
            LogHungry(baby, slot: carriers.TryGetValue(baby.Key, out int at) ? at : null, pantries, hours);
        }

        if (touched) world.Machines.Touch();
    }

    /// <summary>
    /// Logs where a baby that went hungry was and what food it could reach, to tell a missing pantry from jars it could not eat.
    /// </summary>
    void LogHungry(Baby baby, int? slot, IEnumerable<Inventory> pantries, double hours)
    {
        var all = pantries.ToList();
        int jars = all.Sum(p => p.All().Count(i => Babies.IsFood(i.Record)));
        int usable = all.Sum(p => p.All().Count(i => Babies.IsFood(i.Record) && i.Charges >= 1));
        log($"baby {baby.Key} hungry: carried by slot {slot?.ToString() ?? "none"}, crib {baby.Crib ?? "none"}, {all.Count} pantries, {jars} jars "
            + $"({usable} with a portion), {hours:0.##} h since the last meal check");
    }

    /// <summary>
    /// The slot of the living player character carrying each baby's item (in their inventory or a bag), by the baby's key.
    /// </summary>
    static Dictionary<ulong, int> CarrierSlots(World world)
    {
        var found = new Dictionary<ulong, int>();
        EachPlayer(world, (s, _, inventory) =>
        {
            foreach (var item in inventory.All())
                if (Babies.Holds(item.Record) && Babies.Key(item.ModTag) is { } key) found.TryAdd(key, s);
        });
        return found;
    }

    /// <summary>
    /// Where each baby was at the last check, by its key, for <see cref="Whereabouts"/>.
    /// </summary>
    readonly Dictionary<ulong, string> _where = [];

    /// <summary>
    /// Logs where each baby is whenever that changes (a character's inventory, a crib, another storage or container, the ground, or nowhere to
    /// be found), so a baby a player can't find can be traced in the log. Display of nothing: log only.
    /// </summary>
    void Whereabouts(World world)
    {
        var now = Places(world);
        foreach (var baby in book.Babies.Values.Where(b => !b.NeedsItem).OrderBy(b => b.Key))
        {
            string where = now.GetValueOrDefault(baby.Key, "nowhere to be found");
            if (_where.GetValueOrDefault(baby.Key) == where) continue;

            _where[baby.Key] = where;
            log($"baby {baby.Key}: {where}");
        }

        foreach (var gone in _where.Keys.Where(k => !book.Babies.ContainsKey(k)).ToArray()) _where.Remove(gone);
    }

    /// <summary>
    /// Where every Baby item in the loaded world lies, by its baby's key.
    /// </summary>
    static Dictionary<ulong, string> Places(World world)
    {
        var found = new Dictionary<ulong, string>();
        void Note(IEnumerable<ItemInstance> items, string where)
        {
            foreach (var item in items)
                if (Babies.Holds(item.Record) && Babies.Key(item.ModTag) is { } key) found.TryAdd(key, where);
        }

        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (table.Cold(s) is not { Inventory: { } inventory } cold) continue;

            string who = $"carried by {cold.Name}{(cold.IsPlayer ? "" : " (not the player's)")}{(table.Next[s].Alive ? "" : " (dead)")}";
            Note(inventory.All(), who);
        }

        foreach (var machine in world.Machines.All)
            if (machine.Storage is { } storage) Note(storage.All(), $"in the storage of {machine.Site} at {machine.Position}");
        foreach (var container in world.Fixtures.All)
            if (container.Contents is { } contents) Note(contents.All(), $"in a container at {container.Position}");
        foreach (var lying in world.GroundItems.All)
        {
            Note([lying.Item], $"on the ground at {lying.Position}");
            if (lying.Item.Contents is { } bag) Note(bag.All(), $"in a bag on the ground at {lying.Position}");
        }

        return found;
    }

    /// <summary>
    /// Finds the crib each baby lies in: the finished crib whose inventory holds its Baby item.
    /// </summary>
    void Locate(World world)
    {
        foreach (var baby in book.Babies.Values.Where(b => !b.NeedsItem)) baby.Crib = null;

        foreach (var site in world.Buildings.All)
        {
            if (site is not { Complete: true, Destroyed: false } || !Ids.IsCrib(site.Record) || InCrib(world, site.Id) is not { } hit) continue;

            (hit.Baby.Crib, hit.Baby.CribAt) = (site.Id, site.Position);
        }
    }

    /// <summary>
    /// A Baby Carrier that was itself a baby (a game saved before babies were items) gives the baby up: on the ground a Baby item lies beside it,
    /// in a player character's inventory the baby joins them (<see cref="Hold"/>), else at their feet.
    /// </summary>
    void OldCarriers(World world)
    {
        foreach (var lying in world.GroundItems.All.Where(g => g.Item.Record == Ids.BabyCarrier && IsBaby(g.Item)).ToArray())
        {
            ulong key = Babies.Key(lying.Item.ModTag)!.Value;
            lying.Item.ModTag = "";
            SetDown(world, key, lying.Position, 0);
        }

        EachPlayer(world, (s, cold, inventory) =>
        {
            foreach (var carrier in inventory.All().Where(i => i.Record == Ids.BabyCarrier && IsBaby(i)).ToArray())
            {
                ulong key = Babies.Key(carrier.ModTag)!.Value;
                carrier.ModTag = "";
                if (Newborn(key) is { } newborn && !Hold(cold, newborn)) Lay(world, newborn, world.Characters.Next[s].Position, 0);
            }
        });
    }

    /// <summary>
    /// A Baby Carrier holds one baby and up to <see cref="Babies.CarrierFood"/> jars of baby food, nothing else: anything more put in one a
    /// player character has goes into their main grid, else at their feet, with a notice.
    /// </summary>
    void CarriersHoldOnlyBabies(World world)
    {
        bool moved = false;
        EachPlayer(world, (s, cold, inventory) =>
        {
            foreach (var carrier in inventory.All().Where(i => i.Record == Ids.BabyCarrier && i.Contents is not null).ToArray())
            foreach (var item in Extra(carrier.Contents!))
            {
                if (!carrier.Contents!.Remove(item)) continue;

                moved = true;
                if (inventory.HasRoomIn("main", item) && inventory.Add(item)) continue;

                if (Babies.Holds(item.Record)) Lay(world, item, world.Characters.Next[s].Position, 0);
                else world.GroundItems.Drop(item, world.Characters.Next[s].Position, 0);
            }
        });
        if (moved) world.Post(ModText.Get("A Baby Carrier holds one baby and up to five jars of baby food."));
    }

    /// <summary>
    /// What a carrier's <paramref name="contents"/> hold past one baby and <see cref="Babies.CarrierFood"/> jars, the first ones of each kept.
    /// </summary>
    internal static IReadOnlyList<ItemInstance> Extra(Inventory contents)
    {
        var items = contents.All().ToList();
        var babies = items.Where(i => Babies.Holds(i.Record)).Skip(1);
        var food = items.Where(i => Babies.IsFood(i.Record)).Skip(Babies.CarrierFood);
        return [.. items.Where(i => !Babies.Holds(i.Record) && !Babies.IsFood(i.Record)).Concat(babies).Concat(food)];
    }

    /// <summary>
    /// Runs <paramref name="each"/> for every living player character with an inventory: its slot, its cold data and its inventory.
    /// </summary>
    static void EachPlayer(World world, Action<int, Meitou.Simulation.CharacterCold, Inventory> each)
    {
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (table.Next[s].Alive && table.Cold(s) is { IsPlayer: true, Inventory: { } inventory } cold) each(s, cold, inventory);
        }
    }

    /// <summary>
    /// Whether <paramref name="item"/>'s tag names a baby in the book not lying in a crib (an old carrier's baby already given its item there).
    /// </summary>
    bool IsBaby(ItemInstance item) => Babies.Key(item.ModTag) is { } key && book.Babies.GetValueOrDefault(key) is { Crib: null };

    /// <summary>
    /// A baby a game saved before cribs had an inventory left in its crib (<see cref="Baby.NeedsItem"/>) gets its Baby item back: in that crib's
    /// inventory while it stands empty, else on the ground where the crib stood, with a notice.
    /// </summary>
    void OldCribs(World world)
    {
        foreach (var baby in book.Babies.Values.Where(b => b.NeedsItem).OrderBy(b => b.Key).ToArray())
        {
            if (Newborn(baby.Key) is not { } item) continue;

            baby.NeedsItem = false;
            string id = baby.Crib ?? "";
            if (Crib(world, id) is not null && InCrib(world, id) is null && StorageOf(world, id)?.Add(item) == true)
            {
                world.Machines.Touch();
                log($"baby {baby.Key}: given its item in crib {id}");
                continue;
            }

            Lay(world, item, baby.CribAt, 0);
            world.Post(ModText.Get("A crib is gone. Its baby lies on the ground where it stood."));
            log($"baby {baby.Key}: crib gone, set down");
        }
    }

    /// <summary>
    /// Posts a notice for each baby that got ready to age up since the last check.
    /// </summary>
    void Readied(World world, FamilySettings settings, double now)
    {
        double last = _checked;
        _checked = now;
        if (double.IsNaN(last)) return;

        foreach (var baby in book.Babies.Values.OrderBy(b => b.Key))
        {
            double ready = Babies.ReadyAt(baby.GrowsFrom, settings.CarrierDays);
            if (ready > last && ready <= now) world.Post(ModText.Format("The baby of {1} and {2} is ready to age up in a crib.", Name(world, baby.BirthParent),
                Name(world, baby.OtherParent)));
        }
    }

    /// <summary>
    /// Forgets the last check time and any walk to a crib (a loaded game posts no notice for babies that got ready before it).
    /// </summary>
    public void Loaded()
    {
        _checked = double.NaN;
        _ate = double.NaN;
        _walking.Clear();
    }

    /// <summary>
    /// The view: each player character's carried babies, each crib's baby and every baby by key.
    /// </summary>
    NurseryView Views(World world, FamilySettings settings, double now)
    {
        var all = book.Babies.Values.ToDictionary(b => b.Key, b => ViewOf(world, b, settings, now));
        var cribs = new Dictionary<string, CribView>();
        foreach (var baby in book.Babies.Values.Where(b => b.Crib is not null).OrderBy(b => b.Key))
        {
            if (cribs.ContainsKey(baby.Crib!) || Crib(world, baby.Crib!) is not { } site) continue;

            string item = InCrib(world, site.Id)?.Item.Record ?? Babies.ItemOf(baby.Key, baby.BirthParent);
            cribs[site.Id] = new CribView(all[baby.Key], site.Position, site.Rotation) { Item = item, Record = site.Record };
        }

        var carried = new Dictionary<CharacterId, List<BabyView>>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Inventory: { } inventory }) continue;

            foreach (var item in inventory.All())
            {
                if (!Babies.Holds(item.Record) || Babies.Key(item.ModTag) is not { } key || !all.TryGetValue(key, out var baby)) continue;

                var who = table.IdOf(s);
                if (!carried.TryGetValue(who, out var list)) carried[who] = list = [];
                list.Add(baby);
            }
        }

        return new NurseryView(
            carried.ToFrozenDictionary(c => c.Key, c => (IReadOnlyList<BabyView>)c.Value),
            cribs.ToFrozenDictionary(),
            all.ToFrozenDictionary());
    }

    /// <summary>
    /// One baby as the interface shows it.
    /// </summary>
    BabyView ViewOf(World world, Baby baby, FamilySettings settings, double now) => new(
        baby.Key,
        Name(world, baby.BirthParent),
        Name(world, baby.OtherParent),
        Babies.DaysLeft(baby.GrowsFrom, now, settings.CarrierDays),
        Babies.Ready(baby.GrowsFrom, now, settings.CarrierDays))
    {
        Race = population?.Data.Db.Find(baby.Race)?.Name ?? "",
        DaysOld = Babies.DaysOld(baby.Born, now),
        Grown = Babies.Grown(baby.GrowsFrom, now, settings.CarrierDays),
        Fed = (float)Math.Clamp(baby.Fed / BabyFood.Belly, 0, 1),
        Hungry = baby.Hungry,
    };

    /// <summary>
    /// The name of the character with <paramref name="id"/>, or "someone" when the world no longer knows them.
    /// </summary>
    internal static string Name(World world, LastingId id) =>
        world.LastingIds.Find(id) is { IsNone: false } who && world.Characters.TryResolveNext(who, out int s)
        && world.Characters.Cold(s) is { Name.Length: > 0 } cold
            ? cold.Name
            : ModText.Get("someone");

    #endregion
}

/// <summary>
/// A baby as the interface shows it: its key, its parents' names, the days until it is ready to age up and whether it is.
/// </summary>
public sealed record BabyView(ulong Key, string BirthParent, string OtherParent, int DaysLeft, bool Ready)
{
    /// <summary>
    /// The name of the race it will age up as (its birth parent's when it was born); empty when unknown.
    /// </summary>
    public string Race { get; init; } = "";

    /// <summary>
    /// Whole game days since its birth.
    /// </summary>
    public int DaysOld { get; init; }

    /// <summary>
    /// How far it is on its way to being ready to age up, 0 to 1.
    /// </summary>
    public float Grown { get; init; }

    /// <summary>
    /// How full its belly is, 0 to 1.
    /// </summary>
    public float Fed { get; init; } = 1;

    /// <summary>
    /// Whether its belly is empty, so it is not growing.
    /// </summary>
    public bool Hungry { get; init; }
}

/// <summary>
/// A crib with a baby in it as the interface shows it: the baby, and where the crib stands and how it is turned (to draw the baby in it).
/// </summary>
public sealed record CribView(BabyView Baby, Vector3 At, Quaternion Turn)
{
    /// <summary>
    /// The Baby item lying in the crib (its record: which look it has).
    /// </summary>
    public string Item { get; init; } = Ids.Newborn;

    /// <summary>
    /// The crib's record: which look it has, and so how high its mattress lies.
    /// </summary>
    public string Record { get; init; } = Ids.Crib;
}

/// <summary>
/// The babies as the interface reads them, replaced whole at each check: each player character's carried babies, each finished crib with a baby
/// (by site id) and every baby by key.
/// </summary>
public sealed record NurseryView(
    FrozenDictionary<CharacterId, IReadOnlyList<BabyView>> Carried,
    FrozenDictionary<string, CribView> Cribs,
    FrozenDictionary<ulong, BabyView> All)
{
    /// <summary>
    /// No babies.
    /// </summary>
    public static readonly NurseryView Empty = new(
        FrozenDictionary<CharacterId, IReadOnlyList<BabyView>>.Empty,
        FrozenDictionary<string, CribView>.Empty,
        FrozenDictionary<ulong, BabyView>.Empty);

    /// <summary>
    /// The babies <paramref name="who"/> carries (none for none).
    /// </summary>
    public IReadOnlyList<BabyView> CarriedBy(CharacterId who) => Carried.GetValueOrDefault(who) ?? [];
}
