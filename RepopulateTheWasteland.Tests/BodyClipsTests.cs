using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A couple's clips play only when both bodies have them; the board names the first that doesn't.
/// </summary>
public sealed class BodyClipsTests
{
    /// <summary>
    /// Both bodies have their clip: nothing is missing.
    /// </summary>
    [Fact]
    public void BothPlay()
    {
        Assert.Null(BodyClips.Missing([("Miu", "kr_big_spoon", true), ("Holy Servant", "kr_little_spoon", true)]));
    }

    /// <summary>
    /// A body without its clip is named with the clip, the first one when both lack theirs.
    /// </summary>
    [Fact]
    public void NamesTheFirstBodyWithoutItsClip()
    {
        Assert.Equal("Holy Servant's body has no kr_little_spoon clip",
            BodyClips.Missing([("Miu", "kr_big_spoon", true), ("Holy Servant", "kr_little_spoon", false)]));
        Assert.Equal("Miu's body has no kr_big_spoon clip",
            BodyClips.Missing([("Miu", "kr_big_spoon", false), ("Holy Servant", "kr_little_spoon", false)]));
    }
}
