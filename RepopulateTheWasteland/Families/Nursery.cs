using System.Collections.Frozen;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby item a newborn is, the Baby Carrier that holds one, the crib it
/// is put in once it is ready, and the walk to the crib a crib row starts. Runs in the family system's serial step; the interface reads only <see cref="View"/>.
/// The family system ages a baby up (<see cref="AgeUp"/>). <c>make</c> makes an item of a record in place of the population's item factory (tests).
/// </summary>
public sealed class Nursery(FamilyBook book, PopulationSystem? population, Action<string> log, Func<string, ItemInstance?>? make = null)
{
    /// <summary>
    /// What the family system does to age a baby up: <c>(world, baby, character, at)</c> stands the child up at <c>at</c> in the character's
    /// squad and returns whether it could.
    /// </summary>
    public delegate bool AgeUp(World world, Baby baby, CharacterId who, Vector3 at);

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
    public bool Carries => make is not null || population?.Data.Items.Info(Ids.Newborn) is not null;

    /// <summary>
    /// Gives the new baby to the birth parent as a Baby item (<see cref="Hold"/>), else lays it on the ground at their feet. False when the data
    /// has no Baby item (the child is born as a character instead).
    /// </summary>
    public bool Give(World world, CharacterId parent, Baby baby)
    {
        if (Newborn(baby.Key) is not { } newborn || world.Characters.Cold(parent.Slot) is not { } cold) return false;

        book.Babies[baby.Key] = baby;
        if (!Hold(cold, newborn)) world.GroundItems.Drop(newborn, world.Characters.Next[parent.Slot].Position, 0);
        log($"baby {baby.Key} born to {baby.BirthParent.Value} and {baby.OtherParent.Value}");
        return true;
    }

    /// <summary>
    /// A new Baby item tagged for baby <paramref name="key"/>; null without the record.
    /// </summary>
    ItemInstance? Newborn(ulong key)
    {
        if ((make is not null ? make(Ids.Newborn) : population?.Data.Items.Create(Ids.Newborn)) is not { } newborn) return null;

        newborn.ModTag = Babies.Tag(key);
        return newborn;
    }

    /// <summary>
    /// Lays baby <paramref name="key"/> on the ground at <paramref name="at"/>.
    /// </summary>
    void SetDown(World world, ulong key, Vector3 at, float yaw)
    {
        if (Newborn(key) is { } item) world.GroundItems.Drop(item, at, yaw);
    }

    /// <summary>
    /// Puts the baby <paramref name="newborn"/> in the Baby Carrier on <paramref name="cold"/>'s back when it is empty, else in their inventory
    /// (the main grid, then a worn bag); false when there is no room.
    /// </summary>
    static bool Hold(Meitou.Simulation.CharacterCold cold, ItemInstance newborn)
    {
        if (cold.Inventory is not { } inventory) return false;

        bool emptyCarrier = inventory.Backpack is { Record: Ids.BabyCarrier, Contents: { } bag } && !bag.All().Any();
        return emptyCarrier && inventory.Add(newborn, mainShut: true) || inventory.Add(newborn);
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
        world.GiveOrder(command.Who, Meitou.Data.Gameplay.Ai.TaskType.MoveCusOrdered, point: site.Position);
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
        switch (command.Action)
        {
            case CribAction.PutIn:
                PutIn(world, command, site, settings);
                break;
            case CribAction.TakeOut:
                TakeOut(world, command.Who, site);
                break;
            case CribAction.AgeUp:
                AgeUpAt(world, command.Who, site, ageUp);
                break;
        }
    }

    /// <summary>
    /// Puts a carried baby ready for a crib (in the inventory or a bag) into the empty crib.
    /// </summary>
    void PutIn(World world, CribCommand command, Meitou.Simulation.Construction.BuildSite site, FamilySettings settings)
    {
        if (InCrib(site.Id) is not null || world.Characters.Cold(command.Who.Slot) is not { Inventory: { } inventory }) return;

        double now = world.GameHours;
        var found = inventory.All()
            .Select(item => (Item: item, Baby: Babies.Key(item.ModTag) is { } key ? book.Babies.GetValueOrDefault(key) : null))
            .Where(c => Babies.Holds(c.Item.Record) && c.Baby is { Crib: null } && (command.Baby == 0 || c.Baby.Key == command.Baby))
            .FirstOrDefault(c => Babies.Ready(c.Baby!.Born, now, settings.CarrierDays));
        if (found.Baby is not { } baby) return;

        inventory.Remove(found.Item);
        baby.Crib = site.Id;
        baby.CribAt = site.Position;
        log($"baby {baby.Key} put in crib {site.Id}");
    }

