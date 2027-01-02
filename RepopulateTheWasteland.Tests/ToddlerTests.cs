using Meitou.Simulation.Bodies;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// A growing child: its work speed, its first steps' speed cap and stumbles, and how long each lasts.
/// </summary>
public sealed class ToddlerTests
{
    /// <summary>
    /// The decided numbers are the defaults: 4 days in the carrier, 20% work speed, about 2 days of first steps, 30 days of growing up.
    /// </summary>
    [Fact]
    public void DefaultsAreTheDecidedNumbers()
    {
        var settings = new FamilySettings();

        Assert.Equal(4, settings.CarrierDays);
        Assert.Equal(20, settings.ToddlerWorkPercent);
        Assert.Equal(2, settings.FirstStepsDays);
        Assert.Equal(5, settings.WalkUpDays);
        Assert.Equal(30, settings.GrowthDays);
    }

    /// <summary>
    /// A growing child's work frame shrinks to the setting's share, on top of postpartum's half; anyone else's is left alone.
    /// </summary>
    [Fact]
    public void AGrowingChildWorksAtTheSettingsShare()
    {
        float factor = Toddler.WorkFactor(20);

        Assert.Equal(0.2f, PostpartumWork.Frame(1, false, true, factor), 4);
        Assert.Equal(0.1f, PostpartumWork.Frame(1, true, true, factor), 4);
        Assert.Equal(1f, PostpartumWork.Frame(1, false, false, factor));
        Assert.Equal(0f, Toddler.WorkFactor(-5));
        Assert.Equal(1f, Toddler.WorkFactor(150));
    }

    /// <summary>
    /// A child that just stood up walks at no more than 3 of the game's mph, never faster than it could anyway.
    /// </summary>
    [Fact]
    public void StandingUpStartsAtThreeMph()
    {
        Assert.Equal(3f, Toddler.Cap(100, 0, 5) * Toddler.MphPerUnit, 3);
        Assert.Equal(13.41f, Toddler.FirstStepsSpeed, 1);
        Assert.Equal(5f, Toddler.Cap(5, 0, 5));
        Assert.Equal(0f, Toddler.Cap(-1, 0, 5));
    }

    /// <summary>
    /// The cap rises evenly to the child's own top speed over the walking up days, and is its own speed with none set.
    /// </summary>
    [Fact]
    public void TheCapRisesToTheChildsOwnSpeedOverTheWalkingUpDays()
    {
        float start = Toddler.FirstStepsSpeed;

        Assert.Equal(start + (40 - start) / 2, Toddler.Cap(40, 60, 5), 3);
        Assert.Equal(40f, Toddler.Cap(40, 120, 5), 3);
        Assert.Equal(40f, Toddler.Cap(40, 500, 5), 3);
        Assert.Equal(40f, Toddler.Cap(40, 0, 0), 3);
        Assert.True(Toddler.Cap(40, 30, 5) < Toddler.Cap(40, 31, 5));
        Assert.Equal(24, Toddler.WalkUpLeft(100, 196, 5));
    }

    /// <summary>
    /// A child stumbles inside its first steps days until its Athletics reaches 10, whichever ends first.
    /// </summary>
    [Fact]
    public void StumblingEndsAfterTheDaysOrAtAthleticsTen()
    {
        Assert.True(Toddler.Stumbles(100, 120, 2, 3));
        Assert.False(Toddler.Stumbles(100, 120, 2, 10));
        Assert.False(Toddler.Stumbles(100, 150, 2, 3));
        Assert.False(Toddler.Stumbles(100, 100, 0, 0));
    }

    /// <summary>
    /// First steps last the setting's days from standing up and growing up its days; none set means none.
    /// </summary>
    [Fact]
    public void FirstStepsAndGrowingCountFromStandingUp()
    {
        Assert.Equal(48, Toddler.FirstStepsLeft(100, 100, 2));
        Assert.Equal(8, Toddler.FirstStepsLeft(100, 140, 2));
        Assert.Equal(0, Toddler.FirstStepsLeft(100, 160, 2));
        Assert.Equal(0, Toddler.FirstStepsLeft(100, 100, 0));
        Assert.Equal(720, Toddler.GrowingLeft(100, 100, 30));
        Assert.Equal(0, Toddler.GrowingLeft(100, 900, 30));
    }

    /// <summary>
    /// The next stumble comes 10 to 30 seconds on, whatever the roll.
    /// </summary>
    [Theory]
    [InlineData(0f, 10f)]
    [InlineData(0.5f, 20f)]
    [InlineData(0.9999f, 30f)]
    [InlineData(-1f, 10f)]
    [InlineData(2f, 30f)]
    public void StumblesComeTenToThirtySecondsApart(float roll, float seconds) =>
        Assert.Equal(seconds, Toddler.SecondsToStumble(roll), 2);

