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
    /// race), or null to have both sleep as usual. Without it the pair plays <see cref="SireClip"/> and <see cref="BirthClip"/>, each at its
    /// partner's use node (on the Double Bed, on the floor beside the mattress: bake the move onto it into the clips, per node as
    /// <see cref="OwnClips.Place"/> does, or set roots).
    /// </summary>
    public Func<CouplePlacement, CouplePlay?>? Place { get; init; }

    /// <summary>
    /// The mod the pair comes from, shown in the list of couple animations (null: the mod file of the sire clip's record).
    /// </summary>
    public string? Source { get; init; }

    /// <summary>
    /// Whether the player can trade these parts. True for packs registered before fixed roles were supported.
    /// </summary>
    public bool AllowSwap { get; init; } = true;

    /// <summary>
    /// The surface the pair was made for. Null opts into all surfaces. Unmarked beds and pairs use a mattress.
    /// </summary>
    public string? Surface { get; init; } = "mattress";

    /// <summary>
    /// Optional sounds played while the pair plays (<see cref="AnimationSounds"/>): one clip repeated, or several in order or at random. A
    /// placement's <see cref="CouplePlay.Sounds"/> replaces them for that bed and pair.
    /// </summary>
    public AnimationSounds? Sounds { get; init; }
}

/// <summary>
/// The player's choices for couple animations, kept as text in <see cref="FamilySettings.AnimationChoices"/>: the ids turned off, the ids
/// whose sire and birth clips are swapped, and the furniture the player let an animation use or kept it off whatever its surface says
/// (<c>off=a,b;swap=c;fon=a&gt;bed;foff=c&gt;bed</c>, docs/repopulate-the-wasteland.md "Furniture for each animation").
/// </summary>
public sealed record AnimationChoices(IReadOnlySet<string> Off, IReadOnlySet<string> Swapped)
{
    /// <summary>
    /// The furniture pairs (<see cref="Pair"/>) the player turned on for an animation made for another surface.
    /// </summary>
    public IReadOnlySet<string> FurnitureOn { get; init; } = new HashSet<string>();

    /// <summary>
    /// The furniture pairs (<see cref="Pair"/>) the player kept an animation off, whatever its surface says.
    /// </summary>
    public IReadOnlySet<string> FurnitureOff { get; init; } = new HashSet<string>();

    /// <summary>
    /// An animation and a BUILDING as one entry of <see cref="FurnitureOn"/> or <see cref="FurnitureOff"/>.
    /// </summary>
    public static string Pair(string animation, string building) => animation + ">" + building;

    /// <summary>
    /// The player's pick for <paramref name="animation"/> on <paramref name="building"/>: true on, false off, null as its surface says.
    /// </summary>
    public bool? Furniture(string animation, string? building)
    {
        if (building is null) return null;

        string pair = Pair(animation, building);
        if (FurnitureOn.Contains(pair)) return true;
        return FurnitureOff.Contains(pair) ? false : null;
    }

    /// <summary>
    /// These choices with the player's pick for <paramref name="animation"/> on <paramref name="building"/> set to <paramref name="pick"/>
    /// (null: back to what its surface says).
    /// </summary>
    public AnimationChoices WithFurniture(string animation, string building, bool? pick)
    {
        string pair = Pair(animation, building);
        HashSet<string> on = new(FurnitureOn, StringComparer.Ordinal), off = new(FurnitureOff, StringComparer.Ordinal);
        on.Remove(pair);
        off.Remove(pair);
        if (pick == true) on.Add(pair);
        else if (pick == false) off.Add(pair);
        return this with { FurnitureOn = on, FurnitureOff = off };
    }

