using Meitou.Modding;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland;

/// <summary>
/// The mod's entry, named by "entry" in meitou.json: adds its records in the data phase and registers what the mod runs (engine docs/modding.md
/// "Registration surface").
/// </summary>
public sealed class RepopulateTheWastelandEntry : IMod, IModDataPhase
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "repopulate.the.wasteland";

    /// <summary>
    /// Adds the Double Bed; logs and adds nothing when the deployed look or the game Bed is missing.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var records = BedRecords.Build(context.Data);
        foreach (var record in records) context.Apply(record);

        context.Log(records.Count > 0 ? "double bed added" : "double bed skipped: its model or the game Bed is missing");
    }

    public void Initialize(ModContext context)
    {
        context.Log("loaded");
    }
}
