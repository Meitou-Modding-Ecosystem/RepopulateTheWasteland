using System.Collections.Frozen;
using System.Reflection;
using Meitou.Game.Ui;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The My Lineage screen (docs/repopulate-the-wasteland.md "My Lineage"): the family graph, the tree's layout with several partners, folded
/// branches per viewer and their save, other mods' titles, and the window's zoom.
/// </summary>
public sealed class LineageTests
{
    static LastingId L(ulong value) => new(value);

    static LineagePerson P(ulong id, bool alive = true) => new(L(id), new CharacterId((int)id, 1), $"Person {id}", alive);

    static LineageLink Child(ulong child, ulong birth, ulong other, double born = 0) => new(L(child), L(birth), L(other), born);

    static readonly IReadOnlySet<LastingId> None = FrozenSet<LastingId>.Empty;

    /// <summary>
    /// Founder 1 with three partners (2, 3, 4): children 10, 11 by 2, child 12 by 3, child 13 by 4; 10 has child 20 with 30 (married in); 11 and
    /// 13 (half siblings) have child 21 together.
    /// </summary>
    static LineageGraph Family()
    {
        ulong[] people = [1, 2, 3, 4, 10, 11, 12, 13, 20, 21, 30];
        LineageLink[] links =
        [
            Child(10, 2, 1, 1), Child(11, 2, 1, 2), Child(12, 3, 1, 3), Child(13, 4, 1, 4),
            Child(20, 30, 10, 5), Child(21, 11, 13, 6),
        ];
        return new LineageGraph(people.Select(id => P(id, id != 2)), links);
    }

    #region Graph

    [Fact]
    public void The_family_reaches_every_relative_by_birth_and_no_one_else()
    {
        var graph = new LineageGraph([P(1), P(2), P(3), P(50), P(51)], [Child(3, 1, 2), Child(51, 50, 0)]);

        Assert.Equal((ulong[])[1, 2, 3], graph.Family(L(3)).Select(id => id.Value).Order());
        Assert.Equal((ulong[])[50, 51], graph.Family(L(50)).Select(id => id.Value).Order());
        Assert.Equal(L(2), graph.OtherParentOf(L(3), L(1)));
        Assert.Equal(LastingId.None, graph.OtherParentOf(L(51), L(50)));
        Assert.True(graph.IsAncestor(L(1), L(3)));
        Assert.False(graph.IsAncestor(L(3), L(1)));
    }

    [Fact]
    public void A_parent_a_link_names_with_no_person_is_added_unnamed()
    {
        var graph = new LineageGraph([P(3)], [Child(3, 7, 0)]);

        Assert.True(graph.People.ContainsKey(L(7)));
        Assert.Equal("", graph.People[L(7)].Name);
        Assert.False(graph.People[L(7)].Alive);
    }

    #endregion

    #region Layout

    [Fact]
    public void Everyone_in_the_tree_shows_exactly_once()
    {
        var graph = Family();
        var layout = LineageLayout.Of(graph, L(20), None);

        var shown = layout.Cards.Select(c => c.Person.Value).ToList();
        Assert.Equal(shown.Distinct().Count(), shown.Count);
        Assert.Equal(graph.Family(L(20)).Select(id => id.Value).Order(), shown.Order());
    }

    [Fact]
    public void A_parent_with_several_partners_has_each_beside_them_and_each_groups_children_under_them()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        var founder = layout.CardOf(L(1))!;
        var partners = layout.Cards.Where(c => c.Partner && c.Y == founder.Y).Select(c => c.Person.Value).ToList();
        Assert.Equal((ulong[])[2, 3, 4], partners.Order());
        // The shared person stands between their partners: the first on the left, the second on the right, the third further left.
        Assert.True(layout.CardOf(L(2))!.X < founder.X);
        Assert.True(layout.CardOf(L(3))!.X > founder.X);
        Assert.True(layout.CardOf(L(4))!.X < layout.CardOf(L(2))!.X);

