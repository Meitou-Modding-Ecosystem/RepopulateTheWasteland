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
    /// First steps walk at no more than 3 of the game's mph, and never faster than the child could anyway.
    /// </summary>
    [Fact]
    public void FirstStepsAreCappedAtThreeMph()
    {
        Assert.Equal(3f, Toddler.Cap(100) * Toddler.MphPerUnit, 3);
        Assert.Equal(13.41f, Toddler.FirstStepsSpeed, 1);
        Assert.Equal(5f, Toddler.Cap(5));
        Assert.Equal(0f, Toddler.Cap(-1));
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
    /// Only a child walking on its own feet stumbles: not one lying, in a bed or a seat, carried, fighting or standing still.
    /// </summary>
    [Fact]
    public void OnlyAWalkingChildStumbles()
    {
        Assert.True(Toddler.MayStumble(true, false, false, false, 10));
        Assert.False(Toddler.MayStumble(false, false, false, false, 10));
        Assert.False(Toddler.MayStumble(true, true, false, false, 10));
        Assert.False(Toddler.MayStumble(true, false, true, false, 10));
        Assert.False(Toddler.MayStumble(true, false, false, true, 10));
        Assert.False(Toddler.MayStumble(true, false, false, false, 0));
    }

    /// <summary>
    /// The stumble clip is the first the chooser has for a body part, starting at the rolled part and going round; none when no part has one.
    /// </summary>
    [Fact]
    public void TheStumbleIsTheFirstPartsClipFromTheRolledOne()
    {
        string[] parts = ["Head", "Left leg", "Right leg"];
        var asked = new List<string>();
        (int, float)? Choose(string part)
        {
            asked.Add(part);
            return part == "Left leg" ? (7, 1.5f) : null;
        }

        Assert.Equal((7, 1.5f), Toddler.Stumble(parts, 2, Choose));
        Assert.Equal(["Right leg", "Head", "Left leg"], asked);
        Assert.Null(Toddler.Stumble(parts, 0, _ => null));
        Assert.Null(Toddler.Stumble(parts, 0, _ => (3, 0f)));
        Assert.Null(Toddler.Stumble([], 0, Choose));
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
