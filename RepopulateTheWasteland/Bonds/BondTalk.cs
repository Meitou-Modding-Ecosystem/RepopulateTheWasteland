using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// What pairs say (docs/repopulate-the-wasteland.md "Bond talk"): a couple's arc beats on their triggers, a partner's remark on the other
/// courting someone else (<see cref="CloseRemarks"/>), small talk and race exchanges while together, each as a speech chain. Run in the bond
/// system's check; its own state is not saved (the book keeps what played).
/// </summary>
public sealed class BondTalk(BondLines lines, RngPurpose purpose, RemarkBook? remarks = null, Action<string>? log = null)
{
    #region Rules

    /// <summary>
    /// Checks two characters must stay together before Together holds (a check is a game second).
    /// </summary>
    public const int TogetherChecks = 20;

    /// <summary>
    /// Game hours after a shared fight, a waking or first aid during which a Fight or Downed beat can still play.
    /// </summary>
    public const double AfterHours = 1;

    /// <summary>
    /// Game hours a beat waiting on Fight, Downed or Town waits before its fallback plays on the next Together.
    /// </summary>
    public const double FallbackHours = 48;

    /// <summary>
    /// Small talks a day of a couple (race exchanges come on top).
    /// </summary>
    public const int ChatsAfter = 2;

    /// <summary>
    /// The least level a pair not yet a couple needs to talk at all; such a pair has one chat a day at most, small talk or race exchange on
    /// alternate days.
    /// </summary>
    public const BondLevel TalkBefore = BondLevel.Close;

    /// <summary>
    /// Every how many days an unmarked race pair's couple gets a race exchange (a marked pair, or a pair not yet a couple, daily).
    /// </summary>
    public const int RaceEvery = 3;

    /// <summary>
    /// Game seconds of silence after each line of a chain.
    /// </summary>
    const float Pause = 0.8f;

    /// <summary>
    /// Salt of the chat picks.
    /// </summary>
    const ulong PickSalt = 0x5254_5750_4943_4B00;

    #endregion

    #region State

    /// <summary>
    /// Checks each pair has been together for.
    /// </summary>
    readonly Dictionary<(ulong, ulong), int> _together = [];

    /// <summary>
    /// Game hours each pair's last counted fight ended.
    /// </summary>
    readonly Dictionary<(ulong, ulong), double> _fightEnded = [];

    /// <summary>
    /// The speech chain each pair has running.
    /// </summary>
    readonly Dictionary<(ulong, ulong), (int Chain, CharacterId A, CharacterId B)> _chains = [];

    /// <summary>
    /// Each character's last waking (game hours), and who last treated it and when.
    /// </summary>
    readonly Dictionary<CharacterId, (bool Out, double Woke, CharacterId By, double Treated)> _bodies = [];

    /// <summary>
    /// The game day and how many chats pairs not yet couples have had on it, across the squad.
    /// </summary>
    (long Day, int Chats) _before = (-1, 0);

    /// <summary>
    /// The books and the people of the check under way, for the close remarks.
    /// </summary>
    (BondBook Bonds, FamilyBook Families, Dictionary<LastingId, BondMember> People, int Courting)? _now;

    /// <summary>
    /// The teed-up pairs whose trigger happened, waiting to talk, with the trigger (<see cref="BondTeeUp"/>).
    /// </summary>
    readonly Dictionary<(ulong, ulong), BondSource> _teed = [];

    /// <summary>
    /// The couples teed up for the close remark (<see cref="TeeUpRemark"/>).
    /// </summary>
    readonly HashSet<(ulong, ulong)> _remarkTeed = [];

    /// <summary>
    /// Why each teed-up remark last waited, logged when it changes (debug only).
    /// </summary>
    readonly Dictionary<(ulong, ulong), string> _remarkWaits = [];

    /// <summary>
    /// Forgets everything (a world loaded: chain ids start again).
    /// </summary>
    public void Reset()
    {
        _together.Clear();
        _fightEnded.Clear();
        _chains.Clear();
        _bodies.Clear();
        _before = (-1, 0);
        _teed.Clear();
        _remarkTeed.Clear();
        _remarkWaits.Clear();
    }

    /// <summary>
    /// A teed-up pair's trigger happened: it talks as soon as both are near and calm (<see cref="TeedUp"/>).
    /// </summary>
    public void TeeUp((ulong, ulong) pair, BondSource source) => _teed[pair] = source;

