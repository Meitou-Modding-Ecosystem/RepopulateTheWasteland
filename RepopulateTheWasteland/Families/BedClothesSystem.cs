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
/// A double bed as bed clothes see it: where it stands and whether the player owns it.
/// </summary>
public readonly record struct BedSpot(System.Numerics.Vector3 Position, int Owner, bool Owned);

/// <summary>
/// What bed clothes ask of the world (<see cref="BedClothesSystem"/>): kept apart so tests can stand in for the families and the beds.
/// </summary>
public sealed class BedClothesWorld
{
    /// <summary>
    /// The adult partners of couples living in the world, with their half of a bed.
    /// </summary>
    public required Func<World, IEnumerable<(LastingId Id, CharacterId Who, BedRole Role)>> Partners { get; init; }

    /// <summary>
    /// The site id of the double bed a character lies in; null when in none.
    /// </summary>
    public required Func<World, CharacterId, string?> LyingIn { get; init; }

    /// <summary>
    /// The finished, standing double bed of a site id; null when there is none (taken down, destroyed, never built).
    /// </summary>
    public required Func<World, string, BedSpot?> Bed { get; init; }

    /// <summary>
    /// Redraws a character whose worn items changed.
    /// </summary>
    public required Action<CharacterCold> Refresh { get; init; }

    /// <summary>
    /// The game's own: <paramref name="family"/>'s couples and double beds, the world's buildings and fixtures.
    /// </summary>
    public static BedClothesWorld Of(FamilySystem family, PopulationData data) => new()
    {
        Partners = family.BedPartners,
        LyingIn = (world, who) => world.Characters.Cold(who.Slot) is { InSomething: HeldState.Bed, InWhat: { } bed }
            && world.Fixtures.Find(bed) is { } fixture && family.Beds.Has(fixture.RecordId) ? fixture.Building : null,
        Bed = (world, site) => world.Buildings.Find(site) is { Complete: true, Destroyed: false } bed && family.Beds.Has(bed.Record)
            ? new BedSpot(bed.Position, bed.Owner, world.Players.Of(bed.Owner) is not null) : null,
        Refresh = cold => CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment),
    };
}

