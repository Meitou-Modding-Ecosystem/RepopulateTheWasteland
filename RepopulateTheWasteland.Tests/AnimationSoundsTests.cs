using System.Numerics;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Sounds played while a couple animation plays: their order, timing, place, stopping, and how placements and swaps carry them.
/// </summary>
public sealed class AnimationSoundsTests
{
    /// <summary>
    /// The couple every player test uses.
    /// </summary>
    static readonly (ulong, ulong) Couple = (1, 2);

    /// <summary>
    /// The partners: the sire at the origin, the birth partner 10 along X.
    /// </summary>
    static readonly CharacterId Sire = new(1, 1), Birth = new(2, 1);

    /// <summary>
    /// Every sound posted: its name, where, and the fade it was stopped with (null: still playing).
    /// </summary>
    sealed class Log
    {
        public readonly List<(string Name, Vector3 At)> Posted = [];
        public readonly List<float?> Stopped = [];

        public Action<float>? Post(AnimationSounds sounds, string name, Vector3 at)
        {
            int index = Posted.Count;
            Posted.Add((name, at));
            Stopped.Add(null);
            return fade => Stopped[index] = fade;
        }
    }

    /// <summary>
    /// A player posting into <paramref name="log"/>, rolling <paramref name="roll"/> (default: the count, so the picks are spread).
    /// </summary>
    static AnimationSoundPlayer Player(Log log, Func<(ulong, ulong), int, ulong>? roll = null) =>
        new(log.Post, roll ?? ((_, count) => (ulong)(count * 7 + 3)));

    /// <summary>
    /// Where each partner is.
    /// </summary>
    static Vector3? Where(CharacterId who) => who == Sire ? Vector3.Zero : who == Birth ? new Vector3(10, 0, 0) : null;

    /// <summary>
    /// Runs <paramref name="player"/> from tick 0 to <paramref name="ticks"/>, telling it about the couple every 30 ticks as the family check does.
    /// </summary>
    static void Run(AnimationSoundPlayer player, AnimationSounds sounds, int ticks, int from = 0)
    {
        for (int tick = from; tick < ticks; tick++)
        {
            if (tick % FamilySystem.CheckTicks == 0) player.Keep(Couple, sounds, Sire, Birth, tick + FamilySystem.CheckTicks + 1);
            player.Step(tick, Where);
        }
    }

    /// <summary>
    /// One clip repeats every its seconds, from the tick the couple starts, each fading the one before out.
    /// </summary>
    [Fact]
    public void OneClipRepeats()
    {
        var log = new Log();
        Run(Player(log), new AnimationSounds("breath.wav", 2), 5 * AnimationSoundPlayer.TicksPerSecond);

        Assert.Equal(["breath.wav", "breath.wav", "breath.wav"], log.Posted.Select(p => p.Name));
        Assert.Equal([AnimationSoundPlayer.FadeSeconds, AnimationSoundPlayer.FadeSeconds, null], log.Stopped);
    }

    /// <summary>
    /// Several clips in order play in turn, each after its own seconds, then start over.
    /// </summary>
    [Fact]
    public void ClipsPlayInOrder()
    {
        var log = new Log();
        var sounds = new AnimationSounds([new("a", 1), new("b", 0.5f), new("c", 1)]);
        Run(Player(log), sounds, 3 * AnimationSoundPlayer.TicksPerSecond);

        Assert.Equal(["a", "b", "c", "a"], log.Posted.Select(p => p.Name));
    }

