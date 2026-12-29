using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using System.Numerics;
using Meitou.Data.Gameplay.Construction;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of a baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby item, with the game Bread's look; the Baby
/// Carrier, a copy of the game's Scavenger's Basket worn on the back with room for one baby, made at the Clothing Bench once Clothing
/// Manufacture is researched; and the Crib, the look the structure import made from <c>Structures/crib.glb</c> with the game Bed's build cost
/// and nobody sleeping in it, unlocked from the start. The baby and the carrier keep the game's looks until they have their own.
/// </summary>
public static class ChildhoodRecords
{
    /// <summary>
    /// The baby, the carrier with its craft and lesson, the crib and the crib's unlock; each is left out when the data lacks the game record it
    /// copies (the carrier also needs the baby, whose size it takes).
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        var bread = Named(game, Ids.Bread, FcsRecordType.Item, Ids.BreadName);
        if (bread is not null) records.Add(Newborn(bread));
        if (bread is not null && Basket(game) is { } basket) records.AddRange([Carrier(basket, bread), .. Crafted(game)]);
        if (BedRecords.GameBed(game) is { } bed) records.AddRange([Crib(game, bed), CribFunction(game), BedRecords.Unlock(Ids.Crib)]);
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
        record.Strings["description"] = ModText.Get("A newborn. Carry them in a Baby Carrier or lay them in a crib until they are ready to age up.");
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

    /// The crib's look (<see cref="Ids.CribLook"/>) under the crib's id and name with the game Bed's build cost; the game Bed itself where the
    /// data lacks the look (tests and tools that read the game without the deployed mod). Never the bed's work, so nobody lies down in it: its
    /// work is <see cref="CribFunction"/>, and its own inventory takes one Baby and nothing else (the grid is the Baby's footprint).
    /// </summary>
    static FcsRecord Crib(GameDatabase game, GameRecord bed)
    {
        var look = game.Find(Ids.CribLook) is { Type: FcsRecordType.Building } model ? model : bed;
        var record = BedRecords.Copy(look, Ids.Crib, ModText.Get("Crib"));
        record.References["functionality"] = [new FcsReference(Ids.CribFunction, 0, 0, 0)];
        record.References["limit inventory"] = [new FcsReference(Ids.Newborn, 0, 0, 0)];
        record.Bools["has inventory"] = true;
        record.Bools["has lock"] = false;
        record.Ints["itemtype limit"] = (int)FcsRecordType.Item;
        // Nobody works it: putting the baby in and taking it out is the crib's own rows or its inventory window.
        record.Ints["max operators"] = 0;
        BedRecords.CopyLinks(bed, record, "construction");
        if (bed.Ints.TryGetValue("build materials", out int bulk)) record.Ints["build materials"] = bulk;
        record.Strings["building category"] = look.GetString("building category") is { Length: > 0 } c ? c : "INTERIOR";
        record.Strings["Description"] = ModText.Get("A safe bed for one baby. Once the baby is ready, help them up onto their feet here.");
        AddNodes(record);
        return record;
    }

    /// <summary>
    /// The crib's interaction points (<see cref="Families.Babies.CribNodes"/>) as use nodes, each facing the crib (a node marker faces along its
    /// local -X), in the record's unscaled frame; any the look or the Bed brought are replaced.
    /// </summary>
    static void AddNodes(FcsRecord record)
    {
        record.Instances.RemoveAll(i => i.Target == Ids.UseNode);

        float scale = record.Floats.GetValueOrDefault("scale", 1);
        foreach (var (id, node) in (ReadOnlySpan<(string, Vector3)>)[("cribnodefront", Families.Babies.CribNodes[0]), ("cribnodeback", Families.Babies.CribNodes[1])])
        {
            var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, node.Z > 0 ? -MathF.PI / 2 : MathF.PI / 2);
            record.Instances.Add(new FcsInstance { Id = id, Target = Ids.UseNode, Position = node / scale, Rotation = facing });
        }
    }

    /// <summary>
    /// The crib's work: the game's General storage (its fields) as a resource storage, the kind of storage whose <c>limit inventory</c> the game
    /// reads; a plain storage of that kind where the data lacks General storage.
    /// </summary>
    static FcsRecord CribFunction(GameDatabase game)
    {
        var record = game.Find(Ids.GeneralStorage) is { Type: FcsRecordType.BuildingFunctionality } general
            ? BedRecords.Copy(general, Ids.CribFunction, ModText.Get("Crib"))
            : new FcsRecord { StringId = Ids.CribFunction, Flags = 0x10, Name = ModText.Get("Crib"), RecordType = FcsRecordType.BuildingFunctionality };
        record.Ints["function"] = MachineData.ResourceStorageFunction;
        return record;
    }
}
