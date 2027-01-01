using System.Text;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A couple the player paired: two characters by lasting id, whether they are trying for a child, the last game day a night together was
/// rolled, the couple animation they last lay together with, and the animations the player turned off or swapped for them.
/// </summary>
public sealed class Couple(LastingId a, LastingId b)
{
    /// <summary>
    /// The partner with the lower id.
    /// </summary>
    public LastingId A { get; } = a.Value <= b.Value ? a : b;

    /// <summary>
    /// The partner with the higher id.
    /// </summary>
    public LastingId B { get; } = a.Value <= b.Value ? b : a;

    /// <summary>
    /// Whether they are trying for a child (off when paired).
    /// </summary>
    public bool Trying { get; set; }

    /// <summary>
    /// The last game day (whole days of game hours) whose night was rolled; -1 for none.
    /// </summary>
    public long RolledDay { get; set; } = -1;

    /// <summary>
    /// The couple animation they lie together with tonight, or last did (an id of <see cref="AnimationBook"/>); null: none yet.
    /// </summary>
    public string? Animation { get; set; }

    /// <summary>
    /// The couple animations turned off for them (every other one that is on in the settings may play).
    /// </summary>
    public HashSet<string> Off { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The couple animations whose sire and birth clips are swapped for them (on top of the settings' swap).
    /// </summary>
    public HashSet<string> Swapped { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Whether <paramref name="id"/> is one of them.
    /// </summary>
    public bool Has(LastingId id) => A == id || B == id;

    /// <summary>
    /// The other partner of <paramref name="id"/>.
    /// </summary>
    public LastingId Other(LastingId id) => A == id ? B : A;
}

/// <summary>
/// A pregnancy: who carries, the other parent, and the game hours of conception.
/// </summary>
public sealed record Expecting(LastingId Carrier, LastingId Other, double Conceived);

/// <summary>
/// A child's line: its birth parent and other parent, the game hours of its birth, and whether it has grown.
/// </summary>
public sealed class Lineage(LastingId child, LastingId birthParent, LastingId otherParent, double born)
{
    /// <summary>
    /// The child.
    /// </summary>
    public LastingId Child { get; } = child;

    /// <summary>
    /// The parent who birthed it.
    /// </summary>
    public LastingId BirthParent { get; set; } = birthParent;

    /// <summary>
    /// The other parent.
    /// </summary>
    public LastingId OtherParent { get; set; } = otherParent;

    /// <summary>
    /// Game hours of the birth.
    /// </summary>
    public double Born { get; set; } = born;

    /// <summary>
    /// Game hours it was born, which the birth parent's postpartum counts from: <see cref="Born"/> unless it rode in a carrier first, when it is
    /// the baby's birth and <see cref="Born"/> its age up.
    /// </summary>
    public double Delivered { get; set; } = born;

    /// <summary>
    /// Whether it has grown up (no more growth, learning bonus or pairing ban).
    /// </summary>
    public bool Grown { get; set; }

    /// <summary>
    /// The <c>Height</c> slider it starts at (the toddler's, <see cref="ToddlerBody.Start"/>; its race's least before 0.36.0); NaN until set at
    /// the birth.
    /// </summary>
    public float StartHeight { get; set; } = float.NaN;

    /// <summary>
    /// The <c>Height</c> slider it grows to (its blended adult look); NaN until set at the birth.
    /// </summary>
    public float AdultHeight { get; set; } = float.NaN;

    /// <summary>
    /// The last growth step's progress (0 to 1), so a look is edited only when it moved.
    /// </summary>
    public float Shown { get; set; }

    /// <summary>
    /// The other sliders it grows, by name: the toddler value it started at and its adult look's (<see cref="ToddlerBody"/>); empty for a child
    /// that stood up before 0.36.0, which grows only in height.
    /// </summary>
    public Dictionary<string, (float Start, float Adult)> Body { get; } = [];

    /// <summary>
    /// The id of the mod that registered this child through <see cref="RepopulateApi"/>; null for a child born here (layout 6).
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// The age in game days the registering mod holds this child at, re-applied each check so it does not grow here; NaN while this mod ages it
    /// (layout 6).
    /// </summary>
    public double HeldAge { get; set; } = double.NaN;

    /// <summary>
    /// The head it inherited, given back once it is grown while it shows a plain one (<see cref="ChildLooks"/>); null until it is first kept to a
    /// child's head (layout 8).
    /// </summary>
    public string? GrownHead { get; set; }

    /// <summary>
    /// The hair it inherited, given back once it is grown while it shows a short style (<see cref="ChildLooks"/>); null until it is first kept to
    /// a child's hair (layout 8).
    /// </summary>
    public string? GrownHair { get; set; }

    /// <summary>
    /// Whether <paramref name="id"/> is one of its parents.
    /// </summary>
    public bool IsParent(LastingId id) => !id.IsNone && (BirthParent == id || OtherParent == id);
}

/// <summary>
/// A birth: who gave it and the game hours it came (<see cref="FamilyBook.Deliveries"/>).
/// </summary>
public readonly record struct Delivery(LastingId BirthParent, double At);

/// <summary>
/// The player's override of a character's race roles, set in the character editor (null: the race's).
/// </summary>
public readonly record struct RoleOverride(bool? Sire, bool? Birth);

/// <summary>
/// Everything the mod keeps per game, keyed by lasting ids (docs/repopulate-the-wasteland.md "Saving"): couples, pregnancies, babies, lineages,
/// the wait after a birth and the editor's overrides. Read and changed in the system's serial step only.
/// </summary>
public sealed class FamilyBook
{
    /// <summary>
    /// The sidecar layout's version.
    /// </summary>
    public const int SaveVersion = 9;

    /// <summary>
    /// The couples.
    /// </summary>
    public List<Couple> Couples { get; } = [];

    /// <summary>
    /// The pregnancies by carrier. Only <see cref="Conceive"/> starts one, and it refuses a child: nothing else writes here but a save.
    /// </summary>
    public IReadOnlyDictionary<LastingId, Expecting> Pregnancies => _pregnancies;

    readonly Dictionary<LastingId, Expecting> _pregnancies = [];

    /// <summary>
    /// Every child born, by child.
    /// </summary>
    public Dictionary<LastingId, Lineage> Lineages { get; } = [];

    /// <summary>
    /// The babies not yet aged up, by key (<see cref="Baby.Key"/>).
    /// </summary>
    public Dictionary<ulong, Baby> Babies { get; } = [];

    /// <summary>
    /// The key the next baby born gets.
    /// </summary>
    public ulong NextBaby { get; set; } = 1;

    /// <summary>
    /// The counter of the lasting ids given to relatives another mod registered who are not in the world (<see cref="ChildRegistry.Unknown"/>,
    /// layout 6).
    /// </summary>
    public uint NextUnknown { get; set; } = 1;

    /// <summary>
    /// The lasting ids given to relatives another mod registered by a key of its own, by <c>source + "\n" + key</c> (layout 6).
    /// </summary>
    public Dictionary<string, LastingId> Absent { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The names other mods gave relatives who may not be in the world (dead, or never met), shown when the character can't be found (layout 6).
    /// </summary>
    public Dictionary<LastingId, string> Names { get; } = [];

    /// <summary>
    /// Game hours until which a parent can't conceive (the wait after a birth).
    /// </summary>
    public Dictionary<LastingId, double> RestUntil { get; } = [];

    /// <summary>
    /// The editor's role overrides.
    /// </summary>
    public Dictionary<LastingId, RoleOverride> Overrides { get; } = [];

    #region Couples

    /// <summary>
    /// The couples <paramref name="id"/> is in (a character may have several partners), by partner id.
    /// </summary>
    public IEnumerable<Couple> CouplesOf(LastingId id) =>
        id.IsNone ? [] : Couples.Where(c => c.Has(id)).OrderBy(c => c.Other(id).Value);

    /// <summary>
    /// The partners of <paramref name="id"/>, by id; empty for none.
    /// </summary>
    public IEnumerable<LastingId> PartnersOf(LastingId id) => CouplesOf(id).Select(c => c.Other(id));

    /// <summary>
    /// The couple of <paramref name="a"/> and <paramref name="b"/>, null when they are not one.
    /// </summary>
    public Couple? CoupleOf(LastingId a, LastingId b) => a.IsNone || b.IsNone || a == b ? null : Couples.Find(c => c.Has(a) && c.Has(b));

    /// <summary>
    /// Pairs two characters. Each keeps any other couple they are in: a character may have several partners at once. True when they are a
    /// couple afterwards (already one: nothing changes); false (nothing changed) for one character twice, a child, or close kin.
    /// </summary>
    public bool Pair(LastingId a, LastingId b)
    {
        if (a.IsNone || b.IsNone || a == b || IsChild(a) || IsChild(b) || Kinship.Close(this, a, b)) return false;
        if (CoupleOf(a, b) is not null) return true;

        Couples.Add(new Couple(a, b));
        return true;
    }

    /// <summary>
    /// Ends the couple of <paramref name="a"/> and <paramref name="b"/>; each keeps their other couples.
    /// </summary>
    public void Unpair(LastingId a, LastingId b) => Couples.RemoveAll(c => c.Has(a) && c.Has(b) && a != b);

    /// <summary>
    /// Ends every couple <paramref name="id"/> is in (one registered as a child).
    /// </summary>
    public void UnpairAll(LastingId id) => Couples.RemoveAll(c => c.Has(id));

    /// <summary>
    /// Every birth: each child's (at its delivery) and each baby's not yet aged up.
    /// </summary>
    public IEnumerable<Delivery> Deliveries() =>
        Lineages.Values
            .Where(l => l.Source is null)
            .Select(l => new Delivery(l.BirthParent, l.Delivered))
            .Concat(Babies.Values.Select(b => new Delivery(b.BirthParent, b.Born)));

    /// <summary>
    /// Characters that may be children from outside this mod (<see cref="Families.OutsideChildren"/>), found again at every family check and
    /// not saved.
    /// </summary>
    public HashSet<LastingId> Outside { get; } = [];

    /// <summary>
    /// Whether <paramref name="id"/> is a child not yet grown: this mod's, one another mod registered, or one that may be another mod's.
    /// </summary>
    public bool IsChild(LastingId id) => Lineages.TryGetValue(id, out var line) && !line.Grown || Outside.Contains(id);

    /// <summary>
    /// Whether neither partner of <paramref name="couple"/> is a growing child, born here, registered or another mod's: only then does the
    /// couple lie together, play an animation or its sounds, or try for a child. A couple paired before one of them was registered as a child
    /// stays in the book but does none of it.
    /// </summary>
    public bool BothGrown(Couple couple) => !IsChild(couple.A) && !IsChild(couple.B);

    /// <summary>
    /// Whether <paramref name="id"/> is either parent of a pregnancy.
    /// </summary>
    public bool Expecting(LastingId id) => !id.IsNone && Pregnancies.Values.Any(p => p.Carrier == id || p.Other == id);

    /// <summary>
    /// The one door to a pregnancy: starts <paramref name="p"/> unless either parent is missing, both are one character, either is a child
    /// (<see cref="IsChild"/>) or the carrier already carries. Returns whether it started.
    /// </summary>
    public bool Conceive(Expecting p)
    {
        if (!MayConceive(p) || _pregnancies.ContainsKey(p.Carrier)) return false;

        _pregnancies[p.Carrier] = p;
        return true;
    }

    /// <summary>
    /// Moves the conception time of the carrier's pregnancy (a debug row). Returns false, and changes nothing, when there is none or a parent
    /// is a child.
    /// </summary>
    public bool Reschedule(LastingId carrier, double conceived)
    {
        if (!_pregnancies.TryGetValue(carrier, out var p) || !MayConceive(p)) return false;

        _pregnancies[carrier] = p with { Conceived = conceived };
        return true;
    }

    /// <summary>
    /// Ends the carrier's pregnancy (a birth, or one a child is part of). Returns whether there was one.
    /// </summary>
    public bool EndPregnancy(LastingId carrier) => _pregnancies.Remove(carrier);

    /// <summary>
    /// The pregnancies a child is part of as either parent: each is ended at once (a save from before a parent counted as a child).
    /// </summary>
    public IEnumerable<Expecting> ChildPregnancies() => Pregnancies.Values.Where(p => !MayConceive(p)).OrderBy(p => p.Carrier.Value);

    /// <summary>
    /// Whether <paramref name="p"/>'s parents are two grown characters.
    /// </summary>
    bool MayConceive(Expecting p) =>
        !p.Carrier.IsNone && !p.Other.IsNone && p.Carrier != p.Other && !IsChild(p.Carrier) && !IsChild(p.Other);

    #endregion

    #region Saving

    /// <summary>
    /// Writes a set of ids, sorted.
    /// </summary>
    static void WriteIds(BinaryWriter w, IReadOnlyCollection<string> ids)
    {
        w.Write(ids.Count);
        foreach (string id in ids.Order(StringComparer.Ordinal)) w.Write(id);
    }

    /// <summary>
    /// Reads a set of ids written by <see cref="WriteIds"/> into <paramref name="into"/>.
    /// </summary>
    static void ReadIds(BinaryReader r, HashSet<string> into)
    {
        for (int n = r.ReadInt32(); n > 0; n--) into.Add(r.ReadString());
    }

    /// <summary>
    /// Writes the book.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(Couples.Count);
        foreach (var c in Couples)
        {
            w.Write(c.A.Value);
            w.Write(c.B.Value);
            w.Write(c.Trying);
            w.Write(c.RolledDay);
            w.Write(c.Animation ?? "");
            WriteIds(w, c.Off);
            WriteIds(w, c.Swapped);
        }

        w.Write(Pregnancies.Count);
        foreach (var p in Pregnancies.Values)
        {
            w.Write(p.Carrier.Value);
            w.Write(p.Other.Value);
            w.Write(p.Conceived);
        }

        w.Write(Lineages.Count);
        foreach (var l in Lineages.Values)
        {
            w.Write(l.Child.Value);
            w.Write(l.BirthParent.Value);
            w.Write(l.OtherParent.Value);
            w.Write(l.Born);
            w.Write(l.Grown);
            w.Write(l.StartHeight);
            w.Write(l.AdultHeight);
            w.Write(l.Shown);
        }

        w.Write(RestUntil.Count);
        foreach (var (id, until) in RestUntil)
        {
            w.Write(id.Value);
            w.Write(until);
        }

        w.Write(Overrides.Count);
        foreach (var (id, o) in Overrides)
        {
            w.Write(id.Value);
            w.Write(Tri(o.Sire));
            w.Write(Tri(o.Birth));
        }

        WriteBabies(w);
        WriteBodies(w);
        WriteRegistered(w);
        WriteHunger(w);
        WriteGrownLooks(w);
        WriteSafety(w);
    }

    /// <summary>
    /// Writes the absent relatives (counter, keys and names) and each line another mod registered: who registered it and the age it is held at (layout 6).
    /// </summary>
    void WriteRegistered(BinaryWriter w)
    {
        w.Write(NextUnknown);
        w.Write(Absent.Count);
        foreach (var (key, id) in Absent.OrderBy(a => a.Key, StringComparer.Ordinal))
        {
            w.Write(key);
            w.Write(id.Value);
        }

        w.Write(Names.Count);
        foreach (var (id, name) in Names.OrderBy(n => n.Key.Value))
        {
            w.Write(id.Value);
            w.Write(name);
        }

        var registered = Lineages.Values.Where(l => l.Source is not null || !double.IsNaN(l.HeldAge)).ToList();
        w.Write(registered.Count);
        foreach (var l in registered)
        {
            w.Write(l.Child.Value);
            w.Write(l.Source ?? "");
            w.Write(l.HeldAge);
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteRegistered"/> wrote.
    /// </summary>
    void ReadRegistered(BinaryReader r)
    {
        NextUnknown = r.ReadUInt32();
        for (int n = r.ReadInt32(); n > 0; n--) Absent[r.ReadString()] = new LastingId(r.ReadUInt64());
        for (int n = r.ReadInt32(); n > 0; n--) Names[new LastingId(r.ReadUInt64())] = r.ReadString();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var child = new LastingId(r.ReadUInt64());
            string source = r.ReadString();
            double held = r.ReadDouble();
            if (!Lineages.TryGetValue(child, out var line)) continue;

            line.Source = source.Length > 0 ? source : null;
            line.HeldAge = held;
        }
    }

    /// <summary>
    /// Writes each growing child's body sliders (layout 5).
    /// </summary>
    void WriteBodies(BinaryWriter w)
    {
        var growing = Lineages.Values.Where(l => l.Body.Count > 0).ToList();
        w.Write(growing.Count);
        foreach (var l in growing)
        {
            w.Write(l.Child.Value);
            w.Write(l.Body.Count);
            foreach (var (slider, (start, adult)) in l.Body.OrderBy(b => b.Key, StringComparer.Ordinal))
            {
                w.Write(slider);
                w.Write(start);
                w.Write(adult);
            }
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteBodies"/> wrote.
    /// </summary>
    void ReadBodies(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var child = new LastingId(r.ReadUInt64());
            var body = Lineages.TryGetValue(child, out var line) ? line.Body : [];
            for (int m = r.ReadInt32(); m > 0; m--) body[r.ReadString()] = (r.ReadSingle(), r.ReadSingle());
        }
    }

    /// <summary>
    /// Writes the babies, the next baby's key and each child's delivery time (layout 3; layout 4 adds whether a baby still needs its item).
    /// </summary>
    void WriteBabies(BinaryWriter w)
    {
        w.Write(Lineages.Count);
        foreach (var l in Lineages.Values)
        {
            w.Write(l.Child.Value);
            w.Write(l.Delivered);
        }

        w.Write(NextBaby);
        w.Write(Babies.Count);
        foreach (var b in Babies.Values.OrderBy(b => b.Key))
        {
            w.Write(b.Key);
            w.Write(b.BirthParent.Value);
            w.Write(b.OtherParent.Value);
            w.Write(b.Born);
            w.Write(b.Race);
            w.Write(b.Crib ?? "");
            w.Write(b.CribAt.X);
            w.Write(b.CribAt.Y);
            w.Write(b.CribAt.Z);
            w.Write(b.NeedsItem);
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteBabies"/> wrote.
    /// </summary>
    void ReadBabies(BinaryReader r, int version)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var child = new LastingId(r.ReadUInt64());
            double delivered = r.ReadDouble();
            if (Lineages.TryGetValue(child, out var line)) line.Delivered = delivered;
        }

        NextBaby = r.ReadUInt64();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var baby = new Baby(r.ReadUInt64(), new(r.ReadUInt64()), new(r.ReadUInt64()), r.ReadDouble(), r.ReadString());
            baby.Crib = r.ReadString() is { Length: > 0 } crib ? crib : null;
            baby.CribAt = new System.Numerics.Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            // Layout 3 kept a baby in a crib as the book's entry alone: it needs its item back.
            baby.NeedsItem = version >= 4 ? r.ReadBoolean() : baby.Crib is not null;
            Babies[baby.Key] = baby;
        }
    }

    /// <summary>
    /// Writes each baby's food: the hours of it in its belly and the hours it has gone hungry (layout 7).
    /// </summary>
    void WriteHunger(BinaryWriter w)
    {
        w.Write(Babies.Count);
        foreach (var b in Babies.Values.OrderBy(b => b.Key))
        {
            w.Write(b.Key);
            w.Write(b.Fed);
            w.Write(b.Unfed);
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteHunger"/> wrote. A baby of an older save keeps a full belly and no time hungry (its <see cref="Baby"/> defaults).
    /// </summary>
    void ReadHunger(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            ulong key = r.ReadUInt64();
            double fed = r.ReadDouble(), unfed = r.ReadDouble();
            if (!Babies.TryGetValue(key, out var baby)) continue;

            (baby.Fed, baby.Unfed) = (fed, unfed);
        }
    }

    /// <summary>
    /// Writes each baby's health and the hour until which it is safe on the ground (layout 9).
    /// </summary>
    void WriteSafety(BinaryWriter w)
    {
        w.Write(Babies.Count);
        foreach (var b in Babies.Values.OrderBy(b => b.Key))
        {
            w.Write(b.Key);
            w.Write(b.Health);
            w.Write(b.SafeUntil);
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteSafety"/> wrote. A baby of an older save keeps full health and no time safe (its <see cref="Baby"/> defaults).
    /// </summary>
    void ReadSafety(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            ulong key = r.ReadUInt64();
            float health = r.ReadSingle();
            double safe = r.ReadDouble();
            if (!Babies.TryGetValue(key, out var baby)) continue;

            (baby.Health, baby.SafeUntil) = (health, safe);
        }
    }

    /// <summary>
    /// Writes the head and hair each growing child gets back once grown (layout 8): only the lines that keep one.
    /// </summary>
    void WriteGrownLooks(BinaryWriter w)
    {
        var kept = Lineages.Values.Where(l => l.GrownHead is not null || l.GrownHair is not null).OrderBy(l => l.Child.Value).ToList();
        w.Write(kept.Count);
        foreach (var l in kept)
        {
            w.Write(l.Child.Value);
            w.Write(l.GrownHead is not null);
            w.Write(l.GrownHead ?? "");
            w.Write(l.GrownHair is not null);
            w.Write(l.GrownHair ?? "");
        }
    }

    /// <summary>
    /// Reads what <see cref="WriteGrownLooks"/> wrote. A child of an older save keeps none and is kept to a child's head and hair at its next
    /// growth step.
    /// </summary>
    void ReadGrownLooks(BinaryReader r)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var child = new LastingId(r.ReadUInt64());
            bool hasHead = r.ReadBoolean();
            string head = r.ReadString();
            bool hasHair = r.ReadBoolean();
            string hair = r.ReadString();
            if (!Lineages.TryGetValue(child, out var line)) continue;

            line.GrownHead = hasHead ? head : null;
            line.GrownHair = hasHair ? hair : null;
        }
    }

    /// <summary>
    /// Replaces the book with what <paramref name="stream"/> holds; a layout from a newer version leaves it empty.
    /// </summary>
    public void Read(Stream stream)
    {
        Clear();
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        int version = r.ReadInt32();
        if (version is < 1 or > SaveVersion) return;

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var couple = new Couple(new(r.ReadUInt64()), new(r.ReadUInt64())) { Trying = r.ReadBoolean(), RolledDay = r.ReadInt64() };
            couple.Animation = r.ReadString() is { Length: > 0 } animation ? animation : null;
            if (version >= 2)
            {
                ReadIds(r, couple.Off);
                ReadIds(r, couple.Swapped);
            }
            Couples.Add(couple);
        }

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var p = new Expecting(new(r.ReadUInt64()), new(r.ReadUInt64()), r.ReadDouble());
            // Read before the lineages, so no child is known yet: Ready ends any pregnancy a child is part of.
            _pregnancies[p.Carrier] = p;
        }

        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var line = new Lineage(new(r.ReadUInt64()), new(r.ReadUInt64()), new(r.ReadUInt64()), r.ReadDouble()) { Grown = r.ReadBoolean() };
            (line.StartHeight, line.AdultHeight, line.Shown) = (r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Lineages[line.Child] = line;
        }

        for (int n = r.ReadInt32(); n > 0; n--) RestUntil[new(r.ReadUInt64())] = r.ReadDouble();
        for (int n = r.ReadInt32(); n > 0; n--) Overrides[new(r.ReadUInt64())] = new RoleOverride(Tri(r.ReadByte()), Tri(r.ReadByte()));
        if (version >= 3) ReadBabies(r, version);
        if (version >= 5) ReadBodies(r);
        if (version >= 6) ReadRegistered(r);
        if (version >= 7) ReadHunger(r);
        if (version >= 8) ReadGrownLooks(r);
        if (version >= 9) ReadSafety(r);
    }

    /// <summary>
    /// Empties the book.
    /// </summary>
    public void Clear()
    {
        Couples.Clear();
        _pregnancies.Clear();
        Lineages.Clear();
        RestUntil.Clear();
        Overrides.Clear();
        Babies.Clear();
        NextBaby = 1;
        NextUnknown = 1;
        Absent.Clear();
        Names.Clear();
    }

    static byte Tri(bool? value) => value switch { null => 0, true => 1, false => 2 };

    static bool? Tri(byte value) => value switch { 1 => true, 2 => false, _ => null };

    #endregion
}

/// <summary>
/// Who counts as close kin (decided: siblings, and a parent and child; cousins do not).
/// </summary>
public static class Kinship
{
    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> are a parent and child or share a parent.
    /// </summary>
    public static bool Close(FamilyBook book, LastingId a, LastingId b)
    {
        var la = book.Lineages.GetValueOrDefault(a);
        var lb = book.Lineages.GetValueOrDefault(b);
        if (la?.IsParent(b) == true || lb?.IsParent(a) == true) return true;
        if (la is null || lb is null) return false;

        return lb.IsParent(la.BirthParent) || lb.IsParent(la.OtherParent);
    }

    /// <summary>
    /// The parents of <paramref name="id"/> (none where unknown).
    /// </summary>
    public static (LastingId Birth, LastingId Other) Parents(FamilyBook book, LastingId id) =>
        book.Lineages.TryGetValue(id, out var line) ? (line.BirthParent, line.OtherParent) : default;

    /// <summary>
    /// The children of <paramref name="id"/>, oldest first.
    /// </summary>
    public static IEnumerable<LastingId> Children(FamilyBook book, LastingId id) =>
        book.Lineages.Values.Where(l => l.IsParent(id)).OrderBy(l => l.Born).Select(l => l.Child);

    /// <summary>
    /// The siblings of <paramref name="id"/> (sharing a parent), oldest first.
    /// </summary>
    public static IEnumerable<LastingId> Siblings(FamilyBook book, LastingId id)
    {
        if (!book.Lineages.TryGetValue(id, out var own)) return [];

        return book.Lineages.Values
            .Where(l => l.Child != id && (l.IsParent(own.BirthParent) || l.IsParent(own.OtherParent)))
            .OrderBy(l => l.Born)
            .Select(l => l.Child);
    }
}
