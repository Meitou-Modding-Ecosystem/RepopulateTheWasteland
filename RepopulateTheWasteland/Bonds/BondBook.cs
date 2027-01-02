using System.Text;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// How close a pair is (docs/repopulate-the-wasteland.md "Bonds"): from bond days, and Partners while the two are a couple.
/// </summary>
public enum BondLevel : byte
{
    /// <summary>
    /// No bond yet.
    /// </summary>
    Strangers,

    /// <summary>
    /// A third of the way to Courting.
    /// </summary>
    Friendly,

    /// <summary>
    /// Two thirds of the way to Courting.
    /// </summary>
    Close,

    /// <summary>
    /// Enough bond days to be paired on the board.
    /// </summary>
    Courting,

    /// <summary>
    /// A couple.
    /// </summary>
    Partners,
}

/// <summary>
/// What gave a pair its last bond day.
/// </summary>
public enum BondSource : byte
{
    /// <summary>
    /// Nothing yet.
    /// </summary>
    None,

    /// <summary>
    /// A fight both were in, long or hard enough.
    /// </summary>
    Fight,

    /// <summary>
    /// One gave the other first aid.
    /// </summary>
    FirstAid,

    /// <summary>
    /// Both trained at dummies near each other.
    /// </summary>
    Training,

    /// <summary>
    /// Both soaked in a bathhouse (the Bathhouse mod) at once.
    /// </summary>
    Bath,

    /// <summary>
    /// Resting or sleeping near each other.
    /// </summary>
    Rest,

    /// <summary>
    /// Arriving in a town together.
    /// </summary>
    Town,

    /// <summary>
    /// A meal together.
    /// </summary>
    Meal,
}

/// <summary>
/// One pair's bond and talk, by lasting ids (the lower id first).
/// </summary>
public sealed class Bond(LastingId a, LastingId b)
{
    /// <summary>
    /// The one with the lower id.
    /// </summary>
    public LastingId A { get; } = a.Value <= b.Value ? a : b;

    /// <summary>
    /// The one with the higher id.
    /// </summary>
    public LastingId B { get; } = a.Value <= b.Value ? b : a;

    #region Bond

    /// <summary>
    /// Game days that gave the pair a bond day.
    /// </summary>
    public int Days { get; set; }

    /// <summary>
    /// The last game day that gave one; -1 for none.
    /// </summary>
    public long CreditDay { get; set; } = -1;

    /// <summary>
    /// What gave the last one.
    /// </summary>
    public BondSource Source { get; set; }

    /// <summary>
    /// The highest level the player was told of.
    /// </summary>
    public BondLevel Told { get; set; }

    #endregion

    #region Talk

    /// <summary>
    /// Whether <see cref="A"/> speaks the "A" lines of a pair of the same personality or race (chosen once per pair, kept for the arc).
    /// </summary>
    public bool LowIsA { get; set; } = true;

    /// <summary>
    /// The game day the counts below are for.
    /// </summary>
    public long TalkDay { get; set; } = -1;

    /// <summary>
    /// Small talks and race exchanges played on <see cref="TalkDay"/>.
    /// </summary>
    public int ChatsToday { get; set; }

    /// <summary>
    /// Race exchanges played on <see cref="TalkDay"/>.
    /// </summary>
    public int RaceToday { get; set; }