    /// <summary>
    /// Random order never plays the same clip twice running while there are others, reaches every clip, and gives the same clips for the same
    /// rolls.
    /// </summary>
    [Fact]
    public void RandomNeverRepeatsAndIsRepeatable()
    {
        var sounds = new AnimationSounds([new("a", 1), new("b", 1), new("c", 1)]) { Order = SoundOrder.Random };
        static ulong Roll((ulong, ulong) _, int count)
        {
            ulong z = (ulong)count * 0x9E3779B97F4A7C15UL + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        var first = new Log();
        Run(Player(first, Roll), sounds, 40 * AnimationSoundPlayer.TicksPerSecond);
        var second = new Log();
        Run(Player(second, Roll), sounds, 40 * AnimationSoundPlayer.TicksPerSecond);

        var names = first.Posted.Select(p => p.Name).ToList();
        Assert.Equal(40, names.Count);
        Assert.All(names.Zip(names.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(["a", "b", "c"], names.Distinct().Order());
        Assert.Equal(names, second.Posted.Select(p => p.Name));
    }

    /// <summary>
    /// The pick for random order: any clip first, never the last one after, and the only clip when there is one.
    /// </summary>
    [Fact]
    public void RandomPickSkipsTheLastClip()
    {
        var three = new AnimationSounds([new("a", 1), new("b", 1), new("c", 1)]) { Order = SoundOrder.Random };
        Assert.Equal([0, 1, 2], Enumerable.Range(0, 3).Select(r => AnimationSoundPlayer.NextIndex(three, -1, (ulong)r)));
        Assert.Equal([0, 2], Enumerable.Range(0, 2).Select(r => AnimationSoundPlayer.NextIndex(three, 1, (ulong)r)));
        Assert.Equal(0, AnimationSoundPlayer.NextIndex(new AnimationSounds("a", 1) { Order = SoundOrder.Random }, 0, 5));
    }

    /// <summary>
    /// Once the couple is no longer told about (they got up), the clip playing fades out and nothing more plays.
    /// </summary>
    [Fact]
    public void StopsWhenTheCoupleGetsUp()
    {
        var log = new Log();
        var player = Player(log);
        var sounds = new AnimationSounds("long", 10);
        Run(player, sounds, 30);
        for (int tick = 30; tick < 400; tick++) player.Step(tick, Where);

        Assert.Single(log.Posted);
        Assert.Equal(AnimationSoundPlayer.FadeSeconds, log.Stopped[0]);
        Assert.Equal(0, player.Count);
    }

    /// <summary>
    /// Changed sounds start from their first clip at once, the old one fading out.
    /// </summary>
    [Fact]
    public void ChangedSoundsStartOver()
    {
        var log = new Log();
        var player = Player(log);
        Run(player, new AnimationSounds("old", 10), 30);
        Run(player, new AnimationSounds("new", 10), 60, from: 30);

        Assert.Equal(["old", "new"], log.Posted.Select(p => p.Name));
        Assert.Equal(AnimationSoundPlayer.FadeSeconds, log.Stopped[0]);
    }

    /// <summary>
    /// Sounds play between the partners, or at the one playing the clip they name; with a partner gone they wait.
    /// </summary>
    [Fact]
    public void PlaysWhereItsSpotIs()
    {
        var log = new Log();
        var player = Player(log);
        player.Keep(Couple, new AnimationSounds("between", 1), Sire, Birth, 100);
        player.Step(0, Where);
        player.Keep((3, 4), new AnimationSounds("at birth", 1) { At = SoundSpot.BirthClip }, Sire, Birth, 100);
        player.Step(1, Where);
        player.Keep((5, 6), new AnimationSounds("gone", 1) { At = SoundSpot.SireClip }, CharacterId.None, Birth, 100);
        player.Step(2, Where);

        Assert.Equal([("between", new Vector3(5, 0, 0)), ("at birth", new Vector3(10, 0, 0))], log.Posted);
    }

    /// <summary>
    /// Sounds that can't play are refused: no clips, an empty name, seconds not above zero, a volume outside 0 to 4.
    /// </summary>
    [Fact]
    public void RefusesSoundsThatCannotPlay()
    {
        Assert.Null(new AnimationSounds("a.wav", 1) { Volume = 4 }.Problem());
        Assert.NotNull(new AnimationSounds([]).Problem());
        Assert.NotNull(new AnimationSounds(" ", 1).Problem());
        Assert.NotNull(new AnimationSounds("a", 0).Problem());
        Assert.NotNull(new AnimationSounds("a", float.NaN).Problem());
        Assert.NotNull(new AnimationSounds("a", 1) { Volume = 5 }.Problem());

        var log = new Log();
        var player = Player(log);
        player.Keep(Couple, new AnimationSounds("a", -1), Sire, Birth, 100);
        player.Step(0, Where);
        Assert.Empty(log.Posted);
    }

    /// <summary>
    /// A play takes the animation's sounds unless its placement gave its own, and a swapped pair's sounds follow their clip to the other partner.
    /// </summary>
    [Fact]
    public void PlacementsAndSwapsCarryTheSounds()
    {
        var placement = new CouplePlacement("bed", null,
            new PlacedPartner(Sire, new LastingId(1), "human", default, 0, null, null),
            new PlacedPartner(Birth, new LastingId(2), "human", default, 0, null, null),
            _ => true);
        var own = new AnimationSounds("own", 1) { At = SoundSpot.SireClip };
        var animation = new CoupleAnimation("m.pair", "Pair", "big", "little") { Sounds = own };

        Assert.Equal(own, CoupleStaging.Resolve(animation, placement).Play!.Sounds);
        Assert.Equal(SoundSpot.BirthClip, CoupleStaging.Resolve(animation, placement, swapped: true).Play!.Sounds!.At);

        var placed = new AnimationSounds("placed", 1);
        var withPlace = animation with { Place = _ => new CouplePlay("big", "little") { Sounds = placed } };
        Assert.Equal(placed, CoupleStaging.Resolve(withPlace, placement).Play!.Sounds);
        Assert.Null(CoupleStaging.Resolve(animation with { Sounds = null }, placement).Play!.Sounds);
    }

    /// <summary>
    /// A couple's first sound is logged once: where it plays when the game queued it, else why nothing is heard; later repeats log nothing.
    /// </summary>
    [Fact]
    public void TheFirstSoundIsLogged()
    {
        var lines = new List<string>();
        var log = new Log();
        Run(new AnimationSoundPlayer(log.Post, (_, count) => (ulong)count, lines.Add), new AnimationSounds("breath.wav", 1),
            3 * AnimationSoundPlayer.TicksPerSecond);
        Assert.Equal(3, log.Posted.Count);
        Assert.Equal(["couple 1+2: sound breath.wav playing at 5,0,0"], lines);

        lines.Clear();
        Run(new AnimationSoundPlayer((_, _, _) => null, (_, count) => (ulong)count, lines.Add), new AnimationSounds("breath.wav", 1),
            2 * AnimationSoundPlayer.TicksPerSecond);
        Assert.Contains("the game queued nothing", Assert.Single(lines));

        lines.Clear();
        var player = new AnimationSoundPlayer(log.Post, (_, count) => (ulong)count, lines.Add);
        player.Keep(Couple, new AnimationSounds("breath.wav", 1), Sire, new CharacterId(9, 1), 100);
        player.Step(0, Where);
        Assert.Contains("a partner is not in the world", Assert.Single(lines));
    }

    /// <summary>
    /// The line logged when a couple starts its clips names the animation, the clips and the sounds, or none.
    /// </summary>
    [Fact]
    public void ThePlayIsLogged()
    {
        var play = new CouplePlay("big", "little") { Sounds = new AnimationSounds("a.wav", 2) };
        Assert.Equal("couple 1+2 plays rtw.extensions.animation1 (big, little), sounds: a.wav",
            FamilySystem.PlayLine(Couple, "rtw.extensions.animation1", play));
        Assert.Equal("couple 1+2 plays ? (big, little), sounds: none", FamilySystem.PlayLine(Couple, null, play with { Sounds = null }));
    }
}
