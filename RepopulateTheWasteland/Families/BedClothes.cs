using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Items;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Which half of a double bed's clothes a sleeper wears (docs/repopulate-the-wasteland.md "Bed clothes").
/// </summary>
public enum BedRole
{
    /// <summary>
    /// The partner who sires (<see cref="Conception.BirthClipFirst"/>: the other one births).
    /// </summary>
    Sire,

    /// <summary>
    /// The partner who births.
    /// </summary>
    Birth,
}

/// <summary>
/// One worn place a sleeper changed on getting into bed: the engine's section and whether the sleeper now wears the bed's item there (false:
/// the worn item only went into the bed, for the underwear switch).
/// </summary>
public readonly record struct ChangedSlot(string Slot, bool FromBed);

/// <summary>
/// One double bed's clothes: a slot per sleeper for each worn place (<see cref="BedClothes.Slots"/>), each holding one item, and whether its
/// sleepers take everything off in bed.
/// </summary>
public sealed class Wardrobe
{
    /// <summary>
    /// The slots' items, each in its section (<see cref="BedClothes.Section"/>); no main grid.
    /// </summary>
    public Inventory Clothes { get; } = new(0, 0);

    /// <summary>
    /// Whether the bed's sleepers take off whatever the bed has nothing for, and sleep in their underwear there.
    /// </summary>
    public bool Underwear { get; set; }

    /// <summary>
    /// Where the bed stands, so its clothes are dropped there once it is gone.
    /// </summary>
    public System.Numerics.Vector3 At { get; set; }

    /// <summary>
    /// Whether it holds nothing and has the switch off: no need to keep it.
    /// </summary>
    public bool Empty => Clothes.Items.Count == 0 && !Underwear;
}

/// <summary>
/// The rules of bed clothes (docs/repopulate-the-wasteland.md "Bed clothes"): a double bed keeps clothes for its sire and its birth giver, one
/// item per worn place, and an adult partner of a couple who gets into it changes into their half for real (the worn item goes into the bed in
/// the bed item's place), changing back on getting up. Pure rules over inventories, so tests run them without a world.
/// </summary>
public static class BedClothes
{
    /// <summary>
    /// The worn places a bed keeps clothes for, in the window's order: the engine's equipment sections, the two weapon places last.
    /// </summary>
    public static readonly IReadOnlyList<string> Slots = ["head", "shirt", "armour", "legs", "boots", "belt", "backpack_attach", "back", "hip"];

    /// <summary>
    /// Whether <paramref name="slot"/> is one of the two weapon places, which take any weapon.
    /// </summary>
    public static bool IsWeapon(string slot) => slot is "back" or "hip";

    /// <summary>
    /// Whether <paramref name="item"/> is worn in <paramref name="slot"/>: a weapon in either weapon place, anything else in its own.
    /// </summary>
    public static bool Takes(string slot, ItemInstance item) => IsWeapon(slot) ? item.AttachSlot == (int)AttachSlot.Weapon : SlotOf(item) == slot;

    /// <summary>
    /// The section of the bed's inventory for <paramref name="role"/>'s <paramref name="slot"/>.
    /// </summary>
    public static string Section(BedRole role, string slot) => (role == BedRole.Sire ? "rtw.sire." : "rtw.birth.") + slot;

    /// <summary>
    /// The role and worn place a section of the bed's inventory is for; null for any other section.
    /// </summary>
    public static (BedRole Role, string Slot)? Of(string section)
    {
        foreach (var role in (BedRole[])[BedRole.Sire, BedRole.Birth])
            foreach (string slot in Slots)
                if (section == Section(role, slot)) return (role, slot);

        return null;
    }

    /// <summary>
    /// The worn place an item other than a weapon goes to (its record's <c>slot</c>), null when it is worn in none of <see cref="Slots"/>.
    /// </summary>
    public static string? SlotOf(ItemInstance item) => SlotOf(item.AttachSlot);

    /// <summary>
    /// The worn place of an attach slot, null when it is none of <see cref="Slots"/>.
    /// </summary>
    public static string? SlotOf(int attachSlot) => (AttachSlot)attachSlot switch
    {
        AttachSlot.Hat => "head",
        AttachSlot.Shirt => "shirt",
        AttachSlot.Body => "armour",
        AttachSlot.Legs => "legs",
        AttachSlot.Boots => "boots",
        AttachSlot.Belt => "belt",
        AttachSlot.Backpack => "backpack_attach",
        _ => null,
    };

