namespace RepopulateTheWasteland.Families;

/// <summary>
/// A pair of clips a couple plays while they lie together in a Double Bed (docs/repopulate-the-wasteland.md "Couple animations"): the couple's
/// lower-id partner plays <see cref="ClipA"/>, the other <see cref="ClipB"/>. Clip names are animation names the game knows (its own or a mod's).
/// </summary>
public sealed record CoupleAnimation(string Id, string Name, string ClipA, string ClipB);

/// <summary>
/// The couple animations other mods registered (<see cref="IRepopulateApi.AddCoupleAnimation"/>), in registration order; a couple picks one or
/// none (the game's own sleeping).
/// </summary>
public sealed class AnimationBook
{
    /// <summary>
    /// The animations in registration order.
    /// </summary>
    readonly List<CoupleAnimation> _all = [];

    /// <summary>
    /// The registered animations, in registration order.
    /// </summary>
    public IReadOnlyList<CoupleAnimation> All => _all;

    /// <summary>
    /// The animation a new couple starts with (the mod's own spooning when Kenshi Animations has its clips); null: the game's own sleeping.
    /// </summary>
    public string? Default { get; set; }

    /// <summary>
    /// Registers an animation, replacing one with the same id in place.
    /// </summary>
    public void Register(CoupleAnimation animation)
    {
        int at = _all.FindIndex(a => a.Id == animation.Id);
        if (at >= 0) _all[at] = animation;
        else _all.Add(animation);
    }

    /// <summary>
    /// The animation with <paramref name="id"/>, null for none or one no longer registered.
    /// </summary>
    public CoupleAnimation? Find(string? id) => id is null ? null : _all.Find(a => a.Id == id);

    /// <summary>
    /// The choice after <paramref name="id"/> in the player's cycle: none, then each registered animation, then none again.
    /// </summary>
    public string? Next(string? id)
    {
        int at = Find(id) is { } current ? _all.IndexOf(current) : -1;
        return at + 1 < _all.Count ? _all[at + 1].Id : null;
    }
}
