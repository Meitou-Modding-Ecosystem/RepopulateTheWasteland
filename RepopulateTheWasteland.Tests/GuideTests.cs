using System.Reflection;
using System.Text.Json;
using Meitou.Modding;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Guide;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The in-game guide: its pages name real settings and pages, every language translates all of it in the player text style, its rows wrap
/// inside the window, and it opens by itself only once, after any What's new window.
/// </summary>
public sealed class GuideTests
{
    static readonly string LocaleFolder = Path.Combine(BoardTests.Root(), "RepopulateTheWasteland", "Guide", "Locale");

    /// <summary>
    /// A width per character, standing in for the game's measure.
    /// </summary>
    static float Measure(string text) => text.Sum(c => c >= '\u1100' ? 16f : 8f);

    [Fact]
    public void Every_page_has_a_title_and_text()
    {
        Assert.NotEmpty(GuideText.Pages);
        foreach (var page in GuideText.Pages)
        {
            Assert.False(string.IsNullOrWhiteSpace(page.Title));
            Assert.True(page.Paragraphs.Count > 0 || page.Settings.Count > 0, page.Title);
        }
    }

    /// <summary>
    /// The settings page names each setting by its label on the Settings screen, so a renamed or removed setting fails here.
    /// </summary>
    [Fact]
    public void Every_setting_the_guide_names_is_a_setting_of_the_mod()
    {
        var labels = typeof(FamilySettings).GetProperties()
            .Select(p => p.GetCustomAttribute<SettingAttribute>()?.Label)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var named = GuideText.Pages.SelectMany(p => p.Settings).Select(s => s.Setting).ToList();

        Assert.NotEmpty(named);
        Assert.All(named, label => Assert.Contains(label, labels));
        Assert.Contains("Guide", labels);
    }

    /// <summary>
    /// The board's Guide button opens a page that exists for every tab.
    /// </summary>
    [Fact]
    public void Each_board_tab_opens_a_page_of_the_guide()
    {
        var titles = GuideText.Pages.Select(p => p.Title).ToList();
        foreach (var tab in Enum.GetValues<BoardWindow.Tab>())
        {
            string title = BoardWindow.GuidePage(tab);
            Assert.Contains(title, titles);
            Assert.Equal(titles.IndexOf(title), GuideText.IndexOf(title));
        }
    }

    [Fact]
    public void Every_language_translates_every_text_and_nothing_else()
    {
        var texts = GuideText.Texts().ToHashSet(StringComparer.Ordinal);
        var files = Directory.GetFiles(LocaleFolder, "*.json").Select(Path.GetFileNameWithoutExtension).Order().ToList();

        Assert.Equal(GutenStructure.Localisation.ModText.Languages.Order(), files);
        foreach (string code in files.OfType<string>())
        {
            var catalogue = Read(code);
            var missing = texts.Where(t => !catalogue.ContainsKey(t)).Take(3).ToList();
            var stale = catalogue.Keys.Where(k => !texts.Contains(k)).Take(3).ToList();
            Assert.True(missing.Count == 0, $"{code} lacks: {string.Join(" | ", missing)}");
            Assert.True(stale.Count == 0, $"{code} translates texts the guide no longer has: {string.Join(" | ", stale)}");
            Assert.Equal(catalogue.Count, GuideText.Catalogue(code).Count);
        }
    }

    /// <summary>
    /// No text is blank or has a dash or a semicolon (the mod's player text style).
    /// </summary>
    [Fact]
    public void Texts_follow_the_player_text_style()
    {
        var all = GuideText.Texts().Select(t => ("en", t))
            .Concat(Directory.GetFiles(LocaleFolder, "*.json").SelectMany(f => Read(Path.GetFileNameWithoutExtension(f)).Values
                .Select(v => (Path.GetFileNameWithoutExtension(f), v))));
        var bad = all.Where(p => p.Item2.Trim().Length == 0 || p.Item2.IndexOfAny(['\u2013', '\u2014', ';', '\uff1b']) >= 0).Take(5).ToList();

        Assert.True(bad.Count == 0, string.Join(" | ", bad));
    }

    [Fact]
    public void A_text_without_a_translation_shows_in_English()
    {
        Assert.Equal("Not in the guide.", GuideText.Lookup("de_DE", "Not in the guide."));
        Assert.Empty(GuideText.Catalogue("en_GB"));
        Assert.NotEqual(GuideText.Pages[0].Title, GuideText.Lookup("de_AT", GuideText.Pages[0].Title));
    }

    [Theory]
    [InlineData("A pair gains at most one bond day each game day, and a bond never fades.")]
    [InlineData("一对人每个游戏日最多获得一天羁绊，羁绊永不消退。陌生人会变成友好，然后亲近。")]
    [InlineData("二人が得られる絆の日数は1日に最大1日で、絆が薄れることはありません。")]
    public void Wrapped_rows_fit_and_keep_every_character(string text)
    {
        var rows = GuideWindow.Wrap(text, 160, Measure);

        Assert.True(rows.Count > 1);
        Assert.All(rows, row => Assert.True(Measure(row) <= 160, row));
        Assert.Equal(text.Replace(" ", ""), string.Concat(rows).Replace(" ", ""));
        Assert.All(rows.Skip(1), row => Assert.False("、。，！？：）".Contains(row[0]), row));
    }