    /// <summary>
    /// Takes the crib's baby out to the character (<see cref="Hold"/>); with no room it stays, with a notice.
    /// </summary>
    void TakeOut(World world, CharacterId who, Meitou.Simulation.Construction.BuildSite site)
    {
        if (InCrib(site.Id) is not { } baby || Newborn(baby.Key) is not { } newborn || world.Characters.Cold(who.Slot) is not { } cold) return;

        if (!Hold(cold, newborn))
        {
            world.Post(ModText.Format("{1} has no room to carry the baby.", cold.Name));
            return;
        }

        baby.Crib = null;
        log($"baby {baby.Key} taken from crib {site.Id}");
    }

    /// <summary>
    /// Ages the crib's baby up beside the crib.
    /// </summary>
    void AgeUpAt(World world, CharacterId who, Meitou.Simulation.Construction.BuildSite site, AgeUp ageUp)
    {
        if (InCrib(site.Id) is not { } baby) return;

        var beside = site.Position + new Vector3(Babies.CribReach / 2, 0, 0);
        if (ageUp(world, baby, who, beside)) book.Babies.Remove(baby.Key);
    }

    /// <summary>
    /// The baby lying in crib <paramref name="site"/>, null for none.
    /// </summary>
    Baby? InCrib(string site) => book.Babies.Values.Where(b => b.Crib == site).OrderBy(b => b.Key).FirstOrDefault();

    /// <summary>
    /// The finished crib with site id <paramref name="id"/>, null when it is not one or is gone.
    /// </summary>
    static Meitou.Simulation.Construction.BuildSite? Crib(World world, string id) =>
        world.Buildings.Find(id) is { Record: Ids.Crib, Complete: true, Destroyed: false } site ? site : null;

    #endregion

    #region Check

