using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The bond system (docs/repopulate-the-wasteland.md "Bonds"): each check it gathers the player's people, gives a pair a bond day for a shared
/// fight, first aid, training or bath, tells the player when a pair's level rises, starts and ends each couple's arc, and lets
/// <see cref="BondTalk"/> speak. The board reads only the published <see cref="View"/>.
/// </summary>
public sealed class BondSystem(PopulationData data, FamilySystem families, Meitou.Simulation.Dialogue.DialogueSystem? speech, BondLines lines,
    RngPurpose purpose, Action<string> log)
    : ITickSystem, IModSaveData, IWorldReady, ICombatHitObserver, IStateHashed
{
    /// <summary>
    /// Salt of the roll that picks which of two alike characters speaks the "A" lines.
    /// </summary>
    const ulong SideSalt = 0x5254_5753_4944_4500;

    /// <summary>
    /// Every pair's bond.
    /// </summary>
    public BondBook Book { get; } = new();

    /// <summary>
    /// The bonds as the board shows them, published each check (any thread).
    /// </summary>
    public BondView View { get; private set; } = BondView.Empty;

    /// <summary>
    /// The talk.
    /// </summary>
    readonly BondTalk _talk = new(lines, purpose);

    /// <summary>
    /// Each pair's fight under way. Not saved: a fight across a save starts again.
    /// </summary>
    readonly Dictionary<(ulong, ulong), SharedFight> _fights = [];

    /// <summary>
    /// Damage each character dealt or took since the last check.
    /// </summary>
    readonly Dictionary<CharacterId, float> _damage = [];

    #region Serial step

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (world.Tick % FamilySystem.CheckTicks != 0) return;

        var settings = FamilySettings.Current;
        double now = world.GameHours;
        var members = BondMembers.Gather(world, data, families.Book);
        Couples(world, members, now);
        Sources(world, settings, members, now);
        _damage.Clear();
        if (settings.BondTalk && speech is { } talk)
            _talk.Check(world, talk, Book, families.Book, members, settings, now);
        var squads = SquadManagement.PlayerSquads(world).Select(q => (q.Id, q.Name, (IReadOnlyList<CharacterId>)[.. q.Members]));
        View = BondView.Of(Book, families.Book, members, settings.CourtingDays) with
        {
            Squads = BondView.SquadsOf(squads, members),
            CourtingDays = settings.CourtingDays,
        };
    }

    /// <summary>
    /// Whether the board may pair <paramref name="a"/> and <paramref name="b"/>: they are Courting, or a couple already.
    /// </summary>
    public bool CanPair(LastingId a, LastingId b)
    {
        if (families.Book.CoupleOf(a)?.Has(b) == true) return true;

        int days = Book.Find(a, b)?.Days ?? 0;
        return BondRules.LevelOf(days, FamilySettings.Current.CourtingDays, false) >= BondLevel.Courting;
    }

    #endregion

    #region Couples

    /// <summary>
    /// Starts an arc for each new couple (a couple from before bonds existed keeps its pairing and starts one too) and ends the arc of a pair
    /// no longer a couple.
    /// </summary>
    void Couples(World world, List<BondMember> members, double now)
    {
        long today = BondRules.Day(now);
        var paired = new HashSet<(ulong, ulong)>();
        foreach (var couple in families.Book.Couples)
        {
            var bond = Bond(world, couple.A, couple.B);
            paired.Add(BondBook.Key(couple.A, couple.B));
            if (bond.PairedDay < 0) Paired(bond, today, now);
            if (bond.Arc is null) StartArc(bond, members);
        }

        foreach (var (key, bond) in Book.Bonds)
        {
            if (bond.PairedDay < 0 || paired.Contains(key)) continue;

            bond.PairedDay = -1;
            bond.Arc = null;
            bond.NextBeat = 0;
            bond.Told = BondRules.LevelOf(bond.Days, FamilySettings.Current.CourtingDays, false);
        }
    }

    /// <summary>
    /// Marks the pair a couple from <paramref name="today"/>: arc day 1.
    /// </summary>
    static void Paired(Bond bond, long today, double now)
    {
        bond.PairedDay = today;
        bond.LastBeat = now;
        bond.NextBeat = 0;
        bond.Told = BondLevel.Partners;
    }

    /// <summary>
    /// Gives the couple its arc once both are in the world and one is written for them, noting it for both.
    /// </summary>
    void StartArc(Bond bond, List<BondMember> members)
    {
        if (ChooseArc(bond, members) is not { } arc) return;

        bond.Arc = arc;
        Book.Had(bond.A, arc);
        Book.Had(bond.B, arc);
    }

    /// <summary>
    /// The pair's arc: of the arcs for their personalities, the first neither has played, else the one they have played least; null while the
    /// pair has no arc yet (either is not in the world, or no arc is written for them).
    /// </summary>
    string? ChooseArc(Bond bond, List<BondMember> members)
    {
        if (members.Find(m => m.Lasting == bond.A) is not { Id.IsNone: false } a || members.Find(m => m.Lasting == bond.B) is not { Id.IsNone: false } b)
            return null;

        var arcs = lines.ArcsFor(a.Temper, b.Temper);
        if (arcs.Count == 0) return null;

        int Played(BondArc arc) => (Book.ArcsHad.GetValueOrDefault(bond.A)?.Contains(arc.Id) == true ? 1 : 0)
            + (Book.ArcsHad.GetValueOrDefault(bond.B)?.Contains(arc.Id) == true ? 1 : 0);
        return arcs.OrderBy(Played).ThenBy(arc => arc.Id, StringComparer.Ordinal).First().Id;
    }

    /// <summary>
    /// The pair's bond, made when new, with its "A" side rolled for a pair of alike characters.
    /// </summary>
    Bond Bond(World world, LastingId a, LastingId b)
    {
        if (Book.Find(a, b) is { } known) return known;

        var bond = Book.Get(a, b);
        bond.LowIsA = Rng.Float(Rng.Hash(world.Seed, bond.A.Value ^ (bond.B.Value * 31), purpose, SideSalt)) < 0.5;
        return bond;
    }

    #endregion

    #region Bond sources

    /// <summary>
    /// Gives each pair within the together distance a bond day for what they share now: a fight (<see cref="BondRules.FightCounts"/>), first aid
    /// either way, training at dummies within <see cref="BondRules.TrainingReach"/>, or a bath.
    /// </summary>
    void Sources(World world, FamilySettings settings, List<BondMember> members, double now)
    {
        float reach = settings.TogetherMetres * 10f;
        float seconds = FamilySystem.CheckTicks * world.TickSeconds;
        long today = BondRules.Day(now);
        for (int i = 0; i < members.Count; i++)
        {
            for (int j = i + 1; j < members.Count; j++)
            {
                var (a, b) = (members[i], members[j]);
                float apart = Vector3.Distance(a.At, b.At);
                var source = apart <= reach ? Shared(a, b, apart, seconds, now) : NoFight(a, b);
                if (source != BondSource.None) Credit(world, settings, a, b, today, source);
            }
        }
    }

    /// <summary>
    /// What the pair shares now, within the together distance.
    /// </summary>
    BondSource Shared(BondMember a, BondMember b, float apart, float seconds, double now)
    {
        if (Fight(a, b, seconds, now)) return BondSource.Fight;
        if (a.Treating == b.Id || b.Treating == a.Id) return BondSource.FirstAid;
        if (a.Training && b.Training && apart <= BondRules.TrainingReach) return BondSource.Training;
        if (a.Bathing && b.Bathing) return BondSource.Bath;

        return BondSource.None;
    }

    /// <summary>
    /// Runs the pair's shared fight while both fight: true on the check it first counts. It ends once neither fights, telling the talk when it
    /// counted.
    /// </summary>
    bool Fight(BondMember a, BondMember b, float seconds, double now)
    {
        var key = BondBook.Key(a.Lasting, b.Lasting);
        if (a.Fighting && b.Fighting)
        {
            var fight = _fights.GetValueOrDefault(key) ?? (_fights[key] = new SharedFight());
            fight.Seconds += seconds;
            fight.Damage += _damage.GetValueOrDefault(a.Id) + _damage.GetValueOrDefault(b.Id);
            if (fight.Counted || !BondRules.FightCounts(fight.Seconds, fight.Damage)) return false;

            fight.Counted = true;
            return true;
        }

        if (!a.Fighting && !b.Fighting && _fights.Remove(key, out var ended) && ended.Counted) _talk.FightEnded(key, now);
        return false;
    }

    /// <summary>
    /// Ends the fight of a pair now too far apart once neither fights.
    /// </summary>
    BondSource NoFight(BondMember a, BondMember b)
    {
        if (!a.Fighting && !b.Fighting) _fights.Remove(BondBook.Key(a.Lasting, b.Lasting));
        return BondSource.None;
    }

    /// <summary>
    /// Gives the pair today's bond day and tells the player when it raised their level.
    /// </summary>
    void Credit(World world, FamilySettings settings, BondMember a, BondMember b, long today, BondSource source)
    {
        var bond = Bond(world, a.Lasting, b.Lasting);
        if (!BondRules.Credit(bond, today, source)) return;

        var level = BondRules.LevelOf(bond.Days, settings.CourtingDays, bond.PairedDay >= 0);
        if (level <= bond.Told) return;

        bond.Told = level;
        if (Told(level, a.Name, b.Name) is { } message) world.Post(message);
        log($"bond {bond.A.Value}-{bond.B.Value}: {BondRules.Name(level)} after {bond.Days} days");
    }

    /// <summary>
    /// The notice for a pair reaching <paramref name="level"/>.
    /// </summary>
    static string? Told(BondLevel level, string a, string b) => level switch
    {
        BondLevel.Friendly => $"{a} and {b} have become friends.",
        BondLevel.Close => $"{a} and {b} have grown close.",
        BondLevel.Courting => $"{a} and {b} are courting. A Family Planning Board can now pair them.",
        _ => null,
    };

    public void HitResolved(World world, in CombatHit hit)
    {
        float damage = hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce;
        if (damage <= 0) return;

        _damage[hit.Attacker] = _damage.GetValueOrDefault(hit.Attacker) + damage;
        _damage[hit.Victim] = _damage.GetValueOrDefault(hit.Victim) + damage;
    }

    #endregion

    #region World and saving

    public void Ready(World world, bool fromSave)
    {
        _fights.Clear();
        _damage.Clear();
        _talk.Reset();
    }

    public void Write(Stream stream) => Book.Write(stream);

    public void Read(Stream stream) => Book.Read(stream);

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(Book.Bonds.Count);
        foreach (var bond in Book.Bonds.Values)
        {
            hasher.Add((long)bond.A.Value);
            hasher.Add((long)bond.B.Value);
            hasher.Add(bond.Days);
            hasher.Add(bond.NextBeat);
        }
    }

    #endregion
}

/// <summary>
/// A fight two characters are in together: game seconds both fought and damage they dealt and took, and whether it has counted.
/// </summary>
sealed class SharedFight
{
    /// <summary>
    /// Game seconds both fought.
    /// </summary>
    public float Seconds;

    /// <summary>
    /// Damage both dealt and took.
    /// </summary>
    public float Damage;

    /// <summary>
    /// Whether it gave a bond day already.
    /// </summary>
    public bool Counted;
}
