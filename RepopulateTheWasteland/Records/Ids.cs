using GutenStructure.Localisation;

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
    /// The Family Planning research, which teaches everything the mod adds to build or cook (the boards' research until 0.42.0, so a game that
    /// finished that knows it all).
    /// </summary>
    public const string FamilyResearch = "10-" + FileName;

    /// <summary>
    /// The number of <see cref="FamilyResearch"/>.
    /// </summary>
    public const int FamilyResearchNumber = 10;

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
    /// The carrier's own look: its MATERIAL_SPECS_CLOTHING, and the meshes and textures of its model in <c>items/carrier</c> (docs/repopulate-the-wasteland.md
    /// "Babies"), by their paths in the install as the game's worn items name theirs.
    /// </summary>
    public const string BabyCarrierLook = "46-" + FileName, BabyCarrierMesh = CarrierFiles + "_male.mesh",
        BabyCarrierMeshFemale = CarrierFiles + "_female.mesh", BabyCarrierTexture = CarrierFiles + "_d.dds", BabyCarrierNormals = CarrierFiles + "_n.dds";

    /// <summary>
    /// The path in the install of the carrier's model files without their endings.
    /// </summary>
    const string CarrierFiles = @".\mods\RepopulateTheWasteland\items\carrier\rtw_baby_carrier";

    /// <summary>
    /// The crib, where a baby ready for it is put and aged up.
    /// </summary>
    public const string Crib = "31-" + FileName;

    /// <summary>
    /// The building the structure import makes from <c>Structures/crib.glb</c> (block 4 in <c>Structures/ids.json</c>): the crib's look only.
    /// </summary>
    public const string CribLook = "900400-" + FileName;

    /// <summary>
    /// The crib in its other looks: the same crib in all else (docs/repopulate-the-wasteland.md "Babies").
    /// </summary>
    public const string CribBone = "43-" + FileName, CribHiver = "44-" + FileName, CribSkeleton = "45-" + FileName;

    /// <summary>
    /// The buildings the structure import makes from <c>Structures/crib-bone.glb</c>, <c>crib-hiver.glb</c> and <c>crib-skeleton.glb</c> (blocks 5
    /// to 7): the other cribs' looks only.
    /// </summary>
    public const string CribBoneLook = "900500-" + FileName, CribHiverLook = "900600-" + FileName, CribSkeletonLook = "900700-" + FileName;

    /// <summary>
    /// Every crib with the look it takes, its name in the build menu and how high its mattress lies in game units (0.1 m): the middle of the
    /// mattress's top under the model's middle, measured on its <c>.glb</c> as a share of its height, times the height its <c>.json</c> scales it
    /// to (<c>crib.glb</c> 0.50 of 1.1 m, <c>crib-bone.glb</c> 0.57 of 0.76 m, <c>crib-hiver.glb</c> 0.63 of 0.69 m, <c>crib-skeleton.glb</c> 0.50
    /// of 0.81 m; each about 1.16 m long). The first is the crib the menu offers first and every crib's rules are the same.
    /// </summary>
    public static readonly IReadOnlyList<(string Crib, string Look, string Name, float Mattress)> Cribs =
    [
        (Crib, CribLook, ModText.Mark("Crib"), 5.6f),
        (CribBone, CribBoneLook, ModText.Mark("Bone Crib"), 4.3f),
        (CribHiver, CribHiverLook, ModText.Mark("Hiver Crib"), 4.3f),
        (CribSkeleton, CribSkeletonLook, ModText.Mark("Skeleton Crib"), 4.0f),
    ];

    /// <summary>
    /// The build menu entry every crib shares (<c>building group</c>), so the looks are variants of one Crib.
    /// </summary>
    public static readonly string CribGroup = ModText.Mark("Crib");

    /// <summary>
    /// Whether <paramref name="record"/> is a crib in any of its looks.
    /// </summary>
    public static bool IsCrib(string? record) => record is not null && Cribs.Any(c => c.Crib == record);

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
    /// The mesh a carrier holds the baby <paramref name="item"/> with in their arms (<see cref="Families.Cradling"/>): its model's held import
    /// (<c>&lt;mesh&gt;_held.mesh</c>, unturned and 0.43 m long, docs/structures.md "Item models"), drawn with the item's own diffuse map. The basket
    /// look's for an item that is no baby.
    /// </summary>
    public static string HeldMesh(string item)
    {
        string mesh = Newborns.FirstOrDefault(n => n.Item == item, Newborns[0]).Mesh;
        string stem = mesh[..^".mesh".Length];
        return stem + "_held.mesh?" + stem + "_d.dds";
    }


    /// <summary>
    /// The baby food jars (docs/repopulate-the-wasteland.md "Baby food"), one for each base they are cooked from, in the order of
    /// <see cref="BabyFoodBases"/>.
    /// </summary>
    public const string BabyFoodGreenfruit = "36-" + FileName, BabyFoodRiceweed = "37-" + FileName, BabyFoodCactus = "38-" + FileName,
        BabyFoodWheatstraw = "39-" + FileName, BabyFoodDriedMeat = "40-" + FileName;

    /// <summary>
    /// Each jar with the game item it is cooked from (its id, and its name to find it when a mod changed the id) and the jar's name.
    /// </summary>
    public static readonly IReadOnlyList<(string Jar, string Base, string BaseName, string Name)> BabyFoods =
    [
        (BabyFoodGreenfruit, "42309-changes_otto.mod", "Greenfruit", ModText.Mark("Baby Food (Greenfruit)")),
        (BabyFoodRiceweed, "42307-changes_otto.mod", "Riceweed", ModText.Mark("Baby Food (Riceweed)")),
        (BabyFoodCactus, "42304-changes_otto.mod", "Cactus", ModText.Mark("Baby Food (Cactus)")),
        (BabyFoodWheatstraw, "1913-gamedata.base", "Wheatstraw", ModText.Mark("Baby Food (Wheatstraw)")),
        (BabyFoodDriedMeat, "42334-changes_otto.mod", "Dried Meat", ModText.Mark("Baby Food (Dried Meat)")),
    ];

    /// <summary>
    /// The jars' inventory picture (<c>items/icons</c>).
    /// </summary>
    public const string BabyFoodIcon = "rtw_baby_food.png";

    /// <summary>
    /// The RTW Cooking Fire: the game's Campfire look with a crafting work that cooks baby food, buildable anywhere from the start.
    /// </summary>
    public const string CookingFire = "41-" + FileName;

    /// <summary>
    /// The Cooking Fire's work: a crafting bench (function 10) cooking the jars and every food of the kitchens in the data.
    /// </summary>
    public const string CookingFireFunction = "42-" + FileName;

    /// <summary>
    /// The game's Campfire, whose look and build cost the Cooking Fire takes, and its name.
    /// </summary>
    public const string Campfire = "16848-nodes_otto1.mod", CampfireName = "Campfire";

    /// <summary>
    /// Crafting works that also cook baby food when the data has them: the game Cooking Stove's "cooking general", and Ultimate World
    /// Expansion's cooking lists.
    /// </summary>
    public static readonly IReadOnlyList<string> Kitchens =
        ["43954-rebirth.mod", "5065306-Universal Wasteland Expansion.mod", "2758416-Farming Crops Enhanced.mod"];

    /// <summary>
    /// The research a game started with a low start has finished (<c>_Low Start</c>). The mod teaches nothing through it.
    /// </summary>
    public const string LowStart = "46044-rebirth.mod";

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
    /// The research every new game starts with finished (<c>_Default Start</c>). The mod teaches nothing through it.
    /// </summary>
    public const string DefaultStart = "5359-gamedata.base";
}
