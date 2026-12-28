using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of a baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby Carrier, a copy of the game's Scavenger's Basket
/// worn on the back; the Newborn, the baby on the ground, with the game Bread's look; and the Crib, the look the structure import made from
/// <c>Structures/crib.glb</c> with the game Bed's build cost and nobody sleeping in it, unlocked from the start. The carrier and the newborn
/// keep the game's looks until they have their own.
/// </summary>
public static class ChildhoodRecords
{
    /// <summary>
    /// The carrier, the newborn, the crib and the crib's unlock; each is left out when the data lacks the game record it copies.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        if (Basket(game) is { } basket) records.Add(Carrier(basket));
        if (Named(game, Ids.Bread, FcsRecordType.Item, Ids.BreadName) is { } bread) records.Add(Newborn(bread));
        if (BedRecords.GameBed(game) is { } bed) records.AddRange([Crib(game, bed), BedRecords.Unlock(Ids.Crib)]);
        return records;
    }

    /// <summary>
    /// The Scavenger's Basket by id, else the first CONTAINER of that name; null without.
    /// </summary>
    static GameRecord? Basket(GameDatabase game) => Named(game, Ids.ScavengersBasket, FcsRecordType.Container, Ids.ScavengersBasketName);

    /// <summary>
    /// The record <paramref name="id"/> of <paramref name="type"/>, else the first of that type named <paramref name="name"/>; null without.
    /// </summary>
    static GameRecord? Named(GameDatabase game, string id, FcsRecordType type, string name) =>
        game.Find(id) is { } byId && byId.Type == type
            ? byId
            : game.OfType(type)
                .Where(r => r.Name == name)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

    /// <summary>
    /// A new ITEM with the Bread's look only (its meshes, physics, icon, material, size and weight): no food, worth nothing.
    /// </summary>
    static FcsRecord Newborn(GameRecord bread)
    {
        var record = new FcsRecord { StringId = Ids.Newborn, Flags = 0x10, Name = ModText.Get("Baby"), RecordType = FcsRecordType.Item };
        foreach (var (key, value) in bread.Filenames) record.Filenames[key] = value;
        foreach (var (key, value) in bread.Floats.Where(f => f.Key.StartsWith("icon ", StringComparison.Ordinal) || f.Key == "weight kg"))
            record.Floats[key] = value;
        foreach (var (key, value) in bread.Ints.Where(i => i.Key.StartsWith("inventory ", StringComparison.Ordinal))) record.Ints[key] = value;
        foreach (var (key, value) in bread.Bools.Where(b => b.Key is "has collision" or "auto icon image")) record.Bools[key] = value;
        BedRecords.CopyLinks(bread, record, "material");
        record.Ints["value"] = 0;
        record.Ints["stackable"] = 1;
        record.Strings["description"] = ModText.Get("A baby someone set down. Pick them up and they go back in a Baby Carrier.");
        return record;
    }

    /// <summary>
    /// The basket under the carrier's id and name, worth nothing to a trader.
    /// </summary>
    static FcsRecord Carrier(GameRecord basket)
    {
        var record = BedRecords.Copy(basket, Ids.BabyCarrier, ModText.Get("Baby Carrier"));
        record.Ints["value"] = 0;
        record.Strings["description"] = ModText.Get("A newborn rides in it on a parent's back until the baby is ready for a crib.");
        return record;
    }

    /// <summary>
    /// The crib's look (<see cref="Ids.CribLook"/>) under the crib's id and name with the game Bed's build cost; the game Bed itself where the
    /// data lacks the look (tests and tools that read the game without the deployed mod). Never the bed's work, so nobody lies down in it.
    /// </summary>
    static FcsRecord Crib(GameDatabase game, GameRecord bed)
    {
        var look = game.Find(Ids.CribLook) is { Type: FcsRecordType.Building } model ? model : bed;
        var record = BedRecords.Copy(look, Ids.Crib, ModText.Get("Crib"));
        record.References.Remove("functionality");
        BedRecords.CopyLinks(bed, record, "construction");
        if (bed.Ints.TryGetValue("build materials", out int bulk)) record.Ints["build materials"] = bulk;
        record.Strings["building category"] = look.GetString("building category") is { Length: > 0 } c ? c : "INTERIOR";
        record.Strings["Description"] = ModText.Get("Put a baby who is ready for it in here, then help them up onto their feet.");
        return record;
    }
}