/// <summary>
/// The double beds' clothes (docs/repopulate-the-wasteland.md "Bed clothes"): each double bed is a container of the mod's (<see cref="IContainerSource"/>)
/// with a slot per sleeper and worn place, which the bed clothes window shows; a few times a game minute an adult partner of a couple lying in a
/// double bed changes into their half of it (<see cref="BedClothes.Change"/>), and changes back once out of it. Saved with the game.
/// </summary>
public sealed class BedClothesSystem(PopulationData data, BedClothesWorld beds, IReadOnlyDictionary<string, (int Width, int Height)> sizes,
    Action<string> log) : ITickSystem, IContainerSource, IModSaveData, IStateHashed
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

    /// <summary>
    /// The beds' clothes and who is changed into them as of the last check, for the debug command (read on the interface's thread).
    /// </summary>
    public string Describe() => _described;

    /// <summary>
    /// What <see cref="Describe"/> returns, written at each check.
    /// </summary>
    string _described = "no check yet";

    string Described(World world)
    {
        var lines = new List<string> { $"{_beds.Count} beds with clothes, {_changed.Count} sleepers changed" };
        foreach (var (site, wardrobe) in _beds.OrderBy(b => b.Key, StringComparer.Ordinal))
        {
            string items = string.Join(", ", wardrobe.Clothes.Items.OrderBy(i => i.Section, StringComparer.Ordinal).Select(i => $"{i.Section[4..]} {i.Name}"));
            lines.Add($"bed {site}{(beds.Bed(world, site) is null ? " (gone)" : "")}: underwear {(wardrobe.Underwear ? "on" : "off")}; {items}");
        }

        foreach (var (id, (site, role, slots)) in _changed.OrderBy(c => c.Key.Value))
        {
            var who = world.LastingIds.Find(id);
            string name = who.IsNone ? $"#{id.Value} (not in the world)" : world.Characters.Cold(who.Slot)?.Name ?? $"#{id.Value}";
            lines.Add($"{name} in bed {site} as {role}: {string.Join(", ", slots.Select(s => s.FromBed ? s.Slot : s.Slot + " off"))}");
        }

        return string.Join('\n', lines);
    }

    /// <summary>
    /// Bed <paramref name="site"/>'s clothes; null when it has none yet.
    /// </summary>
    public Wardrobe? ClothesOf(string site) => _beds.GetValueOrDefault(site);

    /// <summary>
    /// Whether the character of <paramref name="id"/> is changed into a bed's clothes now.
    /// </summary>
    public bool Changed(LastingId id) => _changed.ContainsKey(id);

    #region Serial step

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
            if (command is BedUnderwearCommand underwear && Owned(world, underwear.Site) is { } bed)
                WardrobeOf(underwear.Site, bed).Underwear = underwear.On;

        if (commands.Count > 0) Publish();
        if (world.Tick % CheckTicks == CheckTicks / 2) Check(world);
    }

    /// <summary>
    /// One check: beds gone hand their sleepers' gear back and drop the rest, sleepers out of their bed change back, partners newly lying in a
    /// double bed change into it.
    /// </summary>
    public void Check(World world)
    {
        Spill(world);
        Redress(world);
        Refit(world);
        Undress(world);
        Publish();
        _described = Described(world);
    }

    /// <summary>
    /// Changes each adult partner newly lying in a double bed into their half of its clothes.
    /// </summary>
    void Undress(World world)
    {
        foreach (var (id, who, role) in beds.Partners(world))
        {
            if (_changed.ContainsKey(id) || beds.LyingIn(world, who) is not { } site || !_beds.TryGetValue(site, out var wardrobe)) continue;
            if (world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold) continue;

            var slots = BedClothes.Change(worn, wardrobe.Clothes, role, wardrobe.Underwear, cold);
            if (slots.Count == 0) continue;

            _changed[id] = (site, role, slots);
            beds.Refresh(cold);
        }
    }

    /// <summary>
    /// Keeps each changed sleeper still in their bed in step with it: clothes laid in the bed or the underwear switch turned on while they sleep
    /// change the places not changed yet, and the switch turned off puts back on what only came off for it.
    /// </summary>
    void Refit(World world)
    {
        foreach (var (id, (site, role, slots)) in _changed.ToArray())
        {
            var who = world.LastingIds.Find(id);
            if (who.IsNone || beds.LyingIn(world, who) != site || !_beds.TryGetValue(site, out var wardrobe)) continue;
            if (world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold) continue;

            var stripped = wardrobe.Underwear ? [] : slots.Where(s => !s.FromBed).ToList();
            var added = BedClothes.Change(worn, wardrobe.Clothes, role, wardrobe.Underwear, cold, slots);
            if (stripped.Count == 0 && added.Count == 0) continue;

            foreach (var item in BedClothes.ChangeBack(worn, wardrobe.Clothes, role, stripped, cold)) Give(world, who, worn, item);
            slots.RemoveAll(stripped.Contains);
            slots.AddRange(added);
            if (slots.Count == 0) _changed.Remove(id);
            beds.Refresh(cold);
        }
    }

    /// <summary>
    /// Changes each changed sleeper back once they are out of that bed (up, knocked out, carried off, dead, in another bed), whether or not they
    /// are still in a couple. One no longer in the world leaves their gear in the bed.
    /// </summary>
    void Redress(World world)
    {
        foreach (var (id, (site, role, slots)) in _changed.ToArray())
        {
            var who = world.LastingIds.Find(id);
            if (who.IsNone || world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold)
            {
                log($"a changed sleeper is gone: their gear stays in bed {site}");
                _changed.Remove(id);
                continue;
            }

            if (world.Characters.IsAlive(who) && beds.LyingIn(world, who) == site) continue;

            ChangeBack(world, who, worn, cold, site, role, slots);
            _changed.Remove(id);
        }
    }

    void ChangeBack(World world, CharacterId who, Inventory worn, CharacterCold cold, string site, BedRole role, List<ChangedSlot> slots)
    {
        var left = BedClothes.ChangeBack(worn, _beds.GetValueOrDefault(site)?.Clothes, role, slots, cold);
        foreach (var item in left) Give(world, who, worn, item);
        beds.Refresh(cold);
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
    /// For each bed that is gone (destroyed or taken down): its changed sleepers change back first, so they get their own gear, then what is
    /// left is dropped where it stood.
    /// </summary>
    void Spill(World world)
    {
        foreach (var (site, wardrobe) in _beds.ToArray())
        {
            if (beds.Bed(world, site) is not null) continue;

            foreach (var (id, (bed, role, slots)) in _changed.ToArray())
            {
                if (bed != site) continue;

                var who = world.LastingIds.Find(id);
                if (!who.IsNone && world.Characters.Cold(who.Slot) is { Inventory: { } worn } cold) ChangeBack(world, who, worn, cold, site, role, slots);
                _changed.Remove(id);
            }

            foreach (var item in wardrobe.Clothes.Items) world.GroundItems.Drop(item, wardrobe.At, 0);
            if (wardrobe.Clothes.Items.Count > 0) log($"bed {site} is gone: its {wardrobe.Clothes.Items.Count} items dropped where it stood");
            _beds.Remove(site);
        }
    }

    /// <summary>
    /// The player's standing double bed of <paramref name="site"/>; null otherwise.
    /// </summary>
    BedSpot? Owned(World world, string site) => beds.Bed(world, site) is { Owned: true } bed ? bed : null;

    /// <summary>
    /// Bed <paramref name="site"/>'s clothes, made empty when it has none yet, with where the bed stands.
    /// </summary>
    Wardrobe WardrobeOf(string site, BedSpot bed)
    {
        if (!_beds.TryGetValue(site, out var wardrobe)) _beds[site] = wardrobe = new Wardrobe();
        wardrobe.At = bed.Position;
        return wardrobe;
    }

    void Publish() => View = new BedClothesView(_beds.Where(b => b.Value.Underwear).Select(b => b.Key).ToFrozenSet(StringComparer.Ordinal));

    #endregion

    #region Container

    public Fixture? Container(World world, string site)
    {
        if (!site.StartsWith(KeyPrefix, StringComparison.Ordinal)) return null;

        string bedSite = site[KeyPrefix.Length..];
        if (Owned(world, bedSite) is not { } bed) return null;

        return new Fixture
        {
            Id = site,
            Building = site,
            Kind = FixtureKind.Container,
            Owner = bed.Owner,
            Position = bed.Position,
            Contents = WardrobeOf(bedSite, bed).Clothes,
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
    /// The save's layout: 1, the first; 2 adds each item's crafter, which the container text leaves out.
    /// </summary>
    const int Layout = 2;

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Layout);
        var kept = _beds.Where(b => !b.Value.Empty).OrderBy(b => b.Key, StringComparer.Ordinal).ToArray();
        w.Write(kept.Length);
        foreach (var (site, wardrobe) in kept) WriteBed(w, site, wardrobe);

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

    static void WriteBed(BinaryWriter w, string site, Wardrobe wardrobe)
    {
        w.Write(site);
        w.Write(wardrobe.Underwear);
        w.Write(wardrobe.At.X);
        w.Write(wardrobe.At.Y);
        w.Write(wardrobe.At.Z);
        w.Write(ContainerSave.Write(wardrobe.Clothes) ?? "");

        // One item a section: the crafter by section.
        var items = wardrobe.Clothes.Items.OrderBy(i => i.Section, StringComparer.Ordinal).ToArray();
        w.Write(items.Length);
        foreach (var item in items)
        {
            w.Write(item.Section);
            w.Write(item.Crafter);
            w.Write(item.CrafterClan);
            w.Write(item.CrafterPlayers);
        }
    }

    public void Read(Stream stream)
    {
        _beds.Clear();
        _changed.Clear();
        using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int layout = r.ReadInt32();
        if (layout is < 1 or > Layout)
        {
            log($"bed clothes save layout {layout} is newer than this version reads: beds start empty");
            return;
        }

        for (int n = r.ReadInt32(); n > 0; n--) ReadBed(r, layout);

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

    void ReadBed(BinaryReader r, int layout)
    {
        string site = r.ReadString();
        if (!_beds.TryGetValue(site, out var wardrobe)) _beds[site] = wardrobe = new Wardrobe();
        wardrobe.Underwear = r.ReadBoolean();
        wardrobe.At = new System.Numerics.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        if (r.ReadString() is { Length: > 0 } text) ContainerSave.Read(text, wardrobe.Clothes, data.Items, null, _sections);
        if (layout < 2) return;

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            string section = r.ReadString();
            var (crafter, clan, players) = (r.ReadString(), r.ReadString(), r.ReadString());
            if (BedClothes.In(wardrobe.Clothes, section) is { } item) (item.Crafter, item.CrafterClan, item.CrafterPlayers) = (crafter, clan, players);
        }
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
