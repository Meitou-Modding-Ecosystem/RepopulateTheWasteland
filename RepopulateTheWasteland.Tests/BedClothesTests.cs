using Meitou.Data.Characters;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The bed clothes rules without a world: which slot takes what, changing into a bed's clothes and back, and the underwear switch.
/// </summary>
public sealed class BedClothesTests
{
    static ItemInstance Worn(string record, AttachSlot slot, int width = 2, int height = 2) =>
        new() { Record = record, Name = record, AttachSlot = (int)slot, Width = width, Height = height };

    /// <summary>
    /// A character wearing <paramref name="items"/>, each in its own worn place.
    /// </summary>
    static Inventory Wearing(params ItemInstance[] items)
    {
        var worn = new Inventory();
        foreach (var item in items) Assert.True(InventoryCommands.TryEquip(worn, item), $"{item.Record} could not be worn");
        return worn;
    }

    static Inventory Bed(params (BedRole Role, ItemInstance Item)[] items)
    {
        var bed = new Inventory(0, 0);
        foreach (var (role, item) in items)
        {
            item.Section = BedClothes.Section(role, BedClothes.SlotOf(item) ?? "back");
            bed.Items.Add(item);
        }

        return bed;
    }

    [Fact]
    public void Every_worn_place_has_a_section_per_role_and_maps_back()
    {
        foreach (var role in (BedRole[])[BedRole.Sire, BedRole.Birth])
            foreach (string slot in BedClothes.Slots)
                Assert.Equal((role, slot), BedClothes.Of(BedClothes.Section(role, slot)));

        Assert.Null(BedClothes.Of("main"));
        Assert.Equal(2 * BedClothes.Slots.Count, BedClothesSystem.SectionsOf(BedClothes.Sizes(null)).Select(s => s.Name).Distinct().Count());
    }

    [Fact]
    public void Weapons_go_in_either_weapon_slot()
    {
        Assert.True(BedClothes.Takes("back", Worn("sword", AttachSlot.Weapon)));
        Assert.True(BedClothes.Takes("hip", Worn("sword", AttachSlot.Weapon)));
        Assert.False(BedClothes.Takes("hip", Worn("pants", AttachSlot.Legs)));
        Assert.Null(BedClothes.Refusal(BedClothes.Section(BedRole.Birth, "hip"), Worn("sword", AttachSlot.Weapon)));
        Assert.NotNull(BedClothes.Refusal(BedClothes.Section(BedRole.Birth, "back"), Worn("pants", AttachSlot.Legs)));
        Assert.Equal("armour", BedClothes.SlotOf((int)AttachSlot.Body));
        Assert.Equal("legs", BedClothes.SlotOf((int)AttachSlot.Legs));
        Assert.Equal("backpack_attach", BedClothes.SlotOf((int)AttachSlot.Backpack));
    }

    [Fact]
    public void Without_data_each_slot_is_the_engines_own_size()
    {
        var sizes = BedClothes.Sizes(null);
        foreach (string slot in BedClothes.Slots) Assert.Equal(InventoryCommands.SectionSize(slot), sizes[slot]);
    }

    [Fact]
    public void A_slot_takes_one_item_worn_in_its_place()
    {
        string pants = BedClothes.Section(BedRole.Sire, "legs");
        Assert.Null(BedClothes.Refusal(pants, Worn("pants", AttachSlot.Legs)));
        Assert.NotNull(BedClothes.Refusal(pants, Worn("shirt", AttachSlot.Shirt)));
        Assert.NotNull(BedClothes.Refusal(pants, Worn("sword", AttachSlot.Weapon)));
        Assert.NotNull(BedClothes.Refusal(pants, new ItemInstance { Record = "pants", AttachSlot = (int)AttachSlot.Legs, Quantity = 2 }));
        Assert.Null(BedClothes.Refusal("main", Worn("sword", AttachSlot.Weapon)));
    }

    [Fact]
    public void A_sleeper_swaps_into_their_own_half_and_back()
    {
        var armour = Worn("plate", AttachSlot.Body);
        var worn = Wearing(armour, Worn("helmet", AttachSlot.Hat));
        var pyjamas = Worn("pyjamas", AttachSlot.Body);
        var nightie = Worn("nightie", AttachSlot.Body);
        var bed = Bed((BedRole.Sire, pyjamas), (BedRole.Birth, nightie));

        var changed = BedClothes.Change(worn, bed, BedRole.Sire, underwear: false, wearer: null);

        Assert.Equal([new ChangedSlot("armour", true)], changed);
        Assert.Same(pyjamas, BedClothes.WornIn(worn, "armour"));
        Assert.Same(armour, BedClothes.In(bed, BedClothes.Section(BedRole.Sire, "armour")));
        Assert.Same(nightie, BedClothes.In(bed, BedClothes.Section(BedRole.Birth, "armour")));
        Assert.Equal("helmet", BedClothes.WornIn(worn, "head")?.Record);

        var left = BedClothes.ChangeBack(worn, bed, BedRole.Sire, changed, wearer: null);

        Assert.Empty(left);
        Assert.Same(armour, BedClothes.WornIn(worn, "armour"));
        Assert.Same(pyjamas, BedClothes.In(bed, BedClothes.Section(BedRole.Sire, "armour")));
    }

