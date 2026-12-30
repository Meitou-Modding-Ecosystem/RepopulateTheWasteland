using System.Reflection;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Save;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Hides the weapons worn on the back and the hip of everyone playing one of the mod's lying clips (a couple animation, labor), so a sword
/// doesn't stick through a partner or the bed (docs/repopulate-the-wasteland.md "Couple animations"). Only the drawn look changes: the weapons
/// stay worn, and the player's own hidden slots are kept. Nothing is saved: the look is rebuilt as a save loads. <paramref name="build"/>, for
/// tests, builds a look leaving out the given worn places (default: the engine's builder).
/// </summary>
public sealed class Sheaths(PopulationData data, Action<CharacterCold> refresh,
    Func<CharacterCold, IReadOnlySet<string>, CharacterAppearance?>? build = null)
{
    /// <summary>
    /// The worn places hidden: the weapon on the back (a crossbow too) and on the hip.
    /// </summary>
    public static readonly IReadOnlySet<string> Sections = new HashSet<string>(StringComparer.Ordinal) { "back", "hip" };

    /// <summary>
    /// The parameters every builder starts with; anything after them must be the hair under headgear.
    /// </summary>
    static readonly Type[] Lead = [typeof(PopulationData), typeof(CharacterCold), typeof(FcsRecord), typeof(IReadOnlyList<SaveItem>), typeof(int),
        typeof(GameRecord), typeof(IReadOnlySet<string>)];

    /// <summary>
    /// The engine's look builder leaving out given worn places (internal: found by reflection, null on an engine without it, which then hides
    /// nothing). Newer engines add a last parameter, the character's hair under headgear, passed as the character has it.
    /// </summary>
    static readonly MethodInfo? Builder = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.Bodies.CharacterAssembly")
        ?.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
        .Where(m => m.Name == "BuildLook" && Leads(m.GetParameters()))
        .OrderBy(m => m.GetParameters().Length)
        .FirstOrDefault();

    static bool Leads(ParameterInfo[] parameters) =>
        parameters.Length >= Lead.Length && parameters.Length <= Lead.Length + 1
        && parameters.Take(Lead.Length).Select(p => p.ParameterType).SequenceEqual(Lead)
        && (parameters.Length == Lead.Length || parameters[^1].ParameterType == HairProperty?.PropertyType);

    /// <summary>
    /// The character's hair under headgear (newer engines); null on an engine without it.
    /// </summary>
    static PropertyInfo? HairProperty => typeof(CharacterCold).GetProperty("HeadgearHair");

    /// <summary>
    /// Whether this engine can hide worn places from the drawn look.
    /// </summary>
    public static bool Works => Builder?.ReturnType == typeof(CharacterAppearance);

    /// <summary>
    /// Everyone drawn without their weapons now: the look they had when it was built and the one drawn instead.
    /// </summary>
    readonly Dictionary<CharacterId, (CharacterAppearance? Worn, CharacterAppearance Drawn)> _bare = [];

    /// <summary>
    /// Whether <paramref name="who"/> is drawn without their weapons now.
    /// </summary>
    public bool Bare(CharacterId who) => _bare.ContainsKey(who);

    /// <summary>
    /// Draws each of <paramref name="lying"/> without their weapons (built again only when the engine has rebuilt their look since: their gear
    /// changed), and everyone drawn so before and no longer lying as the player has them again.
    /// </summary>
    public void Keep(World world, IReadOnlyCollection<CharacterId> lying)
    {
        foreach (var who in _bare.Keys.Where(w => !lying.Contains(w)).OrderBy(w => w.Slot).ToArray()) Restore(world, who);
        foreach (var who in lying) Hide(world, who);
    }

    void Hide(World world, CharacterId who)
    {
        if (world.Characters.Cold(who.Slot) is not { Inventory: { } worn } cold) return;
        if (_bare.TryGetValue(who, out var kept) && ReferenceEquals(cold.OwnAppearance, kept.Drawn) && ReferenceEquals(cold.Appearance, kept.Worn)) return;

        if (!worn.Items.Any(i => Sections.Contains(i.Section)) || (build ?? Look)(cold, Hidden(cold)) is not { } bare)
        {
            _bare.Remove(who);
            return;
        }

        cold.OwnAppearance = bare;
        _bare[who] = (cold.Appearance, bare);
    }

    void Restore(World world, CharacterId who)
    {
        var (_, drawn) = _bare[who];
        _bare.Remove(who);
        if (world.Characters.Cold(who.Slot) is { } cold && ReferenceEquals(cold.OwnAppearance, drawn)) refresh(cold);
    }

    /// <summary>
    /// The worn places left out of <paramref name="cold"/>'s drawn look while lying: <see cref="Sections"/> and the player's own hidden slots.
    /// </summary>
    public static IReadOnlySet<string> Hidden(CharacterCold cold)
    {
        var hidden = new HashSet<string>(Sections, StringComparer.Ordinal);
        if (cold.HiddenSlots is { } own) hidden.UnionWith(own);
        return hidden;
    }

    /// <summary>
    /// <paramref name="cold"/>'s look wearing what it wears but for <paramref name="hidden"/>; null when it can't be built (an animal, no look,
    /// or an engine without the builder).
    /// </summary>
    CharacterAppearance? Look(CharacterCold cold, IReadOnlySet<string> hidden)
    {
        if (!Works || cold.Animal is not null || cold.Appearance is not { Animal: null } look || cold.Inventory is not { } worn) return null;

        var items = SavedKit.FromInventory(worn);
        var body = look.Loadout?.Appearance.Record ?? look.Body?.Record;
        var faction = (uint)cold.Faction < (uint)data.Factions.Count ? data.Db.Find(data.FactionRecord(cold.Faction).Id) : null;
        object?[] arguments = Builder!.GetParameters().Length > Lead.Length
            ? [data, cold, body, items, look.Loadout?.Seed ?? 0, faction, hidden, HairProperty!.GetValue(cold)]
            : [data, cold, body, items, look.Loadout?.Seed ?? 0, faction, hidden];
        return Builder.Invoke(null, arguments) as CharacterAppearance;
    }
}
