using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Guide;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// The in-game guide (docs/repopulate-the-wasteland.md "Guide"): the pages of <see cref="GuideText"/>, a list of them on the left and the open
/// page's text on the right. Opened by the Family planning window's Guide button, the Guide row of the mod's settings and the key action
/// "Families: guide", and once by itself in the first world the player plays with this version or later (hidden setting
/// <see cref="FamilySettings.GuideShown"/>), after any mod's What's new window. While open it holds the What's new windows' shared slot, so
/// none opens on top of it. Its X or Esc closes it. Host thread.
/// </summary>
public sealed class GuideWindow(ModContext context) : IUiExtension
{
    #region Layout

    /// <summary>
    /// The window's size in design units (<see cref="WindowZoom"/>).
    /// </summary>
    public const float Width = 980, Height = 600;

    /// <summary>
    /// The margin, the top of the lists, the page list's width, a page button's height and step, and the text's row height.
    /// </summary>
    const float Margin = 16, Top = 56, ListWidth = 220, ButtonHeight = 30, ButtonStep = 36, RowHeight = 22;

    /// <summary>
    /// The text's left edge and width.
    /// </summary>
    public const float TextLeft = Margin + ListWidth + 16, TextWidth = Width - TextLeft - Margin;

    /// <summary>
    /// The text styles' scales: page heading, setting name, body.
    /// </summary>
    const float HeadScale = 1.05f, NameScale = 0.95f, BodyScale = 0.92f;

    /// <summary>
    /// Frames a ready world is drawn before the guide may open by itself, so every What's new window has decided first.
    /// </summary>
    const int SettleFrames = 90;

    #endregion

    #region State

    /// <summary>
    /// The What's new windows' process-wide slot naming the window open (GutenStructure WhatsNew.cs <c>WhatsNewWindow.OpenSlot</c>).
    /// </summary>
    public const string OpenSlot = "meitou.whats-new.open";

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// The page shown.
    /// </summary>
    public int Page { get; private set; }

    /// <summary>
    /// Frames drawn with a ready world, up to <see cref="SettleFrames"/>.
    /// </summary>
    int _settled;

    /// <summary>
    /// The registered styles and action.
    /// </summary>
    string _window = "", _title = "", _head = "", _name = "", _text = "", _dim = "", _button = "", _active = "", _action = "";

    /// <summary>
    /// Each registered style's text scale.
    /// </summary>
    readonly Dictionary<string, float> _textScales = [];

    /// <summary>
    /// The window's zoom this frame.
    /// </summary>
    WindowZoom _zoom = new(1, 1, true, true);

    /// <summary>
    /// Nodes made this frame, for unique ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The open page's rows, and what they were laid out for (page, language, text width factor).
    /// </summary>
    (int Page, string Language, float Factor, List<GuideRow> Rows)? _laid;

    public string Id => RepopulateTheWastelandEntry.Id + ".guide";

    /// <summary>
    /// Opens guide page <paramref name="page"/> somewhere else first (the game's Tutorials window, <see cref="GuideTutorials"/>); true when it
    /// did, and this window stays closed. Null: always this window.
    /// </summary>
    public Func<int, bool>? OpenElsewhere { get; set; }

    /// <summary>
    /// Opens the guide on <paramref name="page"/>: in <see cref="OpenElsewhere"/> where it opens, else in this window.
    /// </summary>
    public void Open(int page = 0)
    {
        if (OpenElsewhere?.Invoke(page) == true) return;

        IsOpen = true;
        Page = Math.Clamp(page, 0, Math.Max(0, GuideText.Pages.Count - 1));
        AppDomain.CurrentDomain.SetData(OpenSlot, Id);
    }

    /// <summary>
    /// Opens the window, or closes it.
    /// </summary>
    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    /// <summary>
    /// Closes the window and gives back the shared slot.
    /// </summary>
    public void Close()
    {
        IsOpen = false;
        if (AppDomain.CurrentDomain.GetData(OpenSlot) as string == Id) AppDomain.CurrentDomain.SetData(OpenSlot, null);
    }

    /// <summary>
    /// Whether the guide opens by itself now: never shown before, a world ready for <see cref="SettleFrames"/> frames, and no window holding the
    /// shared slot.
    /// </summary>
    public static bool OpensItself(bool shown, int settled, object? slot) => !shown && settled >= SettleFrames && slot is null;

