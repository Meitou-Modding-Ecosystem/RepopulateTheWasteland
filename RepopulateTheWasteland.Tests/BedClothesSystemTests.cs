using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Bed clothes in a world, through the night's interruptions: whatever happens while a partner sleeps, every item stays in the world (worn,
/// carried, in the bed or on the ground, never lost or doubled), and their own gear comes back to them.
/// </summary>
public sealed class BedClothesSystemTests
{
    const string Plate = "plate", Pyjamas = "pyjamas", Katana = "katana", Knife = "knife", Club = "club", Cap = "cap";
    const string Bed = "bed1", OtherBed = "bed2";

    /// <summary>
    /// A world with one sleeper of a couple, a double bed (and a second one) and stand-ins for where they lie.
    /// </summary>
    sealed class Night : IDisposable
    {
        public readonly World World;
        public readonly PopulationData Data;
        public readonly BedClothesSystem Clothes;
        public readonly CharacterId Sleeper;
        public readonly LastingId Id;
        public readonly Dictionary<string, BedSpot> Beds = new() { [Bed] = new(new Vector3(500, 0, 500), 0, true), [OtherBed] = new(new Vector3(600, 0, 600), 0, true) };
        public string? LyingIn;
        public bool Paired = true;

        public Night(params ItemInstance[] wearing)
        {
            Data = new PopulationData { Db = Database(), Sites = [], Factions = [] };
            var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
            World = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
                [new MovementSystem(new PathService(ground, true))]);
            Clothes = New();

            var inventory = new Inventory();
            foreach (var item in wearing) Assert.True(Wear(inventory, item), $"{item.Record} could not be worn");
            var cold = new CharacterCold { Name = "Sleeper", IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats(), Inventory = inventory };
            Sleeper = World.Characters.Spawn(new CharacterHot { Position = new Vector3(1000, 0, 1000) }, cold, World.Tick);
            Id = World.LastingIds.GetOrGive(Sleeper);
            World.RunTick();
        }

        /// <summary>
        /// A bed clothes system over this night's stand-ins.
        /// </summary>
        public BedClothesSystem New() => new(Data, new BedClothesWorld
        {
            Partners = _ => Paired ? [(Id, Sleeper, BedRole.Sire)] : [],
            LyingIn = (_, who) => who == Sleeper ? LyingIn : null,
            Bed = (_, site) => Beds.TryGetValue(site, out var bed) ? bed : null,
            Refresh = _ => { },
        }, BedClothes.Sizes(Data.Db), _ => { });

        public Inventory Worn => World.Characters.Cold(Sleeper.Slot)!.Inventory!;

        public ItemInstance Item(string record) => Data.Items.Create(record)!;

        /// <summary>
        /// Lays <paramref name="item"/> in bed <paramref name="site"/>'s slot of <paramref name="role"/> for <paramref name="slot"/>, as the
        /// window does.
        /// </summary>
        public void Stock(string site, BedRole role, string slot, ItemInstance item)
        {
            var bed = Clothes.Container(World, BedClothesSystem.KeyOf(site))!.Contents!;
            Assert.Null(BedClothes.Refusal(BedClothes.Section(role, slot), item));
            (item.Section, item.X, item.Y) = (BedClothes.Section(role, slot), 0, 0);
            bed.Items.Add(item);
        }

        public Inventory BedOf(string site) => Clothes.ClothesOf(site)!.Clothes;

        public void Lie(string? site)
        {
            LyingIn = site;
            Clothes.Check(World);
        }

        public void Underwear(string site, bool on) => Clothes.Inputs(World, [new BedUnderwearCommand(site, on) { Tick = World.Tick }]);

        /// <summary>
        /// Every item in the world: worn or carried, in either bed, on the ground.
        /// </summary>
        public HashSet<ItemInstance> All()
        {
            var all = new HashSet<ItemInstance>(ReferenceEqualityComparer.Instance);
            if (World.LastingIds.Find(Id) is { IsNone: false } who && World.Characters.Cold(who.Slot)?.Inventory is { } worn)
                foreach (var item in worn.Items) Assert.True(all.Add(item), $"{item.Record} is twice in the world");

            foreach (string site in Beds.Keys.Concat([Bed, OtherBed]).Distinct())
                foreach (var item in Clothes.ClothesOf(site)?.Clothes.Items ?? [])
                    Assert.True(all.Add(item), $"{item.Record} is twice in the world");

            foreach (var ground in World.GroundItems.All) Assert.True(all.Add(ground.Item), $"{ground.Item.Record} is twice in the world");
            return all;
        }

