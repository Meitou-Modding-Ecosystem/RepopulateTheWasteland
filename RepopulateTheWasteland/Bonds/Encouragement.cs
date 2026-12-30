using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The board's encouragement (docs/repopulate-the-wasteland.md "Encouragement"): the player encourages two characters, and each of them, in each
/// chat slot (the setting's hours between chats, counted from the game's start), keeps that slot for the other with <see cref="HoldChance"/>.
/// A held slot waits for a fitting moment with the partner: the character chats with no one else in it, even when that leaves it unused. Story
/// beats of a couple are not chats and are never held.
/// </summary>
public static class Encouragement
{
    /// <summary>
    /// The chance a slot is held for the encouraged partner (decided: 1 in 2).
    /// </summary>
    public const double HoldChance = 0.5;

    /// <summary>
    /// Salt of the hold rolls.
    /// </summary>
    const ulong HoldSalt = 0x5254_5745_4E43_4F55;

    /// <summary>
    /// The chat slot <paramref name="now"/> falls in: whole spans of <paramref name="gapHours"/> game hours since the game's start.
    /// </summary>
    public static long Slot(double now, int gapHours) => (long)Math.Floor(now / Math.Max(1, gapHours));

    /// <summary>
    /// Whether <paramref name="who"/> holds <paramref name="slot"/> for their encouraged partner: a roll fixed per world, character and slot.
    /// </summary>
    public static bool Holds(ulong seed, LastingId who, long slot, RngPurpose purpose) =>
        Rng.Float(Rng.Hash(seed, who.Value, purpose, HoldSalt ^ (ulong)slot)) < HoldChance;

    /// <summary>
    /// Whom each character holds the slot for this time, by lasting id: the encouraged characters whose roll holds it.
    /// </summary>
    public static Dictionary<LastingId, LastingId> Held(BondBook book, ulong seed, long slot, RngPurpose purpose)
    {
        var held = new Dictionary<LastingId, LastingId>();
        foreach (var (a, b) in book.Encouraged)
        {
            if (Holds(seed, new(a), slot, purpose)) held[new(a)] = new(b);
            if (Holds(seed, new(b), slot, purpose)) held[new(b)] = new(a);
        }

        return held;
    }

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> may chat: neither holds the slot for someone else.
    /// </summary>
    public static bool MayChat(IReadOnlyDictionary<LastingId, LastingId> held, LastingId a, LastingId b) =>
        (!held.TryGetValue(a, out var forA) || forA == b) && (!held.TryGetValue(b, out var forB) || forB == a);
}
