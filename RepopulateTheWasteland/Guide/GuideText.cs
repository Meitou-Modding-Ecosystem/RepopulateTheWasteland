using System.Collections.Concurrent;
using System.Text.Json;
using GutenStructure.Localisation;
using Meitou.Localisation;

namespace RepopulateTheWasteland.Guide;

/// <summary>
/// One setting the guide's settings page names: the setting's label as registered (<c>[Setting]</c> on <see cref="Families.FamilySettings"/>)
/// and what changing it does.
/// </summary>
public sealed record GuideSetting(string Setting, string Text);

/// <summary>
/// One page of the guide: its title, its paragraphs and the settings it lists.
/// </summary>
public sealed record GuidePage(string Title, IReadOnlyList<string> Paragraphs, IReadOnlyList<GuideSetting> Settings);

/// <summary>
/// The in-game guide's text (docs/repopulate-the-wasteland.md "Guide"): the English pages in <c>Guide/guide.json</c>, embedded as
/// <c>guide/guide.json</c>, and their translations in <c>Guide/Locale/&lt;code&gt;.json</c> (English text to translation), embedded as
/// <c>guide-locale/&lt;code&gt;.json</c>. A text without one shows in English.
/// </summary>
public static class GuideText
{
    /// <summary>
    /// The embedded pages' name.
    /// </summary>
    public const string PagesResource = "guide/guide.json";

    /// <summary>
    /// The prefix of the embedded catalogues' names.
    /// </summary>
    public const string ResourcePrefix = "guide-locale/";

    /// <summary>
    /// Field names in <c>guide.json</c> are lower case.
    /// </summary>
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// The catalogues read so far, by language code.
    /// </summary>
    static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Catalogues = new();

    /// <summary>
    /// The guide's pages in English, in order.
    /// </summary>
    public static IReadOnlyList<GuidePage> Pages { get; } = Load();

    /// <summary>
    /// Every English text of the pages (titles, paragraphs, each setting's text), each once; a setting's label is the mod's catalogue's.
    /// </summary>
    public static IEnumerable<string> Texts() =>
        Pages.SelectMany(p => p.Paragraphs.Prepend(p.Title).Concat(p.Settings.Select(s => s.Text))).Distinct(StringComparer.Ordinal);

    /// <summary>
    /// The index of the page titled <paramref name="title"/> in English; 0 for none.
    /// </summary>
    public static int IndexOf(string title)
    {
        for (int i = 0; i < Pages.Count; i++)
        {
            if (Pages[i].Title == title) return i;
        }

        return 0;
    }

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

    /// <summary>
    /// The pages in <c>guide.json</c>.
    /// </summary>
    public static List<GuidePage> Parse(Stream json)
    {
        var file = JsonSerializer.Deserialize<PagesFile>(json, JsonOptions) ?? new PagesFile([]);

        return [.. file.Pages.Select(p => new GuidePage(p.Title, p.Paragraphs ?? [], p.Settings ?? []))];
    }

    /// <summary>
    /// Reads the embedded pages.
    /// </summary>
    static List<GuidePage> Load()
    {
        using var stream = typeof(GuideText).Assembly.GetManifestResourceStream(PagesResource)
            ?? throw new InvalidOperationException($"{PagesResource} is not embedded");

        return Parse(stream);
    }

    static IReadOnlyDictionary<string, string> Find(string language)
    {
        string part = language.Split('_')[0];
        string? code = ModText.Languages.FirstOrDefault(c => c.Equals(language, StringComparison.OrdinalIgnoreCase))
            ?? ModText.Languages.FirstOrDefault(c => c.Split('_')[0].Equals(part, StringComparison.OrdinalIgnoreCase));
        return code is null ? new Dictionary<string, string>() : Read(code);
    }

    static IReadOnlyDictionary<string, string> Read(string code)
    {
        using var stream = typeof(GuideText).Assembly.GetManifestResourceStream(ResourcePrefix + code + ".json");
        if (stream is null) return new Dictionary<string, string>();

        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
    }

    /// <summary>
    /// <c>guide.json</c> as stored.
    /// </summary>
    sealed record PagesFile(List<PageEntry> Pages);

    /// <summary>
    /// One page as stored.
    /// </summary>
    sealed record PageEntry(string Title, List<string>? Paragraphs, List<GuideSetting>? Settings);
}
