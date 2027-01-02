using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland;

/// <summary>
/// What other mods may tell Repopulate The Wasteland, and read from it, while a world runs (docs/depending-on-repopulate-the-wasteland.md
/// "Children from other mods"). Reach it by reflection (type <c>RepopulateTheWasteland.RepopulateApi</c>, static methods), never through an
/// assembly reference, so a mod works with or without this one and in either load order. Each call is the running world's: false or null when
/// the world runs no family system. Call it on the simulation's thread from a serial step (a system's <c>Inputs</c>), never from a parallel
/// update or the interface. <see cref="IRepopulateApi"/> stays for what is registered once at start (races, beds, couple animations).
/// It never pairs characters or starts a pregnancy, and gets no call that does: only this mod's own rules start one, and never for a child.
/// </summary>
public static class RepopulateApi
{
    /// <summary>
    /// The API's version: raised when a member is added; a member is never removed or changed.
    /// </summary>
    public const int Version = 2;

    /// <summary>
    /// Tells this mod that <paramref name="child"/> is a child, <paramref name="ageDays"/> game days after it stood up (0: a toddler on its first
    /// steps; <see cref="GrowthDays"/> or more: grown at the next check). A child this mod already knows (born here or registered before) keeps
    /// its parents and looks and takes the new age, which is how another mod overrides an age. With <paramref name="holdAge"/> the child stays at
    /// that age until the next call, so the calling mod drives growing up; without, it grows here from that age. <paramref name="source"/> is the
    /// calling mod's id. From then on this mod treats it as its own growing child: the Toddler effect and work speed, first steps, frail body
    /// parts, no pairing, and the family window; it never changes the look of a child it did not make. False for a dead or missing character, a
    /// negative or non-finite age, an empty source, or no family system.
    /// </summary>
    public static bool RegisterChild(World world, CharacterId child, double ageDays, bool holdAge, string source) =>
        Families(world)?.RegisterChild(world, child, ageDays, holdAge, source) == true;

    /// <summary>
    /// Registers a whole family tree in one call, from JSON: <c>{"people":[{"id":"L:123","name":"Hiro","birthParent":"K:mother",
    /// "otherParent":"L:45","childhood":0.4,"hold":true}, ...]}</c>. An <c>id</c> is <c>L:</c> and a character's lasting id (alive, dead or out of
    /// the world), or any other text of your own for someone who was never a character; naming the same key as the parent of several people
    /// makes them siblings when nobody knows who that parent was. <c>name</c> is shown for someone not in the world. <c>childhood</c> (0 to 1,
    /// the share of childhood behind) or <c>ageDays</c> registers a living character as a growing child, as <see cref="RegisterChild"/> does,
    /// with <c>hold</c> as its <c>holdAge</c>. A parent left out keeps what RTW has; a person born here keeps its parents. Nothing is registered
    /// when anything is wrong. Returns null when registered, else the reason (also when there is no family system).
    /// </summary>
    public static string? RegisterFamily(World world, string source, string json) =>
        Families(world) is { } families ? families.RegisterFamily(world, source, json) : "Repopulate The Wasteland runs no family system in this world";

    /// <summary>
    /// Names the parents of a child registered with <see cref="RegisterChild"/> (<see cref="CharacterId.None"/> for one unknown): they count
    /// as close kin for pairing, show in the family window, and their nearness speeds the child's learning. A child born here keeps its own.
    /// False when <paramref name="child"/> is no registered child, a parent is the child itself, or there is no family system.
    /// </summary>
    public static bool SetChildParents(World world, CharacterId child, CharacterId birthParent, CharacterId otherParent) =>
        Families(world)?.SetChildParents(world, child, birthParent, otherParent) == true;

    /// <summary>
    /// Ends <paramref name="child"/>'s childhood at the next check, whoever registered it, letting go of any held age. False when it is no
    /// growing child or there is no family system.
    /// </summary>
    public static bool GrowUp(World world, CharacterId child) => Families(world)?.GrowUp(world, child) == true;

    /// <summary>
    /// Whether <paramref name="child"/> is a growing child here, born here or registered.
    /// </summary>
    public static bool IsChild(World world, CharacterId child) => ChildAgeDays(world, child) is not null;

    /// <summary>
    /// <paramref name="child"/>'s age in game days since it stood up, or null when it is no growing child here.
    /// </summary>
    public static double? ChildAgeDays(World world, CharacterId child) => Families(world)?.ChildAgeDays(world, child);

    /// <summary>
    /// Whether <paramref name="who"/> is pregnant with a child of this mod (version 2). Another mod that starts pregnancies of its own asks it
    /// so it doesn't start a second one; false for someone who isn't, a missing character, or no family system.
    /// </summary>
    public static bool IsPregnant(World world, CharacterId who) => Families(world)?.IsPregnant(world, who) == true;

    /// <summary>
    /// The game days a child takes to grow up (the player's setting, 30 by default): divide an age by it for the share of childhood behind it.
    /// </summary>
    public static int GrowthDays() => Math.Max(1, FamilySettings.Current.GrowthDays);

    /// <summary>
    /// The running world's family system, if it has one.
    /// </summary>
    static FamilySystem? Families(World world) => world.SystemOf<FamilySystem>();
}
