using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using System.Numerics;
using Meitou.Data.Gameplay.Construction;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of a baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby item in each of its looks (its own models, the
/// game Bread's where the data lacks them), 3 x 3 in an inventory; the Baby
/// Carrier, a copy of the game's Scavenger's Basket worn on the back with room for one baby and its food, made at the Clothing Bench once Clothing
/// Manufacture is researched; and the Crib in each of its looks (<see cref="Ids.Cribs"/>, the structure import's from <c>Structures/crib*.glb</c>)
/// with the game Bed's build cost and nobody sleeping in it, one build menu entry, taught by <see cref="FamilyResearch"/>. The carrier is worn as its own model.
/// </summary>
public static class ChildhoodRecords
{
    /// <summary>
    /// The baby, the carrier with its craft and lesson, and the cribs; each is left out when the data lacks the game record it
    /// copies (the carrier also needs the baby, whose size it takes).
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        var bread = Named(game, Ids.Bread, FcsRecordType.Item, Ids.BreadName);
        if (bread is not null) records.AddRange(Ids.Newborns.Select(n => Newborn(game, bread, n)));
        if (bread is not null && Basket(game) is { } basket) records.AddRange([CarrierLook(), Carrier(basket), .. Crafted(game)]);
        if (BedRecords.GameBed(game) is { } bed)
        {
            // The menu offers a group's members from the last in the list first, so the plain crib comes last.
            records.AddRange(Ids.Cribs.Reverse().Select(c => Crib(game, bed, c.Crib, c.Look, c.Name)));
            records.Add(CribFunction(game));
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
    /// The inventory footprint of a baby, in cells: 3 x 3. The crib's grid is that size, so it holds one baby.
    /// </summary>
    public const int Footprint = 3;

    /// <summary>
    /// A new ITEM named Baby in the look <paramref name="look"/> names: its model's mesh and material and its own inventory picture once the
    /// import has made that material (<see cref="Ids.Newborns"/>), else the Bread's look; the Bread's physics and weight either way, 3 x 3 in an
    /// inventory, no food, worth nothing.
    /// </summary>
    static FcsRecord Newborn(GameDatabase game, GameRecord bread, (string Item, string Mesh, string Material, string Icon) look)
    {
        var record = Bread(bread, look.Item);
        record.Ints["inventory footprint width"] = Footprint;
        record.Ints["inventory footprint height"] = Footprint;
        if (game.Find(look.Material) is not { Type: FcsRecordType.MaterialSpecsClothing }) return record;

        // Meshes and pictures are found by their bare names (the mod's folders join the game's resource groups).
        record.Filenames["mesh"] = record.Filenames["ground mesh"] = look.Mesh;
        record.References["material"] = [new FcsReference(look.Material, 0, 0, 0)];
        record.Filenames["icon"] = look.Icon;
        record.Bools["auto icon image"] = false;
        return record;
    }

    /// <summary>
    /// A new ITEM <paramref name="id"/> with the Bread's look only (its meshes, physics, icon, material, size and weight): no food, worth nothing.
    /// </summary>
    static FcsRecord Bread(GameRecord bread, string id)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = ModText.Get("Baby"), RecordType = FcsRecordType.Item };
        foreach (var (key, value) in bread.Filenames) record.Filenames[key] = value;
        foreach (var (key, value) in bread.Floats.Where(f => f.Key.StartsWith("icon ", StringComparison.Ordinal) || f.Key == "weight kg"))
            record.Floats[key] = value;
        foreach (var (key, value) in bread.Ints.Where(i => i.Key.StartsWith("inventory ", StringComparison.Ordinal))) record.Ints[key] = value;
        foreach (var (key, value) in bread.Bools.Where(b => b.Key is "has collision" or "auto icon image")) record.Bools[key] = value;
        BedRecords.CopyLinks(bread, record, "material");
        record.Ints["value"] = 0;
        record.Ints["stackable"] = 1;
        record.Floats["quality"] = Unrated;
        record.Strings["description"] = ModText.Get("A newborn. Carry them in a Baby Carrier or lay them in a crib until they are ready to age up.");
        return record;
    }

    /// <summary>
    /// The quality of an item that has none to speak of: the game's tooltip shows an item's quality whenever it is not 1, and a record without
    /// the key reads 0 ("Quality 0/100" on a baby).
    /// </summary>
    public const float Unrated = 1;

    /// <summary>
    /// The carrier's storage in cells: a baby's footprint beside a column of two jars, with a row of jars under them (decided: one baby and up
    /// to <see cref="Families.Babies.CarrierFood"/> jars of baby food).
    /// </summary>
    public const int CarrierWidth = 7, CarrierHeight = 5;

    /// <summary>
    /// The carrier's material: its own diffuse and normal maps, no dye.
    /// </summary>
    static FcsRecord CarrierLook()
    {
        var look = new FcsRecord { StringId = Ids.BabyCarrierLook, Flags = 0x10, Name = "Baby Carrier", RecordType = FcsRecordType.MaterialSpecsClothing };
        look.Floats["paint factor 1"] = look.Floats["paint factor 2"] = 0;
        look.Floats["specular mult"] = 1;
        look.Ints["material type"] = 0;
        look.Filenames["texture map"] = Ids.BabyCarrierTexture;
        look.Filenames["normal map"] = Ids.BabyCarrierNormals;
        look.Filenames["color map"] = "";
        return look;
    }

    /// <summary>
    /// The basket under the carrier's id and name, worth nothing to a trader, with room for one baby and its food, worn as the carrier's own
    /// model (a basket on a frame, the baby on the wearer's back; <see cref="Families.CarrierBaby"/> draws the baby in it): on the ground too, and
    /// its inventory picture is drawn from it.
    /// </summary>
    static FcsRecord Carrier(GameRecord basket)
    {
        var record = BedRecords.Copy(basket, Ids.BabyCarrier, ModText.Get("Baby Carrier"));
        record.Filenames["mesh"] = Ids.BabyCarrierMesh;
        record.Filenames["mesh female"] = Ids.BabyCarrierMeshFemale;
        record.References["material"] = [new FcsReference(Ids.BabyCarrierLook, 0, 0, 0)];
        record.Filenames["ground mesh"] = record.Filenames["icon"] = "";
        record.Bools["auto icon image"] = true;
        record.Ints["value"] = 0;
        record.Ints["storage size width"] = CarrierWidth;
        record.Ints["storage size height"] = CarrierHeight;
        record.Strings["description"] = ModText.Get("Holds one baby and up to five jars of baby food on a parent's back.");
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
    /// The crib look <paramref name="lookId"/> under the crib's id <paramref name="id"/> and <paramref name="name"/> with the game Bed's build
    /// cost, in the cribs' shared build menu entry (<see cref="Ids.CribGroup"/>); the game Bed itself where the data lacks the look (tests and
    /// tools that read the game without the deployed mod). Never the bed's work, so nobody lies down in it: its work is
    /// <see cref="CribFunction"/>, and its own inventory takes a Baby in any look and nothing else, on a grid of one baby's footprint. Every
    /// look is the same crib in all but its model.
    /// </summary>
    static FcsRecord Crib(GameDatabase game, GameRecord bed, string id, string lookId, string name)
    {
        var look = game.Find(lookId) is { Type: FcsRecordType.Building } model ? model : bed;
        var record = BedRecords.Copy(look, id, ModText.Get(name));
        record.Strings["building group"] = ModText.Get(Ids.CribGroup);
        record.References["functionality"] = [new FcsReference(Ids.CribFunction, 0, 0, 0)];
        record.References["limit inventory"] = [.. Ids.Newborns.Select(n => new FcsReference(n.Item, 0, 0, 0))];
        // With more than one item listed the game takes the grid from the storage size, not the item's footprint.
        record.Ints["storage size width"] = Footprint;
        record.Ints["storage size height"] = Footprint;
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