    /// <summary>
    /// No choices: every animation on, none swapped.
    /// </summary>
    public static readonly AnimationChoices None = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>
    /// The choices in <paramref name="text"/>; parts it does not know are ignored.
    /// </summary>
    public static AnimationChoices Parse(string? text)
    {
        HashSet<string> off = new(StringComparer.Ordinal), swapped = new(StringComparer.Ordinal);
        HashSet<string> furnitureOn = new(StringComparer.Ordinal), furnitureOff = new(StringComparer.Ordinal);
        foreach (string part in (text ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length < 2) continue;

            var ids = pair[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            switch (pair[0].Trim())
            {
                case "off": off.UnionWith(ids); break;
                case "swap": swapped.UnionWith(ids); break;
                case "fon": furnitureOn.UnionWith(ids.Where(IsPair)); break;
                case "foff": furnitureOff.UnionWith(ids.Where(IsPair)); break;
            }
        }

        return new AnimationChoices(off, swapped) { FurnitureOn = furnitureOn, FurnitureOff = furnitureOff };
    }

    /// <summary>
    /// The choices as text, ids sorted (empty for none).
    /// </summary>
    public string Format()
    {
        var parts = new List<string>();
        if (Off.Count > 0) parts.Add("off=" + string.Join(",", Off.Order(StringComparer.Ordinal)));
        if (Swapped.Count > 0) parts.Add("swap=" + string.Join(",", Swapped.Order(StringComparer.Ordinal)));
        if (FurnitureOn.Count > 0) parts.Add("fon=" + string.Join(",", FurnitureOn.Order(StringComparer.Ordinal)));
        if (FurnitureOff.Count > 0) parts.Add("foff=" + string.Join(",", FurnitureOff.Order(StringComparer.Ordinal)));
        return string.Join(";", parts);
    }

    /// <summary>
    /// Whether <paramref name="text"/> names an animation and a building (<see cref="Pair"/>).
    /// </summary>
    static bool IsPair(string text)
    {
        int at = text.IndexOf('>');
        return at > 0 && at < text.Length - 1;
    }

    /// <summary>
    /// These choices with <paramref name="id"/> turned on or off.
    /// </summary>
    public AnimationChoices Toggled(string id) => this with { Off = Flip(Off, id) };

    /// <summary>
    /// These choices with <paramref name="id"/>'s sire and birth clips swapped, or swapped back.
    /// </summary>
    public AnimationChoices SwappedOver(string id) => this with { Swapped = Flip(Swapped, id) };

    static HashSet<string> Flip(IReadOnlySet<string> set, string id)
    {
        var flipped = new HashSet<string>(set, StringComparer.Ordinal);
        if (!flipped.Remove(id)) flipped.Add(id);
        return flipped;
    }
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
    /// The player's choices in force (the settings' by default).
    /// </summary>
    public Func<AnimationChoices> Choices { get; set; } = () => FamilySettings.Current.Choices;

    /// <summary>
    /// Whether the animation <paramref name="id"/> is registered and not turned off.
    /// </summary>
    public bool IsOn(string? id) => Find(id) is not null && !Choices().Off.Contains(id!);

    /// <summary>
    /// The animation a new couple starts with: <see cref="Default"/> unless it is turned off (then the game's own sleeping).
    /// </summary>
    public string? StartWith => IsOn(Default) ? Default : null;

    /// <summary>
    /// The animations <paramref name="couple"/> may lie together with: on in the settings and not turned off for them, in registration order.
    /// </summary>
    public IReadOnlyList<CoupleAnimation> ForCouple(Couple couple) =>
        [.. _all.Where(a => !Choices().Off.Contains(a.Id) && !couple.Off.Contains(a.Id))];

    /// <summary>
    /// The animation <paramref name="couple"/> lies together with tonight (null: none may play): one of <see cref="ForCouple"/> by
    /// <paramref name="roll"/>, a number fixed for the couple and the night, so it holds all night and changes night to night.
    /// </summary>
    public CoupleAnimation? Tonight(Couple couple, ulong roll) => Tonight(couple, roll, null);

    /// <summary>
    /// Limit the nightly roll to the bed's surface before invoking any placement callback. Null keeps the unrestricted lookup.
    /// </summary>
    public CoupleAnimation? Tonight(Couple couple, ulong roll, string? surface) => Tonight(couple, roll, surface, null);

    /// <summary>
    /// Limit the nightly roll to the animations that fit the bed (<see cref="Fits"/>): its surface, or the player's pick for its BUILDING
    /// <paramref name="building"/>. A null surface keeps the unrestricted lookup, but for furniture the player kept an animation off.
    /// </summary>
    public CoupleAnimation? Tonight(Couple couple, ulong roll, string? surface, string? building)
    {
        var choices = Choices();
        bool Eligible(CoupleAnimation a) => (surface is null ? choices.Furniture(a.Id, building) != false : Fits(a, building, surface, choices))
            && !choices.Off.Contains(a.Id) && !couple.Off.Contains(a.Id);

        int count = 0;
        foreach (var animation in _all)
            if (Eligible(animation)) count++;
        if (count == 0) return null;

        int pick = (int)(roll % (ulong)count);
        foreach (var animation in _all)
            if (Eligible(animation) && pick-- == 0) return animation;
        return null;
    }

    /// <summary>
    /// Whether <paramref name="animation"/> is made for a bed of <paramref name="surface"/>: its own surface, or one for every surface.
    /// </summary>
    public static bool MadeFor(CoupleAnimation animation, string surface) => animation.Surface is null || animation.Surface == surface;

    /// <summary>
    /// Whether <paramref name="animation"/> may play on the BUILDING <paramref name="building"/> of <paramref name="surface"/>: the player's
    /// pick for it when they made one, else whether it is made for that surface (<see cref="MadeFor"/>).
    /// </summary>
    public bool Fits(CoupleAnimation animation, string? building, string surface) => Fits(animation, building, surface, Choices());

    static bool Fits(CoupleAnimation animation, string? building, string surface, AnimationChoices choices) =>
        choices.Furniture(animation.Id, building) ?? MadeFor(animation, surface);

    /// <summary>
    /// Whether the player put <paramref name="animation"/> on furniture it is not made for: it then plays there anyway
    /// (<see cref="CoupleStaging.Resolve(CoupleAnimation, CouplePlacement, bool, bool)"/>).
    /// </summary>
    public bool Forced(CoupleAnimation animation, string? building, string surface) =>
        !MadeFor(animation, surface) && Choices().Furniture(animation.Id, building) == true;

    /// <summary>
    /// Whether <paramref name="couple"/> plays <paramref name="animation"/> with its parts swapped: by the settings or for them, not both.
    /// </summary>
    public bool IsSwapped(Couple couple, string animation) =>
        Find(animation) is { AllowSwap: true } && (Choices().Swapped.Contains(animation) ^ couple.Swapped.Contains(animation));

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
    /// The choice after <paramref name="id"/> in the player's cycle: none, then each animation that is on, then none again.
    /// </summary>
    public string? Next(string? id)
    {
        int at = Find(id) is { } current ? _all.IndexOf(current) : -1;
        var off = Choices().Off;
        for (int i = at + 1; i < _all.Count; i++)
            if (!off.Contains(_all[i].Id)) return _all[i].Id;

        return null;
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