    /// <summary>
    /// Forgets the teed-up pairs still waiting to talk.
    /// </summary>
    public void ClearTeeUps()
    {
        _teed.Clear();
        _remarkTeed.Clear();
        _remarkWaits.Clear();
    }

    /// <summary>
    /// Readies a couple's close remark: at their next Together moment one of them (the lower id first) remarks on the other courting someone,
    /// skipping the daily chance and the once-a-day limit, and that counts as the day's remark. It waits while neither courts anyone.
    /// </summary>
    public void TeeUpRemark((ulong, ulong) pair)
    {
        _remarkTeed.Add(pair);
        _remarkWaits.Remove(pair);
    }

    /// <summary>
    /// Logs why a teed-up remark waits this check, when the reason changed (null: it is not waiting on anything here).
    /// </summary>
    void RemarkWaits((ulong, ulong) key, string? why)
    {
        if (!_remarkTeed.Contains(key) || why is null || _remarkWaits.GetValueOrDefault(key) == why) return;

        _remarkWaits[key] = why;
        log?.Invoke($"close remark {key.Item1}-{key.Item2} waits: {why}");
    }

    /// <summary>
    /// A pair's counted fight ended at <paramref name="hours"/>.
    /// </summary>
    public void FightEnded((ulong, ulong) pair, double hours) => _fightEnded[pair] = hours;

    #endregion

    #region Check

    /// <summary>
    /// One check: notes wakings and first aid, then lets each bonded pair near each other speak once at most.
    /// </summary>
    public void Check(World world, DialogueSystem speech, BondBook book, FamilyBook families, List<BondMember> members, FamilySettings settings,
        double now)
    {
        Bodies(members, now);
        _now = (book, families, members.ToDictionary(m => m.Lasting), settings.CourtingDays);
        var busy = Busy(speech);
        var held = Encouragement.Held(book, world.Seed, Encouragement.Slot(now, settings.SmallTalkGapHours), purpose);
        float talk = settings.TalkMetres * 10f;
        for (int i = 0; i < members.Count; i++)
        {
            for (int j = i + 1; j < members.Count; j++)
            {
                var (a, b) = (members[i], members[j]);
                var key = BondBook.Key(a.Lasting, b.Lasting);
                var moment = Moment(a, b, key, talk);
                if (book.Find(a.Lasting, b.Lasting) is not { } bond)
                {
                    RemarkWaits(key, "they have no bond");
                    continue;
                }

                if (busy.Contains(a.Id) || busy.Contains(b.Id) || speech.IsInConversation(a.Id) || speech.IsInConversation(b.Id))
                {
                    RemarkWaits(key, "one of them is already talking");
                    continue;
                }

                var pair = new Pair(bond, Low(a, b), High(a, b), moment)
                {
                    Encouraged = book.Encouraged.Contains(key),
                    MayChat = Encouragement.MayChat(held, a.Lasting, b.Lasting),
                };
                if (Talk(world, speech, pair, key, settings, now) is { } chain)
                {
                    _chains[key] = (chain, a.Id, b.Id);
                    busy.Add(a.Id);
                    busy.Add(b.Id);
                }
            }
        }
    }

    /// <summary>
    /// Notes each character's waking and who treats it.
    /// </summary>
    void Bodies(List<BondMember> members, double now)
    {
        foreach (var m in members)
        {
            var body = _bodies.TryGetValue(m.Id, out var known) ? known : (Out: false, Woke: double.NegativeInfinity, By: CharacterId.None,
                Treated: double.NegativeInfinity);
            if (body.Out && m.Conscious) body.Woke = now;
            body.Out = !m.Conscious;
            _bodies[m.Id] = body;
        }

        foreach (var m in members)
        {
            if (m.Treating.IsNone || m.Treating == m.Id || !_bodies.TryGetValue(m.Treating, out var patient)) continue;

            _bodies[m.Treating] = patient with { By = m.Id, Treated = now };
        }
    }

    /// <summary>
    /// The characters in a running chain of the mod's, forgetting chains that ended.
    /// </summary>
    HashSet<CharacterId> Busy(DialogueSystem speech)
    {
        var busy = new HashSet<CharacterId>();
        foreach (var (key, running) in _chains.ToList())
        {
            if (speech.ChainStatus(running.Chain).State != SpeechChainState.Running) _chains.Remove(key);
            else busy.UnionWith([running.A, running.B]);
        }

        return busy;
    }

