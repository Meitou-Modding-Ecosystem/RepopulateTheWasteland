using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The visible belly's growth steps, and that it does nothing on an engine without look bulges.
/// </summary>
public sealed class BellyTests
{
    /// <summary>
    /// Hidden for the first sixth, then growing in steps to the full size at the end.
    /// </summary>
    [Fact]
    public void GrowsInStepsAfterTheFirstSixth()
    {
        Assert.Equal(0, Belly.Step(0));
        Assert.Equal(0, Belly.Step(1.0 / 6));
        Assert.Equal(1, Belly.Step(0.17));
        Assert.Equal(Belly.Steps / 2, Belly.Step(1.0 / 6 + 5.0 / 12 - 0.001));
        Assert.Equal(Belly.Steps, Belly.Step(1));
        Assert.Equal(Belly.Steps, Belly.Step(1.5));
    }

    /// <summary>
    /// Each step's push is its share of the full push.
    /// </summary>
    [Fact]
    public void PushFollowsTheStep()
    {
        foreach (var shape in Belly.Shapes)
        {
            Assert.Equal(0, Belly.Push(shape, 0));
            Assert.Equal(shape.FullPush, Belly.Push(shape, Belly.Steps));
            Assert.Equal(shape.FullPush / 2, Belly.Push(shape, Belly.Steps / 2), 5);
        }
    }

    /// <summary>
    /// The pinned upstream engine has no look bulges: the belly is unavailable and showing it changes nothing.
    /// </summary>
    [Fact]
    public void UnavailableWithoutLookBulges()
    {
        bool engineHas = typeof(Meitou.Simulation.CharacterCold).GetProperty("LookBulges") is not null;

        Assert.Equal(engineHas, Belly.Available);
    }

    /// <summary>
    /// On an engine with look bulges, showing a step puts every bulge with its push on the character, the same step leaves the list alone, and 0 takes
    /// it off.
    /// </summary>
    [Fact]
    public void ShowsAndClearsOnAnEngineWithLookBulges()
    {
        Assert.SkipWhen(!Belly.Available, "the pinned engine has no look bulges");

        var cold = new Meitou.Simulation.CharacterCold();
        var property = typeof(Meitou.Simulation.CharacterCold).GetProperty("LookBulges")!;

        Belly.Show(cold, 4);
        var shown = (System.Collections.IList)property.GetValue(cold)!;
        Assert.Equal(Belly.Shapes.Length, shown.Count);
        for (int i = 0; i < shown.Count; i++)
            Assert.Equal(Belly.Push(Belly.Shapes[i], 4), (float)shown[i]!.GetType().GetProperty("Push")!.GetValue(shown[i])!);

        Belly.Show(cold, 4);
        Assert.Same(shown, property.GetValue(cold));

        Belly.Show(cold, 0);
        Assert.Empty((System.Collections.IList)property.GetValue(cold)!);
    }

    /// <summary>
    /// Each bulge's full push is within the engine's cap (0.45 of the reach), so the whole push is used, and its centre sits back from the reach's
    /// edge so the belly's surface is inside it.
    /// </summary>
    [Fact]
    public void FullPushFitsTheEngineCap()
    {
        Assert.Equal(4, Belly.Shapes.Length);
        foreach (var shape in Belly.Shapes)
        {
            Assert.True(shape.FullPush <= 0.45f * shape.Radius + 1e-4f);
            Assert.True(shape.Offset.Z < shape.Radius / 2);
        }
    }
}