        // Each child of the founder sits a row lower.
        Assert.All((ulong[])[10, 11, 12, 13], c => Assert.Equal(founder.Y + LineageLayout.RowHeight, layout.CardOf(L(c))!.Y));
    }

    [Fact]
    public void A_child_of_two_relatives_shows_once_with_a_note_for_the_other_parent()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        var child = layout.CardOf(L(21))!;
        Assert.False(child.Partner);
        Assert.Single(layout.Tags, t => t.Partner == L(13) || t.Partner == L(11));
    }

    [Fact]
    public void A_partner_married_into_the_tree_stands_beside_their_partner()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        var spouse = layout.CardOf(L(30))!;
        Assert.True(spouse.Partner);
        Assert.Equal(layout.CardOf(L(10))!.Y, spouse.Y);
    }

    [Fact]
    public void No_two_portraits_of_a_row_overlap()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        foreach (var row in layout.Cards.GroupBy(c => c.Y))
        {
            var xs = row.Select(c => c.X).Order().ToList();
            for (int i = 1; i < xs.Count; i++) Assert.True(xs[i] - xs[i - 1] >= LineageLayout.CardWidth, $"row {row.Key}: {xs[i - 1]} and {xs[i]}");
        }

        Assert.All(layout.Cards, c => Assert.InRange(c.X + LineageLayout.CardWidth, 0, layout.Width));
        Assert.All(layout.Cards, c => Assert.InRange(c.Y + LineageLayout.CardHeight, 0, layout.Height));
    }

    [Fact]
    public void Folding_a_branch_hides_everyone_under_it_and_keeps_its_button()
    {
        var open = LineageLayout.Of(Family(), L(1), None);
        var folded = LineageLayout.Of(Family(), L(1), new HashSet<LastingId> { L(10) });

        Assert.NotNull(folded.CardOf(L(10)));
        Assert.True(folded.CardOf(L(10))!.Collapsed);
        Assert.True(folded.CardOf(L(10))!.HasBranch);
        Assert.Null(folded.CardOf(L(20)));
        Assert.NotNull(open.CardOf(L(20)));
        Assert.Equal(open.Cards.Count - 1, folded.Cards.Count);
    }

    [Fact]
    public void Folding_the_founder_leaves_the_founder_partners_and_couple_lines()
    {
        var layout = LineageLayout.Of(Family(), L(1), new HashSet<LastingId> { L(1) });

        Assert.Equal((ulong[])[1, 2, 3, 4], layout.Cards.Select(c => c.Person.Value).Order());
        Assert.Equal(3, layout.Lines.Count(l => l.Y1 == l.Y2));
        Assert.All(layout.Lines, l => Assert.True(Math.Max(l.Y1, l.Y2) < LineageLayout.Margin + LineageLayout.RowHeight - 20));
        Assert.Empty(layout.Tags);
    }

    [Fact]
    public void A_couple_from_two_branches_side_by_side_keeps_its_couple_line_when_folded()
    {
        // 10 (child of 1 and 2) and 11 (child of 5 and 6) have 20: their cards stand next to each other in one row, under different parents.
        var graph = new LineageGraph([P(1), P(2), P(5), P(6), P(10), P(11), P(20)], [Child(10, 2, 1), Child(11, 6, 5), Child(20, 11, 10)]);

        foreach (var folds in new[] { new HashSet<LastingId>(), new HashSet<LastingId> { L(10) }, new HashSet<LastingId> { L(11) } })
        {
            var layout = LineageLayout.Of(graph, L(20), folds);
            var (left, right) = (layout.CardOf(L(10))!, layout.CardOf(L(11))!);
            float y = left.Y + LineageLayout.PortraitTop + LineageLayout.PortraitSize / 2;

            Assert.Contains(layout.Lines, l => l.Y1 == y && l.Y2 == y && l.X1 == left.X + LineageLayout.CardWidth && l.X2 == right.X);
            Assert.Empty(layout.Tags);
        }
    }

    [Fact]
    public void A_character_with_no_family_is_a_tree_of_one()
    {
        var layout = LineageLayout.Of(LineageGraph.Empty, L(99), None);

        var card = Assert.Single(layout.Cards);
        Assert.Equal(L(99), card.Person);
        Assert.False(card.HasBranch);
    }

    [Fact]
    public void Lines_join_each_child_to_the_row_above()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        foreach (var card in layout.Cards.Where(c => !c.Partner && c.Person != L(1)))
        {
            float centre = card.X + LineageLayout.CardWidth / 2;
            Assert.Contains(layout.Lines, l => l.X1 == centre && l.X2 == centre && l.Y2 == card.Y);
        }
    }

    [Fact]
    public void A_couple_line_joins_each_partner_to_the_person_and_their_children_drop_from_its_middle()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);
        var founder = layout.CardOf(L(1))!;

        // Next to the founder: straight across the gap at the portraits' middle, the children's line dropping from its middle.
        foreach (ulong partner in (ulong[])[2, 3])
        {
            var card = layout.CardOf(L(partner))!;
            float y = founder.Y + LineageLayout.PortraitTop + LineageLayout.PortraitSize / 2;
            float from = Math.Min(card.X, founder.X) + LineageLayout.CardWidth, to = Math.Max(card.X, founder.X);
            Assert.Contains(layout.Lines, l => l.Y1 == y && l.Y2 == y && l.X1 == from && l.X2 == to);
            Assert.Contains(layout.Lines, l => l.X1 == (from + to) / 2 && l.X2 == l.X1 && l.Y1 == y && l.Y2 > y);
            Assert.Contains(layout.Tags, t => t.Partner == L(partner));
        }

        // Further out: a line over the cards, down into the partner's card, the children's line dropping through the gap beside the partner.
        var outer = layout.CardOf(L(4))!;
        float centre = outer.X + LineageLayout.CardWidth / 2;
        Assert.Contains(layout.Lines, l => l.X1 == centre && l.X2 == centre && l.Y2 == outer.Y && l.Y1 < l.Y2);
        float gap = outer.X + LineageLayout.CardWidth + LineageLayout.CoupleGap / 2;
        Assert.Contains(layout.Lines, l => l.X1 == gap && l.X2 == gap && l.Y1 < outer.Y && l.Y2 > outer.Y + LineageLayout.CardHeight);
    }

    [Fact]
    public void Siblings_are_never_joined_side_by_side_at_card_height()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);
        var row = layout.Cards.Where(c => c.Y == layout.CardOf(L(10))!.Y).ToList();
        float y = row[0].Y + LineageLayout.PortraitTop + LineageLayout.PortraitSize / 2;

        foreach (var line in layout.Lines.Where(l => l.Y1 == y && l.Y2 == y))
        {
            var left = row.Single(c => c.X + LineageLayout.CardWidth == line.X1);
            var right = row.Single(c => c.X == line.X2);
            Assert.True(left.Partner || right.Partner);
        }
    }

    [Fact]
    public void Couple_lines_of_one_person_never_cross()
    {
        // Founder 1 with five partners (2 to 6), a child by each.
        var ids = Enumerable.Range(1, 6).Select(i => (ulong)i).Concat(Enumerable.Range(102, 5).Select(i => (ulong)i));
        var graph = new LineageGraph(ids.Select(id => P(id)), [.. Enumerable.Range(2, 5).Select(i => Child((ulong)(100 + i), (ulong)i, 1, i))]);
        var layout = LineageLayout.Of(graph, L(1), None);
        var founder = layout.CardOf(L(1))!;
        float bottom = founder.Y + LineageLayout.CardHeight;

        var across = layout.Lines.Where(l => l.Y1 == l.Y2 && l.Y1 < bottom).ToList();
        var downs = layout.Lines.Where(l => l.X1 == l.X2).ToList();
        foreach (var h in across)
        {
            foreach (var v in downs)
                Assert.False(v.X1 > h.X1 && v.X1 < h.X2 && Math.Min(v.Y1, v.Y2) < h.Y1 && Math.Max(v.Y1, v.Y2) > h.Y1, $"{v} crosses {h}");
        }
    }

    [Fact]
    public void One_partner_beside_a_parent_needs_no_name_on_the_line()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);

        Assert.DoesNotContain(layout.Tags, t => t.Partner == L(30));
    }

    [Fact]
    public void Several_partners_bars_never_share_a_height()
    {
        var layout = LineageLayout.Of(Family(), L(1), None);
        var founder = layout.CardOf(L(1))!;
        float bottom = founder.Y + LineageLayout.CardHeight;

        var bars = layout.Lines.Where(l => l.Y1 == l.Y2 && l.Y1 > bottom && l.Y1 < founder.Y + LineageLayout.RowHeight).Select(l => l.Y1).ToList();
        Assert.Equal(bars.Count, bars.Distinct().Count());
    }

    [Fact]
    public void A_baby_not_yet_aged_up_is_in_the_tree_under_both_parents()
    {
        var book = new FamilyBook();
        book.Babies[7] = new Baby(7, L(1), L(2), 5, "Greenlander");
        var graph = LineageGraph.Of(book, id => new LineagePerson(id, CharacterId.None, id.ToString(), true));

        var baby = graph.People[LineageGraph.BabyId(7)];
        Assert.True(baby.Baby);
        Assert.True(baby.Alive);
        Assert.Equal([LineageGraph.BabyId(7)], graph.ChildrenOf(L(1)));
        Assert.Equal([LineageGraph.BabyId(7)], graph.ChildrenOf(L(2)));
        Assert.NotEqual(ChildRegistry.AbsentHigh, LineageGraph.BabyHigh);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void Someone_the_game_marks_dead_is_dead_while_their_body_lies(bool body, bool dead, bool living) =>
        Assert.Equal(living, LineageSystem.Living(body, dead));

    #endregion

    #region Saved choices

    [Fact]
    public void Folds_are_kept_for_each_viewer_apart_and_through_a_save()
    {
        var system = new LineageSystem(() => null);
        system.Fold(L(100), L(10), true);
        system.Fold(L(200), L(11), true);
        system.ChooseTitle(L(10), "twr:hunter");

        var stream = new MemoryStream();
        system.Write(stream);
        stream.Position = 0;
        var loaded = new LineageSystem(() => null);
        loaded.Read(stream);

        Assert.Equal((LastingId[])[L(10)], loaded.Folded[L(100)]);
        Assert.Equal((LastingId[])[L(11)], loaded.Folded[L(200)]);
        Assert.Equal("twr:hunter", loaded.FirstTitle[L(10)]);
    }

    [Fact]
    public void Opening_the_last_folded_branch_forgets_the_viewer()
    {
        var system = new LineageSystem(() => null);
        Assert.True(system.Fold(L(100), L(10), true));
        Assert.False(system.Fold(L(100), L(10), true));
        Assert.True(system.Fold(L(100), L(10), false));

        Assert.Empty(system.Folded);
    }

    [Fact]
    public void A_save_of_a_newer_layout_is_skipped()
    {
        var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) w.Write(LineageSystem.SaveVersion + 1);
        stream.Position = 0;

        var system = new LineageSystem(() => null);
        system.Read(stream);

        Assert.Empty(system.Folded);
    }

    #endregion

    #region Titles

    [Fact]
    public void The_chosen_title_comes_first_and_an_unknown_one_keeps_the_order()
    {
        LineageTitle[] titles = [new("uct", "Sgt. …", "A"), new("twr:a", "Hunter", "B"), new("twr:b", "Slayer", "B")];

        Assert.Equal((string[])["twr:b", "uct", "twr:a"], LineageTitles.Ordered(titles, "twr:b").Select(t => t.Key));
        Assert.Equal((string[])["uct", "twr:a", "twr:b"], LineageTitles.Ordered(titles, "gone").Select(t => t.Key));
        Assert.Equal((string[])["uct", "twr:a", "twr:b"], LineageTitles.Ordered(titles, null).Select(t => t.Key));
    }

    [Fact]
    public void A_custom_title_leaves_the_name_out()
    {
        Assert.Equal("Sgt. … the Brave", LineageTitles.OwnText("Sgt. ", " the Brave", ""));
        Assert.Equal("Lord … of Stack", LineageTitles.OwnText("x", "y", "Lord {$n} of Stack"));
        Assert.Equal("… , Hunter", LineageTitles.OwnText("", ", Hunter", ""));
        Assert.Equal("", LineageTitles.OwnText(" ", "", ""));
    }

    [Fact]
    public void Without_the_title_mods_nobody_has_titles()
    {
        var read = LineageTitles.Reader();

        Assert.Empty(read(42));
        Assert.Empty(read(0));
    }

    [Fact]
    public void The_view_gives_the_picked_title_first()
    {
        var titles = new Dictionary<LastingId, IReadOnlyList<LineageTitle>> { [L(1)] = [new("uct", "A", "x"), new("twr:b", "B", "y")] };
        var view = LineageView.Empty with
        {
            Titles = titles.ToFrozenDictionary(),
            FirstTitle = new Dictionary<LastingId, string> { [L(1)] = "twr:b" }.ToFrozenDictionary(),
        };

        Assert.Equal("B", view.TitlesOf(L(1))[0].Text);
        Assert.Empty(view.TitlesOf(L(2)));
    }

    #endregion

    #region Window

    [Fact]
    public void A_baby_card_shows_its_baby_items_own_icon()
    {
        Assert.Equal("rtw_baby_tengu.png", LineageWindow.BabyIconOf(Records.Ids.NewbornTengu));
        Assert.Equal("rtw_baby_ninja.png", LineageWindow.BabyIconOf(Records.Ids.NewbornNinja));
        Assert.Equal("rtw_baby_basket.png", LineageWindow.BabyIconOf("not a baby"));
        Assert.All(Records.Ids.Newborns, n => Assert.True(File.Exists(Path.Combine(Root(), "RepopulateTheWasteland", "items", "icons", n.Icon)), n.Icon));
    }

    static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "RepopulateTheWasteland", "meitou.json"))) dir = dir.Parent;
        return dir!.FullName;
    }

    [Fact]
    public void Folds_clicked_while_paused_stay_shown_until_the_world_has_them()
    {
        var clicked = new Dictionary<LastingId, HashSet<LastingId>> { [L(1)] = [L(10)] };

        Assert.Equal([L(10)], LineageWindow.Shown(clicked, L(1), None));
        Assert.True(clicked.ContainsKey(L(1)));

        Assert.Equal([L(10)], LineageWindow.Shown(clicked, L(1), new HashSet<LastingId> { L(10) }));
        Assert.False(clicked.ContainsKey(L(1)));

        Assert.Equal([L(11)], LineageWindow.Shown(clicked, L(1), new HashSet<LastingId> { L(11) }));
    }

    [Fact]
    public void The_zoom_fits_a_wide_tree_and_never_grows_a_small_one()
    {
        Assert.Equal(1, LineageWindow.FitZoom(300, 100));
        Assert.Equal(LineageWindow.ViewWidth / 2000, LineageWindow.FitZoom(2000, 100), 3);
        Assert.Equal(LineageWindow.MinZoom, LineageWindow.FitZoom(100000, 100));
        Assert.Equal(LineageWindow.ViewHeight / 1000, LineageWindow.FitZoom(300, 1000), 3);
    }

    [Fact]
    public void A_tree_smaller_than_the_area_stands_in_its_middle_and_a_larger_one_stops_at_its_edges()
    {
        Assert.Equal(-100, LineageWindow.Clamp(500, 800, 1000));
        Assert.Equal(0, LineageWindow.Clamp(-50, 3000, 1000));
        Assert.Equal(2000, LineageWindow.Clamp(5000, 3000, 1000));
        Assert.Equal(700, LineageWindow.Clamp(700, 3000, 1000));
    }

    [Fact]
    public void Initials_stand_in_for_a_missing_portrait()
    {
        Assert.Equal("RB", LineageWindow.Initials("ruka beep bop"));
        Assert.Equal("H", LineageWindow.Initials("Hamut"));
        Assert.Equal("?", LineageWindow.Initials(""));
    }

    [Fact]
    public void The_engine_the_mod_builds_against_draws_live_portraits()
    {
        var property = typeof(UiNode).GetProperty("PortraitOf", BindingFlags.Public | BindingFlags.Instance);

        Assert.NotNull(property);
        Assert.Equal(typeof(CharacterId?), property!.PropertyType);
    }

    #endregion
}