    /// <summary>
    /// What the pair's moment is this check: how far apart, whether calm, awake, together, both in bed or in a town.
    /// </summary>
    Moment Moment(BondMember a, BondMember b, (ulong, ulong) key, float talk)
    {
        bool near = Vector3.Distance(a.At, b.At) <= talk;
        bool calm = a.Conscious && b.Conscious && !a.Fighting && !b.Fighting;
        bool awake = !a.Asleep && !b.Asleep;
        int together = near && calm && awake ? _together.GetValueOrDefault(key) + 1 : 0;
        if (together > 0) _together[key] = together;
        else _together.Remove(key);

        return new Moment(near && calm, near && calm && awake, together >= TogetherChecks, near && calm && a.Asleep && b.Asleep,
            a.InTown && b.InTown, _fightEnded.GetValueOrDefault(key, double.NegativeInfinity))
        {
            Near = near,
            Meal = near && calm && a.Dining && b.Dining,
        };
    }

    static BondMember Low(BondMember a, BondMember b) => a.Lasting.Value <= b.Lasting.Value ? a : b;

    static BondMember High(BondMember a, BondMember b) => a.Lasting.Value <= b.Lasting.Value ? b : a;

    #endregion

    #region Speaking

    /// <summary>
    /// What the pair says this check: a teed-up pair's talk once both are near and calm, else what <see cref="Speak"/> allows.
    /// </summary>
    int? Talk(World world, DialogueSystem speech, Pair pair, (ulong, ulong) key, FamilySettings settings, double now)
    {
        if (_remarkTeed.Contains(key) && TeedUpRemark(world, speech, pair, now) is { } remark)
        {
            _remarkTeed.Remove(key);
            return remark;
        }

        if (!_teed.TryGetValue(key, out var source)) return Speak(world, speech, pair, settings, now);
        if (!pair.Moment.Calm) return null;

        var chain = TeedUp(world, speech, pair, source, settings, now);
        _teed.Remove(key);
        return chain;
    }

    /// <summary>
    /// A teed-up pair's talk (<see cref="BondTeeUp"/>): a couple's next beat if its trigger is the one <paramref name="source"/> readies
    /// (<see cref="BondTeeUp.BeatTrigger"/>), without waiting for its arc day; else a race exchange or small talk that suits their level (race
    /// first on the days it would come), skipping the hours between chats, the day's counts and encouragement's held slots.
    /// </summary>
    int? TeedUp(World world, DialogueSystem speech, Pair pair, BondSource source, FamilySettings settings, double now)
    {
        var bond = pair.Bond;
        if (bond.PairedDay >= 0 && NextBeat(bond) is { } beat && beat.Trigger == BondTeeUp.BeatTrigger(source))
        {
            pair.Arc = lines.Arc(bond.Arc);
            bond.NextBeat++;
            bond.LastBeat = now;
            return Play(world, speech, pair, beat.Lines, pair.Arc!.Pair, m => m.Temper.ToString());
        }

        long today = BondRules.Day(now);
        if (bond.TalkDay != today) (bond.TalkDay, bond.ChatsToday, bond.RaceToday) = (today, 0, 0);

        var level = BondRules.LevelOf(bond.Days, settings.CourtingDays, bond.PairedDay >= 0);
        bool raceFirst = bond.RaceToday == 0 && RaceAllowed(pair, today);
        var chain = raceFirst ? Race(world, speech, pair, level) ?? SmallTalk(world, speech, pair, level)
            : SmallTalk(world, speech, pair, level) ?? Race(world, speech, pair, level);
        return chain is null ? null : Said(pair, true, today, now, chain);
    }

    /// <summary>
    /// The couple's next beat, whatever its day; null when the arc is done or unknown.
    /// </summary>
    BondBeat? NextBeat(Bond bond) =>
        lines.Arc(bond.Arc) is { } arc && bond.NextBeat < arc.Beats.Count ? arc.Beats[bond.NextBeat] : null;

