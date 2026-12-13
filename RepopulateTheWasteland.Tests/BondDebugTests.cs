using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The bonds' debug row: its field and how it finds the squadmate.
/// </summary>
public sealed class BondDebugTests
{
    /// <summary>
    /// The points come first or last; a name may have spaces; no number, 0 or no name is refused.
    /// </summary>
    [Theory]
    [InlineData("3 Ana", 3, "Ana")]
    [InlineData("Ana 3", 3, "Ana")]
    [InlineData("  5   Big Joe ", 5, "Big Joe")]
    [InlineData("-2 Bo", -2, "Bo")]
    public void ParsesPointsAndName(string field, int points, string name) => Assert.Equal((points, name), BondDebug.Parse(field));

    [Theory]
    [InlineData("")]
    [InlineData("3")]
    [InlineData("Ana Bo")]
    [InlineData("0 Ana")]
    public void RefusesBadFields(string field) => Assert.Null(BondDebug.Parse(field));

    /// <summary>
    /// The first squadmate by squad order with the name wins, ignoring case, never the character itself.
    /// </summary>
    [Fact]
    public void TakesTheFirstByName()
    {
        var who = new CharacterId(1, 0);
        var first = new CharacterId(2, 0);
        var second = new CharacterId(3, 0);
        (CharacterId, string)[] squad = [(who, "Ana"), (first, "Bo"), (second, "Bo")];

        Assert.Equal(first, BondDebug.FirstNamed(squad, who, "bo"));
        Assert.Null(BondDebug.FirstNamed(squad, who, "Ana"));
        Assert.Null(BondDebug.FirstNamed(squad, who, "Cy"));
    }
}
