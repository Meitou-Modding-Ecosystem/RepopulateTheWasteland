using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of a baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby item, with the game Bread's look; the Baby
/// Carrier, a copy of the game's Scavenger's Basket worn on the back with room for one baby, made at the Clothing Bench once Clothing
/// Manufacture is researched; and the Crib, the look the structure import made from <c>Structures/crib.glb</c> with the game Bed's build cost,
/// nobody sleeping in it and an inventory with room for one baby, unlocked from the start. The baby and the carrier keep the game's looks until
/// they have their own.
/// </summary>
public static class ChildhoodRecords
{
    /// <summary>
    /// The baby, the carrier with its craft and lesson, the crib with its storage and the crib's unlock; each is left out when the data lacks the
    /// game record it copies (the carrier and the crib's inventory also need the baby, whose size they take).
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        var bread = Named(game, Ids.Bread, FcsRecordType.Item, Ids.BreadName);
        if (bread is not null) records.Add(Newborn(bread));
        if (bread is not null && Basket(game) is { } basket) records.AddRange([Carrier(basket, bread), .. Crafted(game)]);
        if (BedRecords.GameBed(game) is { } bed)
        {
            var crib = Crib(game, bed);
            if (bread is not null) records.Add(Holds(crib, bread));
            records.AddRange([crib, BedRecords.Unlock(Ids.Crib)]);
        }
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
        record.Strings["description"] = ModText.Get("A newborn. Carry them in a Baby Carrier or lay them in a crib, where they stand up once they are old enough.");
        return record;
    }

    /// <summary>
    /// The basket under the carrier's id and name, worth nothing to a trader, with room for one baby (its storage the size of the Bread).
    /// </summary>
    static FcsRecord Carrier(GameRecord basket, GameRecord bread)
    {
        var record = BedRecords.Copy(basket, Ids.BabyCarrier, ModText.Get("Baby Carrier"));
        record.Ints["value"] = 0;
        record.Ints["storage size width"] = bread.GetInt("inventory footprint width", 1);
        record.Ints["storage size height"] = bread.GetInt("inventory footprint height", 1);
        record.Strings["description"] = ModText.Get("Holds one baby on a parent's back.");
        return record;
    }

    /// <summary>
    /// Changes to the game's Clothing Bench (makes the carrier, from its own fabric) and Clothing Manufacture research (teaches it); left out
    /// when the data lacks either.
    /// </summary>
    static IEnumerable<FcsRecord> Crafted(GameDatabase game)
    {
        if (game.Find(Ids.ClothingBenchFunction) is not { Type: FcsRecordType.BuildingFunctionality }) yield break;
        if (game.Find(Ids.ClothingManufacture) is not { Type: FcsRecordType.Research }) yield break;

        var bench = new FcsRecord { StringId = Ids.ClothingBenchFunction, Flags = 0x11, RecordType = FcsRecordType.BuildingFunctionality };
        bench.References["backpack crafts"] = [new FcsReference(Ids.BabyCarrier, 0, 0, 0)];
        yield return bench;

        var lesson = new FcsRecord { StringId = Ids.ClothingManufacture, Flags = 0x11, RecordType = FcsRecordType.Research };
        lesson.References["enable backpack"] = [new FcsReference(Ids.BabyCarrier, 0, 0, 0)];
        yield return lesson;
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
        record.Strings["Description"] = ModText.Get("Holds one baby. Once the baby is old enough, help them up onto their feet here.");
        return record;
    }

    /// <summary>
    /// Gives <paramref name="crib"/> its inventory, the Baby item's size and taking only the Baby item (a resource storage's <c>limit
    /// inventory</c>), and returns that storage work (<see cref="Ids.CribStorage"/>).
    /// </summary>
    static FcsRecord Holds(FcsRecord crib, GameRecord bread)
    {
        var work = new FcsRecord { StringId = Ids.CribStorage, Flags = 0x10, Name = ModText.Get("Crib"), RecordType = FcsRecordType.BuildingFunctionality };
        work.Ints["function"] = Meitou.Data.Gameplay.Construction.MachineData.ResourceStorageFunction;
        crib.References["functionality"] = [new FcsReference(Ids.CribStorage, 0, 0, 0)];
        crib.References["limit inventory"] = [new FcsReference(Ids.Newborn, 0, 0, 0)];
        crib.Bools["has inventory"] = true;
        crib.Ints["storage size width"] = bread.GetInt("inventory footprint width", 1);
        crib.Ints["storage size height"] = bread.GetInt("inventory footprint height", 1);
        return work;
    }
}
