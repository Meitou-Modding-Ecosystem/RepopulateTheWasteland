using System.Numerics;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The visible belly's growth steps, its own bulge layer where the engine has one, and that it does nothing on an engine without look bulges.
/// </summary>
[Collection(nameof(BellyTests))]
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

    [Fact]
    public void LegacyBellyYieldsToAnotherModsListEvenIfItLooksLikeOurs()
    {
        var property = typeof(CharacterCold).GetProperty("LookBulges");
        Assert.SkipWhen(property is null, "no legacy shared list");
        var cold = new CharacterCold();
        Belly.Show(cold, 3);
        var other = new CharacterCold();
        Belly.Show(other, 5);
        property!.SetValue(cold, property.GetValue(other));
        var foreign = property.GetValue(cold);
        Belly.Show(cold, 6);
        Belly.Show(cold, 0);
        Assert.Same(foreign, property.GetValue(cold));
        Assert.Equal(-1, Belly.Current(cold));
    }

    [Fact]
    public void RealEngineLayersKeepAnotherOwnersShapes()
    {
        var type = typeof(CharacterCold).Assembly.GetType("Meitou.Simulation.ModLookBulges");
        Assert.SkipWhen(type is null, "no engine bulge layers");
        object Layer(string name)
        {
            var layer = Activator.CreateInstance(type!, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, [name], null)!;
            type!.GetMethod("Take", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(layer, null);
            return layer;
        }

        var cold = new CharacterCold();
        var other = Layer("other");
        try
        {
            Belly.Use(other);
            Belly.Show(cold, 3);
            Belly.Use(Layer("rtw"));
            foreach (int step in new[] { 1, 4, 8, 2, 0 })
            {
                Belly.Show(cold, step);
                Assert.Equal(step, Belly.Current(cold));
            }
            Belly.Use(other);
            Assert.Equal(3, Belly.Current(cold));
        }
        finally
        {
            Belly.Use(null);
        }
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

    /// <summary>
    /// With a bulge layer the belly sets its full-term bulges once and grows by the layer's strength, in the belly's steps; the same step
    /// changes nothing and 0 takes the layer off.
    /// </summary>
    [Fact]
    public void GrowsThroughItsOwnLayer()
    {
        var context = new FakeContext();
        try
        {
            Belly.Register(context);
            Assert.True(Belly.Layered);
            Assert.True(Belly.Available);
            Assert.Equal(Belly.Steps, context.Layer.Steps);

            var cold = new CharacterCold();
            Belly.Show(cold, 4);
            var shown = context.Layer.Of(cold);
            Assert.Equal(Belly.Shapes.Length, shown.Count);
            for (int i = 0; i < shown.Count; i++)
            {
                Assert.Equal(Belly.Bone, shown[i].Bone);
                Assert.Equal(Belly.Shapes[i].FullPush, shown[i].Push);
            }
            Assert.Equal(0.5f, context.Layer.StrengthOf(cold));
            Assert.Equal(4, Belly.Current(cold));

            Belly.Show(cold, 4);
            Belly.Show(cold, 6);
            Assert.Same(shown, context.Layer.Of(cold));
            Assert.Equal(1, context.Layer.Sets);
            Assert.Equal(0.75f, context.Layer.StrengthOf(cold));

            Belly.Show(cold, 0);
            Assert.Empty(context.Layer.Of(cold));
            Assert.Equal(1, context.Layer.StrengthOf(cold));
            Assert.Equal(0, Belly.Current(cold));
        }
        finally
        {
            Belly.Use(null);
        }
    }

    /// <summary>
    /// A context without bulge layers, or a layer without the calls the belly needs, leaves the belly on the shared list (or off).
    /// </summary>
    [Fact]
    public void KeepsTheSharedListWithoutLayers()
    {
        try
        {
            Belly.Register(new object());
            Assert.False(Belly.Layered);

            Belly.Use(new object());
            Assert.False(Belly.Layered);
            Assert.Equal(typeof(CharacterCold).GetProperty("LookBulges") is not null, Belly.Available);
        }
        finally
        {
            Belly.Use(null);
        }
    }

    /// <summary>
    /// The engine's <c>LookBulge</c> as the belly builds it.
    /// </summary>
    public readonly record struct FakeBulge(string Bone, Vector3 Offset, float Radius, float Push);

    /// <summary>
    /// A stand-in for the engine's <c>ModContext</c>, handing out one layer.
    /// </summary>
    public sealed class FakeContext
    {
        /// <summary>
        /// The layer handed out.
        /// </summary>
        public FakeLayer Layer { get; } = new();

        /// <summary>
        /// The engine's call.
        /// </summary>
        public FakeLayer AddLookBulges() => Layer;
    }

    /// <summary>
    /// A stand-in for the engine's <c>ModLookBulges</c>, keeping each character's bulges and strength.
    /// </summary>
    public sealed class FakeLayer
    {
        /// <summary>
        /// Each character's bulges and strength.
        /// </summary>
        readonly Dictionary<CharacterCold, (IReadOnlyList<FakeBulge> Bulges, float Strength)> _entries = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// The strength rounding.
        /// </summary>
        public int Steps { get; set; }

        /// <summary>
        /// How many times bulges were set.
        /// </summary>
        public int Sets { get; private set; }

        /// <summary>
        /// Sets the bulges; null or empty takes the entry off.
        /// </summary>
        public void Set(CharacterCold cold, IReadOnlyList<FakeBulge>? bulges)
        {
            if (bulges is not { Count: > 0 })
            {
                _entries.Remove(cold);
                return;
            }

            Sets++;
            _entries[cold] = (bulges.ToArray(), StrengthOf(cold));
        }

        /// <summary>
        /// Sets the strength, rounded to <see cref="Steps"/>.
        /// </summary>
        public void SetStrength(CharacterCold cold, float strength)
        {
            float stepped = Steps > 0 ? MathF.Round(strength * Steps) / Steps : strength;
            _entries[cold] = (Of(cold), stepped);
        }

        /// <summary>
        /// The strength, 1 when unset.
        /// </summary>
        public float StrengthOf(CharacterCold cold) => _entries.TryGetValue(cold, out var entry) ? entry.Strength : 1;

        /// <summary>
        /// The bulges.
        /// </summary>
        public IReadOnlyList<FakeBulge> Of(CharacterCold cold) => _entries.TryGetValue(cold, out var entry) ? entry.Bulges : [];

        /// <summary>
        /// Takes the bulges and strength off.
        /// </summary>
        public void Clear(CharacterCold cold) => Set(cold, null);
    }
}

/// <summary>
/// Runs the belly's tests alone: the belly's layer is shared state, and other tests show and clear bellies too.
/// </summary>
[CollectionDefinition(nameof(BellyTests), DisableParallelization = true)]
public sealed class BellyCollection;