    /// <summary>
    /// The size of each worn place's slot, in cells: the widest and the tallest footprint of anything the data has for it, so any such item fits
    /// (the engine's own slot size when the data has none).
    /// </summary>
    public static IReadOnlyDictionary<string, (int Width, int Height)> Sizes(GameDatabase? db)
    {
        var sizes = Slots.ToDictionary(s => s, s => (Width: 0, Height: 0), StringComparer.Ordinal);
        foreach (var record in Worn(db))
            if (SlotOf(record.GetInt("slot", (int)AttachSlot.None)) is { } slot) Grow(sizes, slot, record);

        foreach (var record in Weapons(db))
        {
            Grow(sizes, "back", record);
            Grow(sizes, "hip", record);
        }

        foreach (string slot in Slots)
            if (sizes[slot] is { Width: <= 0 } or { Height: <= 0 }) sizes[slot] = InventoryCommands.SectionSize(slot);

        return sizes;
    }

    /// <summary>
    /// Grows <paramref name="slot"/>'s size to take <paramref name="record"/>'s footprint.
    /// </summary>
    static void Grow(Dictionary<string, (int Width, int Height)> sizes, string slot, GameRecord record)
    {
        var (w, h) = sizes[slot];
        sizes[slot] = (Math.Max(w, record.GetInt("inventory footprint width", 1)), Math.Max(h, record.GetInt("inventory footprint height", 1)));
    }

    /// <summary>
    /// The weapons and crossbows.
    /// </summary>
    static IEnumerable<GameRecord> Weapons(GameDatabase? db) => db is null ? [] : db.OfType(FcsRecordType.Weapon).Concat(db.OfType(FcsRecordType.Crossbow));

    /// <summary>
    /// The records that can be worn: armour, bags and belt items.
    /// </summary>
    static IEnumerable<GameRecord> Worn(GameDatabase? db) => db is null ? [] :
        db.OfType(FcsRecordType.Armour).Concat(db.OfType(FcsRecordType.Container)).Concat(db.OfType(FcsRecordType.Item));

    /// <summary>
    /// Why <paramref name="item"/> may not go into bed section <paramref name="section"/>: null when it may (one unit of something worn in that
    /// place), else the refusal shown.
    /// </summary>
    public static string? Refusal(string section, ItemInstance item)
    {
        if (Of(section) is not var (_, slot)) return null;
        if (!Takes(slot, item)) return IsWeapon(slot) ? ModText.Get("Only a weapon goes in this slot.") : ModText.Get("Only clothes worn there go in this slot.");

        return item.Quantity == 1 ? null : ModText.Get("Only one goes in this slot.");
    }

    #region Changing

    /// <summary>
    /// Changes a sleeper of <paramref name="role"/> into the bed's clothes: each of the role's slots with an item is swapped with what the sleeper
    /// wears there (worn into the bed, the bed's worn), and with <paramref name="underwear"/> every other worn place's item goes into the bed's
    /// empty slot. Nothing locked on (shackles) moves, and a bed item the sleeper may not wear stays in the bed. Returns the places changed, which
    /// <see cref="ChangeBack"/> undoes.
    /// </summary>
    public static List<ChangedSlot> Change(Inventory worn, Inventory bed, BedRole role, bool underwear, CharacterCold? wearer) =>
        Change(worn, bed, role, underwear, wearer, []);

    /// <summary>
    /// <see cref="Change(Inventory, Inventory, BedRole, bool, CharacterCold?)"/> for a sleeper already changed in <paramref name="done"/>: only
    /// the other places change (clothes laid in the bed, or the underwear switch turned on, while they sleep).
    /// </summary>
    public static List<ChangedSlot> Change(Inventory worn, Inventory bed, BedRole role, bool underwear, CharacterCold? wearer,
        IReadOnlyList<ChangedSlot> done)
    {
        var changed = new List<ChangedSlot>();
        foreach (string slot in Slots)
        {
            if (done.Any(d => d.Slot == slot)) continue;

            string section = Section(role, slot);
            var mine = WornIn(worn, slot);
            if (mine is { LockedOn: true }) continue;

            if (In(bed, section) is { } night)
            {
                if (Swap(worn, bed, section, mine, night, wearer)) changed.Add(new ChangedSlot(slot, true));
            }
            else if (underwear && mine is not null)
            {
                Put(worn, bed, section, mine);
                changed.Add(new ChangedSlot(slot, false));
            }
        }

        return changed;
    }

