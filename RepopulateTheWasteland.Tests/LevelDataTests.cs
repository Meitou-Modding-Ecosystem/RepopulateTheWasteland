using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The mod's level data (docs/level-data.md): every file in <c>leveldata/</c> is one the game's loader reads, and reads.
/// </summary>
public sealed class LevelDataTests
{
    /// <summary>
    /// The committed level data has no problem.
    /// </summary>
    [Fact]
    public void The_committed_level_data_loads()
    {
        string folder = Path.Combine(RepoRoot(), "RepopulateTheWasteland", "leveldata");

        Assert.Empty(Problems(folder));
    }

    /// <summary>
    /// The check finds a file the loader would skip by its name and one it can't read, and passes a zone and a level file it reads.
    /// </summary>
    [Fact]
    public void The_check_finds_skipped_and_broken_files()
    {
        string folder = Directory.CreateTempSubdirectory("rtw-leveldata").FullName;
        try
        {
            FcsWriter.WriteFile(new FcsFile(), Path.Combine(folder, "zone.12.34.zone"));
            FcsWriter.WriteFile(new FcsFile(), Path.Combine(folder, WorldLevelData.LevelFileName));
            File.WriteAllText(Path.Combine(folder, "zone_12_35.zone"), "");
            File.WriteAllText(Path.Combine(folder, "zone.12.36.zone"), "not a zone");

            var problems = Problems(folder);

            Assert.Equal(2, problems.Count);
            Assert.Contains(problems, p => p.Contains("zone_12_35.zone", StringComparison.Ordinal));
            Assert.Contains(problems, p => p.Contains("zone.12.36.zone", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    /// What is wrong with a level data folder, one line per file: a name the loader skips (it reads <c>zone.X.Y.zone</c>, the level file and
    /// the interiors file) or content it can't read. None for a missing folder.
    /// </summary>
    static List<string> Problems(string folder)
    {
        var problems = new List<string>();
        if (!Directory.Exists(folder)) return problems;

        foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (!Read(path)) problems.Add($"{path}: not read by the game");
            else if (!LoaderReads(folder, path)) problems.Add($"{path}: the loader skips this name");
        }

        return problems;
    }

    /// <summary>
    /// Whether the loader opens this file: a zone file or the level or interiors file, straight in the folder.
    /// </summary>
    static bool LoaderReads(string folder, string path)
    {
        if (Path.GetDirectoryName(path) != folder) return false;

        string name = Path.GetFileName(path);
        return ZoneCoordinate.TryParseFileName(name, out _)
            || name == WorldLevelData.LevelFileName
            || name == WorldLevelData.InteriorsFileName;
    }

    /// <summary>
    /// Whether the file decodes as level data. A file that isn't a zone or level file by name is not read as one.
    /// </summary>
    static bool Read(string path)
    {
        if (!path.EndsWith(".zone", StringComparison.Ordinal) && !path.EndsWith(".level", StringComparison.Ordinal)) return true;

        try
        {
            LevelFile.Read(File.ReadAllBytes(path));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland.slnx"))) dir = dir.Parent;
        return dir!.FullName;
    }
}
