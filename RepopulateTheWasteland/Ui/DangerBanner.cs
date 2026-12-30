using System.Diagnostics;
using System.Globalization;
using Meitou.Data.Ui;
using Meitou.Modding;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The big red warning over the screen about a baby on the ground (docs/repopulate-the-wasteland.md "Babies on the ground"): each warning new to
/// the interface (<see cref="GroundBabies.Alerts"/>) shows for <see cref="HoldSeconds"/> and fades out over <see cref="FadeSeconds"/>, a newer one
/// taking its place. A mod window of the whole screen's width that takes no clicks. Display only: host thread.
/// </summary>
public sealed class DangerBanner(Func<FamilySystem?> system, ModContext context)
{
    /// <summary>
    /// The window's id.
    /// </summary>
    public const string Window = "danger-banner";

    /// <summary>
    /// The real seconds a warning shows at full strength, and then fades over.
    /// </summary>
    const double HoldSeconds = 5, FadeSeconds = 1;

    /// <summary>
    /// The layout: a strip across the upper screen, its text in the game's banner font, centred, red, wrapped inside a margin (on one line a
    /// long warning ran off both sides of a 1600 x 900 screen), taking no clicks.
    /// </summary>
    const string Layout = """
        <MyGUI type="Layout" version="3.2.0">
          <Widget type="Widget" skin="PanelEmpty" position_real="0 0.12 1 0.22" layer="Window" name="RtwDangerRoot">
            <Property key="NeedMouse" value="false"/>
            <Widget type="TextBox" skin="TextBox" position_real="0.06 0 0.88 1" align="Stretch" name="RtwDangerText">
              <Property key="FontName" value="Kenshi_BannerTextFont"/>
              <Property key="TextAlign" value="Center"/>
              <Property key="WordWrap" value="true"/>
              <Property key="TextColour" value="0.92 0.1 0.08"/>
              <Property key="TextShadow" value="true"/>
              <Property key="NeedMouse" value="false"/>
            </Widget>
          </Widget>
        </MyGUI>
        """;

    /// <summary>
    /// The family system whose warnings were last read (another world's numbers start again).
    /// </summary>
    FamilySystem? _of;

    /// <summary>
    /// The number of the last warning shown.
    /// </summary>
    long _shown;

    /// <summary>
    /// The text of the warning showing (empty for none yet).
    /// </summary>
    string _text = "";

    /// <summary>
    /// The real time the warning showing went up.
    /// </summary>
    readonly Stopwatch _since = new();

    /// <summary>
    /// Registers the window and the frame that opens and closes it.
    /// </summary>
    public void Register()
    {
        context.AddWindow(Window, MyGuiReader.ParseLayout(Layout), Bind);
        context.AddFrame(_ => Frame());
    }

    /// <summary>
    /// Takes the newest warning not yet shown, and opens the window while one shows.
    /// </summary>
    void Frame()
    {
        var family = system();
        if (!ReferenceEquals(family, _of)) (_of, _shown) = (family, 0);

        if (family?.Nursery.Ground.Alerts is { Count: > 0 } alerts && alerts[^1].Number > _shown)
        {
            (_shown, _text) = (alerts[^1].Number, alerts[^1].Text);
            _since.Restart();
        }

        bool showing = _text.Length > 0 && _since.Elapsed.TotalSeconds < HoldSeconds + FadeSeconds;
        bool open = context.Interface.IsWindowOpen(Window);
        if (showing && !open) context.Interface.OpenWindow(Window);
        else if (!showing && open) context.Interface.CloseWindow(Window);
    }

    /// <summary>
    /// The warning's text at its fade's strength.
    /// </summary>
    void Bind(UiWindowBind bind)
    {
        double fade = Math.Clamp((HoldSeconds + FadeSeconds - _since.Elapsed.TotalSeconds) / FadeSeconds, 0, 1);
        bind.Bindings.Text["RtwDangerText"] = _text;
        bind.Bindings.Properties["RtwDangerText"] = new Dictionary<string, string> { ["WordWrap"] = "true", ["TextAlign"] = "Center" };
        bind.Bindings.Properties["RtwDangerRoot"] = new Dictionary<string, string>
        {
            ["Alpha"] = fade.ToString("0.###", CultureInfo.InvariantCulture),
            ["NeedMouse"] = "false",
        };
    }
}