    [Fact]
    public void Words_are_never_broken()
    {
        var rows = GuideWindow.Wrap("Research Family Planning at any research bench first.", 100, Measure);

        Assert.All(rows, row => Assert.All(row.Split(' '), word => Assert.Contains(word, "Research Family Planning at any research bench first.".Split(' '))));
    }

    /// <summary>
    /// Every page lays out in every language: rows go down the page and each fits the text's width.
    /// </summary>
    [Fact]
    public void Every_page_lays_out_in_every_language_within_the_window()
    {
        foreach (string code in GutenStructure.Localisation.ModText.Languages.Prepend("en_GB"))
        {
            foreach (var page in GuideText.Pages)
            {
                var rows = GuideWindow.Layout(page, t => GuideText.Lookup(code, t), s => s, (t, scale) => Measure(t) * scale);

                Assert.Equal(GuideRowKind.Heading, rows[0].Kind);
                Assert.True(rows.Zip(rows.Skip(1)).All(p => p.Second.Top > p.First.Top), $"{code} {page.Title}");
                Assert.All(rows, r => Assert.True(Measure(r.Text) * (r.Kind switch { GuideRowKind.Heading => 1.05f, GuideRowKind.Name => 0.95f, _ => 0.92f }) <= GuideWindow.TextWidth,
                    $"{code}: {r.Text}"));
            }
        }
    }

    [Fact]
    public void The_guide_opens_by_itself_once_after_the_world_settles_and_any_whats_new_window()
    {
        Assert.False(GuideWindow.OpensItself(shown: false, settled: 10, slot: null));
        Assert.True(GuideWindow.OpensItself(shown: false, settled: 90, slot: null));
        Assert.False(GuideWindow.OpensItself(shown: true, settled: 90, slot: null));
        Assert.False(GuideWindow.OpensItself(shown: false, settled: 90, slot: "another.mod"));
    }

    [Fact]
    public void The_shown_mark_is_a_hidden_setting_off_at_first()
    {
        var shown = typeof(FamilySettings).GetProperty(nameof(FamilySettings.GuideShown))!.GetCustomAttribute<SettingAttribute>()!;

        Assert.False(new FamilySettings().GuideShown);
        Assert.Equal(nameof(FamilySettings.HideSeenVersion), shown.VisibleWhen);
    }

    [Fact]
    public void Each_guide_page_is_a_tutorial_of_its_paragraphs_then_its_settings_four_to_a_page()
    {
        var tutorials = GuideTutorials.Build("en_GB");

        Assert.Equal(GuideText.Pages.Count, tutorials.Count);
        for (int i = 0; i < tutorials.Count; i++)
        {
            var page = GuideText.Pages[i];
            int settingPages = (page.Settings.Count + GuideTutorials.SettingsPerPage - 1) / GuideTutorials.SettingsPerPage;
            Assert.Equal("Families: " + page.Title, tutorials[i].Title);
            Assert.Equal(page.Paragraphs.Count + settingPages, tutorials[i].Pages.Count);
            Assert.All(tutorials[i].Pages, text => Assert.False(string.IsNullOrWhiteSpace(text)));
            Assert.All(page.Settings, s => Assert.Contains(tutorials[i].Pages, text => text.StartsWith(s.Setting + "\n", StringComparison.Ordinal)
                || text.Contains("\n\n" + s.Setting + "\n", StringComparison.Ordinal)));
        }
    }

    public static TheoryData<string> Languages() => [.. GutenStructure.Localisation.ModText.Languages];

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_tutorial_text_has_its_translation(string code)
    {
        var english = GuideTutorials.Build("en_GB");
        var shown = GuideTutorials.Build(code);
        var translations = GuideTutorials.Translations(english, shown);

        Assert.Equal(english.Select(t => t.Pages.Count), shown.Select(t => t.Pages.Count));
        for (int i = 0; i < english.Count; i++)
        {
            Assert.Equal(shown[i].Title, translations[english[i].Title]);
            for (int k = 0; k < english[i].Pages.Count; k++) Assert.Equal(shown[i].Pages[k], translations[english[i].Pages[k]]);
        }
    }

    [Fact]
    public void English_needs_no_tutorial_translations()
    {
        var english = GuideTutorials.Build("en_GB");

        Assert.Empty(GuideTutorials.Translations(english, english));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void The_guide_window_stays_closed_where_the_tutorials_window_opens(bool elsewhere, bool open)
    {
        var window = new GuideWindow(null!) { OpenElsewhere = _ => elsewhere };

        window.Open(2);
        Assert.Equal(open, window.IsOpen);
        window.Close();
    }

    static Dictionary<string, string> Read(string? code) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(LocaleFolder, code + ".json"))) ?? [];
}
