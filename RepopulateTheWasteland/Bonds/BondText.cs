using System.Collections.Concurrent;
using System.Text.Json;
using GutenStructure.Localisation;
using Meitou.Localisation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The bond talk's lines in the game's language (docs/repopulate-the-wasteland.md "Languages"): <c>Bonds/Locale/&lt;code&gt;.json</c> maps
/// each English line to its translation, embedded as <c>bonds-locale/&lt;code&gt;.json</c>. A line without one is said in English.
/// <c>tools/translate-bond-lines.py</c> fills the files.
/// </summary>
public static class BondText
{
    /// <summary>
    /// The prefix of the embedded catalogues' names.
    /// </summary>
    public const string ResourcePrefix = "bonds-locale/";

    /// <summary>
    /// The catalogues read so far, by language code.
    /// </summary>
    static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Catalogues = new();

    /// <summary>
    /// <paramref name="english"/> in the game's language, else as written.
    /// </summary>
    public static string Get(string english) => Lookup(Loc.Language.Code, english);

    /// <summary>
    /// <paramref name="english"/> in <paramref name="language"/> (a code such as <c>de_DE</c>, or one of its language part), else as written.
    /// </summary>
    public static string Lookup(string language, string english) => Catalogue(language).GetValueOrDefault(english, english);

    /// <summary>
    /// The catalogue of <paramref name="language"/>: the code ignoring case, else the first of the same language part; empty for English and
    /// any language without one.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Catalogue(string language) => Catalogues.GetOrAdd(language.Replace('-', '_'), Find);

    static IReadOnlyDictionary<string, string> Find(string language)
    {
        string part = language.Split('_')[0];
        string? code = ModText.Languages.FirstOrDefault(c => c.Equals(language, StringComparison.OrdinalIgnoreCase))
            ?? ModText.Languages.FirstOrDefault(c => c.Split('_')[0].Equals(part, StringComparison.OrdinalIgnoreCase));
        return code is null ? new Dictionary<string, string>() : Read(code);
    }

    static IReadOnlyDictionary<string, string> Read(string code)
    {
        using var stream = typeof(BondText).Assembly.GetManifestResourceStream(ResourcePrefix + code + ".json");
        if (stream is null) return new Dictionary<string, string>();

        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
    }
}
