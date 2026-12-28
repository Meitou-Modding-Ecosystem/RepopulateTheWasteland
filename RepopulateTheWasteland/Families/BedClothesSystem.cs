using System.Collections.Frozen;
using Meitou.Data;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Switches whether a double bed's sleepers take everything off in bed (the bed's "Underwear in bed" button).
/// </summary>
public sealed record BedUnderwearCommand(string Site, bool On) : SimCommand;

/// <summary>
/// What the interface reads of the beds' clothes: each bed (by site id) whose sleepers take everything off.
/// </summary>
public sealed record BedClothesView(FrozenSet<string> Underwear)
{
    /// <summary>
    /// No bed has the switch on.
    /// </summary>
    public static readonly BedClothesView Empty = new(FrozenSet<string>.Empty);
}

/// <summary>
/// The double beds' clothes (docs/repopulate-the-wasteland.md "Bed clothes"): each double bed is a container of the mod's (<see cref="IContainerSource"/>)
/// with a slot per sleeper and worn place, which the bed clothes window shows; a few times a game minute an adult partner of a couple lying in a
/// double bed changes into their half of it (<see cref="BedClothes.Change"/>), and changes back once out of it. Saved with the game.
/// </summary>
public sealed class BedClothesSystem(PopulationData data, FamilySystem family, IReadOnlyDictionary<string, (int Width, int Height)> sizes, Action<string> log)
    : ITickSystem, IContainerSource, IModSaveData, IStateHashed
{
    /// <summary>
    /// Ticks between checks; offset from the family checks by half of it.
    /// </summary>
    const int CheckTicks = FamilySystem.CheckTicks;

    /// <summary>
    /// What starts the key of a bed's clothes container; the bed's site id follows.
    /// </summary>
    public const string KeyPrefix = "rtw.bedclothes:";

    /// <summary>
    /// The beds' clothes by the bed's site id.
    /// </summary>
    readonly Dictionary<string, Wardrobe> _beds = new(StringComparer.Ordinal);

    /// <summary>
    /// The sleepers changed into a bed's clothes: the bed's site id, their half and the places changed.
    /// </summary>
    readonly Dictionary<LastingId, (string Bed, BedRole Role, List<ChangedSlot> Slots)> _changed = [];

    /// <summary>
    /// The latest published view; the interface reads it on its own thread.
    /// </summary>
    public BedClothesView View { get; private set; } = BedClothesView.Empty;

    /// <summary>
    /// The key of bed <paramref name="site"/>'s clothes container.
    /// </summary>
    public static string KeyOf(string site) => KeyPrefix + site;

    /// <summary>
    /// The sections of a bed's clothes container: every role's slot of every worn place, each as large as anything worn there.
    /// </summary>
    public static IReadOnlyList<ContainerSection> SectionsOf(IReadOnlyDictionary<string, (int Width, int Height)> sizes) =>
    [
        .. ((BedRole[])[BedRole.Sire, BedRole.Birth]).SelectMany(role => BedClothes.Slots.Select(slot =>
            new ContainerSection(BedClothes.Section(role, slot), sizes[slot].Width, sizes[slot].Height))),
    ];

    readonly IReadOnlyList<ContainerSection> _sections = SectionsOf(sizes);

    #region Serial step

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is BedUnderwearCommand underwear && Bed(world, underwear.Site) is { } bed) WardrobeOf(bed).Underwear = underwear.On;

        if (commands.Count > 0) Publish();
        if (world.Tick % CheckTicks != CheckTicks / 2) return;

        Spill(world);
        Undress(world);
        Redress(world);
    }

    /// <summary>
    /// Changes each adult partner newly lying in a double bed into their half of its clothes.
    /// </summary>
    void Undress(World world)
    {
        foreach (var (id, who, role) in family.BedPartners(world))
        {
            if (_changed.ContainsKey(id) || BedOf(world, who) is not { } site || !_beds.TryGetValue(site, out var wardrobe)) continue;
            if (world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold) continue;

            var slots = BedClothes.Change(worn, wardrobe.Clothes, role, wardrobe.Underwear, cold);
            if (slots.Count == 0) continue;

            _changed[id] = (site, role, slots);
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        }
    }

    /// <summary>
    /// Changes each changed sleeper back once they are out of that bed (up, or in another), whether or not they are still in a couple.
    /// </summary>
    void Redress(World world)
    {
        foreach (var (id, (site, role, slots)) in _changed.ToArray())
        {
            if (world.LastingIds.Find(id) is not { IsNone: false } who) continue;
            if (!world.Characters.IsAlive(who))
            {
                // The dead keep what they wear; what they took off stays in the bed.
                _changed.Remove(id);
                continue;
            }

            if (BedOf(world, who) == site || world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold) continue;

            var left = BedClothes.ChangeBack(worn, _beds.GetValueOrDefault(site)?.Clothes, role, slots, cold);
            foreach (var item in left) Give(world, who, worn, item);
            _changed.Remove(id);
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        }
    }

    /// <summary>
    /// Puts what a sleeper could not wear again into their inventory, else on the ground at their feet.
    /// </summary>
    static void Give(World world, CharacterId who, Inventory worn, ItemInstance item)
    {
        if (worn.AddTo("main", item)) return;

        var at = world.Characters.Next[who.Slot];
        world.GroundItems.Drop(item, at.Position, at.Yaw);
    }

    /// <summary>
    /// Drops the clothes of a bed that is gone (destroyed or taken down) where it stood; the sleepers changed in it keep what they wear.
    /// </summary>
    void Spill(World world)
    {
        foreach (var (site, wardrobe) in _beds.ToArray())
        {
            if (Bed(world, site, owned: false) is not null) continue;

            var at = world.Buildings.Find(site)?.Position ?? wardrobe.At;
            foreach (var item in wardrobe.Clothes.Items) world.GroundItems.Drop(item, at, 0);
            if (wardrobe.Clothes.Items.Count > 0) log($"bed {site} is gone: its {wardrobe.Clothes.Items.Count} bed clothes dropped where it stood");
            _beds.Remove(site);
        }

        Publish();
    }

    /// <summary>
    /// The site id of the double bed <paramref name="who"/> lies in; null when not in one.
    /// </summary>
    string? BedOf(World world, CharacterId who)
    {
        if (world.Characters.Cold(who.Slot) is not { InSomething: HeldState.Bed, InWhat: { } bed }) return null;

        return world.Fixtures.Find(bed) is { } fixture && family.Beds.Has(fixture.RecordId) ? fixture.Building : null;
    }

    /// <summary>
    /// The finished double bed with site id <paramref name="site"/>, the player's unless <paramref name="owned"/> is false; null otherwise.
    /// </summary>
    BuildSite? Bed(World world, string site, bool owned = true)
    {
        if (world.Buildings.Find(site) is not { Complete: true, Destroyed: false } bed || !family.Beds.Has(bed.Record)) return null;

        return !owned || bed.Owner == world.Player.Faction ? bed : null;
    }

    /// <summary>
    /// Bed <paramref name="bed"/>'s clothes, made empty when it has none yet, with where the bed stands.
    /// </summary>
    Wardrobe WardrobeOf(BuildSite bed)
    {
        var wardrobe = WardrobeOf(bed.Id);
        wardrobe.At = bed.Position;
        return wardrobe;
    }

    /// <summary>
    /// Bed <paramref name="site"/>'s clothes, made empty when it has none yet.
    /// </summary>
    Wardrobe WardrobeOf(string site)
    {
        if (!_beds.TryGetValue(site, out var wardrobe)) _beds[site] = wardrobe = new Wardrobe();
        return wardrobe;
    }

    void Publish() => View = new BedClothesView(_beds.Where(b => b.Value.Underwear).Select(b => b.Key).ToFrozenSet(StringComparer.Ordinal));

    #endregion

    #region Container

    public Fixture? Container(World world, string site)
    {
        if (!site.StartsWith(KeyPrefix, StringComparison.Ordinal) || Bed(world, site[KeyPrefix.Length..]) is not { } bed) return null;

        return new Fixture
        {
            Id = site,
            Building = site,
            Kind = FixtureKind.Container,
            Owner = world.Player.Faction,
            Position = bed.Position,
            Contents = WardrobeOf(bed).Clothes,
        };
    }

    public IReadOnlyList<ContainerSection> Sections(World world, string site) => site.StartsWith(KeyPrefix, StringComparison.Ordinal) ? _sections : [];

    public string? Refuses(World world, in ContainerSectionAsk ask)
    {
        if (ask.Refusal is not null || ask.Use != StorageUse.Put || !ask.Site.StartsWith(KeyPrefix, StringComparison.Ordinal)) return ask.Refusal;

        return BedClothes.Refusal(ask.Section.Name, ask.Item);
    }

    #endregion

    #region Saving

    /// <summary>
    /// The save's layout: 1.
    /// </summary>
    const int Layout = 1;

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Layout);
        var kept = _beds.Where(b => !b.Value.Empty).OrderBy(b => b.Key, StringComparer.Ordinal).ToArray();
        w.Write(kept.Length);
        foreach (var (site, wardrobe) in kept)
        {
            w.Write(site);
            w.Write(wardrobe.Underwear);
            w.Write(wardrobe.At.X);
            w.Write(wardrobe.At.Y);
            w.Write(wardrobe.At.Z);
            w.Write(ContainerSave.Write(wardrobe.Clothes) ?? "");
        }

        w.Write(_changed.Count);
        foreach (var (id, (site, role, slots)) in _changed.OrderBy(c => c.Key.Value))
        {
            w.Write(id.Value);
            w.Write(site);
            w.Write((int)role);
            w.Write(slots.Count);
            foreach (var (slot, fromBed) in slots)
            {
                w.Write(slot);
                w.Write(fromBed);
            }
        }
    }

    public void Read(Stream stream)
    {
        _beds.Clear();
        _changed.Clear();
        using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (r.ReadInt32() != Layout) return;

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var wardrobe = WardrobeOf(r.ReadString());
            wardrobe.Underwear = r.ReadBoolean();
            wardrobe.At = new System.Numerics.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (r.ReadString() is { Length: > 0 } text) ContainerSave.Read(text, wardrobe.Clothes, data.Items, null, _sections);
        }

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var id = new LastingId(r.ReadUInt64());
            string site = r.ReadString();
            var role = (BedRole)r.ReadInt32();
            var slots = new List<ChangedSlot>();
            for (int k = r.ReadInt32(); k > 0; k--) slots.Add(new ChangedSlot(r.ReadString(), r.ReadBoolean()));
            _changed[id] = (site, role, slots);
        }

        Publish();
    }

    public void Hash(ref StateHasher hasher)
    {
        foreach (var (site, wardrobe) in _beds.Where(b => !b.Value.Empty).OrderBy(b => b.Key, StringComparer.Ordinal))
        {
            hasher.Add(FamilySystem.Fnv(site));
            hasher.Add(wardrobe.Underwear);
            foreach (var item in wardrobe.Clothes.Items.OrderBy(i => i.Section, StringComparer.Ordinal)) hasher.Add(FamilySystem.Fnv(item.Section + item.Record));
        }

        hasher.Add(_changed.Count);
        foreach (var id in _changed.Keys.OrderBy(k => k.Value)) hasher.Add((long)id.Value);
    }

    #endregion
}