    /// <summary>
    /// Once a world has settled, opens the guide the first time and keeps it as shown.
    /// </summary>
    void Decide()
    {
        if (context.Tick <= 0)
        {
            _settled = 0;
            return;
        }

        if (_settled < SettleFrames) _settled++;
        if (IsOpen || !OpensItself(FamilySettings.Current.GuideShown, _settled, AppDomain.CurrentDomain.GetData(OpenSlot))) return;

        Open();
        FamilySettings.SaveGuideShown?.Invoke();
    }

    #endregion

    #region Registration

    public void Register(UiRegistration registration)
    {
        Styles(registration);
        registration.AddKeyInput(Key);
        string control = registration.RegisterControl("guide", Frame);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 31);
        FamilySettings.OpenGuideWindow = () => Open();
    }

    /// <summary>
    /// Esc closes the window.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !IsOpen) return false;

        Close();
        return true;
    }

    void Dispatch(UiActionContext action)
    {
        string[] parts = action.Argument.Split('|');
        switch (parts[0])
        {
            case "close":
                Close();
                break;
            case "page" when int.TryParse(parts[1], out int page):
                Open(page);
                break;
            case "step" when int.TryParse(parts[1], out int step):
                Open(Page + step);
                break;
        }
    }

    #endregion

    #region Frame

    /// <summary>
    /// The window this frame; first, whether it opens by itself.
    /// </summary>
    UiNode Frame(UiFrameContext frame)
    {
        Decide();
        if (!IsOpen || GuideText.Pages.Count == 0) return new UiNode("rtw-guide") { Visible = false };

        _made = 0;
        _zoom = WindowZoom.Of(frame, Width, Height, FamilySettings.Current.WindowSize / 100f);
        float width = Width * _zoom.Scale, height = Height * _zoom.Scale;
        var placement = new UiPlacement(width, height, Left: new UiLength(-width / 2, 0.5f), Top: new UiLength(-height / 2, 0.5f));
        var panel = new UiNode("rtw-guide-window") { Placement = placement, Style = _window };
        panel.Children.Add(Label(ModText.Get("Family planning guide"), Margin, 12, Width - Margin * 2 - 40, 30, _title));
        panel.Children.Add(Button("×", "close", Width - Margin - 32, 12, 32));
        PageList(panel);
        panel.Children.Add(Text(Rows(frame)));
        Paging(panel);

        var root = new UiNode("rtw-guide") { Pickable = false };
        root.Children.Add(panel);
        return root;
    }

    /// <summary>
    /// A button for each page, the open one lit.
    /// </summary>
    void PageList(UiNode panel)
    {
        for (int i = 0; i < GuideText.Pages.Count; i++)
        {
            string title = GuideText.Get(GuideText.Pages[i].Title);
            panel.Children.Add(Button(title, $"page|{i}", Margin, Top + i * ButtonStep, ListWidth, style: i == Page ? _active : null));
        }
    }

    /// <summary>
    /// The open page's rows in a scrolling view.
    /// </summary>
    UiNode Text(List<GuideRow> rows)
    {
        var view = new UiNode($"rtw-guide-text{Page}", UiNodeKind.ScrollView)
        {
            Placement = _zoom.At(TextLeft, Top, TextWidth, Height - Top - Margin - 44),
            ScrollStep = RowHeight * 2 * _zoom.Scale,
        };

        foreach (var row in rows)
        {
            string style = row.Kind switch { GuideRowKind.Heading => _head, GuideRowKind.Name => _name, _ => _text };
            float indent = row.Kind == GuideRowKind.Setting ? 16 : 0;
            view.Children.Add(Label(row.Text, indent, row.Top, TextWidth - indent - 20, RowHeight, style));
        }

        return view;
    }

    /// <summary>
    /// Previous and Next under the text, and which page this is.
    /// </summary>
    void Paging(UiNode panel)
    {
        float y = Height - Margin - 30;
        panel.Children.Add(Button(ModText.Get("Previous"), "step|-1", TextLeft, y, 110, Page > 0));
        panel.Children.Add(Label(ModText.Format("Page {1} of {2}", Page + 1, GuideText.Pages.Count), TextLeft + 124, y, 140, 30, _dim));
        panel.Children.Add(Button(ModText.Get("Next"), "step|1", TextLeft + 270, y, 110, Page < GuideText.Pages.Count - 1));
    }

    /// <summary>
    /// The open page's rows, laid out again when the page, the language or the text's width changes.
    /// </summary>
    List<GuideRow> Rows(UiFrameContext frame)
    {
        string language = Loc.Language.Code;
        float factor = WindowZoom.TextFactor(frame);
        if (_laid is { } laid && laid.Page == Page && laid.Language == language && Math.Abs(laid.Factor - factor) < 0.01f) return laid.Rows;

        var rows = Layout(GuideText.Pages[Page], GuideText.Get, ModText.Get, Measure(frame, factor));
        _laid = (Page, language, factor, rows);
        return rows;
    }

    /// <summary>
    /// How wide a text is drawn at a scale, in design units: measured, or <see cref="BoardWindow.CharWidth"/> a character where the frame can't
    /// measure.
    /// </summary>
    static Func<string, float, float> Measure(UiFrameContext frame, float factor)
    {
        if (!(factor > 0) || !float.IsFinite(factor)) return (text, scale) => text.Length * BoardWindow.CharWidth * scale;

        return (text, scale) => frame.Measure(text).X / factor * scale;
    }

    #endregion

    #region Layout

    /// <summary>
    /// <paramref name="page"/> as rows from the top of the text: its title, each paragraph wrapped to <see cref="TextWidth"/>, then each setting's
    /// name and its text, indented. <paramref name="translate"/> gives a guide text in the game's language, <paramref name="settingName"/> a
    /// setting's label, and <paramref name="measure"/> how wide a text is drawn at a scale, in design units.
    /// </summary>
    public static List<GuideRow> Layout(GuidePage page, Func<string, string> translate, Func<string, string> settingName,
        Func<string, float, float> measure)
    {
        var rows = new List<GuideRow>();
        float y = 0;
        rows.Add(new GuideRow(GuideRowKind.Heading, translate(page.Title), y));
        y += RowHeight + 10;
        foreach (string paragraph in page.Paragraphs)
        {
            y = Add(rows, GuideRowKind.Body, translate(paragraph), TextWidth - 20, BodyScale, measure, y) + 10;
        }

        foreach (var setting in page.Settings)
        {
            y = Add(rows, GuideRowKind.Name, settingName(setting.Setting), TextWidth - 20, NameScale, measure, y);
            y = Add(rows, GuideRowKind.Setting, translate(setting.Text), TextWidth - 36, BodyScale, measure, y) + 8;
        }

        return rows;
    }

    /// <summary>
    /// Adds <paramref name="text"/>'s rows of <paramref name="kind"/> from <paramref name="y"/>; returns the top of the next row.
    /// </summary>
    static float Add(List<GuideRow> rows, GuideRowKind kind, string text, float width, float scale, Func<string, float, float> measure, float y)
    {
        foreach (string row in Wrap(text, width, t => measure(t, scale)))
        {
            rows.Add(new GuideRow(kind, row, y));
            y += RowHeight;
        }

        return y;
    }

    /// <summary>
    /// <paramref name="text"/> in rows no wider than <paramref name="width"/> by <paramref name="measure"/>, broken between words, and between
    /// any two Chinese or Japanese characters (which have no spaces), never before their closing punctuation. A piece wider than a row gets one
    /// of its own.
    /// </summary>
    public static List<string> Wrap(string text, float width, Func<string, float> measure)
    {
        var rows = new List<string>();
        string row = "";
        foreach (var (piece, spaced) in Pieces(text))
        {
            string tried = row.Length == 0 ? piece : row + (spaced ? " " : "") + piece;
            if (row.Length > 0 && measure(tried) > width)
            {
                rows.Add(row);
                row = piece;
                continue;
            }

            row = tried;
        }

        if (row.Length > 0) rows.Add(row);
        return rows;
    }

    /// <summary>
    /// The pieces a row may break between, each with whether a space comes before it: words, and each Chinese or Japanese character with any
    /// closing punctuation after it.
    /// </summary>
    static IEnumerable<(string Piece, bool Spaced)> Pieces(string text)
    {
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            bool spaced = true;
            int start = 0;
            for (int i = 0; i < word.Length; i++)
            {
                if (!Wide(word[i])) continue;

                if (i > start)
                {
                    yield return (word[start..i], spaced);
                    spaced = false;
                }

                int end = i + 1;
                while (end < word.Length && Closing(word[end])) end++;
                yield return (word[i..end], spaced);
                spaced = false;
                start = end;
                i = end - 1;
            }

            if (start < word.Length) yield return (word[start..], spaced);
        }
    }

    /// <summary>
    /// A Chinese or Japanese character or full-width sign, between any two of which a row may break.
    /// </summary>
    static bool Wide(char c) => c is >= '\u3000' and <= '\u9fff' or >= '\uf900' and <= '\ufaff' or >= '\uff00' and <= '\uffef';

    /// <summary>
    /// Punctuation that never starts a row.
    /// </summary>
    static bool Closing(char c) => "、。，．！？：）」』】〕・ー々ぁぃぅぇぉっゃゅょァィゥェォッャュョ）！，．：？".Contains(c);

    #endregion

    #region Nodes

    void Styles(UiRegistration r)
    {
        _window = r.RegisterStyle("rtw-guide-window", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.97f) });
        _title = Style(r, "rtw-guide-title", TextStyle(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f));
        _head = Style(r, "rtw-guide-head", TextStyle(new Vector4(0.95f, 0.85f, 0.55f, 1), HeadScale));
        _name = Style(r, "rtw-guide-name", TextStyle(new Vector4(0.85f, 0.75f, 0.5f, 1), NameScale));
        _text = Style(r, "rtw-guide-text", TextStyle(new Vector4(0.92f, 0.92f, 0.88f, 1), BodyScale));
        _dim = Style(r, "rtw-guide-dim", TextStyle(new Vector4(0.68f, 0.68f, 0.64f, 1), 0.9f));
        _button = Style(r, "rtw-guide-button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1)));
        _active = Style(r, "rtw-guide-active", ButtonStyle(new Vector4(0.42f, 0.35f, 0.22f, 1)));
        _action = r.RegisterAction("rtw-guide-act", Dispatch);
    }

    string Style(UiRegistration r, string name, UiStyle style)
    {
        string key = r.RegisterStyle(name, style);
        _textScales[key] = style.TextScale;
        return key;
    }

    float? TextScale(string style) => _zoom.Size == 1 ? null : _textScales.GetValueOrDefault(style, 1) * _zoom.Size;

    static UiStyle TextStyle(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    static UiStyle ButtonStyle(Vector4 background) => new()
    {
        Background = background,
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Disabled = new Vector4(0.14f, 0.13f, 0.12f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
        TextScale = 0.9f,
    };

    UiNode Label(string text, float x, float y, float w, float h, string style) => new($"rtw-guide-l{_made++}", UiNodeKind.Label)
    {
        Placement = _zoom.At(x, y, w, h),
        Text = text,
        Style = style,
        TextScale = TextScale(style),
        Pickable = false,
    };

    UiNode Button(string text, string argument, float x, float y, float w, bool enabled = true, string? style = null) =>
        new($"rtw-guide-b{_made++}", UiNodeKind.Button)
        {
            Placement = _zoom.At(x, y, w, ButtonHeight),
            Text = text,
            Style = style ?? _button,
            TextScale = TextScale(style ?? _button),
            Action = _action,
            Argument = argument,
            Enabled = enabled,
        };

    #endregion
}

/// <summary>
/// What a row of the guide's text is.
/// </summary>
public enum GuideRowKind
{
    /// <summary>
    /// The page's title.
    /// </summary>
    Heading,

    /// <summary>
    /// A paragraph's row.
    /// </summary>
    Body,

    /// <summary>
    /// A setting's name.
    /// </summary>
    Name,

    /// <summary>
    /// A row of what a setting does, indented under its name.
    /// </summary>
    Setting,
}

/// <summary>
/// One row of the guide's text: its kind, text and top in design units from the top of the text.
/// </summary>
public sealed record GuideRow(GuideRowKind Kind, string Text, float Top);
