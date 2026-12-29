using Meitou.Simulation;

namespace MeitouChildrenOfKenshi;

/// <summary>
/// A stand-in for Children of Kenshi's API for other mods (its <c>ChildrenApi.IsChild(World, CharacterId)</c>), found by the same reflection
/// <see cref="RepopulateTheWasteland.Families.OutsideChildren"/> uses on the real mod. It calls a child only who a test puts in
/// <see cref="Children"/>.
/// </summary>
public static class ChildrenApi
{
    /// <summary>
    /// The characters it calls children.
    /// </summary>
    public static HashSet<CharacterId> Children { get; } = [];

    /// <summary>
    /// The real API's version.
    /// </summary>
    public static int Version => 1;

    /// <summary>
    /// Whether <paramref name="who"/> is in <see cref="Children"/>.
    /// </summary>
    public static bool IsChild(World world, CharacterId who) => Children.Contains(who);
}
