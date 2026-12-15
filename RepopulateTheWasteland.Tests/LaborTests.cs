using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Labor's length in ticks, the notice's flashing and its wording, and the setting's default.
/// </summary>
public sealed class LaborTests
{
    /// <summary>
    /// A minute at 30 ticks a second is 1800 ticks; none or a broken tick length is no labor.
    /// </summary>
    [Fact]
    public void LastsTheSecondsInTicks()
    {
        Assert.Equal(1800, Labor.Ticks(60, 1f / 30));
        Assert.Equal(0, Labor.Ticks(0, 1f / 30));
        Assert.Equal(0, Labor.Ticks(60, 0));
    }

    /// <summary>
    /// The notice shows for the lit part of each second and hides for the rest, also on a negative clock.
    /// </summary>
    [Fact]
    public void FlashesEachSecond()
    {
        Assert.True(Labor.Lit(0));
        Assert.True(Labor.Lit(Labor.LitMs - 1));
        Assert.False(Labor.Lit(Labor.LitMs));
        Assert.False(Labor.Lit(Labor.FlashMs - 1));
        Assert.True(Labor.Lit(Labor.FlashMs * 7 + 10));
        Assert.False(Labor.Lit(-1));
    }

    /// <summary>
    /// One name, two and three, and nobody.
    /// </summary>
    [Fact]
    public void NamesEveryoneInLabor()
    {
        Assert.Equal("", Labor.Notice([]));
        Assert.Equal("Miu is going into labor!", Labor.Notice(["Miu"]));
        Assert.Equal("Miu and Ana are going into labor!", Labor.Notice(["Miu", "Ana"]));
        Assert.Equal("Miu, Ana and Ruka are going into labor!", Labor.Notice(["Miu", "Ana", "Ruka"]));
    }

    /// <summary>
    /// Labor lasts about a minute by default, and the knock-out that keeps the carrier down outlasts it.
    /// </summary>
    [Fact]
    public void LastsAMinuteByDefault()
    {
        Assert.Equal(60, new FamilySettings().LaborSeconds);
        Assert.True(Labor.KoMargin > 0);
    }
}
