using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The bonds without a world: levels, bond days, fights, the cast, the save, the lines shipped with the mod and who speaks them.
/// </summary>
public sealed class BondsTests
{
    #region Rules

    /// <summary>
    /// Friendly at a third of Courting's days, Close at two thirds, Courting at the setting (10), Partners while a couple.
    /// </summary>
    [Theory]
    [InlineData(0, BondLevel.Strangers)]
    [InlineData(3, BondLevel.Strangers)]
    [InlineData(4, BondLevel.Friendly)]
    [InlineData(6, BondLevel.Friendly)]
    [InlineData(7, BondLevel.Close)]
    [InlineData(9, BondLevel.Close)]
    [InlineData(10, BondLevel.Courting)]
    [InlineData(40, BondLevel.Courting)]
    public void LevelsFollowBondDays(int days, BondLevel level)
    {
        Assert.Equal(level, BondRules.LevelOf(days, 10, false));
        Assert.Equal(BondLevel.Partners, BondRules.LevelOf(days, 10, true));
    }

    /// <summary>
    /// A game day gives a pair at most one bond day, whatever they share.
    /// </summary>
    [Theory]
    [InlineData(BondLevel.Strangers, 0, 0, true, false)]
    [InlineData(BondLevel.Friendly, 0, 0, true, false)]
    [InlineData(BondLevel.Close, 0, 0, true, true)]
    [InlineData(BondLevel.Courting, 0, 2, true, true)]
    [InlineData(BondLevel.Close, 1, 0, true, false)]
    [InlineData(BondLevel.Close, 0, 3, true, false)]
    [InlineData(BondLevel.Courting, 0, 0, false, false)]
    public void TalkBeforePairingIsCloseOnlyAndCapped(BondLevel level, int pairToday, int squadToday, bool defaultCap, bool allowed)
    {
        int cap = defaultCap ? new FamilySettings().ChatsBeforePairing : 0;

        Assert.Equal(3, new FamilySettings().ChatsBeforePairing);
        Assert.Equal(allowed, BondTalk.AllowsBefore(level, pairToday, squadToday, cap));
    }

    [Fact]
    public void OneBondDayPerDay()
    {
        var bond = new Bond(new(2), new(1));

        Assert.True(BondRules.Credit(bond, 5, BondSource.Fight));
        Assert.False(BondRules.Credit(bond, 5, BondSource.Bath));
        Assert.True(BondRules.Credit(bond, 6, BondSource.Training));
        Assert.Equal(2, bond.Days);
        Assert.Equal(BondSource.Training, bond.Source);
        Assert.Equal(new LastingId(1), bond.A);
    }

    /// <summary>
    /// A shared fight counts once it lasts 10 game seconds or the pair dealt and took 200 damage, not before.
    /// </summary>
    [Fact]
    public void ShortFightsDontCount()
    {
        Assert.False(BondRules.FightCounts(9, 199));
        Assert.True(BondRules.FightCounts(10, 0));
        Assert.True(BondRules.FightCounts(2, 200));
    }

    /// <summary>
    /// Arc day 1 is the day of the pairing.
    /// </summary>
    [Fact]
    public void ArcDaysCountFromPairing()
    {
        Assert.Equal(1, BondRules.ArcDay(12, 12));
        Assert.Equal(10, BondRules.ArcDay(21, 12));
        Assert.Equal(2, BondRules.Day(48.5));
    }

    #endregion

    #region Cast

    /// <summary>
    /// The six default personality tags map to their tempers; any other tag takes one by lasting id, the same every time.
    /// </summary>
    [Fact]
    public void TagsMapToTempers()
    {
        Assert.Equal(Temper.Honorable, BondCast.TemperOf(1, 99));
        Assert.Equal(Temper.Traitorous, BondCast.TemperOf(2, 99));
        Assert.Equal(Temper.Smart, BondCast.TemperOf(5, 99));
        Assert.Equal(Temper.Dumb, BondCast.TemperOf(6, 99));
        Assert.Equal(Temper.Brave, BondCast.TemperOf(9, 99));
        Assert.Equal(Temper.Fearful, BondCast.TemperOf(10, 99));
        Assert.Equal((Temper)(14 % 6), BondCast.TemperOf(11, 14));
        Assert.Equal(BondCast.TemperOf(13, 7), BondCast.TemperOf(0, 7));
    }

    /// <summary>
    /// Robots are Skeletons, restricted races Hive, the base races by name, anything else Other.
    /// </summary>
    [Fact]
    public void RacesMapToKin()
    {
        var db = new GameDatabase();
        var file = new FcsFile();
        var robot = Race("1-r", "Skeleton");
        robot.Bools[OffspringKeys.Robot] = true;
        var hive = Race("2-r", "Hive Worker Drone");
        hive.Bools[OffspringKeys.Restricted] = true;
        file.Records.AddRange([robot, hive, Race("3-r", "Shek"), Race("4-r", "Greenlander"), Race("5-r", "Wolfkin")]);
        db.Apply(file, "test.mod");

        Assert.Equal(Kin.Skeleton, BondCast.KinOf(db.Find("1-r")));
        Assert.Equal(Kin.Hive, BondCast.KinOf(db.Find("2-r")));
        Assert.Equal(Kin.Shek, BondCast.KinOf(db.Find("3-r")));
        Assert.Equal(Kin.Greenlander, BondCast.KinOf(db.Find("4-r")));
        Assert.Equal(Kin.Other, BondCast.KinOf(db.Find("5-r")));
        Assert.Equal(Kin.Other, BondCast.KinOf(null));
    }

