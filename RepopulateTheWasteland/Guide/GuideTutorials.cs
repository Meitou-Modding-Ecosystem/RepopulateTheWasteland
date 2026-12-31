using System.Reflection;
using GutenStructure.Localisation;
using Meitou.Localisation;
using Meitou.Modding;

namespace RepopulateTheWasteland.Guide;

/// <summary>
/// One guide page as a tutorial of the game's Tutorials window (F1): its title and its pages' texts.
/// </summary>
public sealed record GuideTutorial(string Title, IReadOnlyList<string> Pages);

/// <summary>
/// The guide in the game's Tutorials window (F1, docs/repopulate-the-wasteland.md "Guide"), where the engine lets mods add tutorials
/// (<c>ModContext.AddTutorial</c>, MeitouClient docs/modding.md "Tutorials"): a row per guide page, found by reflection, so an older game keeps the
/// guide's own window. Host thread.
/// </summary>
public sealed class GuideTutorials
{
    /// <summary>
    /// How many settings one tutorial page lists.
    /// </summary>
    public const int SettingsPerPage = 4;

    /// <summary>
    /// The row title's text, the guide page's title filling it.
    /// </summary>
    public static readonly string TitleText = ModText.Mark("Families: {1}");

    /// <summary>
    /// The engine's tutorials (<c>ModTutorial</c>), in the guide's page order.
    /// </summary>
    readonly List<object> _tutorials;

    /// <summary>
    /// The guide's tutorials as the engine took them.
    /// </summary>
    GuideTutorials(List<object> tutorials) => _tutorials = tutorials;

    /// <summary>
    /// The guide as tutorials in <paramref name="language"/>: per page a tutorial titled "Families: page title" whose pages are its paragraphs, then
    /// its settings <see cref="SettingsPerPage"/> to a page (each its name and text).
    /// </summary>
    public static List<GuideTutorial> Build(string language)
    {
        string Guide(string english) => GuideText.Lookup(language, english);
        string Mod(string english) => ModText.Lookup(language, english);

        var tutorials = new List<GuideTutorial>();
        foreach (var page in GuideText.Pages)
        {
            var pages = page.Paragraphs.Select(Guide).ToList();
            foreach (var chunk in page.Settings.Chunk(SettingsPerPage))
                pages.Add(string.Join("\n\n", chunk.Select(s => Mod(s.Setting) + "\n" + Guide(s.Text))));

            tutorials.Add(new GuideTutorial(Loc.Format(Mod(TitleText), Guide(page.Title)), pages));
        }

        return tutorials;
    }

    /// <summary>
    /// Adds the guide's tutorials to the Tutorials window, their texts in English with the game's language's translations; null when the game has
    /// no mod tutorials. During <see cref="IMod.Initialize"/>.
    /// </summary>
    public static GuideTutorials? Register(ModContext context)
    {
        var add = typeof(ModContext).GetMethod("AddTutorial", [typeof(string), typeof(string[])]);
        if (add is null) return null;

        var english = Build("en_GB");
        var shown = Build(context.Language);
        context.AddTranslations(context.Language, Translations(english, shown));

        var tutorials = new List<object>();
        foreach (var tutorial in english)
            if (add.Invoke(context, [tutorial.Title, tutorial.Pages.ToArray()]) is { } added) tutorials.Add(added);
        return new GuideTutorials(tutorials);
    }

    /// <summary>
    /// Each English text of <paramref name="english"/> to its text in <paramref name="shown"/>, where they differ.
    /// </summary>
    public static Dictionary<string, string> Translations(List<GuideTutorial> english, List<GuideTutorial> shown)
    {
        var pairs = new Dictionary<string, string>();
        for (int i = 0; i < english.Count; i++)
        {
            pairs.TryAdd(english[i].Title, shown[i].Title);
            for (int k = 0; k < english[i].Pages.Count; k++) pairs.TryAdd(english[i].Pages[k], shown[i].Pages[k]);
        }

        foreach (string key in pairs.Where(p => p.Key == p.Value).Select(p => p.Key).ToList()) pairs.Remove(key);
        return pairs;
    }

    /// <summary>
    /// Opens the Tutorials window on guide page <paramref name="page"/>'s row; false when it did not open.
    /// </summary>
    public bool Open(ModContext context, int page)
    {
        if (page < 0 || page >= _tutorials.Count || !Enum.TryParse("Tutorials", out ModScreen screen)) return false;

        var tutorial = _tutorials[page];
        if (tutorial.GetType().GetProperty("Row", BindingFlags.Public | BindingFlags.Instance)?.GetValue(tutorial) is not int row || row < 0)
            return false;
        return context.Interface.OpenScreen(screen, new ScreenTarget(Tab: row));
    }
}
