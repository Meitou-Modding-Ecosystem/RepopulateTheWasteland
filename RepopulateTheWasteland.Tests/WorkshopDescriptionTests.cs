namespace RepopulateTheWasteland.Tests;

/// <summary>
/// <c>docs/workshop/description.txt</c>, which Workshop Watcher puts on the Steam page at each upload (docs/steam-workshop.md). The watcher
/// leaves the page's description as it is when the text can't be uploaded, so these keep the file uploadable.
/// </summary>
public sealed class WorkshopDescriptionTests
{
    // Steam's limit is 8000 characters; the watcher adds a "Requires MeitouClient X or newer." line and a blank line on top.
    const int Limit = 8000 - 50;

    [Fact]
    public void Fits_Steam_with_room_for_the_Meitou_line()
    {
        string text = Description();

        Assert.True(text.Length <= Limit, $"description.txt is {text.Length} characters; keep it at {Limit} or fewer.");
    }

    [Fact]
    public void Has_no_double_quotes_or_backslashes()
    {
        string text = Description();

        Assert.DoesNotContain('"', text);
        Assert.DoesNotContain('\\', text);
    }

    static string Description() => File.ReadAllText(Path.Combine(RepoRoot(), "docs", "workshop", "description.txt")).Replace("\r", "");

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
