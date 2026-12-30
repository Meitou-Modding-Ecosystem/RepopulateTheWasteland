using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Cradling (docs/repopulate-the-wasteland.md "Babies"): a grown player character who carries a Baby item, in their inventory or a bag, and
/// stands idle raises their arms (Kenshi Animations' <see cref="In"/>), rocks the baby (<see cref="Hold"/>, looping) and lowers their arms when
/// the baby leaves them (<see cref="Out"/>). The baby is drawn in their arms only while they rock it: the held mesh of its look hung on the left
/// forearm (<see cref="Offset"/>, <see cref="Turn"/>). Any order, a fight or another clip ends it at once. Without the clips (Kenshi Animations
/// missing or older) nobody cradles. Nothing is saved: the engine keeps neither the clip nor the mesh through a save, and cradling starts again.
/// </summary>
public sealed class Cradling(FamilyBook book, Func<World, CharacterId, string, bool>? plays = null)
{
    /// <summary>
    /// The clips: the arms come up (0.8 s), the baby is rocked (a loop), the arms come down (0.8 s).
    /// </summary>
    public const string In = "kr_cradling_in", Hold = "kr_cradling_hold", Out = "kr_cradling_out";

    /// <summary>
    /// The seconds the clips that come in and out last.
    /// </summary>
    public const float InSeconds = 0.8f, OutSeconds = 0.8f;

    /// <summary>
    /// The baby's bone mesh: its key among the character's, and the bone it hangs on.
    /// </summary>
    public const string Key = "rtw.cradle", Bone = "Bip01 L Forearm";

    /// <summary>
    /// Where the held mesh's origin (the middle of its base) sits in the forearm's frame, in game units, and how it is turned there: fitted to
    /// the baby in the arms of the Cradling clip's Blender scene (the basket look, 0.43 m long), the same through the whole Hold loop.
    /// </summary>
    public static readonly Vector3 Offset = new(4.036f, -2.111f, 0.160f);

    /// <summary>
    /// How the held mesh is turned in the forearm's frame (see <see cref="Offset"/>).
    /// </summary>
    public static readonly Quaternion Turn = Quaternion.Normalize(new(-0.07562f, 0.35892f, 0.45953f, 0.80888f));

    /// <summary>
    /// What a cradle is doing: its arms coming up, rocking or going down.
    /// </summary>
    public enum Phase
    {
        In,
        Hold,
        Out,
    }

    /// <summary>
    /// One character's cradling: its phase, the tick that phase ends (the hold: never) and the mesh of the baby it rocks.
    /// </summary>
    public sealed record Cradle(Phase Phase, long Until, string Mesh);

    /// <summary>
    /// Who may cradle by the last family check: each grown player character carrying a baby, with the held mesh of its baby's look.
    /// </summary>
    readonly Dictionary<CharacterId, string> _carriers = [];

    /// <summary>
    /// Who cradles now.
    /// </summary>
    readonly Dictionary<CharacterId, Cradle> _cradles = [];

    /// <summary>
    /// Who cradles now and how.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, Cradle> Cradles => _cradles;