    /// <summary>
    /// Plays a race exchange that suits <paramref name="level"/>, counting it for the day; null when none does.
    /// </summary>
    int? Race(World world, DialogueSystem speech, Pair pair, BondLevel level)
    {
        if (Pick(world, pair, lines.RaceFor(pair.Low.Kin, pair.High.Kin), pair.Bond.UsedRace, level) is not { } race) return null;

        pair.Bond.RaceToday++;
        return Play(world, speech, pair, race.Lines, RaceNames(pair), m => m.Kin.ToString());
    }

    /// <summary>
    /// Plays small talk that suits <paramref name="level"/>, counting it for the day; null when none does.
    /// </summary>
    int? SmallTalk(World world, DialogueSystem speech, Pair pair, BondLevel level)
    {
        if (Pick(world, pair, lines.ChatsFor(pair.Low.Temper, pair.High.Temper), pair.Bond.UsedChats, level) is not { } chat) return null;

        pair.Bond.ChatsToday++;
        return Play(world, speech, pair, chat.Lines, TemperNames(pair), m => m.Temper.ToString());
    }

    /// <summary>
    /// The pair's next beat if one is due, else a race exchange or small talk if one is allowed; returns the chain started, or null.
    /// </summary>
    int? Speak(World world, DialogueSystem speech, Pair pair, FamilySettings settings, double now)
    {
        long today = BondRules.Day(now);
        if (pair.Bond.PairedDay >= 0 && Beat(pair, today, now) is { } beat)
        {
            pair.Bond.NextBeat++;
            pair.Bond.LastBeat = now;
            return Play(world, speech, pair, beat, pair.Arc!.Pair, m => m.Temper.ToString());
        }

        if (pair.Bond.PairedDay >= 0 && pair.Moment.ForRemark && Remark(world, speech, pair, today) is { } remark) return remark;
        if (pair.Bond.PairedDay >= 0 && Away(world, speech, pair, now) is { } away) return away;

        if (!pair.MayChat || !pair.Moment.Together || now - pair.Bond.LastChat < settings.SmallTalkGapHours) return null;

        return Chat(world, speech, pair, settings, today, now);
    }

    #endregion

    #region Beats

    /// <summary>
    /// The lines of the couple's next beat if its day has come and its trigger holds now (or its fallback's, after waiting
    /// <see cref="FallbackHours"/>); null otherwise.
    /// </summary>
    IReadOnlyList<BondLine>? Beat(Pair pair, long today, double now)
    {
        if (lines.Arc(pair.Bond.Arc) is not { } arc || pair.Bond.NextBeat >= arc.Beats.Count) return null;

        pair.Arc = arc;
        var beat = arc.Beats[pair.Bond.NextBeat];
        if (BondRules.ArcDay(today, pair.Bond.PairedDay) < beat.Day) return null;
        if (Holds(pair, beat.Trigger, beat.Down, now)) return beat.Lines;

        double ready = Math.Max(pair.Bond.LastBeat, (pair.Bond.PairedDay + beat.Day - 1) * 24.0);
        if (beat.Fallback is { } fallback && now - ready >= FallbackHours && Holds(pair, fallback.Trigger, null, now)) return fallback.Lines;

        return null;
    }

    /// <summary>
    /// Whether <paramref name="trigger"/> holds for the pair now; <paramref name="down"/> names who must have been down for Downed.
    /// </summary>
    bool Holds(Pair pair, string trigger, string? down, double now) => trigger switch
    {
        "Paired" => pair.Moment.Awake,
        "Bed" => pair.Moment.Bed,
        "Together" or "Bond" => pair.Moment.Together,
        "Town" => pair.Moment.Awake && pair.Moment.Town,
        "Fight" => pair.Moment.Awake && now - pair.Moment.FightEnded <= AfterHours,
        "Downed" => pair.Moment.Calm && Downed(pair, down, now),
        _ => false,
    };

    /// <summary>
    /// Whether the one <paramref name="down"/> names ("A" or "B") came round, or was treated by the other, within <see cref="AfterHours"/>.
    /// </summary>
    bool Downed(Pair pair, string? down, double now)
    {
        if (pair.Arc is null || down is null) return false;

        var who = Speaker(pair, down, pair.Arc.Pair, m => m.Temper.ToString());
        var other = who.Id == pair.Low.Id ? pair.High : pair.Low;
        if (!_bodies.TryGetValue(who.Id, out var body)) return false;

        return now - body.Woke <= AfterHours || body.By == other.Id && now - body.Treated <= AfterHours;
    }

