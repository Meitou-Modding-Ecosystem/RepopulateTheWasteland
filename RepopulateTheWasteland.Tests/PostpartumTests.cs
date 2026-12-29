using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The Postpartum effect after a birth: how long it lasts, what it slows, and the steps it patches.
/// </summary>
public sealed class PostpartumTests
{
    static readonly LastingId Mum = new(1), Dad = new(2), Other = new(5);

    /// <summary>
    /// The decided numbers are the defaults: 24 hours, baths don't clear it, newborns at half health, 12 hours between chats.
    /// </summary>
    [Fact]
    public void DefaultsAreTheDecidedNumbers()
    {
        var settings = new FamilySettings();

        Assert.Equal(24, settings.PostpartumHours);
        Assert.False(settings.BathsClearPostpartum);
        Assert.Equal(50, settings.NewbornHealthPercent);
        Assert.Equal(12, settings.SmallTalkGapHours);
        Assert.Equal(8, settings.TalkMetres);
    }

    /// <summary>
    /// A newborn starts at half health and grows into the rest.
    /// </summary>
    [Fact]
    public void NewbornHealthRisesFromHalf()
    {
        Assert.Equal(0.5f, Growing.HealthFactor(50, 0));
        Assert.Equal(0.75f, Growing.HealthFactor(50, 0.5f));
        Assert.Equal(1f, Growing.HealthFactor(50, 1));
    }

    /// <summary>
    /// A child that stands up with an adult's 125 health on a part shows half of it as a newborn (the engine lowers only the maximum), a
    /// healthy part grows with its maximum, a wound stays the same share of it, and a part down is left alone.
    /// </summary>
    [Fact]
    public void AChildsPartHealthKeepsInStepWithItsMaximum()
    {
        float newborn = Growing.FleshAfter(125, 125, null, 0.5f);
        Assert.Equal(62.5f, newborn);

        Assert.Equal(93.75f, Growing.FleshAfter(newborn, 125, 0.5f, 0.75f), 3);
        Assert.Equal(125f, Growing.FleshAfter(93.75f, 125, 0.75f, 1f), 3);
        Assert.Equal(30f, Growing.FleshAfter(20, 125, 0.5f, 0.75f), 3);
        Assert.Equal(20f, Growing.FleshAfter(20, 125, null, 0.5f));
        Assert.Equal(-10f, Growing.FleshAfter(-10, 125, 0.5f, 0.75f));
    }

    /// <summary>
    /// The hours left count from the parent's latest birth and end at 0; the other parent and a stranger have none.
    /// </summary>
    [Fact]
    public void HoursCountFromTheLatestBirth()
    {
        Delivery[] lines = [new(Mum, 100), new(Mum, 200)];

        Assert.Equal(14, Postpartum.HoursLeft(lines, Mum, 210, 24));
        Assert.Equal(0, Postpartum.HoursLeft(lines, Mum, 230, 24));
        Assert.Equal(0, Postpartum.HoursLeft(lines, Dad, 210, 24));
        Assert.Equal(0, Postpartum.HoursLeft(lines, Other, 210, 24));
    }

    /// <summary>
    /// Only birth parents inside their hours are recovering, each once with the most hours left, in id order.
    /// </summary>
    [Fact]
    public void RecoveringListsBirthParentsInTheirHours()
    {
        Delivery[] lines = [new(Mum, 100), new(Mum, 200), new(Other, 150)];

        var recovering = Postpartum.Recovering(lines, 210, 24);

        Assert.Equal([(Mum, 14.0)], recovering.Values.Select(r => (r.Parent, r.Left)));
        Assert.Empty(Postpartum.Recovering(lines, 210, 0));
    }

    /// <summary>
    /// The effect is Bad (so it shows red and a bathhouse would clear it), and slows a fight's steps to a fifth.
    /// </summary>
    [Fact]
    public void EffectIsBadAndSlowsFightSteps()
    {
        var effect = Postpartum.Effect;

        Assert.Equal("rtw.postpartum", effect.Id);
        Assert.Equal(StatusEffectTone.Bad, effect.Tone);
        var term = Assert.Single(effect.Terms);
        Assert.Equal(ModifierTarget.Of(BodyNumber.CombatMoveSpeed), term.Target);
        Assert.Equal((ModifierOp.Multiply, 0.2f), (term.Op, term.Amount));
    }

    /// <summary>
    /// Walks are capped at a fifth of the top speed.
    /// </summary>
    [Fact]
    public void CapIsAFifthOfTheTopSpeed()
    {
        Assert.Equal(8f, Postpartum.Cap(40), 3);
        Assert.Equal(0f, Postpartum.Cap(-1));
    }

    /// <summary>
    /// Attacks, blocks and reloads go at half speed while recovering; a bolt's flight and anyone else's rates are left alone.
    /// </summary>
    [Fact]
    public void CombatRatesHalveExceptBolts()
    {
        Assert.Equal(0.6f, Postpartum.Rate(CombatSpeedKind.Attack, 1.2f, true), 3);
        Assert.Equal(2f, Postpartum.Rate(CombatSpeedKind.Block, 4, true));
        Assert.Equal(0.5f, Postpartum.Rate(CombatSpeedKind.Reload, 1, true));
        Assert.Equal(300f, Postpartum.Rate(CombatSpeedKind.Projectile, 300, true));
        Assert.Equal(1.2f, Postpartum.Rate(CombatSpeedKind.Attack, 1.2f, false));
    }

    /// <summary>
    /// A step's frame halves while recovering.
    /// </summary>
    [Fact]
    public void WorkFrameHalves()
    {
        Assert.Equal(0.5f, PostpartumWork.Frame(1, true));
        Assert.Equal(1f, PostpartumWork.Frame(1, false));
    }

    /// <summary>
    /// Every work step the prefix patches is in the engine the mod builds against, with the worker and the frame it binds by name.
    /// </summary>
    [Fact]
    public void EveryWorkStepIsInTheEngine()
    {
        foreach (var (type, method) in PostpartumWork.Steps) Assert.NotNull(PostpartumWork.Target(type, method));
        Assert.Null(PostpartumWork.Target(typeof(PostpartumTests), nameof(WorkFrameHalves)));
    }
}