    /// <summary>
    /// Game hours of the last small talk or race exchange.
    /// </summary>
    public double LastChat { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The small talks played, by id; cleared once every one fit for the pair has played.
    /// </summary>
    public HashSet<string> UsedChats { get; } = [];

    /// <summary>
    /// The race exchanges played, by id; cleared the same way.
    /// </summary>
    public HashSet<string> UsedRace { get; } = [];

    #endregion

    #region Arc

    /// <summary>
    /// The couple's arc (an arc id of <see cref="BondLines"/>); null while not a couple.
    /// </summary>
    public string? Arc { get; set; }

    /// <summary>
    /// The index of the next beat to play.
    /// </summary>
    public int NextBeat { get; set; }

    /// <summary>
    /// The game day they were paired (arc day 1); -1 while not a couple.
    /// </summary>
    public long PairedDay { get; set; } = -1;

    /// <summary>
    /// Game hours the last beat played (or the pairing).
    /// </summary>
    public double LastBeat { get; set; }

    #endregion

    #region Close remarks

    /// <summary>
    /// The game hours <see cref="A"/> last remarked on <see cref="B"/> courting someone else (<see cref="CloseRemarks"/>); negative infinity
    /// for never.
    /// </summary>
    public double RemarkAtA { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game hours <see cref="B"/> last remarked on <see cref="A"/> courting someone else; negative infinity for never.
    /// </summary>
    public double RemarkAtB { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game hours <paramref name="noticer"/> (one of the two) last remarked on the other courting someone else.
    /// </summary>
    public double RemarkAt(LastingId noticer) => noticer == A ? RemarkAtA : RemarkAtB;

    /// <summary>
    /// The game hours since which <see cref="A"/> could remark on <see cref="B"/> courting someone else and has not (negative infinity: not waiting).
    /// </summary>
    public double RemarkWaitA { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// The game hours since which <see cref="B"/> could remark on <see cref="A"/> courting someone else and has not.
    /// </summary>
    public double RemarkWaitB { get; set; } = double.NegativeInfinity;

    /// <summary>
    /// Since when <paramref name="noticer"/> (one of the two) could remark and has not.
    /// </summary>
    public double RemarkWait(LastingId noticer) => noticer == A ? RemarkWaitA : RemarkWaitB;

    /// <summary>
    /// Sets since when <paramref name="noticer"/> could remark (negative infinity: not waiting).
    /// </summary>
    public void Waiting(LastingId noticer, double hours)
    {
        if (noticer == A) RemarkWaitA = hours;
        else RemarkWaitB = hours;
    }

    /// <summary>
    /// Notes that <paramref name="noticer"/> (one of the two) remarked at <paramref name="hours"/>.
    /// </summary>
    public void Remarked(LastingId noticer, double hours)
    {
        if (noticer == A) RemarkAtA = hours;
        else RemarkAtB = hours;
        Waiting(noticer, double.NegativeInfinity);
    }

    #endregion

    /// <summary>
    /// Whether <paramref name="id"/> is one of the two.
    /// </summary>
    public bool Has(LastingId id) => A == id || B == id;

    /// <summary>
    /// The other one of <paramref name="id"/>.
    /// </summary>
    public LastingId Other(LastingId id) => A == id ? B : A;
}

/// <summary>
/// Every pair's bond (docs/repopulate-the-wasteland.md "Bonds" and "Saving"), and the arcs each character has had, so a later partner gets
/// another. Read and changed in the bond system's serial step only.
/// </summary>
public sealed class BondBook
{
    /// <summary>
    /// The save layout's version.
    /// </summary>
    public const int SaveVersion = 6;

    /// <summary>
    /// The bonds by their ids, lower first.
    /// </summary>
    public SortedDictionary<(ulong, ulong), Bond> Bonds { get; } = [];

    /// <summary>
    /// The arcs each character has played, in order.
    /// </summary>
    public Dictionary<LastingId, List<string>> ArcsHad { get; } = [];

    /// <summary>
    /// The game day each character last bonded on through a paced trigger (<see cref="BondPace"/>): once a day at most.
    /// </summary>
    public Dictionary<LastingId, long> BondedDay { get; } = [];

    /// <summary>
    /// The pairs the player encouraged on the board, by key (<see cref="Encouragement"/>); a character is in one at most.
    /// </summary>
    public SortedSet<(ulong, ulong)> Encouraged { get; } = [];

    /// <summary>
    /// Encourages the pair, ending any other encouragement either one had; or (<paramref name="on"/> false) ends theirs.
    /// </summary>
    public void Encourage(LastingId a, LastingId b, bool on)
    {
        var key = Key(a, b);
        Encouraged.RemoveWhere(k => k == key || (on && (Holds(k, a.Value) || Holds(k, b.Value))));
        if (on && a != b) Encouraged.Add(key);
    }

    /// <summary>
    /// Whom <paramref name="who"/> is encouraged with, null for no one.
    /// </summary>
    public LastingId? EncouragedWith(LastingId who)
    {
        foreach (var key in Encouraged)
        {
            if (Holds(key, who.Value)) return new LastingId(key.Item1 == who.Value ? key.Item2 : key.Item1);
        }

        return null;
    }

    static bool Holds((ulong, ulong) key, ulong id) => key.Item1 == id || key.Item2 == id;

    /// <summary>
    /// The key of the pair <paramref name="a"/> and <paramref name="b"/>.
    /// </summary>
    public static (ulong, ulong) Key(LastingId a, LastingId b) => a.Value <= b.Value ? (a.Value, b.Value) : (b.Value, a.Value);

    /// <summary>
    /// The pair's bond, null for none yet.
    /// </summary>
    public Bond? Find(LastingId a, LastingId b) => Bonds.GetValueOrDefault(Key(a, b));

    /// <summary>
    /// The pair's bond, made when new.
    /// </summary>
    public Bond Get(LastingId a, LastingId b)
    {
        var key = Key(a, b);
        if (Bonds.TryGetValue(key, out var bond)) return bond;

        bond = new Bond(a, b);
        Bonds[key] = bond;
        return bond;
    }

    /// <summary>
    /// Notes that <paramref name="who"/> played <paramref name="arc"/>.
    /// </summary>
    public void Had(LastingId who, string arc)
    {
        if (!ArcsHad.TryGetValue(who, out var list)) ArcsHad[who] = list = [];
        if (!list.Contains(arc)) list.Add(arc);
    }

    #region Saving

    /// <summary>
    /// Writes the book.
    /// </summary>
    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(Bonds.Count);
        foreach (var bond in Bonds.Values) WriteBond(w, bond);

        w.Write(ArcsHad.Count);
        foreach (var (id, arcs) in ArcsHad)
        {
            w.Write(id.Value);
            WriteStrings(w, arcs);
        }

        w.Write(BondedDay.Count);
        foreach (var (id, day) in BondedDay.OrderBy(p => p.Key.Value))
        {
            w.Write(id.Value);
            w.Write(day);
        }

        w.Write(Encouraged.Count);
        foreach (var (a, b) in Encouraged)
        {
            w.Write(a);
            w.Write(b);
        }

        WriteRemarks(w);
    }

    /// <summary>
    /// Writes each side of a pair's last close remark and since when it has waited for one, in game hours (layout 6; 5 had no waits, 4 held days), only the pairs with one.
    /// </summary>
    void WriteRemarks(BinaryWriter w)
    {
        var remarked = Bonds.Values.Where(b => Made(b.RemarkAtA) || Made(b.RemarkAtB) || Made(b.RemarkWaitA) || Made(b.RemarkWaitB)).ToList();
        w.Write(remarked.Count);
        foreach (var b in remarked)
        {
            w.Write(b.A.Value);
            w.Write(b.B.Value);
            w.Write(b.RemarkAtA);
            w.Write(b.RemarkAtB);
            w.Write(b.RemarkWaitA);
            w.Write(b.RemarkWaitB);
        }
    }

    static bool Made(double hours) => !double.IsNegativeInfinity(hours);

    /// <summary>
    /// Reads what <see cref="WriteRemarks"/> wrote. A layout 4 day (-1 for none) reads as that day's start. A pair of an older save has made none.
    /// </summary>
    void ReadRemarks(BinaryReader r, int version)
    {
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var key = (r.ReadUInt64(), r.ReadUInt64());
            var (atA, atB) = version >= 5 ? (r.ReadDouble(), r.ReadDouble()) : (FromDay(r.ReadInt64()), FromDay(r.ReadInt64()));
            var (waitA, waitB) = version >= 6 ? (r.ReadDouble(), r.ReadDouble()) : (double.NegativeInfinity, double.NegativeInfinity);
            if (!Bonds.TryGetValue(key, out var bond)) continue;

            (bond.RemarkAtA, bond.RemarkAtB, bond.RemarkWaitA, bond.RemarkWaitB) = (atA, atB, waitA, waitB);
        }
    }

    static double FromDay(long day) => day < 0 ? double.NegativeInfinity : day * 24.0;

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
            var bond = ReadBond(r);
            Bonds[Key(bond.A, bond.B)] = bond;
        }

        for (int n = r.ReadInt32(); n > 0; n--) ArcsHad[new(r.ReadUInt64())] = ReadStrings(r);
        if (version < 2) return;

        for (int n = r.ReadInt32(); n > 0; n--) BondedDay[new(r.ReadUInt64())] = r.ReadInt64();
        if (version < 3) return;

        for (int n = r.ReadInt32(); n > 0; n--) Encouraged.Add((r.ReadUInt64(), r.ReadUInt64()));
        if (version < 4) return;

        ReadRemarks(r, version);
    }

