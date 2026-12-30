using Meitou.Data.Fcs;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The child look experiment (<see cref="ChildLookExperiment"/>): its file reads, the row's field parses, and a variant's sliders grow out
/// toward the character's own.
/// </summary>
public sealed class ChildLookExperimentTests
{
    /// <summary>
    /// The committed variants file reads, and every variant's bulges are ones the engine takes.
    /// </summary>
    [Fact]
    public void TheFileReads()
    {
        ChildLookExperiment.Register(new object(), Path.Combine(RepoRoot(), "RepopulateTheWasteland"));
        var (variants, error) = ChildLookExperiment.Load();

        Assert.Null(error);
        Assert.NotEmpty(variants!);
        foreach (var v in variants!.Values)
        {
            foreach (var bulge in v.Bulges) Assert.Null(bulge.ToLook(1).Problem());
        }
    }

    /// <summary>
    /// The field gives a variant and its progress, clamped; with no progress a toddler's.
    /// </summary>
    [Theory]
    [InlineData("1c", "1c", 0)]
    [InlineData(" 2a @ 0.5", "2a", 0.5)]
    [InlineData("3b@7", "3b", 1)]
    [InlineData("3b@soon", "3b", 0)]
    public void TheFieldParses(string field, string name, float progress) => Assert.Equal((name, progress), ChildLookExperiment.Parse(field));

    /// <summary>
    /// A toddler has the variant's body and face; halfway it is halfway to its own; grown it is its own. A girl's bust grows from none.
    /// </summary>
    [Fact]
    public void SlidersGrowOut()
    {
        var variant = new ChildLookExperiment.Variant { Body = new() { ["Arm bulk"] = 80 }, Face = new() { ["Eyes size"] = 40 } };

        Assert.Equal((80f, 50f, 0f), Sliders(variant, 0));
        Assert.Equal((100f, 30f, 60f), Sliders(variant, 0.5f));
        Assert.Equal((120f, 10f, 120f), Sliders(variant, 1));
    }

    /// <summary>
    /// Arm bulk, eyes size and bust of a girl with arm bulk 120, eyes size 10 and bust 120, given <paramref name="variant"/> at
    /// <paramref name="progress"/>.
    /// </summary>
    static (float Arm, float Eyes, float Bust) Sliders(ChildLookExperiment.Variant variant, float progress)
    {
        var look = new FcsRecord();
        look.Floats["Arm bulk"] = 120;
        look.Floats["Eyes size"] = 10;
        look.Floats["Breast size"] = 120;
        look.Bools["sex female"] = true;
        var changed = ChildLookExperiment.Sliders(look, variant, progress);
        return (changed.Floats["Arm bulk"], changed.Floats["Eyes size"], changed.Floats["Breast size"]);
    }

    /// <summary>
    /// A bulge for one sex is drawn only on that sex; one for neither on both.
    /// </summary>
    [Fact]
    public void BulgesGoByTheirSex()
    {
        Assert.True(new ChildLookExperiment.Bulge { Sex = "female" }.On(true));
        Assert.False(new ChildLookExperiment.Bulge { Sex = "female" }.On(false));
        Assert.True(new ChildLookExperiment.Bulge { Sex = "Male" }.On(false));
        Assert.True(new ChildLookExperiment.Bulge().On(false));
        Assert.True(new ChildLookExperiment.Bulge().On(true));
    }

    static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "RepopulateTheWasteland.slnx")) && !Directory.Exists(Path.Combine(dir, ".git")))
            dir = Path.GetDirectoryName(dir);
        return dir!;
    }
}
