using System.Reflection;
using System.Text.RegularExpressions;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The name of the mod a code mod's assembly belongs to, for the list of couple animations: its title, else its product, else its file name
/// spaced at word starts ("RTWExtensions" reads "RTW Extensions").
/// </summary>
public static partial class ModSource
{
    /// <summary>
    /// The mod name of <paramref name="assembly"/>; null for none, or for a runtime assembly (a call made through reflection names the
    /// runtime, not the mod).
    /// </summary>
    public static string? Of(Assembly? assembly)
    {
        if (assembly is null) return null;
        if (IsRuntime(assembly)) return null;

        string? named = assembly.GetCustomAttribute<AssemblyTitleAttribute>()?.Title is { Length: > 0 } title ? title
            : assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product;
        string file = assembly.GetName().Name ?? "";
        return named is { Length: > 0 } && named != file ? named : Spaced(file);
    }

    /// <summary>
    /// <paramref name="name"/> with a space before each word that starts with a capital after a lower-case letter, or ends a run of capitals.
    /// </summary>
    public static string Spaced(string name) => WordStart().Replace(name, " ").Trim();

    /// <summary>
    /// Whether <paramref name="assembly"/> belongs to .NET itself.
    /// </summary>
    private static bool IsRuntime(Assembly assembly)
    {
        string name = assembly.GetName().Name ?? "";
        return name is "mscorlib" or "netstandard" || name.StartsWith("System.", StringComparison.Ordinal);
    }

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordStart();
}