    /// <summary>
    /// Empties the book.
    /// </summary>
    public void Clear()
    {
        Bonds.Clear();
        ArcsHad.Clear();
        BondedDay.Clear();
        Encouraged.Clear();
    }

    static void WriteBond(BinaryWriter w, Bond b)
    {
        w.Write(b.A.Value);
        w.Write(b.B.Value);
        w.Write(b.Days);
        w.Write(b.CreditDay);
        w.Write((byte)b.Source);
        w.Write((byte)b.Told);
        w.Write(b.LowIsA);
        w.Write(b.TalkDay);
        w.Write(b.ChatsToday);
        w.Write(b.RaceToday);
        w.Write(b.LastChat);
        WriteStrings(w, b.UsedChats.Order(StringComparer.Ordinal));
        WriteStrings(w, b.UsedRace.Order(StringComparer.Ordinal));
        w.Write(b.Arc ?? "");
        w.Write(b.NextBeat);
        w.Write(b.PairedDay);
        w.Write(b.LastBeat);
    }

    static Bond ReadBond(BinaryReader r)
    {
        var b = new Bond(new(r.ReadUInt64()), new(r.ReadUInt64()))
        {
            Days = r.ReadInt32(), CreditDay = r.ReadInt64(), Source = (BondSource)r.ReadByte(), Told = (BondLevel)r.ReadByte(),
            LowIsA = r.ReadBoolean(), TalkDay = r.ReadInt64(), ChatsToday = r.ReadInt32(), RaceToday = r.ReadInt32(), LastChat = r.ReadDouble(),
        };
        b.UsedChats.UnionWith(ReadStrings(r));
        b.UsedRace.UnionWith(ReadStrings(r));
        b.Arc = r.ReadString() is { Length: > 0 } arc ? arc : null;
        b.NextBeat = r.ReadInt32();
        b.PairedDay = r.ReadInt64();
        b.LastBeat = r.ReadDouble();
        return b;
    }

    static void WriteStrings(BinaryWriter w, IEnumerable<string> strings)
    {
        var list = strings.ToList();
        w.Write(list.Count);
        foreach (string s in list) w.Write(s);
    }

    static List<string> ReadStrings(BinaryReader r)
    {
        var list = new List<string>();
        for (int n = r.ReadInt32(); n > 0; n--) list.Add(r.ReadString());
        return list;
    }

    #endregion
}
