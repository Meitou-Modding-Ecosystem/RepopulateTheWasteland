using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The character editor's sire and birth boxes: their captions and their cycle.
/// </summary>
public sealed class EditorRolesTests
{
    /// <summary>
    /// A click goes default, yes, no, default.
    /// </summary>
    [Fact]
    public void CycleGoesDefaultYesNo()
    {
        Assert.True(EditorRoles.Next(null));
        Assert.False(EditorRoles.Next(true));
        Assert.Null(EditorRoles.Next(false));
    }

    /// <summary>
    /// The caption shows the override, else the race's answer marked as the race's.
    /// </summary>
    [Fact]
    public void CaptionShowsOverrideOrRace()
    {
        Assert.Equal("Can sire: yes", EditorRoles.Caption("Can sire", true, OffspringRole.Birth, OffspringRole.Sire));
        Assert.Equal("Can sire: no", EditorRoles.Caption("Can sire", false, OffspringRole.Sire, OffspringRole.Sire));
        Assert.Equal("Can birth: yes (race)", EditorRoles.Caption("Can birth", null, OffspringRole.Birth, OffspringRole.Birth));
        Assert.Equal("Can birth: no (race)", EditorRoles.Caption("Can birth", null, OffspringRole.Sire, OffspringRole.Birth));
        Assert.Equal("Can sire: race not registered", EditorRoles.Caption("Can sire", null, null, OffspringRole.Sire));
    }
}
