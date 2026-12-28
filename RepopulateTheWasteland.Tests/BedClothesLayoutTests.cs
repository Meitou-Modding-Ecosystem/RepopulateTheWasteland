using System.Numerics;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The bed clothes window's layout: every caption readable, centred over its own slot, and nothing overlapping or outside the window.
/// </summary>
public sealed class BedClothesLayoutTests
{
    /// <summary>
    /// Slot sizes in cells, as large as the game's biggest worn items.
    /// </summary>
    static readonly Dictionary<string, (int Width, int Height)> Sizes = new()
    {
        ["head"] = (4, 3), ["shirt"] = (4, 5), ["armour"] = (4, 6), ["legs"] = (4, 6), ["boots"] = (3, 3), ["belt"] = (4, 2),
        ["backpack_attach"] = (5, 5), ["back"] = (10, 2), ["hip"] = (10, 2),
    };

    /// <summary>
    /// A font of 8 layout pixels a character, 15 high.
    /// </summary>
    static Vector2 Measure(string text) => new(8 * text.Length, 15);

    static string Name(string slot) => slot switch
    {
        "back" => "Weapon on the back",
        "hip" => "Weapon on the hip",
        "backpack_attach" => "Backpack",
        "armour" => "Body armour",
        _ => slot,
    };

    static BedClothesLayout Layout(Func<string, Vector2> measure) =>
        new BedClothesLayout(Sizes, measure, Name, role => role == BedRole.Sire ? "Sire" : "Birth giver", new string('x', 160)).Build();

    static Dictionary<string, BedClothesLayout.Box> Boxes(BedClothesLayout layout) => layout.Boxes.ToDictionary(b => b.Name);

    /// <summary>
    /// Each slot's rectangle in the window's inside: placed from its caption.
    /// </summary>
    static (float X, float Y, float Width, float Height) Rect(BedClothesLayout layout, BedClothesLayout.Slot slot)
    {
        var caption = Boxes(layout)[slot.Anchor];
        var (w, h) = Sizes[slot.Place];
        return (caption.X + slot.X, caption.Y + slot.Y, w * BedClothesLayout.Cell, h * BedClothesLayout.Cell);
    }

    static bool Overlap((float X, float Y, float Width, float Height) a, (float X, float Y, float Width, float Height) b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    [Fact]
    public void Every_slot_hangs_from_its_own_caption()
    {
        var layout = Layout(Measure);

        Assert.Equal(2 * BedClothes.Slots.Count, layout.Slots.Count);
        foreach (var slot in layout.Slots) Assert.Equal(BedClothesLayout.CaptionOf(slot.Role, slot.Place), slot.Anchor);
    }

    [Fact]
    public void Captions_sit_centred_above_their_slots()
    {
        var layout = Layout(Measure);
        var boxes = Boxes(layout);

        foreach (var slot in layout.Slots)
        {
            var caption = boxes[slot.Anchor];
            var rect = Rect(layout, slot);
            Assert.Equal(caption.X + caption.Width / 2, rect.X + rect.Width / 2, 3);
            Assert.True(caption.Y + caption.Height <= rect.Y, $"{slot.Anchor} runs into its slot");
        }
    }

    [Fact]
    public void Every_text_has_room_for_its_words()
    {
        var layout = Layout(Measure);

        foreach (var slot in layout.Slots)
        {
            var caption = Boxes(layout)[slot.Anchor];
            Assert.True(caption.Width >= Measure(Name(slot.Place)).X, $"{slot.Anchor} is cut");
            Assert.True(caption.Height >= Measure(Name(slot.Place)).Y, $"{slot.Anchor} is too low");
        }

        var help = Boxes(layout)[BedClothesLayout.Help];
        Assert.True(help.Height >= Math.Ceiling(Measure(new string('x', 160)).X / help.Width) * 15, "the help line is cut");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nothing_overlaps_or_leaves_the_window(bool measured)
    {
        var layout = Layout(measured ? Measure : _ => Vector2.Zero);
        var rects = layout.Slots.Select(s => Rect(layout, s))
            .Concat(layout.Boxes.Select(b => (b.X, b.Y, b.Width, b.Height)))
            .ToList();

        foreach (var r in rects)
        {
            Assert.True(r.X >= 0 && r.Y >= 0, "starts outside the window");
            Assert.True(r.X + r.Width <= layout.Inside.X + 0.01f && r.Y + r.Height <= layout.Inside.Y + 0.01f, "ends outside the window");
        }

        var headings = BedClothesLayout.Roles.Select(BedClothesLayout.HeadingOf).ToHashSet();
        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++) Assert.False(Overlap(rects[i], rects[j]), $"items {i} and {j} overlap");
        }

        Assert.Equal(2, layout.Boxes.Count(b => headings.Contains(b.Name)));
    }
}