    static FcsRecord Race(string id, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = FcsRecordType.Race };

    /// <summary>
    /// The race matrix marks a pair either way round, and never one with an uncovered race.
    /// </summary>
    [Fact]
    public void MatrixMarksBothWays()
    {
        Assert.True(BondCast.Marked(Kin.Greenlander, Kin.Scorchlander));
        Assert.True(BondCast.Marked(Kin.Scorchlander, Kin.Greenlander));
        Assert.True(BondCast.Marked(Kin.Hive, Kin.Skeleton));
        Assert.True(BondCast.Marked(Kin.Greenlander, Kin.Shek));
        Assert.False(BondCast.Marked(Kin.Greenlander, Kin.Hive));
        Assert.False(BondCast.Marked(Kin.Shek, Kin.Other));
    }

    #endregion

    #region Save

    /// <summary>
    /// The book reads back what it wrote.
    /// </summary>
    [Fact]
    public void BookRoundTrips()
    {
        var book = new BondBook();
        var bond = book.Get(new(4), new(3));
        bond.Days = 7;
        bond.CreditDay = 12;
        bond.Source = BondSource.FirstAid;
        bond.Told = BondLevel.Close;
        bond.LowIsA = false;
        bond.TalkDay = 12;
        bond.ChatsToday = 1;
        bond.RaceToday = 1;
        bond.LastChat = 290.5;
        bond.UsedChats.UnionWith(["hh-02", "hh-01"]);
        bond.UsedRace.Add("gs-03");
        bond.Arc = "two-oaths";
        bond.NextBeat = 4;
        bond.PairedDay = 9;
        bond.LastBeat = 250;
        book.Had(new(3), "two-oaths");
        book.Had(new(3), "second");

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var read = new BondBook();
        read.Read(stream);

        var back = Assert.Single(read.Bonds.Values);
        Assert.Equal((new LastingId(3), new LastingId(4)), (back.A, back.B));
        Assert.Equal((7, 12L, BondSource.FirstAid, BondLevel.Close, false), (back.Days, back.CreditDay, back.Source, back.Told, back.LowIsA));
        Assert.Equal((12L, 1, 1, 290.5), (back.TalkDay, back.ChatsToday, back.RaceToday, back.LastChat));
        Assert.Equal(["hh-01", "hh-02"], back.UsedChats.Order());
        Assert.Equal("gs-03", Assert.Single(back.UsedRace));
        Assert.Equal(("two-oaths", 4, 9L, 250.0), (back.Arc, back.NextBeat, back.PairedDay, back.LastBeat));
        Assert.Equal(["two-oaths", "second"], read.ArcsHad[new(3)]);
    }