    /// <summary>
    /// Only a child walking on its own feet stumbles: not one lying, in a bed or a seat, carried, trading blows or standing still. Running at a
    /// foe is walking: the child that ran from its crib into a fight never tripped.
    /// </summary>
    [Fact]
    public void OnlyAWalkingChildStumbles()
    {
        Assert.True(Toddler.MayStumble(true, false, false, false, false, 10));
        Assert.False(Toddler.MayStumble(false, false, false, false, false, 10));
        Assert.False(Toddler.MayStumble(true, true, false, false, false, 10));
        Assert.False(Toddler.MayStumble(true, false, true, false, false, 10));
        Assert.False(Toddler.MayStumble(true, false, false, true, false, 10));
        Assert.True(Toddler.MayStumble(true, false, false, true, true, 10));
        Assert.False(Toddler.MayStumble(true, false, false, false, false, 0));
    }

    /// <summary>
    /// A fighter runs at its foe both near it and on a long path chase: the child on a long run at a bandit never tripped while only the near run
    /// counted.
    /// </summary>
    [Fact]
    public void ALongChaseCountsAsRunningAtTheFoe()
    {
        Assert.True(Toddler.Charging(true, -1));
        Assert.True(Toddler.Charging(false, 12));
        Assert.True(Toddler.Charging(false, 0));
        Assert.False(Toddler.Charging(false, -1));
    }

    /// <summary>
    /// A stumbling child is held still by a fixed speed under the walking speed, so its clip plays in a fight too, and the hold goes once the stumble
    /// is over; another fixed speed is never taken or cleared.
    /// </summary>
    [Fact]
    public void AStumbleHoldsTheChildStillAndLetsGo()
    {
        Assert.InRange(Toddler.StumbleHold, float.Epsilon, Toddler.MovingSpeed);
        Assert.Equal(Toddler.StumbleHold, Toddler.HeldSpeed(0, true, false));
        Assert.Equal(Toddler.StumbleHold, Toddler.HeldSpeed(Toddler.StumbleHold, true, true));
        Assert.Equal(0, Toddler.HeldSpeed(Toddler.StumbleHold, false, true));
        Assert.Equal(25, Toddler.HeldSpeed(25, true, false));
        Assert.Equal(25, Toddler.HeldSpeed(25, false, false));
        Assert.Equal(0, Toddler.HeldSpeed(0, false, false));
    }

    /// <summary>
    /// A stumble is asked from behind, so it throws the child forwards: first a big one for a leg, going round the legs from the rolled one, then a
    /// light one for any part; none when no part has one.
    /// </summary>
    [Fact]
    public void TheStumbleThrowsTheChildForwardsFromALegFirst()
    {
        string[] legs = ["Left leg", "Right leg"];
        string[] parts = ["Head", "Left leg", "Right leg"];
        var asked = new List<(string, bool)>();
        (int, float)? Choose(string part, bool big)
        {
            asked.Add((part, big));
            return part == "Left leg" && big ? (7, 1.4f) : !big && part == "Head" ? (3, 0.6f) : null;
        }

        Assert.Equal(1, Toddler.StumbleFromBehind);
        Assert.Equal((7, 1.4f), Toddler.Stumble(legs, parts, 1, Choose));
        Assert.Equal([("Right leg", true), ("Left leg", true)], asked);

        asked.Clear();
        Assert.Equal((3, 0.6f), Toddler.Stumble([], parts, 2, Choose));
        Assert.Equal([("Right leg", false), ("Head", false)], asked);

        Assert.Null(Toddler.Stumble(legs, parts, 0, (_, _) => null));
        Assert.Null(Toddler.Stumble(legs, parts, 0, (_, _) => (3, 0f)));
        Assert.Null(Toddler.Stumble([], [], 0, Choose));
    }

    /// <summary>
    /// The cap on the running speed range holds the running value (the range's point times 0.5 + 0.5 x body scale) at the cap, so the top speed
    /// stays under it in a fight too, whatever the child's size.
    /// </summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(0.6f)]
    [InlineData(1.3f)]
    public void TheRangeCapHoldsTheRunningValueAtTheCap(float scale)
    {
        float cap = Toddler.FirstStepsSpeed;
        Assert.Equal(cap, Toddler.RangeCap(cap, scale) * (0.5f + 0.5f * scale), 3);
        Assert.Equal(0, Toddler.RangeCap(-5, scale));
    }

    /// <summary>
    /// Both effects are plain, so a bath leaves them, and neither changes a number of its own: the family system does the slowing.
    /// </summary>
    [Fact]
    public void EffectsArePlain()
    {
        foreach (var effect in (StatusEffect[])[Toddler.Effect, Toddler.FirstSteps])
        {
            Assert.Equal(StatusEffectTone.Neutral, effect.Tone);
            Assert.Empty(effect.Terms);
        }

        Assert.Equal(["rtw.toddler", "rtw.first.steps"], new[] { Toddler.Effect.Id, Toddler.FirstSteps.Id });
    }
}
