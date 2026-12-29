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
    /// The Family Planning Board in its Wasteland, Independent and Spring looks (docs/repopulate-the-wasteland.md "Family Planning Board"): the
    /// buildings the structure import makes from <c>Structures/wasteland-board.glb</c> (block 1), <c>Structures/independent-board.glb</c>
    /// (block 2) and <c>Structures/spring-board.glb</c> (block 3).
    /// </summary>
    public const string WastelandBoard = "900100-" + FileName, IndependentBoard = "900200-" + FileName, SpringBoard = "900300-" + FileName;

    /// <summary>
    /// Every board.
    /// </summary>
    public static readonly string[] Boards = [WastelandBoard, IndependentBoard, SpringBoard];

    /// <summary>
    /// The research that unlocks the boards, and its number.
    /// </summary>
    public const string BoardResearch = "10-" + FileName;

    /// <summary>
    /// The number of <see cref="BoardResearch"/>.
    /// </summary>
    public const int BoardResearchNumber = 10;

    /// <summary>
    /// The mod's couple animation file (<see cref="CoupleClipRecords"/>).
    /// </summary>
    public const string CoupleClipFile = "20-" + FileName;

    /// <summary>
    /// The ANIMATION records of the mod's own clips: the big spoon, the little spoon and labor.
    /// </summary>
    public const string BigSpoonAnimation = "21-" + FileName, LittleSpoonAnimation = "22-" + FileName, LaborAnimation = "23-" + FileName;

    /// <summary>
    /// The ANIMATION records of the spoons moved onto the Double Bed's mattress, from its nearer and farther use node.
    /// </summary>
    public const string BigSpoonNearAnimation = "24-" + FileName, BigSpoonFarAnimation = "25-" + FileName,
        LittleSpoonNearAnimation = "26-" + FileName, LittleSpoonFarAnimation = "27-" + FileName;

    /// <summary>
    /// The baby carrier: a bag worn on the back that holds one baby (docs/repopulate-the-wasteland.md "Babies").
    /// </summary>
    public const string BabyCarrier = "30-" + FileName;

    /// <summary>
    /// The crib, where a baby ready for it is put and aged up.
    /// </summary>
    public const string Crib = "31-" + FileName;

    /// <summary>
    /// The building the structure import makes from <c>Structures/crib.glb</c> (block 4 in <c>Structures/ids.json</c>): the crib's look only.
    /// </summary>
    public const string CribLook = "900400-" + FileName;

    /// <summary>
    /// The crib's work: a resource storage (function 2) whose only item is the Baby, so the crib holds one baby.
    /// </summary>
    public const string CribFunction = "33-" + FileName;

    /// <summary>
    /// The game's General storage functionality, which the crib's work copies its fields from.
    /// </summary>
    public const string GeneralStorage = "2950-gamedata.base";

    /// <summary>
    /// The Baby item: a baby not yet ready for a crib, carried, held in a Baby Carrier or lying on the ground. This one is the basket look; the
    /// others (<see cref="Newborns"/>) are the same item in another look.
    /// </summary>
    public const string Newborn = "32-" + FileName;

    /// <summary>
    /// The Baby item in the tengu look.
    /// </summary>
    public const string NewbornTengu = "34-" + FileName;

    /// <summary>
    /// The Baby item in the ninja look.
    /// </summary>
    public const string NewbornNinja = "35-" + FileName;

    /// <summary>
    /// Every look of the Baby item with its model (<c>ItemModels/&lt;model&gt;.glb</c>: the import's mesh and material) and its inventory picture
    /// (<c>items/icons</c>), in the order a birth picks from (<see cref="Families.Babies.ItemOf"/>).
    /// </summary>
    public static readonly IReadOnlyList<(string Item, string Mesh, string Material, string Icon)> Newborns =
    [
        (Newborn, "repopulatethewasteland_baby_basket.mesh", "950000-" + FileName, "rtw_baby_basket.png"),
        (NewbornTengu, "repopulatethewasteland_baby_tengu.mesh", "950100-" + FileName, "rtw_baby_tengu.png"),
        (NewbornNinja, "repopulatethewasteland_baby_ninja.mesh", "950200-" + FileName, "rtw_baby_ninja.png"),
    ];

    /// <summary>
    /// The game's Bread, the look a baby keeps where the data lacks its own model (a released zip without the import, the tests).
    /// </summary>
    public const string Bread = "1946-gamedata.base";

    /// <summary>
    /// The Bread's name, to find it when a mod changed its id.
    /// </summary>
    public const string BreadName = "Bread";

    /// <summary>
    /// The game's Scavenger's Basket (a backpack defined in rebirth.mod), the baby carrier's look until it has its own.
    /// </summary>
    public const string ScavengersBasket = "45554-changes_otto.mod";

    /// <summary>
    /// The Scavenger's Basket's name, to find it when a mod changed its id.
    /// </summary>
    public const string ScavengersBasketName = "Scavenger's Basket";

    /// <summary>
    /// The game Clothing Bench's crafting function, where Baby Carriers are made.
    /// </summary>
    public const string ClothingBenchFunction = "2931-gamedata.base";

    /// <summary>
    /// The game's Clothing Manufacture research, which builds the Clothing Bench and teaches the Baby Carrier.
    /// </summary>
    public const string ClothingManufacture = "2932-gamedata.base";

    /// <summary>
    /// The game's science book, what research costs.
    /// </summary>
    public const string ScienceBook = "16855-nodes_otto1.mod";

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
