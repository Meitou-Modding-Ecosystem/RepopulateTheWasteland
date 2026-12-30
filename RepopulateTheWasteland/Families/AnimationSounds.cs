using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The order <see cref="AnimationSounds"/> plays its clips in.
/// </summary>
public enum SoundOrder
{
    /// <summary>
    /// Each clip in turn, back to the first after the last.
    /// </summary>
    InOrder,

    /// <summary>
    /// A clip picked at random each time, never the one just played while there are others.
    /// </summary>
    Random,
}

/// <summary>
/// Where <see cref="AnimationSounds"/> plays: between the two partners, or at the one playing a clip. A swapped pair's sounds follow their
/// clip, so <see cref="SireClip"/> sounds at whoever plays the sire clip.
/// </summary>
public enum SoundSpot
{
    /// <summary>
    /// Halfway between the two partners.
    /// </summary>
    Couple,

    /// <summary>
    /// At the partner playing the sire clip.
    /// </summary>
    SireClip,

    /// <summary>
    /// At the partner playing the birth clip.
    /// </summary>
    BirthClip,
}

/// <summary>
/// One sound of <see cref="AnimationSounds"/>: a sound event of a loaded bank by name (the game's or a mod bank's), or a 16-bit PCM <c>.wav</c>
/// of at most 20 s under the folder of <see cref="AnimationSounds.Mod"/> (a relative path), and the game seconds from its start to the next.
/// </summary>
/// <param name="Name">The bank event's name, or the <c>.wav</c> file's path under the mod's folder.</param>
/// <param name="Seconds">Game seconds from this sound's start until the next one starts: its length, plus any pause after it.</param>
public sealed record AnimationSound(string Name, float Seconds);

/// <summary>
/// Sounds played while a couple animation plays (docs/depending-on-repopulate-the-wasteland.md "Sounds"): one clip repeated, or several, in
/// order or at random, from the tick the couple starts it until they get up. Display only: nothing of it is saved or read by the simulation.
/// </summary>
/// <param name="Clips">The sounds, at least one.</param>
public sealed record AnimationSounds(IReadOnlyList<AnimationSound> Clips)
{
    /// <summary>
    /// One sound, repeated every <paramref name="seconds"/> game seconds.
    /// </summary>
    public AnimationSounds(string name, float seconds) : this([new AnimationSound(name, seconds)])
    {
    }

    /// <summary>
    /// The order the clips play in (default: in order).
    /// </summary>
    public SoundOrder Order { get; init; } = SoundOrder.InOrder;

    /// <summary>
    /// Where they play (default: between the partners).
    /// </summary>
    public SoundSpot At { get; init; } = SoundSpot.Couple;

    /// <summary>
    /// The volume of a <c>.wav</c>, 0 to 4 (default 1); a bank event keeps its own level.
    /// </summary>
    public float Volume { get; init; } = 1;

    /// <summary>
    /// The registering mod's context: a <c>.wav</c> name is a path under its folder (null: under this mod's, so only bank events make sense).
    /// </summary>
    public ModContext? Mod { get; init; }

    /// <summary>
    /// These sounds with <see cref="SoundSpot.SireClip"/> and <see cref="SoundSpot.BirthClip"/> traded, for a pair whose clips are swapped.
    /// </summary>
    public AnimationSounds Swapped() => At switch
    {
        SoundSpot.SireClip => this with { At = SoundSpot.BirthClip },
        SoundSpot.BirthClip => this with { At = SoundSpot.SireClip },
        _ => this,
    };

    /// <summary>
    /// What is wrong with these sounds, null when they can play: no clips, an empty name, a time not above zero, or a volume outside 0 to 4.
    /// </summary>
    public string? Problem()
    {
        if (Clips is null || Clips.Count == 0) return "no sound clips";
        foreach (var clip in Clips)
        {
            if (clip is null || string.IsNullOrWhiteSpace(clip.Name)) return "a sound clip has no name";
            if (!float.IsFinite(clip.Seconds) || clip.Seconds <= 0) return $"sound {clip.Name} has seconds {clip.Seconds}, not above zero";
        }

        if (!float.IsFinite(Volume) || Volume is < 0 or > 4) return $"volume {Volume} is outside 0 to 4";
        return null;
    }
}

