using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The couple animations other mods add, and the player's cycle through them.
/// </summary>
public sealed class CoupleAnimationsTests
{
    /// <summary>
    /// The cycle goes none, each animation in registration order, none again.
    /// </summary>
    [Fact]
    public void CycleGoesThroughEachThenNone()
    {
        var book = new AnimationBook();
        book.Register(new CoupleAnimation("a", "Spoon", "spoon-front", "spoon-back"));
        book.Register(new CoupleAnimation("b", "Hold hands", "hands-left", "hands-right"));

        Assert.Equal("a", book.Next(null));
        Assert.Equal("b", book.Next("a"));
        Assert.Null(book.Next("b"));
        Assert.Equal("a", book.Next("gone"));
    }

    /// <summary>
    /// With nothing registered the cycle stays at none.
    /// </summary>
    [Fact]
    public void NothingRegisteredStaysNone()
    {
        Assert.Null(new AnimationBook().Next(null));
    }

    /// <summary>
    /// A second registration with the same id replaces the first in its place; a saved choice no longer registered is none.
    /// </summary>
    [Fact]
    public void SameIdReplacesInPlace()
    {
        var book = new AnimationBook();
        book.Register(new CoupleAnimation("a", "Spoon", "x", "y"));
        book.Register(new CoupleAnimation("b", "Hold hands", "x", "y"));
        book.Register(new CoupleAnimation("a", "Spoon 2", "x2", "y2"));

        Assert.Equal(["a", "b"], book.All.Select(a => a.Id));
        Assert.Equal("Spoon 2", book.Find("a")!.Name);
        Assert.Null(book.Find("missing"));
        Assert.Null(book.Find(null));
    }
}
