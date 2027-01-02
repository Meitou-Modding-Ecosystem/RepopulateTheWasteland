using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// The bond system (docs/repopulate-the-wasteland.md "Bonds"): each check it gathers the player's people, gives a pair a bond day for a shared
/// fight, first aid, training or bath, tells the player when a pair's level rises, starts and ends each couple's arc, and lets
/// <see cref="BondTalk"/> speak. The board reads only the published <see cref="View"/>.
/// </summary>
public sealed class BondSystem(PopulationData data, FamilySystem families, Meitou.Simulation.Dialogue.DialogueSystem? speech, BondLines lines,
    RngPurpose purpose, Action<string> log, RemarkBook? remarks = null)
    : ITickSystem, IModSaveData, IWorldReady, ICombatHitObserver, IStateHashed
{
    /// <summary>
    /// Salt of the roll that picks which of two alike characters speaks the "A" lines.
    /// </summary>
    const ulong SideSalt = 0x5254_5753_4944_4500;

    /// <summary>
    /// Salt of the roll that orders a couple's arcs.
    /// </summary>
    const ulong ArcSalt = 0x5254_5741_5243_0000;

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
    readonly BondTalk _talk = new(lines, purpose, remarks, log);

    /// <summary>
    /// Each pair's fight under way. Not saved: a fight across a save starts again.
    /// </summary>
    readonly Dictionary<(ulong, ulong), SharedFight> _fights = [];

    /// <summary>
    /// Damage each character dealt or took since the last check.
    /// </summary>
    readonly Dictionary<CharacterId, float> _damage = [];

    /// <summary>
    /// Whether each character was in a town at the last check, to see arrivals. Not saved.
    /// </summary>
    readonly Dictionary<CharacterId, bool> _inTown = [];

    /// <summary>
    /// The debug rows' teed-up pairs. Not saved.
    /// </summary>
    readonly BondTeeUp _teeUp = new();

    /// <summary>
    /// What happened between which pair this check, for the tee-ups.
    /// </summary>
    readonly List<(LastingId A, LastingId B, BondSource Source)> _happened = [];

    /// <summary>
    /// The pairs given a bond day this check, so a tee-up firing on the same trigger does not give a second.
    /// </summary>
    readonly HashSet<(ulong, ulong)> _creditedNow = [];

    /// <summary>
    /// The salt of the roll that picks whom a group trigger's owner bonds with.
    /// </summary>
    const ulong PickSalt = 0x5254_5750_4943_4B00;

    #region Serial step

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is BondDebugCommand debug) world.Post(AddPoints(world, debug));
            else if (command is BondTeeUpCommand teeUp) world.Post(TeeUp(world, teeUp));
            else if (command is BondTeeUpClearCommand) world.Post(ClearTeeUps());
            else if (command is EncourageCommand encourage) Encourage(world, encourage);
        }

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
            PairAnyLevel = settings.PairAnyLevel,
            Encouraged = BondView.EncouragedOf(Book, members),
        };
    }

    /// <summary>
    /// Encourages two living characters (making their bond, so they can talk before any bond day), or ends their encouragement.
    /// </summary>
    void Encourage(World world, EncourageCommand command)
    {
        if (!world.Characters.IsAlive(command.A) || !world.Characters.IsAlive(command.B) || command.A == command.B) return;

        var a = world.LastingIds.GetOrGive(command.A);
        var b = world.LastingIds.GetOrGive(command.B);
        if (command.On) Bond(world, a, b);
        Book.Encourage(a, b, command.On);
        log($"encouraged {LogName.Of(world, a)} and {LogName.Of(world, b)}: {command.On}");
    }

    /// <summary>
    /// Whether the board may pair <paramref name="a"/> and <paramref name="b"/>: they are Courting (any level with the setting), or a couple
    /// already.
    /// </summary>
    public bool CanPair(LastingId a, LastingId b)
    {
        if (families.Book.CoupleOf(a, b) is not null) return true;

        int days = Book.Find(a, b)?.Days ?? 0;
        var settings = FamilySettings.Current;
        return BondRules.MayPair(days, settings.CourtingDays, settings.PairAnyLevel);
    }

    #endregion

    #region Debug

    /// <summary>
    /// Adds the debug row's bond days between the character and the squadmate it names (the first by squad order), telling the player of a
    /// new level as a bond day would.
    /// </summary>
    string AddPoints(World world, BondDebugCommand debug)
    {
        if (Squadmate(world, debug.Who, debug.Name) is not ({ } cold, { } other)) return Refusal(world, debug.Who, debug.Name);

        var settings = FamilySettings.Current;
        var a = world.LastingIds.GetOrGive(debug.Who);
        var b = world.LastingIds.GetOrGive(other);
        var bond = Bond(world, a, b);
        bond.Days = Math.Max(0, bond.Days + debug.Points);
        string otherName = world.Characters.Cold(other.Slot)?.Name ?? debug.Name;
        var level = BondRules.LevelOf(bond.Days, settings.CourtingDays, bond.PairedDay >= 0);
        if (level > bond.Told && Told(level, cold.Name, otherName) is { } message) world.Post(message);
        bond.Told = level;

        log($"debug bond {LogName.Of(world, bond.A)} and {LogName.Of(world, bond.B)}: {debug.Points:+#;-#;0} to {bond.Days} days");
        return $"{cold.Name} and {otherName}: {bond.Days} bond days ({BondRules.Name(level)}).";
    }

    /// <summary>
    /// Arms the debug row's pair for its trigger (<see cref="BondTeeUp"/>), making their bond so they can talk before any bond day.
    /// </summary>
    string TeeUp(World world, BondTeeUpCommand command)
    {
        if (Squadmate(world, command.Who, command.Name) is not ({ } cold, { } other)) return Refusal(world, command.Who, command.Name);

        var a = world.LastingIds.GetOrGive(command.Who);
        var b = world.LastingIds.GetOrGive(other);
        string otherName = world.Characters.Cold(other.Slot)?.Name ?? command.Name;
        if (command.Remark) return TeeUpRemark(world, a, b, cold.Name, otherName);

        Bond(world, a, b);
        _teeUp.Arm(a, b, command.Source);
        log($"debug tee-up {LogName.Of(world, a)} and {LogName.Of(world, b)}: {command.Source}");
        return $"{cold.Name} and {otherName} are teed up for {BondTeeUp.Name(command.Source)}: the next time it happens between them they bond and talk.";
    }

    /// <summary>
    /// Readies a couple's close remark (<see cref="BondTalk.TeeUpRemark"/>).
    /// </summary>
    string TeeUpRemark(World world, LastingId a, LastingId b, string aName, string bName)
    {
        if (families.Book.CoupleOf(a, b) is null) return $"{aName} and {bName} are not a couple: the close remark is between partners.";

        _talk.TeeUpRemark(BondBook.Key(a, b));
        var third = Courted(world, a, b) ?? Courted(world, b, a);
        log($"debug tee-up {LogName.Of(world, a)} and {LogName.Of(world, b)}: close remark, courted {(third is { } t ? LogName.Of(world, t) : "nobody")}");
        if (!FamilySettings.Current.BondTalk || speech is null)
            return $"{aName} and {bName} are teed up for the close remark, but bond talk is off (setting) or the game has no speech: it can't come.";
        if (third is null)
            return $"{aName} and {bName} are teed up for the close remark, but neither is courting anyone else yet ({FamilySettings.Current.CourtingDays} "
                + "bond days with someone in the squad who is not their partner): it waits until one is.";

        return $"{aName} and {bName} are teed up for the close remark: it comes at their next moment together.";
    }

    /// <summary>
    /// Whom <paramref name="partner"/> is courting now, for <paramref name="noticer"/>'s close remark (<see cref="CloseRemarks.Third"/>), or null.
    /// </summary>
    LastingId? Courted(World world, LastingId noticer, LastingId partner)
    {
        var present = BondMembers.Gather(world, data, families.Book).Select(m => m.Lasting).ToHashSet();
        return CloseRemarks.Third(Book, families.Book, noticer, partner, FamilySettings.Current.CourtingDays, present.Contains);
    }

    /// <summary>
    /// Forgets every tee-up.
    /// </summary>
    string ClearTeeUps()
    {
        int had = _teeUp.Armed.Count;
        _teeUp.Clear();
        _talk.ClearTeeUps();
        return $"Cleared {had} tee-ups.";
    }

    /// <summary>
    /// The character and the squadmate the debug row names (the first by squad order); null when either is missing.
    /// </summary>
    static (CharacterCold Cold, CharacterId Other)? Squadmate(World world, CharacterId who, string name)
    {
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold) return null;
        if (SquadManagement.PlayerSquads(world).Find(q => q.Members.Contains(who)) is not { } squad) return null;

        var names = squad.Members.Select(m => (m, world.Characters.TryResolveNext(m, out int s) ? world.Characters.Cold(s)?.Name ?? "" : ""));
        return BondDebug.FirstNamed(names, who, name) is { } other ? (cold, other) : null;
    }

    /// <summary>
    /// Why <see cref="Squadmate"/> found nobody.
    /// </summary>
    static string Refusal(World world, CharacterId who, string name)
    {
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold) return "Select a character.";
        if (!SquadManagement.PlayerSquads(world).Exists(q => q.Members.Contains(who))) return $"{cold.Name} is in none of your squads.";

        return $"Nobody called {name} is in {cold.Name}'s squad.";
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
            if (bond.Arc is null) StartArc(world, bond, members);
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
    void StartArc(World world, Bond bond, List<BondMember> members)
    {
        if (ChooseArc(world, bond, members) is not { } arc) return;

        bond.Arc = arc;
        Book.Had(bond.A, arc);
        Book.Had(bond.B, arc);
    }

    /// <summary>
    /// The pair's arc (<see cref="BondRules.PickArc"/>), rolled per pair and arc; null while the pair has no arc yet (either is not in the
    /// world, or no arc is written for them).
    /// </summary>
    string? ChooseArc(World world, Bond bond, List<BondMember> members)
    {
        if (members.Find(m => m.Lasting == bond.A) is not { Id.IsNone: false } a || members.Find(m => m.Lasting == bond.B) is not { Id.IsNone: false } b)
            return null;

        var inUse = Book.Bonds.Values
            .Where(other => other != bond && other.Arc is not null)
            .Select(other => other.Arc!)
            .ToHashSet(StringComparer.Ordinal);
        ulong pair = bond.A.Value ^ (bond.B.Value * 31);
        return BondRules.PickArc(lines.ArcsFor(a.Temper, b.Temper), arc => Played(bond, arc), inUse.Contains,
            id => Rng.Hash(world.Seed, pair ^ Rng.StableHash(id), purpose, ArcSalt));
    }

    /// <summary>
    /// How many of the pair have played <paramref name="arc"/> before.
    /// </summary>
    int Played(Bond bond, BondArc arc)
    {
        return (Book.ArcsHad.GetValueOrDefault(bond.A)?.Contains(arc.Id) == true ? 1 : 0)
            + (Book.ArcsHad.GetValueOrDefault(bond.B)?.Contains(arc.Id) == true ? 1 : 0);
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
    /// Bonding this check (docs/repopulate-the-wasteland.md "Bonds"): bathing or a meal together gives a pair its bond day outright; every other
    /// trigger is paced by <see cref="BondPace"/> (ready characters, once a day, first trigger wins).
    /// </summary>
    void Sources(World world, FamilySettings settings, List<BondMember> members, double now)
    {
        long today = BondRules.Day(now);
        _happened.Clear();
        _creditedNow.Clear();
        var triggers = Triggers(world, settings, members, today, now);
        var bondedToday = Book.BondedDay.Where(p => p.Value == today).Select(p => p.Key).ToHashSet();
        var byLasting = members.ToDictionary(m => m.Lasting);

        var bonded = BondPace.Resolve(triggers, who => BondPace.Ready(world.Seed, who, today, purpose, settings.BondChance), bondedToday,
            (a, b) => Book.Find(a, b) is { } bond ? bond.CreditDay >= today ? -1 : bond.Days : 0,
            who => Rng.Float(Rng.Hash(world.Seed, who.Value ^ (ulong)world.Tick, purpose, PickSalt)));
        foreach (var (a, b, source) in bonded)
        {
            Book.BondedDay[a] = Book.BondedDay[b] = today;
            Credit(world, settings, byLasting[a], byLasting[b], today, source);
        }

        TeedUp(world, settings, byLasting, today, now);
        foreach (var m in members) _inTown[m.Id] = m.InTown;
    }

    /// <summary>
    /// Gives each teed-up pair whose trigger happened this check its bond day, whatever the pace, unless this check gave it already, and readies
    /// their talk.
    /// </summary>
    void TeedUp(World world, FamilySettings settings, Dictionary<LastingId, BondMember> byLasting, long today, double now)
    {
        foreach (var (a, b, source) in _teeUp.Fire(_happened))
        {
            if (!_creditedNow.Contains(BondBook.Key(a, b)))
            {
                Book.BondedDay[a] = Book.BondedDay[b] = today;
                Credit(world, settings, byLasting[a], byLasting[b], today, source, force: true);
            }

            _talk.TeeUp(BondBook.Key(a, b), source);
            log($"debug tee-up fired {LogName.Of(world, a)} and {LogName.Of(world, b)}: {source} at {now:0.0} h");
        }
    }

    /// <summary>
    /// The paced triggers now, crediting bathing and meals together on the way: per pair within the together distance a counted fight in progress,
    /// first aid, training at dummies within <see cref="BondRules.TrainingReach"/>, resting or sleeping within talking distance, and arriving in
    /// a town where the other is.
    /// </summary>
    List<BondTrigger> Triggers(World world, FamilySettings settings, List<BondMember> members, long today, double now)
    {
        float reach = settings.TogetherMetres * 10f;
        float near = settings.TalkMetres * 10f;
        float seconds = FamilySystem.CheckTicks * world.TickSeconds;
        var paired = new List<BondTrigger>();
        var groups = new SortedDictionary<(ulong, BondSource), (LastingId Owner, List<LastingId> With)>();
        void Group(BondMember owner, BondSource source, BondMember other)
        {
            _happened.Add((owner.Lasting, other.Lasting, source));
            var key = (owner.Lasting.Value, source);
            if (!groups.TryGetValue(key, out var group)) groups[key] = group = (owner.Lasting, []);
            group.With.Add(other.Lasting);
        }

        for (int i = 0; i < members.Count; i++)
        {
            for (int j = i + 1; j < members.Count; j++)
            {
                var (a, b) = (members[i], members[j]);
                float apart = Vector3.Distance(a.At, b.At);
                if (apart > reach)
                {
                    NoFight(a, b);
                    continue;
                }

                if (Fight(a, b, seconds, now)) Both(a, b, BondSource.Fight, Group);
                if (a.Treating == b.Id || b.Treating == a.Id)
                {
                    paired.Add(new BondTrigger(a.Lasting, BondSource.FirstAid, [b.Lasting], true));
                    paired.Add(new BondTrigger(b.Lasting, BondSource.FirstAid, [a.Lasting], true));
                    _happened.Add((a.Lasting, b.Lasting, BondSource.FirstAid));
                }

                if (a.Training && b.Training && apart <= BondRules.TrainingReach) Both(a, b, BondSource.Training, Group);
                if (a.Resting && b.Resting && apart <= near) Both(a, b, BondSource.Rest, Group);
                if (Entered(a) && b.InTown) Group(a, BondSource.Town, b);
                if (Entered(b) && a.InTown) Group(b, BondSource.Town, a);
                if (a.Bathing && b.Bathing) Shared(world, settings, a, b, today, BondSource.Bath);
                if (a.Dining && b.Dining && apart <= near) Shared(world, settings, a, b, today, BondSource.Meal);
            }
        }

        return [.. paired, .. groups.Select(g => new BondTrigger(g.Value.Owner, g.Key.Item2, g.Value.With, false))];
    }
    /// <summary>
    /// Runs the pair's shared fight while both fight: true on every check from the one it counts until it ends. It ends once neither fights, telling the talk when it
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
            if (!fight.Counted && BondRules.FightCounts(fight.Seconds, fight.Damage)) fight.Counted = true;
            return fight.Counted;
        }

        if (!a.Fighting && !b.Fighting && _fights.Remove(key, out var ended) && ended.Counted) _talk.FightEnded(key, now);
        return false;
    }

    /// <summary>
    /// Adds the group trigger to both of the pair, each owning one with the other.
    /// </summary>
    static void Both(BondMember a, BondMember b, BondSource source, Action<BondMember, BondSource, BondMember> group)
    {
        group(a, source, b);
        group(b, source, a);
    }

    /// <summary>
    /// Whether <paramref name="m"/> arrived in a town since the last check (not on the first check it is seen).
    /// </summary>
    bool Entered(BondMember m) => m.InTown && _inTown.TryGetValue(m.Id, out bool was) && !was;

    /// <summary>
    /// Ends the fight of a pair now too far apart once neither fights.
    /// </summary>
    void NoFight(BondMember a, BondMember b)
    {
        if (!a.Fighting && !b.Fighting) _fights.Remove(BondBook.Key(a.Lasting, b.Lasting));
    }

    /// <summary>
    /// Bathing or a meal together: its bond day outright, noted for the tee-ups.
    /// </summary>
    void Shared(World world, FamilySettings settings, BondMember a, BondMember b, long today, BondSource source)
    {
        _happened.Add((a.Lasting, b.Lasting, source));
        Credit(world, settings, a, b, today, source);
    }

    /// <summary>
    /// Gives the pair today's bond day (<paramref name="force"/>: even when today gave one) and tells the player when it raised their level.
    /// </summary>
    void Credit(World world, FamilySettings settings, BondMember a, BondMember b, long today, BondSource source, bool force = false)
    {
        var bond = Bond(world, a.Lasting, b.Lasting);
        if (force) bond.CreditDay = Math.Min(bond.CreditDay, today - 1);
        if (!BondRules.Credit(bond, today, source)) return;

        _creditedNow.Add(BondBook.Key(a.Lasting, b.Lasting));

        var level = BondRules.LevelOf(bond.Days, settings.CourtingDays, bond.PairedDay >= 0);
        if (level <= bond.Told) return;

        bond.Told = level;
        if (Told(level, a.Name, b.Name) is { } message) world.Post(message);
        log($"bond {LogName.Of(world, bond.A)} and {LogName.Of(world, bond.B)}: {BondRules.Name(level)} after {bond.Days} days");
    }

    /// <summary>
    /// The notice for a pair reaching <paramref name="level"/>.
    /// </summary>
    static string? Told(BondLevel level, string a, string b) => level switch
    {
        BondLevel.Friendly => ModText.Format("{1} and {2} have become friends.", a, b),
        BondLevel.Close => ModText.Format("{1} and {2} have grown close.", a, b),
        BondLevel.Courting => ModText.Format("{1} and {2} are courting. A Family Planning Board can now pair them.", a, b),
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
        _inTown.Clear();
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
            hasher.Add(bond.RemarkAtA);
            hasher.Add(bond.RemarkAtB);
            hasher.Add(bond.RemarkWaitA);
            hasher.Add(bond.RemarkWaitB);
        }

        hasher.Add(Book.Encouraged.Count);
        foreach (var (a, b) in Book.Encouraged)
        {
            hasher.Add((long)a);
            hasher.Add((long)b);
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

/// <summary>
/// Encourages two characters on the board (<see cref="Encouragement"/>), or (<paramref name="On"/> false) ends it.
/// </summary>
public sealed record EncourageCommand(CharacterId A, CharacterId B, bool On) : SimCommand;
