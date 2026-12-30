using Meitou.Game.Ui;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The Family Planning Board's zoom for one frame (docs/repopulate-the-wasteland.md "Board menu"): screen pixels per design unit, the player's
/// size it shows at, and whether − and + can change it. The window grows with the player's text (the engine draws text at the screen's size,
/// never under its least size, while a window's places are pixels), times the player's own size (the − and + buttons), and never past the
/// screen. The same rule as the Storage mod's Manage storehouse window.
/// </summary>
/// <param name="Scale">Screen pixels per design unit.</param>
/// <param name="Size">The player's size the window shows at (1: 100%): their chosen one, or less where the screen holds no more.</param>
/// <param name="CanShrink">Whether − makes it smaller.</param>
/// <param name="CanGrow">Whether + makes it larger: below the largest size and not yet filling the screen.</param>
public readonly record struct WindowZoom(float Scale, float Size, bool CanShrink, bool CanGrow)
{
    /// <summary>
    /// The smallest, default and largest player's size, and the step of − and +, percent.
    /// </summary>
    public const int MinSize = 50, DefaultSize = 100, MaxSize = 300, Step = 10;

    /// <summary>
    /// The most the text can widen the window by itself.
    /// </summary>
    const float MaxTextFactor = 4;

    /// <summary>
    /// The share of the screen's width and height the window may fill.
    /// </summary>
    const float ScreenShare = 0.98f;

    /// <summary>
    /// A sentence of everyday text, measured to tell how wide the player's text is drawn.
    /// </summary>
    const string Sample = "Click to choose which animations this couple lies together with.";

    /// <summary>
    /// How much wider the text is drawn than the board's design reckons (<see cref="BoardWindow.CharWidth"/>); 0 while it cannot be measured.
    /// </summary>
    public static float TextFactor(UiFrameContext frame) => frame.Measure(Sample).X / (Sample.Length * BoardWindow.CharWidth);

    /// <summary>
    /// The zoom this frame of a window <paramref name="width"/> by <paramref name="height"/> design units at the player's size
    /// <paramref name="size"/> (1: 100%), from the frame's screen and measured text.
    /// </summary>
    public static WindowZoom Of(UiFrameContext frame, float width, float height, float size) =>
        Of(frame.Viewport.Width, frame.Viewport.Height, TextFactor(frame), size, width, height);

    /// <summary>
    /// The zoom on a <paramref name="screenWidth"/> by <paramref name="screenHeight"/> pixel screen of a window <paramref name="width"/> by
    /// <paramref name="height"/> design units, for text drawn <paramref name="textFactor"/> times as wide as the design reckons (0 or not
    /// finite: not measured, then the screen's height over 1080 stands in) and the player's size <paramref name="size"/> (1: 100%).
    /// </summary>
    public static WindowZoom Of(float screenWidth, float screenHeight, float textFactor, float size, float width, float height)
    {
        float auto = textFactor > 0 && float.IsFinite(textFactor) ? textFactor : screenHeight / 1080;
        auto = Math.Clamp(float.IsFinite(auto) ? auto : 1, 1, MaxTextFactor);
        size = Math.Clamp(float.IsFinite(size) ? size : 1, MinSize / 100f, MaxSize / 100f);
        float fit = screenWidth > 0 && screenHeight > 0
            ? Math.Min(screenWidth * ScreenShare / width, screenHeight * ScreenShare / height)
            : float.PositiveInfinity;
        float wanted = auto * size;
        float scale = Math.Min(wanted, fit);
        return new WindowZoom(scale, scale / auto, size * 100 > MinSize + 0.5f, wanted < fit * 0.999f && size * 100 < MaxSize - 0.5f);
    }

    /// <summary>
    /// A place of <paramref name="width"/> by <paramref name="height"/> design units at <paramref name="left"/>, <paramref name="top"/>, in screen
    /// pixels at <see cref="Scale"/>.
    /// </summary>
    public UiPlacement At(float left, float top, float width, float height) =>
        new(width * Scale, height * Scale, Left: left * Scale, Top: top * Scale);

    /// <summary>
    /// The player's size, percent, as the window shows it: a whole step.
    /// </summary>
    public int Percent => Math.Clamp((int)MathF.Round(Size * 100 / Step) * Step, MinSize, MaxSize);

    /// <summary>
    /// The size one press of − (<paramref name="steps"/> -1) or + (1) gives from <paramref name="percent"/>, within <see cref="MinSize"/> and
    /// <see cref="MaxSize"/>.
    /// </summary>
    public static int Stepped(int percent, int steps) => Math.Clamp(percent + steps * Step, MinSize, MaxSize);
}