    /// <summary>
    /// Changes a sleeper back out of the bed's clothes in each of <paramref name="changed"/>: what they wear there from the bed goes back into it,
    /// and what the bed holds for them there is worn again. With no bed (<paramref name="bed"/> null: it is gone) nothing comes back. Returns their own
    /// gear that could not be worn again (something else is worn there now): the caller puts it in the sleeper's inventory, else on the ground.
    /// </summary>
    public static List<ItemInstance> ChangeBack(Inventory worn, Inventory? bed, BedRole role, IReadOnlyList<ChangedSlot> changed, CharacterCold? wearer)
    {
        var left = new List<ItemInstance>();
        if (bed is null) return left;

        foreach (var (slot, fromBed) in changed)
        {
            string section = Section(role, slot);
            var stowed = In(bed, section);
            var mine = WornIn(worn, slot);
            if (mine is { LockedOn: true }) continue;

            if (stowed is not null) bed.Items.Remove(stowed);
            if (fromBed && mine is not null) Put(worn, bed, section, mine);
            if (stowed is null) continue;

            if (WornIn(worn, slot) is null && Wear(worn, stowed, slot, wearer)) continue;
            left.Add(stowed);
        }

        return left;
    }

    /// <summary>
    /// Swaps <paramref name="mine"/> (none: nothing worn there) with <paramref name="night"/> from bed section <paramref name="section"/>; false,
    /// with nothing moved, when the sleeper may not wear it.
    /// </summary>
    static bool Swap(Inventory worn, Inventory bed, string section, ItemInstance? mine, ItemInstance night, CharacterCold? wearer)
    {
        string slot = Of(section)!.Value.Slot;
        bed.Items.Remove(night);
        if (mine is not null) worn.Items.Remove(mine);
        if (Wear(worn, night, slot, wearer))
        {
            if (mine is not null) PutBack(bed, section, mine);
            return true;
        }

        PutBack(bed, section, night);
        if (mine is not null) worn.Items.Add(mine);
        return false;
    }

    /// <summary>
    /// Wears <paramref name="item"/> in <paramref name="slot"/> by the engine's own rules (its race, a closed section); false when it is not worn.
    /// </summary>
    static bool Wear(Inventory worn, ItemInstance item, string slot, CharacterCold? wearer)
    {
        if (IsWeapon(slot)) return WearWeapon(worn, item, slot, wearer);

        bool done = slot == "backpack_attach" ? InventoryCommands.TryWearBag(worn, item, wearer) : InventoryCommands.TryEquip(worn, item, wearer);
        if (done && item.Section == slot) return true;
        if (done) worn.Items.Remove(item);

        return false;
    }

    /// <summary>
    /// Wears weapon <paramref name="item"/> in weapon place <paramref name="slot"/> exactly (the engine's own equip picks the first free one) by the
    /// engine's rules: the place open to the wearer, the wearer's race allowed, the weapon lying upright in its first free cells.
    /// </summary>
    static bool WearWeapon(Inventory worn, ItemInstance item, string slot, CharacterCold? wearer)
    {
        if (item.AttachSlot != (int)AttachSlot.Weapon || item.Quantity != 1) return false;
        if (InventoryCommands.SectionClosedFor(wearer, slot, item) || !item.WearableBy(WearAsks.Of(wearer, item.Record, slot))) return false;

        var (width, height) = InventoryCommands.SectionSize(slot);
        for (int y = 0; y + item.Height <= height; y++)
            for (int x = 0; x + item.Width <= width; x++)
            {
                if (!worn.IsFree(slot, x, y, item.Width, item.Height)) continue;

                (item.Section, item.X, item.Y, item.Rotated) = (slot, x, y, false);
                worn.Items.Add(item);
                return true;
            }

        return false;
    }

    /// <summary>
    /// Moves worn <paramref name="item"/> into bed section <paramref name="section"/>.
    /// </summary>
    static void Put(Inventory worn, Inventory bed, string section, ItemInstance item)
    {
        worn.Items.Remove(item);
        PutBack(bed, section, item);
    }

    /// <summary>
    /// Lays <paramref name="item"/> in bed section <paramref name="section"/>, upright at its first cell, as a container section holds it.
    /// </summary>
    static void PutBack(Inventory bed, string section, ItemInstance item)
    {
        (item.Section, item.X, item.Y, item.Rotated) = (section, 0, 0, false);
        bed.Items.Add(item);
    }

    /// <summary>
    /// What a character wears in <paramref name="slot"/>; null for nothing.
    /// </summary>
    public static ItemInstance? WornIn(Inventory worn, string slot) => worn.Items.Find(i => i.Section == slot);

    /// <summary>
    /// The item in bed section <paramref name="section"/>; null for none.
    /// </summary>
    public static ItemInstance? In(Inventory bed, string section) => bed.Items.Find(i => i.Section == section);

    #endregion
}
