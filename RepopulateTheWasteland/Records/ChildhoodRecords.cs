using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The records of a baby's first stage (docs/repopulate-the-wasteland.md "Babies"): the Baby Carrier, a copy of the game's Scavenger's Basket
/// worn on the back, and the Crib, a copy of the game Bed nobody sleeps in, unlocked from the start. Both keep the game's looks until they have
/// their own.
/// </summary>
public static class ChildhoodRecords
{
    /// <summary>
    /// The carrier, the crib and the crib's unlock; each is left out when the data lacks the game record it copies.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        var records = new List<FcsRecord>();
        if (Basket(game) is { } basket) records.Add(Carrier(basket));
        if (BedRecords.GameBed(game) is { } bed) records.AddRange([Crib(bed), BedRecords.Unlock(Ids.Crib)]);
        return records;
    }

    /// <summary>
    /// The Scavenger's Basket by id, else the first CONTAINER of that name; null without.
    /// </summary>
    static GameRecord? Basket(GameDatabase game) =>
        game.Find(Ids.ScavengersBasket) is { Type: FcsRecordType.Container } byId
            ? byId
            : game.OfType(FcsRecordType.Container)
                .Where(r => r.Name == Ids.ScavengersBasketName)
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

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
    /// The game Bed under the crib's id and name, without the bed's work, so nobody lies down in it.
    /// </summary>
    static FcsRecord Crib(GameRecord bed)
    {
        var record = BedRecords.Copy(bed, Ids.Crib, ModText.Get("Crib"));
        record.References.Remove("functionality");
        record.Strings["Description"] = ModText.Get("Put a baby who is ready for it in here, then help them up onto their feet.");
        return record;
    }
}
