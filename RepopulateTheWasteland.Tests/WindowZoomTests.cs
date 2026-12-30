using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The Family Planning Board's zoom: it grows with the player's text and their own size, never past the screen, and its buttons stop there.
/// </summary>
public sealed class WindowZoomTests
{
    static WindowZoom Of(float screenWidth, float screenHeight, float textFactor, float size) =>
        WindowZoom.Of(screenWidth, screenHeight, textFactor, size, BoardWindow.Width, BoardWindow.Height);

    [Fact]
    public void Text_drawn_at_the_design_width_on_a_1080_screen_keeps_the_design_size()
    {
        var zoom = Of(1920, 1080, 1, 1);

        Assert.Equal(1, zoom.Scale);
        Assert.Equal(100, zoom.Percent);
        Assert.True(zoom.CanShrink);
        Assert.True(zoom.CanGrow);
    }

    [Fact]
    public void Wider_text_and_the_players_size_multiply()
    {
        Assert.Equal(1.6f, Of(3840, 2160, 1.6f, 1).Scale, 3);
        Assert.Equal(1.8f, Of(3840, 2160, 1.2f, 1.5f).Scale, 3);
        Assert.Equal(1, Of(1920, 1080, 0.8f, 1).Scale);
        Assert.Equal(1.5f, Of(3000, 1620, float.NaN, 1).Scale, 3);
    }

    [Fact]
    public void The_window_never_grows_past_the_screen_and_plus_stops_there()
    {
        var zoom = Of(3322, 1314, 1.7f, 3);

        Assert.True(BoardWindow.Width * zoom.Scale <= 3322);
        Assert.True(BoardWindow.Height * zoom.Scale <= 1314);
        Assert.False(zoom.CanGrow);
        Assert.True(zoom.Percent < 300, "the size shown is what the screen holds, so − shrinks it at once");
    }

    [Fact]
    public void Minus_and_plus_stop_at_the_ends()
    {
        Assert.False(Of(1920, 1080, 1, 0.5f).CanShrink);
        Assert.Equal(WindowZoom.MinSize, WindowZoom.Stepped(WindowZoom.MinSize, -1));
        Assert.Equal(WindowZoom.MaxSize, WindowZoom.Stepped(WindowZoom.MaxSize, 1));
        Assert.Equal(110, WindowZoom.Stepped(100, 1));
    }

    [Fact]
    public void The_animation_list_and_the_furniture_panel_fit_side_by_side()
    {
        Assert.True(BoardWindow.PanelLeft >= 16 + BoardWindow.ListWidth);
        Assert.True(BoardWindow.PanelWidth >= 300);
        Assert.Equal(BoardWindow.Width - 16, BoardWindow.PanelLeft + BoardWindow.PanelWidth);
    }
}
