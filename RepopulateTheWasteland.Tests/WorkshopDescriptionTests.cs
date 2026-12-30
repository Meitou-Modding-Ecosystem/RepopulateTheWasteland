namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The Workshop page's text, <c>docs/workshop/description.txt</c>: the Workshop Watcher sends it with each upload only when steamcmd can
/// carry it, so it stays within Steam's 8000 characters with room for the watcher's "Requires MeitouClient" line, and has no double quote
/// or backslash. Otherwise the page silently keeps its old text.
/// </summary>
public sealed class WorkshopDescriptionTests
{
    /// <summary>
    /// The most the file may hold: Steam's 8000 less room for the line the watcher puts on top.
    /// </summary>
    const int MaxLength = 7950;

    [Fact]
    public void Fits_on_the_Workshop_page_with_the_watchers_line()
    {
        string text = File.ReadAllText(DescriptionPath());

        Assert.True(text.Length <= MaxLength, $"description.txt is {text.Length} characters, over {MaxLength}.");
    }

    [Fact]
    public void Holds_nothing_steamcmd_cannot_carry()
    {
        string text = File.ReadAllText(DescriptionPath());

        Assert.DoesNotContain("\"", text);
        Assert.DoesNotContain("\\", text);
    }

    /// <summary>
    /// The description file, found from the test's folder up to the repository root.
    /// </summary>
    static string DescriptionPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "docs", "workshop", "description.txt");
            if (File.Exists(path)) return path;
        }

        throw new FileNotFoundException("No docs/workshop/description.txt above " + AppContext.BaseDirectory);
    }
}