/// <summary>
/// Plays the sounds of the couple animations playing now (<see cref="AnimationSounds"/>): told each check which couples play which sounds,
/// stepped every tick, it posts each couple's next clip when it is due, fades the one before out, and stops a couple's sound once it is no
/// longer told about them (they got up). Not saved: after a load each couple starts again from its first clip.
/// </summary>
/// <param name="post">Plays a sound at a world point, returning what stops it (by fade seconds), or null when nothing was queued.</param>
/// <param name="roll">A number for the couple and its count of clips played so far: the random order's pick.</param>
public sealed class AnimationSoundPlayer(Func<AnimationSounds, string, Vector3, Action<float>?>? post, Func<(ulong, ulong), int, ulong> roll,
    Action<string>? log = null)
{
    /// <summary>
    /// Ticks in a game second.
    /// </summary>
    public const int TicksPerSecond = 30;

    /// <summary>
    /// Seconds over which a clip cut short by the next, or by the couple getting up, fades out.
    /// </summary>
    public const float FadeSeconds = 0.25f;

    /// <summary>
    /// One couple's sounds now: who plays where, the last tick they were told about, the next clip's tick, how many clips played, the last
    /// one's index and what stops it.
    /// </summary>
    sealed class Playing(AnimationSounds sounds)
    {
        /// <summary>
        /// The sounds.
        /// </summary>
        public AnimationSounds Sounds { get; } = sounds;

        /// <summary>
        /// The partners playing the sire clip and the birth clip.
        /// </summary>
        public CharacterId Sire, Birth;

        /// <summary>
        /// The last tick the couple plays without being told again, and the tick the next clip is due.
        /// </summary>
        public long Kept, Next = long.MinValue;

        /// <summary>
        /// The clips played so far, and the last one's index (-1: none yet).
        /// </summary>
        public int Count, Last = -1;

        /// <summary>
        /// Stops the clip playing now, by fade seconds (null: none).
        /// </summary>
        public Action<float>? Stop;
    }

    /// <summary>
    /// The couples playing sounds, by couple.
    /// </summary>
    readonly Dictionary<(ulong, ulong), Playing> _playing = [];

    /// <summary>
    /// The couples playing sounds now.
    /// </summary>
    public int Count => _playing.Count;

    /// <summary>
    /// Tells the player that <paramref name="couple"/> plays <paramref name="sounds"/> (null: none) until <paramref name="until"/>: the clips
    /// start from the first at the next step when they are new or changed, and stop once <paramref name="until"/> passes untold again.
    /// </summary>
    public void Keep((ulong, ulong) couple, AnimationSounds? sounds, CharacterId sire, CharacterId birth, long until)
    {
        if (sounds is null || sounds.Problem() is not null)
        {
            Drop(couple);
            return;
        }

        if (!_playing.TryGetValue(couple, out var playing) || playing.Sounds != sounds)
        {
            Drop(couple);
            _playing[couple] = playing = new Playing(sounds);
        }

        (playing.Sire, playing.Birth, playing.Kept) = (sire, birth, until);
    }

    /// <summary>
    /// Stops <paramref name="couple"/>'s sounds now.
    /// </summary>
    public void Drop((ulong, ulong) couple)
    {
        if (_playing.Remove(couple, out var playing)) playing.Stop?.Invoke(FadeSeconds);
    }

    /// <summary>
    /// Plays each couple's clip that is due at <paramref name="tick"/>, where <paramref name="where"/> puts its partners (null: gone, so
    /// nothing plays), and stops the sounds of couples not told about since their time ran out.
    /// </summary>
    public void Step(long tick, Func<CharacterId, Vector3?> where)
    {
        if (_playing.Count == 0) return;

        foreach (var (couple, playing) in _playing.ToArray())
        {
            if (tick > playing.Kept) Drop(couple);
            else if (tick >= playing.Next) PlayNext(couple, playing, tick, where);
        }
    }

    /// <summary>
    /// Plays the couple's next clip and times the one after it.
    /// </summary>
    void PlayNext((ulong, ulong) couple, Playing playing, long tick, Func<CharacterId, Vector3?> where)
    {
        int index = NextIndex(playing.Sounds, playing.Last, roll(couple, playing.Count));
        var clip = playing.Sounds.Clips[index];
        playing.Stop?.Invoke(FadeSeconds);
        var spot = Spot(playing, where);
        playing.Stop = spot is { } at ? post?.Invoke(playing.Sounds, clip.Name, at) : null;
        if (playing.Count == 0) log?.Invoke(FirstPlay(couple, clip.Name, spot, playing.Stop is not null));
        playing.Last = index;
        playing.Count++;
        playing.Next = tick + Math.Max(1, (long)MathF.Round(clip.Seconds * TicksPerSecond));
    }

    /// <summary>
    /// The clip after <paramref name="last"/> (-1: none yet): the next in order, or one picked by <paramref name="roll"/> that is not the last
    /// while there are others.
    /// </summary>
    /// <summary>
    /// The log line for a couple's first sound: played, or why nothing was heard (no place for it, or the game queued nothing: no such
    /// file, no world or no audio).
    /// </summary>
    public static string FirstPlay((ulong A, ulong B) couple, string clip, Vector3? spot, bool queued) =>
        spot is null ? $"couple {couple.A}+{couple.B}: sound {clip} not played, a partner is not in the world"
        : queued ? $"couple {couple.A}+{couple.B}: sound {clip} playing at {spot.Value.X:0},{spot.Value.Y:0},{spot.Value.Z:0}"
        : $"couple {couple.A}+{couple.B}: sound {clip} not played, the game queued nothing (file missing, no audio or no world)";

    public static int NextIndex(AnimationSounds sounds, int last, ulong roll)
    {
        int count = sounds.Clips.Count;
        if (sounds.Order == SoundOrder.InOrder || count == 1) return (last + 1) % count;
        if (last < 0) return (int)(roll % (ulong)count);

        int pick = (int)(roll % (ulong)(count - 1));
        return pick >= last ? pick + 1 : pick;
    }

    /// <summary>
    /// Where the couple's sounds play now, null when a partner it needs is gone.
    /// </summary>
    static Vector3? Spot(Playing playing, Func<CharacterId, Vector3?> where) => playing.Sounds.At switch
    {
        SoundSpot.SireClip => where(playing.Sire),
        SoundSpot.BirthClip => where(playing.Birth),
        _ => where(playing.Sire) is { } a && where(playing.Birth) is { } b ? (a + b) / 2 : null,
    };
}