    #endregion

    #region Close remarks

    /// <summary>
    /// A partner's remark on the other courting someone else, when one is due today (<see cref="RemarkDue"/>): the one with the lower id first.
    /// Returns the chain started, or null.
    /// </summary>
    int? Remark(World world, DialogueSystem speech, Pair pair, long today)
    {
        foreach (var (noticer, partner) in new[] { (pair.Low, pair.High), (pair.High, pair.Low) })
        {
            if (RemarkDue(world.Seed, pair.Bond, noticer.Lasting, partner.Lasting, today, world.GameHours) is not { } third) continue;

            pair.Bond.Remarked(noticer.Lasting, world.GameHours);
            var chain = PlayRemark(world, speech, pair, noticer, third, today);
            LogRemark(pair, noticer, third.Lasting, chain, world.GameHours, "the day's chance");
            return chain;
        }

        return null;
    }

    /// <summary>
    /// Logs a close remark said (or its chain refused): who, about whom, when, and why it came.
    /// </summary>
    void LogRemark(Pair pair, BondMember noticer, LastingId third, int? chain, double hours, string why)
    {
        var key = BondBook.Key(pair.Low.Lasting, pair.High.Lasting);
        string when = $"day {BondRules.Day(hours)}, hour {hours % 24:0.00}";
        log?.Invoke(chain is null ? $"close remark {key.Item1}-{key.Item2}: the speech chain was refused ({why}, {when})"
            : $"close remark {key.Item1}-{key.Item2}: said by {noticer.Lasting.Value} about {third.Value} ({why}, {when})");
    }

    /// <summary>
    /// A partner's away line (<see cref="CloseRemark.Away"/>) when the remark has waited <see cref="CloseRemarks.AwayHours"/> for a moment with
    /// the other: said by the noticer alone, awake, calm and out of the other's reach. Notes since when each side could remark, and forgets it
    /// when the other courts no one. Returns the chain started, or null.
    /// </summary>
    int? Away(World world, DialogueSystem speech, Pair pair, double now)
    {
        if (_now is not { } state) return null;

        foreach (var (noticer, partner) in new[] { (pair.Low, pair.High), (pair.High, pair.Low) })
        {
            var bond = pair.Bond;
            if (CloseRemarks.Third(state.Bonds, state.Families, noticer.Lasting, partner.Lasting, state.Courting, state.People.ContainsKey)
                is not { } third)
            {
                bond.Waiting(noticer.Lasting, double.NegativeInfinity);
                continue;
            }

            if (!CloseRemarks.Rested(bond.RemarkAt(noticer.Lasting), now)) continue;

            if (double.IsNegativeInfinity(bond.RemarkWait(noticer.Lasting))) bond.Waiting(noticer.Lasting, now);
            if (!CloseRemarks.AwayDue(bond.RemarkWait(noticer.Lasting), now) || pair.Moment.Near) continue;
            if (!noticer.Conscious || noticer.Fighting || noticer.Asleep) continue;

            var chain = PlayAway(world, speech, noticer, partner, state.People[third], BondRules.Day(now));
            if (chain is null) continue;

            bond.Remarked(noticer.Lasting, now);
            LogRemark(pair, noticer, third, chain, now, "the away line, three days with no moment together");
            return chain;
        }

        return null;
    }

    /// <summary>
    /// Starts the chain of <paramref name="noticer"/>'s away line on <paramref name="partner"/> and <paramref name="third"/>: today's pick among
    /// the remarks with one, the noticer's lines only. Null when none has one or the chain didn't start.
    /// </summary>
    int? PlayAway(World world, DialogueSystem speech, BondMember noticer, BondMember partner, BondMember third, long today)
    {
        var all = (remarks?.All ?? [RemarkBook.Own]).Where(r => r.Away.Any(l => l.ByNoticer)).ToList();
        if (all.Count == 0) return null;

        var remark = CloseRemarks.Pick(all, world.Seed, noticer.Lasting, today, purpose);
        var turns = remark.Away
            .Where(l => l.ByNoticer)
            .Select(l => new SpeechTurn(noticer.Id, CloseRemarks.Said(remark, l, noticer.Kin == Kin.Hive, third.Name, partner.Name, noticer.Name))
            {
                Options = new SpeechOptions { Logged = true },
                PauseAfter = Pause,
            })
            .ToList();
        int chain = speech.StartChain(world, turns);
        return chain == 0 ? null : chain;
    }