    /// <summary>
    /// A layout from a newer version leaves the book empty.
    /// </summary>
    [Fact]
    public void NewerSaveIsIgnored()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) w.Write(BondBook.SaveVersion + 1);
        stream.Position = 0;
        var book = new BondBook();
        book.Get(new(1), new(2));

        book.Read(stream);

        Assert.Empty(book.Bonds);
    }

    #endregion

    #region Lines

    /// <summary>
    /// The trigger names the talk knows.
    /// </summary>
    static readonly string[] Triggers = ["Paired", "Bed", "Together", "Fight", "Downed", "Town", "Bond"];

    /// <summary>
    /// Every embedded file reads, and every arc is whole: ten beats in order, days that never go back, known triggers, A and B speakers only,
    /// a fallback on each Fight, Downed and Town beat and who is down on each Downed beat.
    /// </summary>
    [Fact]
    public void ShippedLinesAreWhole()
    {
        var lines = BondLines.Embedded();

        Assert.Empty(lines.Errors);
        Assert.True(lines.Counts.Arcs >= 21);
        foreach (var a in Enum.GetValues<Temper>())
        {
            foreach (var b in Enum.GetValues<Temper>().Where(b => b >= a))
            {
                var arc = Assert.Single(lines.ArcsFor(a, b).Take(1));
                ArcIsWhole(arc);
            }
        }
    }

    /// <summary>
    /// Every personality pair has small talk with unique ids and A and B speakers only, some of it fit for a pair not yet close.
    /// </summary>
    [Fact]
    public void ShippedSmallTalkIsWhole()
    {
        var lines = BondLines.Embedded();
        foreach (var a in Enum.GetValues<Temper>())
        {
            foreach (var b in Enum.GetValues<Temper>().Where(b => b >= a))
            {
                var chats = lines.ChatsFor(a, b);
                Assert.NotEmpty(chats);
                Assert.Equal(chats.Count, chats.Select(c => c.Id).Distinct().Count());
                Assert.Contains(chats, c => c.Suits(BondLevel.Friendly));
                Assert.All(chats, c => Assert.All(c.Lines, l => Assert.Contains(l.Speaker, (string[])["A", "B"])));
            }
        }
    }

    /// <summary>
    /// Every pair of the five races has exchanges with unique ids and A and B speakers only, some fit before a pair is close.
    /// </summary>
    [Fact]
    public void ShippedRaceExchangesAreWhole()
    {
        var lines = BondLines.Embedded();
        var kin = Enum.GetValues<Kin>().Where(k => k != Kin.Other).ToList();
        foreach (var a in kin)
        {
            foreach (var b in kin.Where(b => b >= a))
            {
                var chats = lines.RaceFor(a, b);
                Assert.NotEmpty(chats);
                Assert.Equal(chats.Count, chats.Select(c => c.Id).Distinct().Count());
                Assert.Contains(chats, c => c.Suits(BondLevel.Friendly));
                Assert.All(chats, c => Assert.All(c.Lines, l => Assert.Contains(l.Speaker, (string[])["A", "B"])));
            }
        }
    }

    static void ArcIsWhole(BondArc arc)
    {
        Assert.Equal(10, arc.Beats.Count);
        int day = 0;
        for (int i = 0; i < arc.Beats.Count; i++)
        {
            var beat = arc.Beats[i];
            Assert.Equal(i + 1, beat.Number);
            Assert.True(beat.Day >= day, $"{arc.Id} beat {beat.Number} goes back a day");
            day = beat.Day;
            Assert.Contains(beat.Trigger, Triggers);
            Assert.NotEmpty(beat.Lines);
            Assert.All(beat.Lines, l => Assert.Contains(l.Speaker, (string[])["A", "B"]));
            if (beat.Trigger is "Fight" or "Downed" or "Town") Assert.Equal("Together", beat.Fallback?.Trigger);
            if (beat.Trigger == "Downed") Assert.Contains(beat.Down, (string[])["A", "B"]);
        }
    }

    /// <summary>
    /// Files read from JSON; a broken one is skipped with its name, the rest still read.
    /// </summary>
    [Fact]
    public void BrokenFileIsSkipped()
    {
        const string chats = """{"pair":["Smart","Honorable"],"chats":[{"id":"x-1","lines":[{"s":"A","t":"Hello."}],"minLevel":"Partners"}]}""";
        const string race = """{"races":["Shek","Greenlander"],"exchanges":[{"id":"r-1","lines":[{"s":"B","t":"Hm.","hive":"Hm."}]}]}""";
        var lines = BondLines.From([("bonds/smalltalk/a.json", chats), ("bonds/race/b.json", race), ("bonds/arcs/c.json", "{ nope")]);

        Assert.Single(lines.Errors);
        var chat = Assert.Single(lines.ChatsFor(Temper.Honorable, Temper.Smart));
        Assert.False(chat.Suits(BondLevel.Courting));
        Assert.True(chat.Suits(BondLevel.Partners));
        Assert.Single(lines.RaceFor(Kin.Greenlander, Kin.Shek));
        Assert.Empty(lines.RaceFor(Kin.Shek, Kin.Other));
    }

    /// <summary>
    /// A Hive speaker says its own words where the line has them.
    /// </summary>
    [Fact]
    public void HiveSpeaksItsOwnWords()
    {
        var line = new BondLine("A", "I'll go.", "This one will go.");

        Assert.Equal("This one will go.", line.For(true));
        Assert.Equal("I'll go.", line.For(false));
        Assert.Equal("Fine.", new BondLine("B", "Fine.").For(true));
    }

    #endregion

    #region Speakers

    /// <summary>
    /// A is the first of the file's pair; for two alike, the side rolled for the pair.
    /// </summary>
    [Fact]
    public void SpeakersFollowThePair()
    {
        var smart = Member(1, Temper.Smart);
        var honorable = Member(2, Temper.Honorable);
        var mixed = new Pair(new Bond(new(1), new(2)), smart, honorable, default);
        string[] names = ["Honorable", "Smart"];

        Assert.Equal(honorable, BondTalk.Speaker(mixed, "A", names, m => m.Temper.ToString()));
        Assert.Equal(smart, BondTalk.Speaker(mixed, "B", names, m => m.Temper.ToString()));

        var other = Member(3, Temper.Smart);
        var alike = new Pair(new Bond(new(1), new(3)) { LowIsA = false }, smart, other, default);
        Assert.Equal(other, BondTalk.Speaker(alike, "A", ["Smart", "Smart"], m => m.Temper.ToString()));
        Assert.Equal(smart, BondTalk.Speaker(alike, "B", ["Smart", "Smart"], m => m.Temper.ToString()));
    }

    static BondMember Member(ulong id, Temper temper) =>
        new(new CharacterId((int)id, 0), new(id), $"P{id}", default, true, false, false, false, false, false, CharacterId.None, temper, Kin.Greenlander);

    #endregion
}
