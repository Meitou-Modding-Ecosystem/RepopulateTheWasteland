namespace RepopulateTheWasteland.Records;

/// <summary>
/// String ids of the records the mod adds in its data phase and of the game records it copies.
/// </summary>
public static class Ids
{
    /// <summary>
    /// The mod's data file name: the suffix of every string id it adds.
    /// </summary>
    public const string FileName = "RepopulateTheWasteland.mod";

    /// <summary>
    /// The buildable Double Bed (docs/repopulate-the-wasteland.md "Double bed").
    /// </summary>
    public const string DoubleBed = "1-" + FileName;

    /// <summary>
    /// The building the structure import makes from <c>Structures/double-bed.glb</c> (block 0 in <c>Structures/ids.json</c>): the look only.
    /// </summary>
    public const string DoubleBedLook = "900000-" + FileName;

    /// <summary>
    /// The game's Bed: the functionality (bed function, lying clip, healing rate), build cost and use node the Double Bed takes.
    /// </summary>
    public const string GameBed = "3460-otto.mod";

    /// <summary>
    /// The game Bed's name, to find it when a mod changed its id.
    /// </summary>
    public const string GameBedName = "Bed";

    /// <summary>
    /// The game's use node (NODE_USE, node type 4): where a sleeper lies in a bed.
    /// </summary>
    public const string UseNode = "1183-gamedata.base";

    /// <summary>
    /// The research every new game starts with finished (<c>_Default Start</c>).
    /// </summary>
    public const string DefaultStart = "5359-gamedata.base";
}