    /// <summary>
    /// A teed-up couple's close remark (<see cref="TeeUpRemark"/>) when they are together and one of them has someone to remark on; null
    /// otherwise.
    /// </summary>
    int? TeedUpRemark(World world, DialogueSystem speech, Pair pair, double now)
    {
        var key = BondBook.Key(pair.Low.Lasting, pair.High.Lasting);
        if (pair.Bond.PairedDay < 0 || _now is not { } state)
        {
            RemarkWaits(key, "they are not a couple in the bond book yet");
            return null;
        }

        if (!pair.Moment.ForRemark)
        {
            RemarkWaits(key, pair.Moment.Awake ? "together for a while (near, calm and awake)" : "near, calm and awake, in bed together or at a meal");
            return null;
        }

        long today = BondRules.Day(now);
        foreach (var (noticer, partner) in new[] { (pair.Low, pair.High), (pair.High, pair.Low) })
        {
            if (CloseRemarks.Third(state.Bonds, state.Families, noticer.Lasting, partner.Lasting, state.Courting, state.People.ContainsKey)
                is not { } third) continue;

            pair.Bond.Remarked(noticer.Lasting, now);
            var chain = PlayRemark(world, speech, pair, noticer, state.People[third], today);
            LogRemark(pair, noticer, third, chain, now, "teed up");
            return chain;
        }

        RemarkWaits(key, "neither is courting anyone else in the squad");
        return null;
    }

    /// <summary>
    /// The third character <paramref name="noticer"/> remarks on today, when the remark is due: none made in the last day
    /// (<see cref="CloseRemarks.Rested"/>), today's roll
    /// (<see cref="CloseRemarks.Rolls"/>) lets it come, and <paramref name="partner"/> is courting someone (<see cref="CloseRemarks.Third"/>).
    /// Null otherwise.
    /// </summary>
    BondMember? RemarkDue(ulong seed, Bond bond, LastingId noticer, LastingId partner, long today, double hours)
    {
        if (_now is not { } now || !CloseRemarks.Rested(bond.RemarkAt(noticer), hours)) return null;
        if (!CloseRemarks.Rolls(seed, noticer, partner, today, purpose)) return null;

        return CloseRemarks.Third(now.Bonds, now.Families, noticer, partner, now.Courting, now.People.ContainsKey) is { } third
            ? now.People[third]
            : null;
    }

    /// <summary>
    /// Starts the chain of <paramref name="noticer"/>'s remark to the other of the pair on their courting <paramref name="third"/>, skipping the
    /// daily chance: today's remark of the registered ones (<see cref="CloseRemarks.Pick"/>), each line by the noticer or the partner, a Hive
    /// speaker's in its own words. Returns the chain, or null when none started.
    /// </summary>
    public int? PlayRemark(World world, DialogueSystem speech, Pair pair, BondMember noticer, BondMember third, long today)
    {
        var all = remarks?.All ?? [RemarkBook.Own];
        var remark = CloseRemarks.Pick(all, world.Seed, noticer.Lasting, today, purpose);
        var partner = noticer.Id == pair.Low.Id ? pair.High : pair.Low;
        var turns = new List<SpeechTurn>();
        foreach (var line in remark.Lines)
        {
            var (who, other) = line.ByNoticer ? (noticer, partner) : (partner, noticer);
            var options = new SpeechOptions { Logged = true, Facing = Facing(HeldIn(world, who.Id), other.Id) };
            string text = CloseRemarks.Said(remark, line, who.Kin == Kin.Hive, third.Name, partner.Name, noticer.Name);
            turns.Add(new SpeechTurn(who.Id, text) { Options = options, PauseAfter = Pause });
        }

        int chain = speech.StartChain(world, turns);
        return chain == 0 ? null : chain;
    }

    #endregion

    #region Small talk and race

