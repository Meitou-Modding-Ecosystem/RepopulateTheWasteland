namespace RepopulateTheWasteland.Families;

/// <summary>
/// A pair of clips that fit together, played while a couple lies together in a double bed (docs/repopulate-the-wasteland.md "Couple
/// animations"): the partner who sires plays <see cref="SireClip"/> (in a spooning pair, the big spoon), the one who births
/// <see cref="BirthClip"/> (<see cref="Conception.BirthClipFirst"/> picks who). Clip names are animation names the game knows (its own or a mod's).
/// </summary>
public sealed record CoupleAnimation(string Id, string Name, string SireClip, string BirthClip)
{
    /// <summary>
    /// Optional placement, asked each time the couple lies together: the two clips for this bed and pair (pre-baked variants per side, bed or
    /// race), or null to have both sleep as usual. Without it the pair plays <see cref="SireClip"/> and <see cref="BirthClip"/>.
    /// </summary>
    public Func<CouplePlacement, CouplePlay?>? Place { get; init; }
}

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

/// <summary>
/// The BUILDING records that count as double beds: every one whose data sets <see cref="BedKeys.DoubleBed"/>, the mod's own Double Bed among
/// them, and those code mods add (<see cref="IRepopulateApi.AddDoubleBed"/>).
/// </summary>
public sealed class BedBook
{
    /// <summary>
    /// The beds' BUILDING string ids.
    /// </summary>
    readonly HashSet<string> _ids = [];

    /// <summary>
    /// The beds' BUILDING string ids.
    /// </summary>
    public IReadOnlyCollection<string> All => _ids;

    /// <summary>
    /// Adds a bed by its BUILDING string id (again: nothing).
    /// </summary>
    public void Add(string building) => _ids.Add(building);

    /// <summary>
    /// Whether the building <paramref name="recordId"/> counts as a double bed.
    /// </summary>
    public bool Has(string? recordId) => recordId is not null && _ids.Contains(recordId);

    /// <summary>
    /// The beds the data marks with <see cref="BedKeys.DoubleBed"/>.
    /// </summary>
    public static BedBook FromData(Meitou.Data.GameDatabase data)
    {
        var book = new BedBook();
        foreach (var record in data.OfType(Meitou.Data.Fcs.FcsRecordType.Building))
        {
            if (record.GetBool(BedKeys.DoubleBed)) book.Add(record.StringId);
        }

        return book;
    }
}