    /// <summary>
    /// Finds who carries a baby (the family check): every living grown player character with a Baby item in their own inventory (not a Baby
    /// Carrier), not a growing child or a toddler.
    /// </summary>
    public void Refresh(World world)
    {
        _carriers.Clear();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: true, Inventory: { } inventory } cold || Toddler.On(cold)) continue;
            if (inventory.Items.FirstOrDefault(i => Babies.Holds(i.Record)) is not { } baby) continue;

            var who = table.IdOf(s);
            if (book.IsChild(world.LastingIds.GetOrGive(who))) continue;
            _carriers[who] = Ids.HeldMesh(baby.Record);
        }
    }

    /// <summary>
    /// Moves every cradle on a tick: a carrier standing idle starts one, a rocking one that lost its baby lowers its arms, and anything else the
    /// character does ends it.
    /// </summary>
    public void Step(World world)
    {
        if (_carriers.Count == 0 && _cradles.Count == 0) return;

        foreach (var who in _carriers.Keys.Union(_cradles.Keys).ToArray())
        {
            if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold)
            {
                _cradles.Remove(who);
                continue;
            }

            bool idle = Idle(world, slot, cold);
            string? mesh = _carriers.GetValueOrDefault(who);
            var now = _cradles.GetValueOrDefault(who);
            Apply(world, who, cold, now, Next(now, idle, mesh, world.Tick, () => CanPlay(world, who), world.TickSeconds));
        }
    }

    /// <summary>
    /// The cradle after <paramref name="now"/> (null: none) on tick <paramref name="tick"/>, for a character who stands idle or not and carries
    /// the baby drawn with <paramref name="mesh"/> (null: none). <paramref name="canPlay"/> asks whether its body plays the three clips.
    /// </summary>
    public static Cradle? Next(Cradle? now, bool idle, string? mesh, long tick, Func<bool> canPlay, float tickSeconds)
    {
        if (!idle) return null;

        return now switch
        {
            null => mesh is not null && canPlay() ? new Cradle(Phase.In, tick + Ticks(InSeconds, tickSeconds), mesh) : null,
            { Phase: Phase.In } when mesh is null => Lower(tick, tickSeconds, now.Mesh),
            { Phase: Phase.In } when tick > now.Until => new Cradle(Phase.Hold, long.MaxValue, mesh!),
            { Phase: Phase.Hold } when mesh is null => Lower(tick, tickSeconds, now.Mesh),
            { Phase: Phase.Hold } when mesh != now.Mesh => now with { Mesh = mesh! },
            { Phase: Phase.Out } when tick > now.Until => null,
            _ => now,
        };
    }

    /// <summary>
    /// The cradle whose arms come down from tick <paramref name="tick"/>.
    /// </summary>
    static Cradle Lower(long tick, float tickSeconds, string mesh) => new(Phase.Out, tick + Ticks(OutSeconds, tickSeconds), mesh);

    /// <summary>
    /// The ticks a clip of <paramref name="seconds"/> lasts, at least one.
    /// </summary>
    public static long Ticks(float seconds, float tickSeconds) => Math.Max(1, (long)MathF.Ceiling(seconds / tickSeconds));

    /// <summary>
    /// Whether a character stands idle for cradling: on their own feet with no task, not moving, out of a bed, cage or seat, not carried, carrying
    /// nobody, not held by a mod and not fighting, and playing no clip but cradling's.
    /// </summary>
    static bool Idle(World world, int slot, Meitou.Simulation.CharacterCold cold)
    {
        ref readonly var hot = ref world.Characters.Next[slot];
        bool still = hot.Task == (byte)CharacterTask.Idle && hot.Velocity.Length() <= Toddler.MovingSpeed;
        return Idle(still, cold.Medical is { Standing: true }, cold.InSomething != HeldState.None, !cold.CarriedBy.IsNone || !cold.Carrying.IsNone,
            cold.ModHold is not null, cold.InCombat, cold.ModClip?.Name);
    }

    /// <summary>
    /// Whether a character stands idle for cradling: still with no task, on their own feet, not held in anything, carrying or carried, held by a
    /// mod or fighting, and playing no clip (<paramref name="clip"/>) but cradling's.
    /// </summary>
    public static bool Idle(bool still, bool standing, bool held, bool carrying, bool modHeld, bool fighting, string? clip) =>
        still && standing && !held && !carrying && !modHeld && !fighting && (clip is null || Ours(clip));

    /// <summary>
    /// Whether <paramref name="clip"/> is one of cradling's.
    /// </summary>
    public static bool Ours(string clip) => clip is In or Hold or Out;

    /// <summary>
    /// Whether the character's body plays the three clips and the game has them.
    /// </summary>
    bool CanPlay(World world, CharacterId who) =>
        plays is not null ? plays(world, who, In) && plays(world, who, Hold) && plays(world, who, Out) : Clips(world, who);

    /// <summary>
    /// Whether the game's library has the three clips and the character's body plays them.
    /// </summary>
    static bool Clips(World world, CharacterId who) =>
        world.SystemOf<AnimationSystem>()?.Library is { } library
        && new[] { In, Hold, Out }.All(c => library.IndexOf(c) >= 0 && BodyClips.Plays(world, who, c));

    /// <summary>
    /// Sets the character's clip and the baby in their arms for the cradle going from <paramref name="was"/> to <paramref name="next"/>.
    /// </summary>
    void Apply(World world, CharacterId who, Meitou.Simulation.CharacterCold cold, Cradle? was, Cradle? next)
    {
        if (next is null)
        {
            _cradles.Remove(who);
            if (was is null) return;

            if (cold.ModClip is { } clip && Ours(clip.Name)) cold.ModClip = null;
            cold.RemoveBoneMesh(Key);
            return;
        }

        _cradles[who] = next;
        if (next == was) return;

        if (next.Phase == Phase.Hold) cold.SetBoneMesh(new Meitou.Simulation.BoneMesh(Key, next.Mesh, Bone, Offset, Turn));
        else cold.RemoveBoneMesh(Key);
        if (next.Phase != was?.Phase) cold.ModClip = new ModClip(ClipOf(next.Phase), next.Until);
    }

    /// <summary>
    /// The clip of <paramref name="phase"/>.
    /// </summary>
    public static string ClipOf(Phase phase) => phase switch
    {
        Phase.In => In,
        Phase.Hold => Hold,
        _ => Out,
    };
}