    /// <summary>
    /// A race exchange if one is allowed today, else small talk if the day's count allows it; null when nothing fits.
    /// </summary>
    int? Chat(World world, DialogueSystem speech, Pair pair, FamilySettings settings, long today, double now)
    {
        var bond = pair.Bond;
        if (bond.TalkDay != today) (bond.TalkDay, bond.ChatsToday, bond.RaceToday) = (today, 0, 0);

        bool couple = bond.PairedDay >= 0;
        var level = BondRules.LevelOf(bond.Days, settings.CourtingDays, couple);
        if (!couple && !MayTalkBefore(bond, level, settings, today, pair.Encouraged)) return null;

        bool uncounted = couple || pair.Encouraged;
        if (RaceAllowed(pair, today) && Race(world, speech, pair, level) is { } race) return Said(pair, uncounted, today, now, race);
        if (couple && bond.ChatsToday >= ChatsAfter) return null;

        return SmallTalk(world, speech, pair, level) is { } chat ? Said(pair, uncounted, today, now, chat) : null;
    }

    /// <summary>
    /// Whether a pair not yet a couple may chat now: nothing said today, and Close or better with the squad under the setting's chats a day,
    /// unless the player encouraged them.
    /// </summary>
    bool MayTalkBefore(Bond bond, BondLevel level, FamilySettings settings, long today, bool encouraged)
    {
        int had = _before.Day == today ? _before.Chats : 0;
        int pairToday = bond.ChatsToday + bond.RaceToday;
        return encouraged ? pairToday == 0 : AllowsBefore(level, pairToday, had, settings.ChatsBeforePairing);
    }

    /// <summary>
    /// The rule for a pair not yet a couple: Close or better, nothing said by the pair today, and fewer than <paramref name="cap"/> such chats
    /// across the squad today.
    /// </summary>
    public static bool AllowsBefore(BondLevel level, int pairToday, int squadToday, int cap) =>
        level >= TalkBefore && pairToday == 0 && squadToday < cap;

    /// <summary>
    /// Notes a chat played, counting it against the squad's day unless <paramref name="uncounted"/> (a couple, or an encouraged pair); returns
    /// the chain.
    /// </summary>
    int? Said(Pair pair, bool uncounted, long today, double now, int? chain)
    {
        pair.Bond.LastChat = now;
        if (!uncounted) _before = (today, (_before.Day == today ? _before.Chats : 0) + 1);
        return chain;
    }

    /// <summary>
    /// Whether the pair may have a race exchange today: before they are a couple on odd days (small talk on even ones), after it daily for a
    /// marked race pair, every <see cref="RaceEvery"/> days otherwise.
    /// </summary>
    static bool RaceAllowed(Pair pair, long today)
    {
        if (pair.Bond.RaceToday > 0) return false;
        if (pair.Bond.PairedDay < 0) return today % 2 == 1;
        if (BondCast.Marked(pair.Low.Kin, pair.High.Kin)) return true;

        return (today - pair.Bond.PairedDay) % RaceEvery == 0;
    }

    /// <summary>
    /// A chat of <paramref name="chats"/> that suits <paramref name="level"/> and has not played, marking it played; once all that suit have
    /// played they may play again. Null when none suits.
    /// </summary>
    BondChat? Pick(World world, Pair pair, IReadOnlyList<BondChat> chats, HashSet<string> used, BondLevel level)
    {
        var suits = chats.Where(c => c.Suits(level)).ToList();
        if (suits.Count == 0) return null;

        var fresh = suits.Where(c => !used.Contains(c.Id)).ToList();
        if (fresh.Count == 0)
        {
            foreach (var c in suits) used.Remove(c.Id);
            fresh = suits;
        }

        ulong key = pair.Bond.A.Value ^ (pair.Bond.B.Value * 31);
        int index = (int)(Rng.Hash(world.Seed, key, purpose, PickSalt ^ (ulong)used.Count ^ ((ulong)pair.Bond.TalkDay << 8)) % (ulong)fresh.Count);
        var chosen = fresh[index];
        used.Add(chosen.Id);
        return chosen;
    }

    static string[] TemperNames(Pair pair)
    {
        var (first, second) = BondLines.Order(pair.Low.Temper, pair.High.Temper);
        return [first.ToString(), second.ToString()];
    }

    static string[] RaceNames(Pair pair)
    {
        var (first, second) = BondLines.Order(pair.Low.Kin, pair.High.Kin);
        return [first.ToString(), second.ToString()];
    }

    #endregion

    #region Playing

