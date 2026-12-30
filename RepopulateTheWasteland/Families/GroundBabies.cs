using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// Babies left on the ground and the predators that come for them (docs/repopulate-the-wasteland.md "Babies on the ground"): a wild animal that
/// eats bodies or attacks people notices a baby within <see cref="NoticeRange"/> and goes to it; once within <see cref="EatReach"/> it eats,
/// taking <see cref="EatenPerSecond"/> of the baby's <see cref="Health"/> a second, and a baby with none left is gone. A big red warning (<see
/// cref="Alerts"/>) goes up when a predator is near, when it starts eating and when the baby is devoured. A baby the mod itself laid on the
/// ground is safe for <see cref="LaidSafeHours"/>; a crib or a meal brings one back to full health. Runs in the family check, serial.
/// </summary>
public sealed class GroundBabies(FamilyBook book, Action<string> log)
{
    #region Rules

    /// <summary>
    /// A baby's full health.
    /// </summary>
    public const float Health = 100;

    /// <summary>
    /// The health a baby loses each game second while a predator eats it.
    /// </summary>
    public const float EatenPerSecond = 10;

    /// <summary>
    /// How near a predator notices a baby on the ground, in world units (50 m).
    /// </summary>
    public const float NoticeRange = 500;

    /// <summary>
    /// How near a predator must be to eat, in world units (3 m).
    /// </summary>
    public const float EatReach = 30;

    /// <summary>
    /// The game hours a baby the mod itself laid on the ground (a birth with no room to carry it, a baby taken out of where it may not be)
    /// is safe from predators.
    /// </summary>
    public const double LaidSafeHours = 1;

    /// <summary>
    /// The game seconds between two move orders to a predator on its way to a baby.
    /// </summary>
    public const float ResendSeconds = 5;

    /// <summary>
    /// Whether <paramref name="cold"/> is a predator for a baby: a conscious wild animal (not the player's) that eats bodies (its look has a
    /// mouth to carry them) or whose faction is hostile to <paramref name="player"/>'s.
    /// </summary>
    public static bool Predator(World world, FactionRelations? relations, int player, CharacterCold cold) =>
        CharacterFacts.Animal(cold) && !cold.IsPlayer && CharacterFacts.Conscious(cold)
        && (FeedSystem.HasMouth(cold) || CharacterFacts.HostileToPlayer(relations, player, cold.Faction, false));

    /// <summary>
    /// Brings <paramref name="baby"/> back to full health (a crib, a meal).
    /// </summary>
    public static void Heal(Baby baby) => baby.Health = Health;

    #endregion

    #region Step

    /// <summary>
    /// The tick of the last step (-1 before the first: a loaded game counts from its first check).
    /// </summary>
    long _stepped = -1;

    /// <summary>
    /// How far each baby's danger has gone, so each warning goes up once: by the baby's key. Not saved (a load may warn again).
    /// </summary>
    readonly Dictionary<ulong, Danger> _danger = [];

    /// <summary>
    /// When each predator on its way to a baby was last given its move order, by its slot and generation.
    /// </summary>
    readonly Dictionary<CharacterId, long> _sent = [];

    /// <summary>
    /// Marks the babies the mod laid on the ground (<paramref name="laid"/>) safe for a while, heals the ones in a crib, and for each baby on
    /// the ground sends the predators near it, lets those in reach eat, and raises the warnings.
    /// </summary>
    public void Step(World world, FactionRelations? relations, double now, IReadOnlyList<ItemInstance> laid)
    {
        float seconds = _stepped < 0 ? 0 : (world.Tick - _stepped) * world.TickSeconds;
        _stepped = world.Tick;

        MarkLaid(laid, now);
        foreach (var baby in book.Babies.Values.Where(b => b.Crib is not null)) Heal(baby);

        var lying = OnTheGround(world);
        foreach (ulong key in _danger.Keys.Where(k => !lying.Any(l => l.Baby.Key == k)).ToArray()) _danger.Remove(key);
        foreach (var gone in _sent.Keys.Where(c => !world.Characters.TryResolveNext(c, out _)).ToArray()) _sent.Remove(gone);

        foreach (var (baby, item) in lying)
        {
            if (now < baby.SafeUntil) continue;

            Threats(world, relations, baby, item, seconds);
        }
    }

    /// <summary>
    /// The babies on the ground, each with its Baby item, in key order.
    /// </summary>
    List<(Baby Baby, GroundItem Item)> OnTheGround(World world)
    {
        var found = new List<(Baby, GroundItem)>();
        foreach (var g in world.GroundItems.All)
        {
            if (Babies.Holds(g.Item.Record) && Babies.Key(g.Item.ModTag) is { } key && book.Babies.TryGetValue(key, out var baby))
                found.Add((baby, g));
        }

        return [.. found.OrderBy(f => f.Item1.Key)];
    }