        /// <summary>
        /// The records of the items in the world.
        /// </summary>
        public string[] Records() => [.. All().Select(i => i.Record).Order(StringComparer.Ordinal)];

        public void Dispose() => World.Dispose();
    }

    static bool Wear(Inventory worn, ItemInstance item) => InventoryCommands.TryEquip(worn, item);

    static GameDatabase Database()
    {
        var file = new FcsFile();
        file.Records.Add(Record(Plate, FcsRecordType.Armour, AttachSlot.Body, 3, 4));
        file.Records.Add(Record(Pyjamas, FcsRecordType.Armour, AttachSlot.Body, 2, 3));
        file.Records.Add(Record(Cap, FcsRecordType.Armour, AttachSlot.Hat, 2, 2));
        file.Records.Add(Record(Katana, FcsRecordType.Weapon, AttachSlot.Weapon, 7, 1));
        file.Records.Add(Record(Knife, FcsRecordType.Weapon, AttachSlot.Weapon, 3, 1));
        file.Records.Add(Record(Club, FcsRecordType.Weapon, AttachSlot.Weapon, 4, 1));
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    static FcsRecord Record(string id, FcsRecordType type, AttachSlot slot, int width, int height)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = id, RecordType = type };
        record.Ints["slot"] = (int)slot;
        record.Ints["inventory footprint width"] = width;
        record.Ints["inventory footprint height"] = height;
        return record;
    }

    /// <summary>
    /// A sleeper wearing plate, a katana on the back and a knife at the hip.
    /// </summary>
    static Night Armed()
    {
        var data = new PopulationData { Db = Database(), Sites = [], Factions = [] };
        var plate = data.Items.Create(Plate)!;
        plate.Crafter = "Smith";
        var night = new Night(plate, data.Items.Create(Katana)!, data.Items.Create(Knife)!);
        var knife = night.Worn.Items.Single(i => i.Record == Knife);
        (knife.Section, knife.X, knife.Y) = ("hip", 0, 0);
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        Assert.Equal(Knife, BedClothes.WornIn(night.Worn, "hip")?.Record);
        return night;
    }

    /// <summary>
    /// Asserts the sleeper wears their own gear again: the plate (by its crafter), the katana on the back and the knife at the hip.
    /// </summary>
    static void HasOwnGear(Night night)
    {
        Assert.Equal(Plate, BedClothes.WornIn(night.Worn, "armour")?.Record);
        Assert.Equal("Smith", BedClothes.WornIn(night.Worn, "armour")!.Crafter);
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        Assert.Equal(Knife, BedClothes.WornIn(night.Worn, "hip")?.Record);
    }

    [Fact]
    public void Weapons_swap_in_bed_and_come_back_to_their_own_places()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Stock(Bed, BedRole.Sire, "hip", night.Item(Club));
        var before = night.Records();

        night.Lie(Bed);

        Assert.True(night.Clothes.Changed(night.Id));
        Assert.Equal(Pyjamas, BedClothes.WornIn(night.Worn, "armour")?.Record);
        Assert.Equal(Club, BedClothes.WornIn(night.Worn, "hip")?.Record);
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        Assert.Equal(Knife, BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "hip"))?.Record);
        Assert.Equal(before, night.Records());

        night.Lie(null);

        Assert.False(night.Clothes.Changed(night.Id));
        HasOwnGear(night);
        Assert.Equal(Club, BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "hip"))?.Record);
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void A_hip_weapon_goes_back_to_the_hip_with_the_back_free()
    {
        var data = new PopulationData { Db = Database(), Sites = [], Factions = [] };
        using var night = new Night(data.Items.Create(Knife)!);
        Assert.Equal(Knife, BedClothes.WornIn(night.Worn, "back")?.Record);
        var knife = BedClothes.WornIn(night.Worn, "back")!;
        (knife.Section, knife.X, knife.Y) = ("hip", 0, 0);
        night.Stock(Bed, BedRole.Sire, "hip", night.Item(Club));

        night.Lie(Bed);
        Assert.Equal(Club, BedClothes.WornIn(night.Worn, "hip")?.Record);
        Assert.Null(BedClothes.WornIn(night.Worn, "back"));

        night.Lie(null);
        Assert.Equal(Knife, BedClothes.WornIn(night.Worn, "hip")?.Record);
        Assert.Null(BedClothes.WornIn(night.Worn, "back"));
    }

    [Fact]
    public void Underwear_takes_the_weapons_too_and_gives_them_back()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        var before = night.Records();

        night.Lie(Bed);

        Assert.DoesNotContain(night.Worn.Items, i => InventoryCommands.IsEquipmentSection(i.Section));
        Assert.Equal(before, night.Records());

        night.Lie(null);

        HasOwnGear(night);
        Assert.Empty(night.BedOf(Bed).Items);
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void Woken_and_carried_off_mid_night_they_get_their_gear_at_the_next_check()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        night.Lie(Bed);

        // Knocked out of bed by a raid: no longer lying in it, not in any bed.
        night.Lie(null);

        HasOwnGear(night);
    }

    [Fact]
    public void A_bed_destroyed_under_a_sleeper_gives_their_gear_back_and_drops_only_its_own()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Underwear(Bed, true);
        night.Lie(Bed);
        var before = night.Records();

        night.Beds.Remove(Bed);
        night.Clothes.Check(night.World);

        HasOwnGear(night);
        Assert.False(night.Clothes.Changed(night.Id));
        Assert.Equal(Pyjamas, Assert.Single(night.World.GroundItems.All).Item.Record);
        Assert.Null(night.Clothes.ClothesOf(Bed));
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void Saved_and_loaded_mid_night_they_still_get_their_own_gear_back()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Underwear(Bed, true);
        night.Lie(Bed);
        var before = night.Records();

        using var save = new MemoryStream();
        night.Clothes.Write(save);
        var loaded = night.New();
        save.Position = 0;
        loaded.Read(save);
        Assert.True(loaded.Changed(night.Id));
        Assert.Equal("Smith", BedClothes.In(loaded.ClothesOf(Bed)!.Clothes, BedClothes.Section(BedRole.Sire, "armour"))!.Crafter);
        Assert.True(loaded.ClothesOf(Bed)!.Underwear);

        night.LyingIn = null;
        loaded.Check(night.World);

        HasOwnGear(night);
        Assert.Equal(Pyjamas, BedClothes.In(loaded.ClothesOf(Bed)!.Clothes, BedClothes.Section(BedRole.Sire, "armour"))?.Record);
        Assert.Equal(before, (string[])[.. loaded.ClothesOf(Bed)!.Clothes.Items.Concat(night.Worn.Items).Select(i => i.Record).Order(StringComparer.Ordinal)]);
    }

    [Fact]
    public void A_couple_split_in_bed_still_changes_back()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        night.Lie(Bed);

        night.Paired = false;
        night.Lie(null);

        HasOwnGear(night);
    }

    [Fact]
    public void Moving_straight_to_another_double_bed_changes_back_first()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        night.Stock(OtherBed, BedRole.Sire, "armour", night.Item(Pyjamas));
        var before = night.Records();
        night.Lie(Bed);

        night.Lie(OtherBed);

        Assert.Empty(night.BedOf(Bed).Items);
        Assert.Equal(Pyjamas, BedClothes.WornIn(night.Worn, "armour")?.Record);
        Assert.Equal(Plate, BedClothes.In(night.BedOf(OtherBed), BedClothes.Section(BedRole.Sire, "armour"))?.Record);
        Assert.Equal(before, night.Records());

        night.Lie(null);
        HasOwnGear(night);
    }

    [Fact]
    public void Gear_taken_out_of_the_bed_while_they_sleep_is_not_doubled()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Lie(Bed);

        // The player takes the sleeper's plate out of the bed and drops it.
        var plate = BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "armour"))!;
        night.BedOf(Bed).Items.Remove(plate);
        night.World.GroundItems.Drop(plate, Vector3.Zero, 0);
        var before = night.Records();

        night.Lie(null);

        Assert.Null(BedClothes.WornIn(night.Worn, "armour"));
        Assert.Equal(Pyjamas, BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "armour"))?.Record);
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void Own_gear_that_cannot_go_back_on_is_carried_not_lost()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        night.Lie(Bed);

        // Someone put a cap on them meanwhile... and pyjamas over where the plate went.
        var pyjamas = night.Item(Pyjamas);
        Assert.True(InventoryCommands.TryEquip(night.Worn, pyjamas));
        var before = night.Records();

        night.Lie(null);

        Assert.Same(pyjamas, BedClothes.WornIn(night.Worn, "armour"));
        Assert.Contains(night.Worn.Items, i => i.Record == Plate && i.Section == "main");
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void A_sleeper_gone_from_the_world_leaves_their_gear_in_the_bed()
    {
        using var night = Armed();
        night.Underwear(Bed, true);
        night.Lie(Bed);

        Assert.True(night.World.Characters.Remove(night.Sleeper));
        night.World.RunTick();
        night.Clothes.Check(night.World);

        Assert.False(night.Clothes.Changed(night.Id));
        Assert.Equal<string>([Katana, Knife, Plate], [.. night.BedOf(Bed).Items.Select(i => i.Record).Order(StringComparer.Ordinal)]);
    }

    [Fact]
    public void A_bed_the_sleeper_has_nothing_in_changes_nothing()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Birth, "armour", night.Item(Pyjamas));

        night.Lie(Bed);

        Assert.False(night.Clothes.Changed(night.Id));
        HasOwnGear(night);
    }

    [Fact]
    public void Underwear_turned_on_while_they_sleep_takes_the_rest_off_and_off_again_puts_it_back()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Lie(Bed);
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        var before = night.Records();

        night.Underwear(Bed, true);
        night.Clothes.Check(night.World);

        Assert.Equal(Pyjamas, BedClothes.WornIn(night.Worn, "armour")?.Record);
        Assert.Null(BedClothes.WornIn(night.Worn, "back"));
        Assert.Null(BedClothes.WornIn(night.Worn, "hip"));
        Assert.Equal(before, night.Records());

        night.Underwear(Bed, false);
        night.Clothes.Check(night.World);

        Assert.Equal(Pyjamas, BedClothes.WornIn(night.Worn, "armour")?.Record);
        Assert.Equal(Katana, BedClothes.WornIn(night.Worn, "back")?.Record);
        Assert.Equal(Knife, BedClothes.WornIn(night.Worn, "hip")?.Record);
        Assert.Equal(before, night.Records());

        night.Lie(null);
        HasOwnGear(night);
        Assert.Equal(before, night.Records());
    }

    [Fact]
    public void Clothes_laid_in_the_bed_while_they_sleep_are_put_on_then_taken_off_in_the_morning()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Lie(Bed);

        night.Stock(Bed, BedRole.Sire, "hip", night.Item(Club));
        night.Clothes.Check(night.World);

        Assert.Equal(Club, BedClothes.WornIn(night.Worn, "hip")?.Record);
        Assert.Equal(Knife, BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "hip"))?.Record);

        night.Lie(null);
        HasOwnGear(night);
        Assert.Equal(Club, BedClothes.In(night.BedOf(Bed), BedClothes.Section(BedRole.Sire, "hip"))?.Record);
    }

    [Fact]
    public void A_bed_of_another_players_clan_opens_as_theirs()
    {
        using var night = Armed();
        night.Beds[Bed] = new(new Vector3(500, 0, 500), 7, true);

        Assert.Equal(7, night.Clothes.Container(night.World, BedClothesSystem.KeyOf(Bed))!.Owner);

        night.Beds[Bed] = new(new Vector3(500, 0, 500), 9, false);
        Assert.Null(night.Clothes.Container(night.World, BedClothesSystem.KeyOf(Bed)));
    }

    [Fact]
    public void The_debug_text_names_the_bed_and_who_is_changed()
    {
        using var night = Armed();
        night.Stock(Bed, BedRole.Sire, "armour", night.Item(Pyjamas));
        night.Lie(Bed);

        string text = night.Clothes.Describe();
        Assert.Contains($"bed {Bed}", text);
        Assert.Contains("Sleeper in bed", text);
        Assert.Contains("armour", text);
    }
}
