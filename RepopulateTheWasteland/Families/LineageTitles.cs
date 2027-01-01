using System.Collections;
using System.Reflection;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// One title a character holds from another mod: its key (the mod's prefix and its own id), the text shown and the mod's name.
/// </summary>
public sealed record LineageTitle(string Key, string Text, string Source);

/// <summary>
/// The titles other mods give characters, for the My Lineage screen (docs/repopulate-the-wasteland.md "Titles"): The Wasteland Remembers' earned
/// titles (<c>WastelandApi.TitlesOf</c>, best first) and Unintrusive Character Titles' own title (its published rules). Both found by reflection,
/// so neither mod is needed; a mod that is missing or changed gives no titles. Read on the simulation thread.
/// </summary>
public static class LineageTitles
{
    #region Mods

    /// <summary>
    /// The Wasteland Remembers' assembly and API type.
    /// </summary>
    const string WastelandAssembly = "LivingWastelandMeitou", WastelandApi = "LivingWasteland.MeitouMod.WastelandApi";

    /// <summary>
    /// Unintrusive Character Titles' assembly and system type.
    /// </summary>
    const string TitlesAssembly = "UnintrusiveCharacterTitles", TitlesSystem = "UnintrusiveCharacterTitles.TitlesSystem";

    /// <summary>
    /// The key prefixes of each mod's titles.
    /// </summary>
    public const string WastelandKey = "twr:", TitlesKey = "uct";

    /// <summary>
    /// The name shown for each mod.
    /// </summary>
    public const string WastelandName = "The Wasteland Remembers", TitlesName = "Unintrusive Character Titles";

    /// <summary>
    /// The most titles kept of one character.
    /// </summary>
    const int MaxTitles = 32;

    /// <summary>
    /// The type named <paramref name="type"/> in the loaded assembly <paramref name="assembly"/>, null when not loaded.
    /// </summary>
    static Type? Find(string assembly, string type) => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => string.Equals(a.GetName().Name, assembly, StringComparison.Ordinal))?.GetType(type);

    #endregion

    #region Reading

    /// <summary>
    /// A reader of every character's titles for one publish: finds the mods once, then answers by lasting id.
    /// </summary>
    public static Func<ulong, IReadOnlyList<LineageTitle>> Reader(Action<string>? log = null)
    {
        var wasteland = WastelandReader(log);
        var own = OwnTitles(log);
        return id => id == 0 ? [] : [.. own(id), .. wasteland(id)];
    }

    /// <summary>
    /// The Wasteland Remembers' titles of a character, best first; none while it is not loaded or not ready.
    /// </summary>
    static Func<ulong, IEnumerable<LineageTitle>> WastelandReader(Action<string>? log)
    {
        var api = Find(WastelandAssembly, WastelandApi);
        var titlesOf = api?.GetMethod("TitlesOf", BindingFlags.Public | BindingFlags.Static, [typeof(ulong)]);
        if (titlesOf is null) return _ => [];
        if (api!.GetProperty("Ready", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is false) return _ => [];

        return id => Guarded(log, () => Rows(titlesOf.Invoke(null, [id])));
    }

    /// <summary>
    /// The titles in The Wasteland Remembers' rows (each a dictionary with <c>Id</c> and <c>Name</c>).
    /// </summary>
    static IEnumerable<LineageTitle> Rows(object? rows)
    {
        if (rows is not IEnumerable list) yield break;

        int n = 0;
        foreach (var row in list)
        {
            if (row is not IReadOnlyDictionary<string, object> values || n >= MaxTitles) continue;

            string name = Clean(values.GetValueOrDefault("Name") as string);
            if (name.Length == 0) continue;

            string id = Clean(values.GetValueOrDefault("Id") as string);
            yield return new LineageTitle(WastelandKey + (id.Length > 0 ? id : name), name, WastelandName);
            n++;
        }
    }

    /// <summary>
    /// Unintrusive Character Titles' title of a character (its prefix and suffix, or its replacement with the name left out); none without one.
    /// </summary>
    static Func<ulong, IEnumerable<LineageTitle>> OwnTitles(Action<string>? log)
    {
        var view = Find(TitlesAssembly, TitlesSystem)?.GetField("View", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        if (view?.GetType().GetProperty("Rules")?.GetValue(view) is not IEnumerable rules) return _ => [];

        var byId = Guarded(log, () => RulesById(rules)).ToDictionary(r => r.Id, r => r.Text);
        return id => byId.TryGetValue(id, out string? text) ? [new LineageTitle(TitlesKey, text, TitlesName)] : [];
    }

    /// <summary>
    /// Each rule's lasting id and title text, from the rules' key and value pairs.
    /// </summary>
    static IEnumerable<(ulong Id, string Text)> RulesById(IEnumerable rules)
    {
        foreach (var pair in rules)
        {
            var type = pair.GetType();
            if (type.GetProperty("Key")?.GetValue(pair) is not ulong id || type.GetProperty("Value")?.GetValue(pair) is not { } rule) continue;

            string text = OwnText(Text(rule, "Prefix"), Text(rule, "Suffix"), Text(rule, "Replace"));
            if (text.Length > 0) yield return (id, text);
        }
    }

    /// <summary>
    /// The text of <paramref name="rule"/>'s string property <paramref name="name"/>.
    /// </summary>
    static string Text(object rule, string name) => rule.GetType().GetProperty(name)?.GetValue(rule) as string ?? "";

    /// <summary>
    /// The title a prefix, suffix and replacement template make: the template without its name token when there is one, else the prefix and
    /// suffix round an ellipsis for the name.
    /// </summary>
    public static string OwnText(string prefix, string suffix, string replace)
    {
        if (Clean(replace).Length > 0) return Clean(replace.Replace("{$n}", "…", StringComparison.Ordinal));

        (prefix, suffix) = (Clean(prefix), Clean(suffix));
        if (prefix.Length == 0 && suffix.Length == 0) return "";

        return Clean($"{prefix} … {suffix}");
    }

    /// <summary>
    /// One line of text with single spaces; "" for none.
    /// </summary>
    static string Clean(string? text) =>
        text is null ? "" : string.Join(' ', text.Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Whether a failure of another mod's titles was logged already (once a session).
    /// </summary>
    static bool s_logged;

    /// <summary>
    /// <paramref name="read"/>'s items, or none (logged once) when the other mod throws.
    /// </summary>
    static List<T> Guarded<T>(Action<string>? log, Func<IEnumerable<T>> read)
    {
        try
        {
            return [.. read()];
        }
        catch (Exception e)
        {
            if (!s_logged) log?.Invoke($"titles from another mod skipped: {e.GetBaseException().Message}");
            s_logged = true;
            return [];
        }
    }

    #endregion

    #region Order

    /// <summary>
    /// <paramref name="titles"/> with the one keyed <paramref name="first"/> moved to the front (unknown or none: as they are).
    /// </summary>
    public static IReadOnlyList<LineageTitle> Ordered(IReadOnlyList<LineageTitle> titles, string? first)
    {
        int at = first is null ? -1 : titles.ToList().FindIndex(t => t.Key == first);
        if (at <= 0) return titles;

        return [titles[at], .. titles.Where((_, i) => i != at)];
    }

    #endregion
}
