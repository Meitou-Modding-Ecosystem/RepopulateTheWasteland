using GutenStructure.Localisation;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Bonds;

/// <summary>
/// One line of a <see cref="CloseRemark"/>: said by the one who noticed (<paramref name="ByNoticer"/>) or by the partner they speak to, its text,
/// and the text for a Hive speaker (who speaks of itself as "this one"; null: the same). In the text <c>{1}</c> is the third character's name,
/// <c>{2}</c> the partner's and <c>{3}</c> the noticer's.
/// </summary>
public sealed record RemarkLine(bool ByNoticer, string Text, string? Hive = null)
{
    /// <summary>
    /// The text for a Hive speaker or not.
    /// </summary>
    public string For(bool hive) => hive && Hive is { Length: > 0 } h ? h : Text;
}

/// <summary>
/// What a character says to a partner who is courting someone else (docs/repopulate-the-wasteland.md "Partners courting someone else"), such
/// as "I see you and Rei have gotten close.": an id (a later one with the same id replaces it) and its lines in order. Register one with
/// <see cref="IRepopulateApi.AddCloseRemark"/>.
/// </summary>
public sealed record CloseRemark(string Id, IReadOnlyList<RemarkLine> Lines)
{
    /// <summary>
    /// The mod it comes from (filled in from the calling assembly when left empty).
    /// </summary>
    public string? Source { get; init; }

    /// <summary>
    /// Puts a line in the game's language before its names are filled in (the registering mod's <c>ModContext.Tr</c>, say); null: as written.
    /// </summary>
    public Func<string, string>? Translate { get; init; }

    /// <summary>
    /// What the noticer says to no one in particular when the remark has not come for <see cref="CloseRemarks.AwayHours"/> because the two were
    /// never together for it, such as "I hope Ana and Rei are getting along okay." (the same names). Only lines by the noticer are said; empty:
    /// this remark has none.
    /// </summary>
    public IReadOnlyList<RemarkLine> Away { get; init; } = [];
}

/// <summary>
/// Every close remark: this mod's own first, then those other mods registered, in the order they came.
/// </summary>
public sealed class RemarkBook
{
    /// <summary>
    /// This mod's own line (decided: "I see you and &lt;third partner&gt; have gotten close."), and its Hive form.
    /// </summary>
    public static readonly CloseRemark Own = new("rtw.gotten-close",
        [new RemarkLine(true, ModText.Mark("I see you and {1} have gotten close."), ModText.Mark("This one sees you and {1} have gotten close."))])
    {
        Source = "Repopulate The Wasteland",
        Translate = ModText.Get,
        Away = [new RemarkLine(true, ModText.Mark("I hope {2} and {1} are getting along okay."),
            ModText.Mark("This one hopes {2} and {1} are getting along okay."))],
    };

    readonly List<CloseRemark> _all = [Own];

    /// <summary>
    /// The remarks, this mod's own first.
    /// </summary>
    public IReadOnlyList<CloseRemark> All => _all;

    /// <summary>
    /// Adds a remark, replacing one with the same id. Returns why it was refused (no id, no lines, a blank line), else null.
    /// </summary>
    public string? Register(CloseRemark remark)
    {
        if (string.IsNullOrWhiteSpace(remark.Id)) return "it has no id";
        if (remark.Lines is not { Count: > 0 }) return "it has no lines";
        if (remark.Lines.Any(l => l is null || string.IsNullOrWhiteSpace(l.Text))) return "a line is blank";
        if (remark.Away is null || remark.Away.Any(l => l is null || string.IsNullOrWhiteSpace(l.Text))) return "an away line is blank";

        int at = _all.FindIndex(r => r.Id == remark.Id);
        if (at >= 0) _all[at] = remark;
        else _all.Add(remark);
        return null;
    }
}

/// <summary>
/// The rules of the close remark (docs/repopulate-the-wasteland.md "Partners courting someone else"), apart from the world so tests can check
/// them: once a game day each partner of a couple has a chance to remark on the other courting a third character, and says it at the couple's
/// next Together moment that day.
/// </summary>
public static class CloseRemarks
{
    /// <summary>
    /// The chance a day that a partner remarks on the other courting someone else (decided: 50%).
    /// </summary>
    public const double DailyChance = 0.5;

