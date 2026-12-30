using System.Reflection;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A growing child's head shape (<see cref="ChildHead"/>): look bulges at full strength for a toddler, fading to none once grown.
/// </summary>
public sealed class ChildHeadTests
{
    /// <summary>
    /// Every bulge's push is within the engine's cap (0.45 of the reach), and the cheeks and jaw sides mirror each other.
    /// </summary>
    [Fact]
    public void PushesFitTheEngineCap()
    {
        foreach (var shape in ChildHead.Shapes) Assert.True(Math.Abs(shape.Push) <= 0.45f * shape.Radius + 1e-4f);

        Assert.Equal(ChildHead.Shapes[0].Offset with { X = -ChildHead.Shapes[0].Offset.X }, ChildHead.Shapes[1].Offset);
        Assert.Equal(ChildHead.Shapes[4].Offset with { X = -ChildHead.Shapes[4].Offset.X }, ChildHead.Shapes[5].Offset);
    }

    /// <summary>
    /// The strength is full for a toddler, half halfway and none once grown.
    /// </summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    public void StrengthFadesAsItGrows(float progress, float strength) => Assert.Equal(strength, ChildHead.Strength(progress), 4);

    /// <summary>
    /// Through a real engine layer: the head's bulges go on a toddler, weaken as it grows and come off once grown; without a layer nothing
    /// happens.
    /// </summary>
    [Fact]
    public void ShapesTheHeadThroughAnEngineLayer()
    {
        var type = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.ModLookBulges");
        Assert.SkipWhen(type is null, "no engine bulge layers");
        var layer = Activator.CreateInstance(type!, BindingFlags.Instance | BindingFlags.NonPublic, null, ["rtw"], null)!;
        type!.GetMethod("Take", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(layer, null);
        int Count(CharacterCold c) => ((System.Collections.ICollection)type.GetMethod("Of")!.Invoke(layer, [c])!).Count;
        float Strength(CharacterCold c) => (float)type.GetMethod("StrengthOf")!.Invoke(layer, [c])!;

        var cold = new CharacterCold();
        try
        {
            ChildHead.Use(layer);
            ChildHead.Show(cold, 0);
            Assert.Equal(ChildHead.Shapes.Length, Count(cold));
            Assert.Equal(1, Strength(cold), 2);

            ChildHead.Show(cold, 0.5f);
            Assert.Equal(0.5f, Strength(cold), 2);

            ChildHead.Show(cold, 1);
            Assert.Equal(0, Count(cold));
        }
        finally
        {
            ChildHead.Use(null);
        }

        var untouched = new CharacterCold();
        ChildHead.Show(untouched, 0);
        Assert.False(ChildHead.Available);
    }
}
