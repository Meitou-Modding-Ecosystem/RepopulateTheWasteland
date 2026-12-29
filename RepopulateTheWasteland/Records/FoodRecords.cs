using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of baby food (docs/repopulate-the-wasteland.md "Baby food"): a jar for each base, 2 x 2 in an inventory with
/// <see cref="Charges"/> portions and no food for anyone grown (no item function); the RTW Cooking Fire, the game Campfire's look with a crafting
/// work that cooks them and every food the kitchens in the data cook, taught by <see cref="FamilyResearch"/> with the jars; and the jars added to
/// the game Cooking Stove's and Universal Wasteland Expansion's cooking lists when the data has them. A jar takes one of its base and <see cref="Hours"/> to cook.
/// </summary>
public static class FoodRecords
{
    /// <summary>
    /// The portions in a jar (decided: 40); a baby eats <see cref="Families.BabyFood.PerDay"/> a day.
    /// </summary>
    public const int Charges = 40;

    /// <summary>
    /// The jar's inventory footprint, in cells (decided: 2 x 2).
    /// </summary>
    public const int Footprint = 2;

    /// <summary>
    /// Game hours a jar takes to cook: the game reads an item's production time as whole hours.
    /// </summary>
    public const int Hours = 1;

    /// <summary>
    /// The jars of each base the data has, the Cooking Fire and its work when the data has the Campfire, and the kitchens' new crafts.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var jars = Ids.BabyFoods
            .Select(f => (Food: f, Base: Named(game, f.Base, f.BaseName)))
            .Where(f => f.Base is not null)
            .Select(f => Jar(f.Food, f.Base!))
            .ToList();
        if (jars.Count == 0) return [];

        var records = new List<FcsRecord>(jars);
        if (Named(game, Ids.Campfire, Ids.CampfireName, FcsRecordType.Building) is { } campfire)
            records.AddRange([Fire(campfire), FireFunction(game, jars)]);
        records.AddRange(Kitchens(game, jars));
        return records;
    }

    /// <summary>
    /// The record <paramref name="id"/> of <paramref name="type"/>, else the first of that type named <paramref name="name"/>; null without.
    /// </summary>
    static GameRecord? Named(GameDatabase game, string id, string name, FcsRecordType type = FcsRecordType.Item) =>
        game.Find(id) is { } byId && byId.Type == type
            ? byId
            : game.OfType(type)
                .Where(r => r.Name == name)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

    /// <summary>
    /// A jar of <paramref name="food"/>: its base's look on the ground and the jar picture in an inventory, 2 x 2, <see cref="Charges"/> portions
    /// with no item function (so no one grown eats it), one of its base to cook, worth what its base is.
    /// </summary>
    static FcsRecord Jar((string Jar, string Base, string BaseName, string Name) food, GameRecord from)
    {
        var record = new FcsRecord { StringId = food.Jar, Flags = 0x10, Name = ModText.Get(food.Name), RecordType = FcsRecordType.Item };
        foreach (var (key, value) in from.Filenames) record.Filenames[key] = value;
        foreach (var (key, value) in from.Floats.Where(f => f.Key == "weight kg")) record.Floats[key] = value;
        foreach (var (key, value) in from.Bools.Where(b => b.Key == "has collision")) record.Bools[key] = value;
        BedRecords.CopyLinks(from, record, "material");
        record.Filenames["icon"] = Ids.BabyFoodIcon;
        record.Bools["auto icon image"] = false;
        record.Ints["inventory footprint width"] = Footprint;
        record.Ints["inventory footprint height"] = Footprint;
        record.Ints["item function"] = 0;
        record.Floats["charges"] = Charges;
        record.Ints["stackable"] = 1;
        record.Floats["quality"] = ChildhoodRecords.Unrated;
        record.Ints["value"] = from.GetInt("value");
        record.Ints["production time"] = Hours;
        record.References["ingredients"] = [new FcsReference(from.StringId, 100, 0, 0)];
        record.Strings["description"] = ModText.Get("Soft food for a baby who has not aged up yet. Babies eat it from the inventory of whoever carries them, or of a squad mate nearby, and from the hands of whoever stands at their crib.");
        return record;
    }

    /// <summary>
    /// The Campfire under the Cooking Fire's id and name, with its use nodes (where the cook stands), its work <see cref="FireFunction"/>.
    /// </summary>
    static FcsRecord Fire(GameRecord campfire)
    {
        var record = campfire.ToFcsRecord();
        (record.StringId, record.Name, record.Flags) = (Ids.CookingFire, ModText.Get("RTW Cooking Fire"), 0x10);
        record.References["functionality"] = [new FcsReference(Ids.CookingFireFunction, 0, 0, 0)];
        record.Strings["Description"] = ModText.Get("A small fire with a pot for cooking baby food and meals on the road.");
        return record;
    }

    /// <summary>
    /// The Cooking Fire's work: a crafting bench whose crafts are the jars, then every craft of the kitchens the data has
    /// (<see cref="KitchenCrafts"/>): one fire for all cooking on the road.
    /// </summary>
    static FcsRecord FireFunction(GameDatabase game, IReadOnlyList<FcsRecord> jars)
    {
        var record = new FcsRecord
        {
            StringId = Ids.CookingFireFunction, Flags = 0x10, Name = ModText.Get("RTW Cooking Fire"),
            RecordType = FcsRecordType.BuildingFunctionality,
        };
        record.Ints["function"] = CraftBench.CraftingFunction;
        record.References["item crafts"] = [.. Crafts(jars), .. KitchenCrafts(game)];
        return record;
    }

    /// <summary>
    /// The crafts of the kitchens the data has (<see cref="Ids.Kitchens"/>, in that order), each item once, as each kitchen lists it.
    /// </summary>
    static IEnumerable<FcsReference> KitchenCrafts(GameDatabase game) =>
        Kitchens(game)
            .SelectMany(k => k.GetReferences("item crafts"))
            .DistinctBy(r => r.TargetStringId)
            .Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2));

    /// <summary>
    /// The kitchens the data has (<see cref="Ids.Kitchens"/>): crafting works of the game's or Universal Wasteland Expansion's cooking.
    /// </summary>
    static IEnumerable<GameRecord> Kitchens(GameDatabase game) =>
        Ids.Kitchens
            .Select(game.Find)
            .OfType<GameRecord>()
            .Where(k => k.Type == FcsRecordType.BuildingFunctionality && k.GetInt("function", -1) == CraftBench.CraftingFunction);

    /// <summary>
    /// Changes to the kitchens the data has (<see cref="Ids.Kitchens"/>) adding the jars to their crafts.
    /// </summary>
    static IEnumerable<FcsRecord> Kitchens(GameDatabase game, IReadOnlyList<FcsRecord> jars)
    {
        foreach (var kitchen in Kitchens(game))
        {
            var change = new FcsRecord { StringId = kitchen.StringId, Flags = 0x11, RecordType = FcsRecordType.BuildingFunctionality };
            change.References["item crafts"] = Crafts(jars);
            yield return change;
        }
    }

    /// <summary>
    /// The jars as a crafts list, each finished item kept up to <see cref="Batch"/> at the bench as the game's own cooking does.
    /// </summary>
    static List<FcsReference> Crafts(IReadOnlyList<FcsRecord> jars) => [.. jars.Select(j => new FcsReference(j.StringId, Batch, 0, 0))];

    /// <summary>
    /// How many finished jars a bench holds, as the game's cooking lists hold of each of their foods.
    /// </summary>
    public const int Batch = 5;
}