    [Fact]
    public void Underwear_takes_off_what_the_bed_has_nothing_for_and_puts_it_back()
    {
        var helmet = Worn("helmet", AttachSlot.Hat);
        var boots = Worn("boots", AttachSlot.Boots);
        var sword = Worn("sword", AttachSlot.Weapon, 4, 1);
        var worn = Wearing(helmet, boots);
        sword.Section = "back";
        worn.Items.Add(sword);
        var bed = Bed();

        Assert.Empty(BedClothes.Change(worn, bed, BedRole.Birth, underwear: false, wearer: null));
        Assert.Empty(bed.Items);

        var changed = BedClothes.Change(worn, bed, BedRole.Birth, underwear: true, wearer: null);

        Assert.Equal(3, changed.Count);
        Assert.All(changed, c => Assert.False(c.FromBed));
        Assert.Null(BedClothes.WornIn(worn, "head"));
        Assert.Null(BedClothes.WornIn(worn, "boots"));
        Assert.Same(sword, BedClothes.In(bed, BedClothes.Section(BedRole.Birth, "back")));
        Assert.Same(helmet, BedClothes.In(bed, BedClothes.Section(BedRole.Birth, "head")));

        Assert.Empty(BedClothes.ChangeBack(worn, bed, BedRole.Birth, changed, wearer: null));
        Assert.Same(helmet, BedClothes.WornIn(worn, "head"));
        Assert.Same(boots, BedClothes.WornIn(worn, "boots"));
        Assert.Same(sword, BedClothes.WornIn(worn, "back"));
        Assert.Empty(bed.Items);
    }

    [Fact]
    public void Something_locked_on_never_moves()
    {
        var shackles = Worn("shackles", AttachSlot.Body);
        var worn = Wearing(shackles);
        shackles.Lock = new LockState { Locked = true, Level = 10 };
        var bed = Bed((BedRole.Sire, Worn("pyjamas", AttachSlot.Body)));

        Assert.Empty(BedClothes.Change(worn, bed, BedRole.Sire, underwear: true, wearer: null));
        Assert.Same(shackles, BedClothes.WornIn(worn, "armour"));
        Assert.Equal("pyjamas", BedClothes.In(bed, BedClothes.Section(BedRole.Sire, "armour"))?.Record);
    }

    [Fact]
    public void A_bed_gone_gives_nothing_back()
    {
        var worn = Wearing(Worn("plate", AttachSlot.Body));
        var bed = Bed((BedRole.Sire, Worn("pyjamas", AttachSlot.Body)));
        var changed = BedClothes.Change(worn, bed, BedRole.Sire, underwear: false, wearer: null);

        Assert.Empty(BedClothes.ChangeBack(worn, null, BedRole.Sire, changed, wearer: null));
        Assert.Equal("pyjamas", BedClothes.WornIn(worn, "armour")?.Record);
    }

    [Fact]
    public void Stowed_gear_that_cannot_be_worn_again_is_handed_back()
    {
        var armour = Worn("plate", AttachSlot.Body);
        var worn = Wearing(armour);
        var bed = Bed();
        var changed = BedClothes.Change(worn, bed, BedRole.Sire, underwear: true, wearer: null);

        // Something else was put on meanwhile: the plate can't go back on and is handed back.
        var other = Worn("robe", AttachSlot.Body);
        Assert.True(InventoryCommands.TryEquip(worn, other));
        var left = BedClothes.ChangeBack(worn, bed, BedRole.Sire, changed, wearer: null);

        Assert.Same(other, BedClothes.WornIn(worn, "armour"));
        Assert.Same(armour, Assert.Single(left));
    }

    [Fact]
    public void The_window_names_every_worn_place()
    {
        foreach (string slot in BedClothes.Slots) Assert.False(string.IsNullOrWhiteSpace(BedClothesWindow.SlotName(slot)));

        Assert.Equal(BedClothes.Slots.Count, BedClothes.Slots.Select(BedClothesWindow.SlotName).Distinct().Count());
    }
}