    /// <summary>
    /// Whom a speaker turns to face for its line: the other of the pair, unless it lies in a bed or is held in a seat, cage or the like, where
    /// turning it would twist its body out of the pose it is held in (a couple's clip in a double bed).
    /// </summary>
    public static CharacterId Facing(Meitou.Simulation.Locks.HeldState held, CharacterId other) =>
        held == Meitou.Simulation.Locks.HeldState.None ? other : CharacterId.None;

    /// <summary>
    /// What <paramref name="who"/> is held in (none when gone).
    /// </summary>
    static Meitou.Simulation.Locks.HeldState HeldIn(World world, CharacterId who) =>
        world.Characters.TryResolveNext(who, out int slot) && world.Characters.Cold(slot) is { } cold
            ? cold.InSomething
            : Meitou.Simulation.Locks.HeldState.None;

    /// <summary>
    /// Starts the chain of <paramref name="said"/>, each line by its speaker (<see cref="Speaker"/>), a Hive speaker's in its own words.
    /// </summary>
    static int? Play(World world, DialogueSystem speech, Pair pair, IReadOnlyList<BondLine> said, IReadOnlyList<string> names,
        Func<BondMember, string> name)
    {
        var turns = new List<SpeechTurn>();
        foreach (var line in said)
        {
            var who = Speaker(pair, line.Speaker, names, name);
            var other = who.Id == pair.Low.Id ? pair.High : pair.Low;
            var options = new SpeechOptions { Logged = true, Facing = Facing(HeldIn(world, who.Id), other.Id) };
            turns.Add(new SpeechTurn(who.Id, BondText.Get(line.For(who.Kin == Kin.Hive))) { Options = options, PauseAfter = Pause });
        }

        int chain = speech.StartChain(world, turns);
        return chain == 0 ? null : chain;
    }

    /// <summary>
    /// Who speaks <paramref name="side"/> ("A": the first of the file's <paramref name="names"/>, "B": the second). When both are alike, the
    /// side rolled for the pair (<see cref="Bond.LowIsA"/>).
    /// </summary>
    public static BondMember Speaker(Pair pair, string side, IReadOnlyList<string> names, Func<BondMember, string> name)
    {
        bool lowIsA = name(pair.Low) == name(pair.High)
            ? pair.Bond.LowIsA
            : string.Equals(name(pair.Low), names[0], StringComparison.OrdinalIgnoreCase);
        bool wantsA = side == "A";
        return wantsA == lowIsA ? pair.Low : pair.High;
    }

    #endregion
}

/// <summary>
/// A pair's moment in one check: near and calm, also awake, together long enough, both in bed, both in a town, and when their last counted fight
/// ended.
/// </summary>
public readonly record struct Moment(bool Calm, bool Awake, bool Together, bool Bed, bool Town, double FightEnded)
{
    /// <summary>
    /// Within talking distance, whatever they are doing.
    /// </summary>
    public bool Near { get; init; }

    /// <summary>
    /// Near, calm and both eating a meal.
    /// </summary>
    public bool Meal { get; init; }

    /// <summary>
    /// A moment for the close remark (<see cref="CloseRemarks"/>): together long enough, in bed together or at a shared meal.
    /// </summary>
    public bool ForRemark => Together || Bed || Meal;
}

/// <summary>
/// A pair as one check speaks for it: its bond, the one with the lower id and the other, the moment, and its arc once looked up.
/// </summary>
public sealed class Pair(Bond bond, BondMember low, BondMember high, Moment moment)
{
    /// <summary>
    /// The pair's bond.
    /// </summary>
    public Bond Bond { get; } = bond;

    /// <summary>
    /// The one with the lower lasting id.
    /// </summary>
    public BondMember Low { get; } = low;

    /// <summary>
    /// The other.
    /// </summary>
    public BondMember High { get; } = high;

    /// <summary>
    /// The pair's moment.
    /// </summary>
    public Moment Moment { get; } = moment;

    /// <summary>
    /// The couple's arc, once looked up.
    /// </summary>
    public BondArc? Arc { get; set; }

    /// <summary>
    /// Whether the player encouraged the pair (<see cref="Encouragement"/>).
    /// </summary>
    public bool Encouraged { get; init; }

    /// <summary>
    /// Whether neither holds this chat slot for someone else (<see cref="Encouragement.MayChat"/>).
    /// </summary>
    public bool MayChat { get; init; } = true;
}
