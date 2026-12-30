using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Double beds are registered as shared furniture through the engine's <c>SetFurnitureUse</c>, found by reflection.
/// </summary>
public sealed class SharedBedsTests
{
    /// <summary>
    /// Each bed is registered once, with an empty node list (the defaults).
    /// </summary>
    [Fact]
    public void RegistersEachBedWithDefaultNodes()
    {
        var context = new FakeContext();
        var errors = new List<string>();

        int count = SharedBeds.Register(context, ["1-bed", "2-bed"], errors.Add);

        Assert.Equal(2, count);
        Assert.Equal(["1-bed", "2-bed"], context.Uses.Select(u => u.Building));
        Assert.All(context.Uses, u => Assert.Empty(u.Nodes));
        Assert.Empty(errors);
    }

    /// <summary>
    /// A bed the game refuses is logged and the rest still register.
    /// </summary>
    [Fact]
    public void LogsARefusedBedAndGoesOn()
    {
        var context = new FakeContext { Refuse = "1-bed" };
        var errors = new List<string>();

        int count = SharedBeds.Register(context, ["1-bed", "2-bed"], errors.Add);

        Assert.Equal(1, count);
        Assert.Equal("2-bed", Assert.Single(context.Uses).Building);
        Assert.Contains("1-bed", Assert.Single(errors));
        Assert.Contains("not a BUILDING", errors[0]);
    }

    /// <summary>
    /// On a Meitou without the call nothing is registered.
    /// </summary>
    [Fact]
    public void DoesNothingWithoutTheCall()
    {
        Assert.Equal(0, SharedBeds.Register(new object(), ["1-bed"], _ => Assert.Fail("nothing to log")));
    }

    /// <summary>
    /// On a Meitou with furniture use, the engine's own <c>FurnitureUse</c> is built for the bed with no node rules.
    /// </summary>
    [Fact]
    public void BuildsTheEnginesFurnitureUse()
    {
        var type = typeof(Meitou.Simulation.CharacterCold).Assembly.GetType("Meitou.Simulation.Production.FurnitureUse");
        Assert.SkipWhen(type is null, "the pinned engine has no furniture use");

        object use = SharedBeds.Use(type!, "1-bed")!;

        Assert.Equal("1-bed", type!.GetProperty("Building")!.GetValue(use));
        Assert.Empty((System.Collections.IEnumerable)type.GetProperty("Nodes")!.GetValue(use)!);
        Assert.Null(type.GetMethod("Refusal")!.Invoke(use, null));
    }

    /// <summary>
    /// The engine's <c>FurnitureNode</c>.
    /// </summary>
    public sealed record FakeNode
    {
        /// <summary>
        /// The node's priority.
        /// </summary>
        public int Priority { get; init; }
    }

    /// <summary>
    /// The engine's <c>FurnitureUse</c>.
    /// </summary>
    public sealed record FakeUse(string Building, IReadOnlyList<FakeNode> Nodes);

    /// <summary>
    /// A stand-in for the engine's <c>ModContext</c>.
    /// </summary>
    public sealed class FakeContext
    {
        /// <summary>
        /// The registrations.
        /// </summary>
        public List<FakeUse> Uses { get; } = [];

        /// <summary>
        /// A building the context refuses.
        /// </summary>
        public string? Refuse { get; init; }

        /// <summary>
        /// The engine's call.
        /// </summary>
        public void SetFurnitureUse(FakeUse use)
        {
            if (use.Building == Refuse) throw new ArgumentException($"'{use.Building}' is not a BUILDING of the loaded data.");

            Uses.Add(use);
        }
    }
}
