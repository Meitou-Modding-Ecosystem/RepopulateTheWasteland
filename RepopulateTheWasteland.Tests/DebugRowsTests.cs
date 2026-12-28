using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The F10 debug rows for pregnancies and children.
/// </summary>
public sealed class DebugRowsTests
{
    /// <summary>
    /// The field gives the days; empty, unreadable or not positive gives one day.
    /// </summary>
    [Theory]
    [InlineData("3", 3)]
    [InlineData("0.5", 0.5)]
    [InlineData("", 1)]
    [InlineData("soon", 1)]
    [InlineData("-2", 1)]
    public void FieldGivesTheDays(string field, double days) => Assert.Equal(days, DebugRows.Days(field));

    /// <summary>
    /// Advancing moves the conception back by the days; a birth makes the pregnancy due now, by the usual rule for due.
    /// </summary>
    [Fact]
    public void MovesThePregnancy()
    {
        Assert.Equal(100 - 72, FamilySystem.Moved(100, DebugAction.Advance, 3, 500, 18));

        double conceived = FamilySystem.Moved(100, DebugAction.Birth, 0, 500, 18);
        Assert.True(Stages.Due(conceived, 500, 18));
        Assert.False(Stages.Due(conceived, 499, 18));
        Assert.Equal(5, Stages.DaysLeft(FamilySystem.Moved(500, DebugAction.Advance, 13, 500, 18), 500, 18));
    }
}