    /// <summary>
    /// Game hours a partner waits after a remark before the next (a full day, so a remark late one day and another just after midnight can't
    /// both come).
    /// </summary>
    public const double Gap = 24;

    /// <summary>
    /// Whether a full day (<see cref="Gap"/>) has passed since a remark made at <paramref name="last"/> (negative infinity for never).
    /// </summary>
    public static bool Rested(double last, double now) => now - last >= Gap;

    /// <summary>
    /// Game hours a noticer waits, from when it first could remark, for a moment with the partner before saying its away line instead (decided:
    /// 3 days).
    /// </summary>
    public const double AwayHours = 72;

    /// <summary>
    /// Whether the away line is due: the noticer could remark since <paramref name="waiting"/> (negative infinity: not waiting), for
    /// <see cref="AwayHours"/> or more.
    /// </summary>
    public static bool AwayDue(double waiting, double now) => now - waiting >= AwayHours;

    /// <summary>
    /// Salt of the daily roll.
    /// </summary>
    const ulong DaySalt = 0x5254_5752_454D_4152;

    /// <summary>
    /// Salt of the pick among the remarks.
    /// </summary>
    const ulong PickSalt = 0x5254_5752_454D_5049;

    /// <summary>
    /// Whether <paramref name="noticer"/>'s roll toward <paramref name="partner"/> on <paramref name="day"/> lets a remark come: fixed per
    /// world, pair, direction and day, so a load gives the same answer.
    /// </summary>
    public static bool Rolls(ulong seed, LastingId noticer, LastingId partner, long day, RngPurpose purpose) =>
        Rng.Float(Rng.Hash(seed, noticer.Value, purpose, DaySalt ^ (ulong)day ^ (partner.Value * 0x9E37_79B9_7F4A_7C15))) < DailyChance;

    /// <summary>
    /// Whom <paramref name="partner"/> is courting besides <paramref name="noticer"/>: the one the player encourages them with, else the one
    /// they are most bonded with at Courting (<paramref name="courting"/> bond days) or better without being a couple, the lower id on a tie.
    /// Only someone for whom <paramref name="present"/> holds (in the world to be named), never the noticer, one already the partner's partner,
    /// or a child. Null for no one.
    /// </summary>
    public static LastingId? Third(BondBook bonds, FamilyBook families, LastingId noticer, LastingId partner, int courting,
        Func<LastingId, bool> present)
    {
        bool Fits(LastingId who) =>
            who != noticer && who != partner && present(who) && !families.IsChild(who) && families.CoupleOf(partner, who) is null;

        if (bonds.EncouragedWith(partner) is { } encouraged && Fits(encouraged)) return encouraged;

        return bonds.Bonds.Values
            .Where(b => b.Has(partner) && BondRules.LevelOf(b.Days, courting, false) >= BondLevel.Courting)
            .Select(b => (Who: b.Other(partner), b.Days))
            .Where(c => Fits(c.Who))
            .OrderByDescending(c => c.Days)
            .ThenBy(c => c.Who.Value)
            .Select(c => (LastingId?)c.Who)
            .FirstOrDefault();
    }

    /// <summary>
    /// The remark <paramref name="noticer"/> makes on <paramref name="day"/>: one of <paramref name="remarks"/>, fixed per world, noticer and day.
    /// </summary>
    public static CloseRemark Pick(IReadOnlyList<CloseRemark> remarks, ulong seed, LastingId noticer, long day, RngPurpose purpose) =>
        remarks[(int)(Rng.Hash(seed, noticer.Value, purpose, PickSalt ^ (ulong)day) % (ulong)remarks.Count)];

    /// <summary>
    /// A line's text as said: translated by its remark, the Hive form for a Hive speaker, with the names filled in.
    /// </summary>
    public static string Said(CloseRemark remark, RemarkLine line, bool hive, string third, string partner, string noticer)
    {
        string text = line.For(hive);
        text = remark.Translate is { } translate ? translate(text) : text;
        return text.Replace("{1}", third).Replace("{2}", partner).Replace("{3}", noticer);
    }
}
