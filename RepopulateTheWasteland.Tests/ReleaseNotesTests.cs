namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The release workflow's notes tell players which Meitou versions the mod supports, worded from meitou.json's gameVersion.
/// </summary>
public sealed class ReleaseNotesTests
{
    [Fact]
    public void The_release_notes_name_the_supported_Meitou_versions()
    {
        var workflow = File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "release.yml"));

        Assert.Contains("\"$MOD_FOLDER/meitou.json\"", workflow);
        Assert.Contains(".get(\"gameVersion\")", workflow);
        Assert.Contains("echo \"$supported\"", workflow);
    }

    /// <summary>
    /// The repository's root: the nearest folder above the test binaries that holds .github.
    /// </summary>
    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, ".github"))) folder = folder.Parent;

        return folder?.FullName ?? throw new DirectoryNotFoundException(".github not found above the tests");
    }
}
