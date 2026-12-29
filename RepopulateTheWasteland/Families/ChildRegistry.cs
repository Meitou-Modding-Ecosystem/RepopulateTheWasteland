using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Children other mods tell this mod about (<see cref="RepopulateApi"/>, docs/depending-on-repopulate-the-wasteland.md "Children from other
/// mods"): each is a <see cref="Lineage"/> in the book like a child born here, so growing up, the Toddler effect, first steps, kinship and the
/// family window treat it the same.
/// </summary>
public static class ChildRegistry
{
    /// <summary>
    /// Makes <paramref name="child"/> a growing child <paramref name="ageDays"/> game days after it stood up, at <paramref name="now"/> (game
    /// hours). A child this mod already knows keeps its parents, looks and source and only takes the age; one it does not know gets a line of
    /// its own with no parents, marked as <paramref name="source"/>'s. With <paramref name="hold"/> the age stays where it is given (the caller
    /// moves it), else it grows here from that age. False for a dead or missing character, a negative or non-finite age or no source.
    /// </summary>
    public static bool Register(FamilyBook book, World world, CharacterId child, double ageDays, bool hold, string source, double now)
    {
        if (string.IsNullOrWhiteSpace(source) || !double.IsFinite(ageDays) || ageDays < 0) return false;
        if (child.IsNone || !world.Characters.IsAlive(child)) return false;

        var id = world.LastingIds.GetOrGive(child);
        double born = now - ageDays * 24;
        if (!book.Lineages.TryGetValue(id, out var line))
        {
            line = new Lineage(id, default, default, born) { Source = source.Trim() };
            book.Lineages[id] = line;
        }

        line.Born = born;
        line.Grown = false;
        line.Shown = -1;
        line.HeldAge = hold ? ageDays : double.NaN;
        return true;
    }

    /// <summary>
    /// Names the parents of a child another mod registered (<see cref="CharacterId.None"/> for one unknown). A child born here keeps the parents
    /// it has. False when <paramref name="child"/> is not a registered child or a parent is the child itself.
    /// </summary>
    public static bool SetParents(FamilyBook book, World world, CharacterId child, CharacterId birthParent, CharacterId otherParent)
    {
        if (Line(book, world, child) is not { Source: not null } line) return false;
        if (birthParent == child || otherParent == child) return false;

        line.BirthParent = Lasting(world, birthParent);
        line.OtherParent = Lasting(world, otherParent);
        return true;
    }

    /// <summary>
    /// Ends <paramref name="child"/>'s childhood: its age is let go and set to the end of growing up (<paramref name="growthDays"/>), so the next
    /// check marks it grown, gives a child born here its adult look and takes the Toddler effects off. False when it is not a growing child.
    /// </summary>
    public static bool GrowUp(FamilyBook book, World world, CharacterId child, int growthDays, double now)
    {
        if (Line(book, world, child) is not { Grown: false } line) return false;

        line.HeldAge = double.NaN;
        line.Born = Math.Min(line.Born, now - Math.Max(1, growthDays) * 24.0);
        line.Shown = -1;
        return true;
    }

    /// <summary>
    /// <paramref name="child"/>'s age in game days since it stood up, or null when it is not a growing child.
    /// </summary>
    public static double? AgeDays(FamilyBook book, World world, CharacterId child, double now) =>
        Line(book, world, child) is { Grown: false } line ? Math.Max(0, (now - line.Born) / 24) : null;

    /// <summary>
    /// Puts each held child back at the age its mod holds it at, before growing up reads the ages.
    /// </summary>
    public static void Hold(FamilyBook book, double now)
    {
        foreach (var line in book.Lineages.Values)
            if (!line.Grown && !double.IsNaN(line.HeldAge)) line.Born = now - line.HeldAge * 24;
    }

    /// <summary>
    /// The book's line of <paramref name="child"/>, if it is alive and has one.
    /// </summary>
    static Lineage? Line(FamilyBook book, World world, CharacterId child)
    {
        if (child.IsNone || !world.Characters.IsAlive(child) || world.Characters.Cold(child.Slot)?.LastingId is not { IsNone: false } id) return null;

        return book.Lineages.GetValueOrDefault(id);
    }

    /// <summary>
    /// <paramref name="who"/>'s lasting id, none for no character.
    /// </summary>
    static LastingId Lasting(World world, CharacterId who) => who.IsNone ? default : world.LastingIds.GetOrGive(who);
}
