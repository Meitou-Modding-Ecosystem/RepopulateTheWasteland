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
    /// The high half of the lasting ids given to relatives registered by a key of the registering mod's own (<see cref="FamilyBook.Absent"/>);
    /// the low half counts. The engine's high half comes from the world seed, so it meets this one about once in four billion worlds.
    /// </summary>
    public const ulong AbsentHigh = 0xFFFF_FFFE_0000_0000;

    /// <summary>
    /// Registers a whole family tree at once (<see cref="RepopulateApi.RegisterFamily"/>): each person's name, parents and, for a living child,
    /// its age. Everything is checked first and nothing changes when anything is wrong; the answer is then the reason, else null. A person
    /// born here keeps the parents it has; a parent left out stays as it was; parents are linked even for people out of the world, so siblings
    /// whose parent nobody knows share a parent by naming the same key.
    /// </summary>
    public static string? RegisterFamily(FamilyBook book, World world, string source, FamilyTree tree, int growthDays, double now)
    {
        if (string.IsNullOrWhiteSpace(source)) return "no source given";
        source = source.Trim();
        if (Checked(book, world, tree) is { } error) return error;

        foreach (var person in tree.People) Apply(book, world, source, person, Math.Max(1, growthDays), now);
        return null;
    }

    /// <summary>
    /// The first thing wrong with <paramref name="tree"/>, else null.
    /// </summary>
    static string? Checked(FamilyBook book, World world, FamilyTree tree)
    {
        if (tree.People.Count == 0) return "the family tree has no people";

        var people = new Dictionary<string, TreePerson>(StringComparer.Ordinal);
        for (int i = 0; i < tree.People.Count; i++)
        {
            var person = tree.People[i];
            if (FamilyTree.Key(person.Id) is not { } key) return $"person {i + 1} has no id";
            if (!people.TryAdd(key, person)) return $"{key} is listed twice";
            if (PersonError(book, world, key, person) is { } error) return error;
        }

        return Cycle(people);
    }

    /// <summary>
    /// What is wrong with one person of a tree, else null.
    /// </summary>
    static string? PersonError(FamilyBook book, World world, string key, TreePerson person)
    {
        string? birth = FamilyTree.Key(person.BirthParent), other = FamilyTree.Key(person.OtherParent);
        if (birth == key || other == key) return $"{key} is their own parent";
        if (birth is not null && birth == other) return $"{key} has {birth} as both parents";
        if (person.Childhood is not null && person.AgeDays is not null) return $"{key} has both childhood and ageDays";

        double? age = person.Childhood ?? person.AgeDays;
        if (age is null) return null;
        if (!double.IsFinite(age.Value) || age < 0) return $"{key} has an age that is negative or not a number";
        if (LivingOf(world, key) is null) return $"{key} is given an age but is no living character in the world";
        if (book.Expecting(new LastingId(FamilyTree.Lasting(key)!.Value))) return $"{key} is expecting a child, so can't be a child";

        return null;
    }

    /// <summary>
    /// A person who is their own ancestor in <paramref name="people"/>, as the reason, else null.
    /// </summary>
    static string? Cycle(Dictionary<string, TreePerson> people)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (string start in people.Keys)
        {
            var path = new HashSet<string>(StringComparer.Ordinal);
            if (Loops(people, start, path, done)) return $"{start} is their own ancestor";
        }

        return null;
    }

    /// <summary>
    /// Whether walking up from <paramref name="key"/> comes back to someone on <paramref name="path"/>.
    /// </summary>
    static bool Loops(Dictionary<string, TreePerson> people, string key, HashSet<string> path, HashSet<string> done)
    {
        if (done.Contains(key)) return false;
        if (!path.Add(key)) return true;

        if (people.TryGetValue(key, out var person))
        {
            foreach (string? parent in (string?[])[FamilyTree.Key(person.BirthParent), FamilyTree.Key(person.OtherParent)])
                if (parent is not null && Loops(people, parent, path, done)) return true;
        }

        path.Remove(key);
        done.Add(key);
        return false;
    }

    /// <summary>
    /// Writes one checked person of a tree into the book.
    /// </summary>
    static void Apply(FamilyBook book, World world, string source, TreePerson person, int growthDays, double now)
    {
        string key = FamilyTree.Key(person.Id)!;
        var id = IdOf(book, source, key);
        if (FamilyTree.Key(person.Name) is { } name) book.Names[id] = name;

        if ((person.AgeDays ?? person.Childhood * growthDays) is { } age && LivingOf(world, key) is { } child)
            Register(book, world, child, age, person.Hold, source, now);

        string? birth = FamilyTree.Key(person.BirthParent), other = FamilyTree.Key(person.OtherParent);
        if (birth is null && other is null) return;

        if (!book.Lineages.TryGetValue(id, out var line))
        {
            line = new Lineage(id, default, default, now) { Source = source, Grown = true };
            book.Lineages[id] = line;
        }

        if (line.Source is null) return;
        if (birth is not null) line.BirthParent = IdOf(book, source, birth);
        if (other is not null) line.OtherParent = IdOf(book, source, other);
    }

    /// <summary>
    /// The lasting id a key names: the character's for <c>L:</c> keys, else the one given to <paramref name="source"/>'s key (given now if new).
    /// </summary>
    static LastingId IdOf(FamilyBook book, string source, string key)
    {
        if (FamilyTree.Lasting(key) is { } lasting) return new LastingId(lasting);

        string absent = source + "\n" + key;
        if (!book.Absent.TryGetValue(absent, out var id))
        {
            id = new LastingId(AbsentHigh | book.NextUnknown++);
            book.Absent[absent] = id;
        }

        return id;
    }

    /// <summary>
    /// The living character an <c>L:</c> key names, else null.
    /// </summary>
    static CharacterId? LivingOf(World world, string key) =>
        FamilyTree.Lasting(key) is { } lasting && world.LastingIds.Find(new LastingId(lasting)) is { IsNone: false } who && world.Characters.IsAlive(who)
            ? who
            : null;

    /// <summary>
    /// Makes <paramref name="child"/> a growing child <paramref name="ageDays"/> game days after it stood up, at <paramref name="now"/> (game
    /// hours). A child this mod already knows keeps its parents, looks and source and only takes the age; one it does not know gets a line of
    /// its own with no parents, marked as <paramref name="source"/>'s. With <paramref name="hold"/> the age stays where it is given (the caller
    /// moves it), else it grows here from that age. A child is in no couple, so registering one ends the couple it was in. False for a dead or
    /// missing character, one expecting a child (either parent of a pregnancy: only grown characters take part in childbearing), a negative or
    /// non-finite age or no source.
    /// </summary>
    public static bool Register(FamilyBook book, World world, CharacterId child, double ageDays, bool hold, string source, double now)
    {
        if (string.IsNullOrWhiteSpace(source) || !double.IsFinite(ageDays) || ageDays < 0) return false;
        if (child.IsNone || !world.Characters.IsAlive(child)) return false;
        var id = world.LastingIds.GetOrGive(child);
        if (book.Expecting(id)) return false;

        book.UnpairAll(id);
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