    /// <summary>
    /// The babies of <paramref name="laid"/> are safe until <see cref="LaidSafeHours"/> from <paramref name="now"/>.
    /// </summary>
    void MarkLaid(IReadOnlyList<ItemInstance> laid, double now)
    {
        foreach (var item in laid)
        {
            if (Babies.Key(item.ModTag) is { } key && book.Babies.TryGetValue(key, out var baby)) baby.SafeUntil = now + LaidSafeHours;
        }
    }

    /// <summary>
    /// The predators near one baby on the ground: those in reach eat it, the rest are sent to it; the warnings go up as the danger grows.
    /// </summary>
    void Threats(World world, FactionRelations? relations, Baby baby, GroundItem item, float seconds)
    {
        var near = Near(world, relations, item.Position);
        if (near.Count == 0)
        {
            _danger.Remove(baby.Key);
            return;
        }

        bool eating = near.Any(p => p.Distance <= EatReach);
        Warn(world, baby, eating ? Danger.Eaten : Danger.Near);
        foreach (var (who, distance) in near)
        {
            if (distance > EatReach) Send(world, who, item.Position);
        }

        if (!eating) return;

        baby.Health -= EatenPerSecond * seconds;
        if (baby.Health <= 0) Devour(world, baby, item);
    }

    /// <summary>
    /// The predators within <see cref="NoticeRange"/> of <paramref name="at"/> with their distances, in slot order.
    /// </summary>
    static List<(CharacterId Who, float Distance)> Near(World world, FactionRelations? relations, Vector3 at)
    {
        var table = world.Characters;
        int player = world.Player.Faction;
        var found = new List<(CharacterId, float)>();
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { } cold) continue;

            float distance = Vector3.Distance(table.Next[s].Position, at);
            if (distance <= NoticeRange && Predator(world, relations, player, cold)) found.Add((table.IdOf(s), distance));
        }

        return found;
    }

    /// <summary>
    /// Sends <paramref name="who"/> to the baby at <paramref name="at"/>, again every <see cref="ResendSeconds"/> while it is on its way.
    /// </summary>
    void Send(World world, CharacterId who, Vector3 at)
    {
        long every = (long)MathF.Ceiling(ResendSeconds / world.TickSeconds);
        if (_sent.TryGetValue(who, out long last) && world.Tick - last < every) return;

        _sent[who] = world.Tick;
        world.GiveOrder(who, TaskType.MoveCusOrdered, point: at);
    }

    /// <summary>
    /// The baby is gone: its item is taken off the ground and it leaves the book, with the last warning.
    /// </summary>
    void Devour(World world, Baby baby, GroundItem item)
    {
        world.GroundItems.Take(item.Id);
        book.Babies.Remove(baby.Key);
        _danger.Remove(baby.Key);
        Alert(world, Danger.Devoured, ModText.Format("The baby of {1} and {2} has been devoured.", Nursery.Name(world, baby.BirthParent),
            Nursery.Name(world, baby.OtherParent)));
        log($"baby {baby.Key} devoured on the ground");
    }

    #endregion

    #region Warnings

    /// <summary>
    /// How far a baby's danger has gone.
    /// </summary>
    public enum Danger
    {
        /// <summary>
        /// No predator near.
        /// </summary>
        None,

        /// <summary>
        /// A predator is near and coming.
        /// </summary>
        Near,

        /// <summary>
        /// A predator is eating it.
        /// </summary>
        Eaten,

        /// <summary>
        /// It is gone.
        /// </summary>
        Devoured,
    }

    /// <summary>
    /// The warnings raised so far, newest last, numbered from 1; the interface shows each one new to it. Only the last few are kept.
    /// </summary>
    public IReadOnlyList<DangerAlert> Alerts { get; private set; } = [];

    /// <summary>
    /// The number of the last warning.
    /// </summary>
    long _alerted;

    /// <summary>
    /// How many warnings are kept.
    /// </summary>
    const int KeptAlerts = 8;

    /// <summary>
    /// Raises the warning for <paramref name="danger"/> once, when the baby's danger first reaches it.
    /// </summary>
    void Warn(World world, Baby baby, Danger danger)
    {
        if (_danger.GetValueOrDefault(baby.Key) >= danger) return;

        _danger[baby.Key] = danger;
        string birth = Nursery.Name(world, baby.BirthParent), other = Nursery.Name(world, baby.OtherParent);
        Alert(world, danger, danger == Danger.Eaten
            ? ModText.Format("A wild animal is eating the baby of {1} and {2}!", birth, other)
            : ModText.Format("A wild animal is near the baby of {1} and {2}!", birth, other));
    }

    /// <summary>
    /// Posts <paramref name="text"/> as a notice and keeps it as a big warning for the interface.
    /// </summary>
    void Alert(World world, Danger danger, string text)
    {
        world.Post(text);
        // Replaced whole: the interface reads it from the host thread.
        Alerts = [.. Alerts.TakeLast(KeptAlerts - 1), new DangerAlert(++_alerted, danger, text)];
    }

    #endregion
}

/// <summary>
/// One big warning about a baby on the ground: its number (rising), how far the danger has gone, and the text shown.
/// </summary>
public sealed record DangerAlert(long Number, GroundBabies.Danger Danger, string Text);