    /// <summary>
    /// The nursery's part of the family check: walks to cribs, what else carriers hold (emptied first, so an old carrier's baby goes back into
    /// it), babies in old carriers, babies whose crib is gone, "ready" notices and the published view.
    /// </summary>
    public void Check(World world, FamilySettings settings, double now, AgeUp ageUp)
    {
        Walks(world, settings, ageUp);
        CarriersHoldOnlyBabies(world);
        OldCarriers(world);
        Orphaned(world);
        Readied(world, settings, now);
        View = Views(world, settings, now);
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
                if (Newborn(key) is { } newborn && !Hold(cold, newborn)) world.GroundItems.Drop(newborn, world.Characters.Next[s].Position, 0);
            }
        });
    }

    /// <summary>
    /// A Baby Carrier holds a baby and nothing else: anything else put in one a player character has goes into their main grid, else at their
    /// feet, with a notice.
    /// </summary>
    void CarriersHoldOnlyBabies(World world)
    {
        bool moved = false;
        EachPlayer(world, (s, cold, inventory) =>
        {
            foreach (var carrier in inventory.All().Where(i => i.Record == Ids.BabyCarrier && i.Contents is not null).ToArray())
            foreach (var item in carrier.Contents!.All().Where(i => !Babies.Holds(i.Record)).ToArray())
            {
                if (!carrier.Contents.Remove(item)) continue;

                moved = true;
                if (!inventory.HasRoomIn("main", item) || !inventory.Add(item)) world.GroundItems.Drop(item, world.Characters.Next[s].Position, 0);
            }
        });
        if (moved) world.Post(ModText.Get("A Baby Carrier holds only a baby."));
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
    /// Whether <paramref name="item"/>'s tag names a baby in the book not lying in a crib.
    /// </summary>
    bool IsBaby(ItemInstance item) => Babies.Key(item.ModTag) is { } key && book.Babies.GetValueOrDefault(key) is { Crib: null };

    /// <summary>
    /// A baby whose crib is gone (destroyed or taken down) is set down on the ground where the crib stood, with a notice.
    /// </summary>
    void Orphaned(World world)
    {
        foreach (var baby in book.Babies.Values.Where(b => b.Crib is not null).OrderBy(b => b.Key).ToArray())
        {
            if (Crib(world, baby.Crib!) is not null || population is null) continue;

            SetDown(world, baby.Key, baby.CribAt, 0);
            baby.Crib = null;
            world.Post(ModText.Get("A crib is gone. Its baby lies on the ground where it stood."));
            log($"baby {baby.Key}: crib gone, set down");
        }
    }

    /// <summary>
    /// Posts a notice for each baby that got ready for a crib since the last check.
    /// </summary>
    void Readied(World world, FamilySettings settings, double now)
    {
        double last = _checked;
        _checked = now;
        if (double.IsNaN(last)) return;

        foreach (var baby in book.Babies.Values.OrderBy(b => b.Key))
        {
            double ready = Babies.ReadyAt(baby.Born, settings.CarrierDays);
            if (ready > last && ready <= now) world.Post(ModText.Format("The baby of {1} and {2} is ready for a crib.", Name(world, baby.BirthParent),
                Name(world, baby.OtherParent)));
        }
    }

    /// <summary>
    /// Forgets the last check time and any walk to a crib (a loaded game posts no notice for babies that got ready before it).
    /// </summary>
    public void Loaded()
    {
        _checked = double.NaN;
        _walking.Clear();
    }

    /// <summary>
    /// The view: each player character's carried babies, each crib's baby and every baby by key.
    /// </summary>
    NurseryView Views(World world, FamilySettings settings, double now)
    {
        var all = book.Babies.Values.ToDictionary(b => b.Key, b => ViewOf(world, b, settings, now));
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
            book.Babies.Values.Where(b => b.Crib is not null).GroupBy(b => b.Crib!).ToFrozenDictionary(g => g.Key, g => all[g.Min(b => b.Key)]),
            all.ToFrozenDictionary());
    }

    /// <summary>
    /// One baby as the interface shows it.
    /// </summary>
    static BabyView ViewOf(World world, Baby baby, FamilySettings settings, double now) => new(
        baby.Key,
        Name(world, baby.BirthParent),
        Name(world, baby.OtherParent),
        Babies.DaysLeft(baby.Born, now, settings.CarrierDays),
        Babies.Ready(baby.Born, now, settings.CarrierDays));

    /// <summary>
    /// The name of the character with <paramref name="id"/>, or "someone" when the world no longer knows them.
    /// </summary>
    static string Name(World world, LastingId id) =>
        world.LastingIds.Find(id) is { IsNone: false } who && world.Characters.TryResolveNext(who, out int s)
        && world.Characters.Cold(s) is { Name.Length: > 0 } cold
            ? cold.Name
            : ModText.Get("someone");

    #endregion
}

/// <summary>
/// A baby as the interface shows it: its key, its parents' names, the days until it is ready for a crib and whether it is.
/// </summary>
public sealed record BabyView(ulong Key, string BirthParent, string OtherParent, int DaysLeft, bool Ready);

/// <summary>
/// The babies as the interface reads them, replaced whole at each check: each player character's carried babies, each crib's baby (by site id)
/// and every baby by key.
/// </summary>
public sealed record NurseryView(
    FrozenDictionary<CharacterId, IReadOnlyList<BabyView>> Carried,
    FrozenDictionary<string, BabyView> Cribs,
    FrozenDictionary<ulong, BabyView> All)
{
    /// <summary>
    /// No babies.
    /// </summary>
    public static readonly NurseryView Empty = new(
        FrozenDictionary<CharacterId, IReadOnlyList<BabyView>>.Empty,
        FrozenDictionary<string, BabyView>.Empty,
        FrozenDictionary<ulong, BabyView>.Empty);

    /// <summary>
    /// The babies <paramref name="who"/> carries (none for none).
    /// </summary>
    public IReadOnlyList<BabyView> CarriedBy(CharacterId who) => Carried.GetValueOrDefault(who) ?? [];
}
