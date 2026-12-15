using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The family rules without a world: conception, stages, inheritance, kinship, the save and the race registration.
/// </summary>
public sealed class FamiliesTests
{
    /// <summary>
    /// Lasting ids for the tests.
    /// </summary>
    static readonly LastingId Mum = new(1), Dad = new(2), Kid = new(3), Kid2 = new(4), Stranger = new(5);

    /// <summary>
    /// A book of races where men sire and women birth ("human"), and one where everyone can do both ("both").
    /// </summary>
    static RaceBook Races()
    {
        var races = new RaceBook();
        races.Register(new RaceOffspring("human", OffspringRole.Sire, OffspringRole.Birth));
        races.Register(new RaceOffspring("both", OffspringRole.Sire | OffspringRole.Birth, OffspringRole.Sire | OffspringRole.Birth));
        return races;
    }

    /// <summary>
    /// A couple of <paramref name="a"/> and <paramref name="b"/> trying for a child.
    /// </summary>
    static Couple Trying(FamilyBook book, LastingId a, LastingId b)
    {
        Assert.True(book.Pair(a, b));
        var couple = book.CoupleOf(a)!;
        couple.Trying = true;
        return couple;
    }

    #region Conception

    /// <summary>
    /// The couple animation's birth clip goes to the one who can birth, either way round; the pregnant one always takes it; with roles both ways
    /// or none registered, the first partner sires.
    /// </summary>
    [Fact]
    public void BirthClipGoesToTheOneWhoBirths()
    {
        var book = new FamilyBook();
        var races = Races();
        Partner mum = new(Mum, "human", true), dad = new(Dad, "human", false);

        Assert.True(Conception.BirthClipFirst(book, races, mum, dad));
        Assert.False(Conception.BirthClipFirst(book, races, dad, mum));

        Partner a = new(Mum, "both", true), b = new(Dad, "both", false);
        Assert.False(Conception.BirthClipFirst(book, races, a, b));
        Assert.False(Conception.BirthClipFirst(book, races, a with { Race = "unknown" }, b));

        book.Pregnancies[Dad] = new Expecting(Dad, Mum, 0);
        Assert.False(Conception.BirthClipFirst(book, races, a, b));
        Assert.True(Conception.BirthClipFirst(book, races, b, a));
    }

    /// <summary>
    /// A man and a woman: the woman carries whatever the coin says.
    /// </summary>
    [Theory]
    [InlineData(0.1)]
    [InlineData(0.9)]
    public void WomanCarriesForManAndWoman(double coin)
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        var result = Conception.Check(book, Races(), couple, new(Dad, "human", false), new(Mum, "human", true), 0, coin, true);

        Assert.Equal(Refusal.None, result.Refusal);
        Assert.Equal(Mum, result.Carrier.Id);
        Assert.Equal(Dad, result.Other.Id);
    }

    /// <summary>
    /// Two men of a race where men only sire share the bed but have no child.
    /// </summary>
    [Fact]
    public void SameSexCoupleWithoutBirthIsRefused()
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        var result = Conception.Check(book, Races(), couple, new(Mum, "human", false), new(Dad, "human", false), 0, 0, true);

        Assert.Equal(Refusal.Roles, result.Refusal);
    }

    /// <summary>
    /// When both can carry, the coin picks.
    /// </summary>
    [Fact]
    public void CoinPicksCarrierWhenBothCan()
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        Partner a = new(Mum, "both", true), b = new(Dad, "both", false);

        Assert.Equal(Mum, Conception.Check(book, Races(), couple, a, b, 0, 0.2, true).Carrier.Id);
        Assert.Equal(Dad, Conception.Check(book, Races(), couple, a, b, 0, 0.7, true).Carrier.Id);
    }

    /// <summary>
    /// The editor's override lets a man of a sire-only race birth.
    /// </summary>
    [Fact]
    public void OverrideGivesBirth()
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        book.Overrides[Mum] = new RoleOverride(false, true);
        var result = Conception.Check(book, Races(), couple, new(Mum, "human", false), new(Dad, "human", false), 0, 0, true);

        Assert.Equal(Refusal.None, result.Refusal);
        Assert.Equal(Mum, result.Carrier.Id);
    }

    /// <summary>
    /// Each rule refuses on its own.
    /// </summary>
    [Fact]
    public void RulesRefuse()
    {
        var races = Races();
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        Partner mum = new(Mum, "human", true), dad = new(Dad, "human", false);

        Assert.Equal(Refusal.NotTrying, Conception.Check(book, races, couple, mum, dad, 0, 0, false).Refusal);
        Assert.Equal(Refusal.Race, Conception.Check(book, races, couple, mum with { Race = "unknown" }, dad, 0, 0, true).Refusal);

        book.RestUntil[Mum] = 100;
        Assert.Equal(Refusal.Resting, Conception.Check(book, races, couple, mum, dad, 50, 0, true).Refusal);
        Assert.Equal(Refusal.None, Conception.Check(book, races, couple, mum, dad, 100, 0, true).Refusal);

        book.Pregnancies[Mum] = new Expecting(Mum, Dad, 0);
        Assert.Equal(Refusal.Pregnant, Conception.Check(book, races, couple, mum, dad, 100, 0, true).Refusal);

        couple.Trying = false;
        Assert.Equal(Refusal.NotTrying, Conception.Check(book, races, couple, mum, dad, 100, 0, true).Refusal);
    }

    /// <summary>
    /// A growing child can't be paired, and a grown one can (but not with a parent or sibling).
    /// </summary>
    [Fact]
    public void ChildrenAndKinCantPair()
    {
        var book = new FamilyBook();
        book.Lineages[Kid] = new Lineage(Kid, Mum, Dad, 0);
        book.Lineages[Kid2] = new Lineage(Kid2, Mum, Stranger, 10) { Grown = true };

        Assert.False(book.Pair(Kid, Stranger));
        Assert.False(book.Pair(Kid2, Mum));
        book.Lineages[Kid].Grown = true;
        Assert.False(book.Pair(Kid, Kid2));
        Assert.False(book.Pair(Kid, Dad));
        Assert.True(book.Pair(Kid2, Dad));
    }

    /// <summary>
    /// Pairing someone already paired ends their old couple.
    /// </summary>
    [Fact]
    public void PairingReplacesOldCouple()
    {
        var book = new FamilyBook();
        Assert.True(book.Pair(Mum, Dad));
        Assert.True(book.Pair(Mum, Stranger));

        Assert.Single(book.Couples);
        Assert.Equal(Stranger, book.PartnerOf(Mum));
        Assert.True(book.PartnerOf(Dad).IsNone);
    }

    /// <summary>
    /// One roll per game day.
    /// </summary>
    [Fact]
    public void DayCountsWholeDays()
    {
        Assert.Equal(0, Conception.Day(23.9));
        Assert.Equal(1, Conception.Day(24));
        Assert.Equal(2, Conception.Day(71));
    }

    #endregion

    #region Kinship

    /// <summary>
    /// Siblings share a parent; cousins are not kin.
    /// </summary>
    [Fact]
    public void KinshipIsSiblingsAndParents()
    {
        var book = new FamilyBook();
        var cousinParent = new LastingId(10);
        var cousin = new LastingId(11);
        book.Lineages[Kid] = new Lineage(Kid, Mum, Dad, 0);
        book.Lineages[Kid2] = new Lineage(Kid2, Mum, Stranger, 5);
        book.Lineages[cousinParent] = new Lineage(cousinParent, new LastingId(20), default, 0);
        book.Lineages[cousin] = new Lineage(cousin, cousinParent, default, 0);

        Assert.True(Kinship.Close(book, Kid, Kid2));
        Assert.True(Kinship.Close(book, Mum, Kid));
        Assert.True(Kinship.Close(book, Kid2, Stranger));
        Assert.False(Kinship.Close(book, Kid, Stranger));
        Assert.False(Kinship.Close(book, Kid, cousin));
        Assert.Equal([Kid, Kid2], Kinship.Children(book, Mum));
        Assert.Equal([Kid2], Kinship.Siblings(book, Kid));
        Assert.Equal((Mum, Dad), Kinship.Parents(book, Kid));
    }

    /// <summary>
    /// Children with an unknown other parent are not siblings through that missing parent.
    /// </summary>
    [Fact]
    public void UnknownParentMakesNoSiblings()
    {
        var book = new FamilyBook();
        book.Lineages[Kid] = new Lineage(Kid, Mum, default, 0);
        book.Lineages[Kid2] = new Lineage(Kid2, Dad, default, 0);

        Assert.False(Kinship.Close(book, Kid, Kid2));
        Assert.Empty(Kinship.Siblings(book, Kid));
    }

    #endregion

    #region Stages and inheritance

    /// <summary>
    /// The stages turn at a third and two thirds, and the penalties follow them.
    /// </summary>
    [Fact]
    public void StagesAndPenalties()
    {
        Assert.Equal(Stage.Early, Stages.StageAt(0.3));
        Assert.Equal(Stage.Middle, Stages.StageAt(1.0 / 3));
        Assert.Equal(Stage.Late, Stages.StageAt(0.7));
        Assert.Equal(1, Stages.Factor(Stage.Early));
        Assert.Equal(0.8f, Stages.Factor(Stage.Middle));
        Assert.Equal(0.6f, Stages.Factor(Stage.Late));
    }

    /// <summary>
    /// An 18-day pregnancy is due at 18 days, not before.
    /// </summary>
    [Fact]
    public void PregnancyIsDueAtItsLength()
    {
        Assert.False(Stages.Due(10, 10 + 18 * 24 - 0.5, 18));
        Assert.True(Stages.Due(10, 10 + 18 * 24, 18));
        Assert.Equal(18, Stages.DaysLeft(10, 10, 18));
        Assert.Equal(0.5, Stages.Progress(0, 9 * 24, 18), 6);
    }

    /// <summary>
    /// A skill is 20% of each parent's.
    /// </summary>
    [Fact]
    public void SkillIsFifthOfEachParent()
    {
        Assert.Equal(20f + 10f, Inheritance.Skill(100, 50), 3);
        Assert.Equal(0f, Inheritance.Skill(0, 0));
    }

    /// <summary>
    /// The look takes values between the parents', the one parent's where only one has a key, and the child's own otherwise.
    /// </summary>
    [Fact]
    public void LookBlendsParents()
    {
        var child = new FcsRecord { StringId = "c", RecordType = FcsRecordType.Character };
        child.Floats["a"] = 0;
        child.Floats["b"] = 0;
        child.Floats["c"] = 7;
        var mum = new FcsRecord { StringId = "m", RecordType = FcsRecordType.Character };
        mum.Floats["a"] = 10;
        mum.Floats["b"] = 4;
        var dad = new FcsRecord { StringId = "d", RecordType = FcsRecordType.Character };
        dad.Floats["a"] = 20;

        var look = Inheritance.Blend(child, mum, dad, _ => 0.5f);

        Assert.Equal(15, look.Floats["a"]);
        Assert.Equal(4, look.Floats["b"]);
        Assert.Equal(7, look.Floats["c"]);
    }

    /// <summary>
    /// Height grows from the start to the adult value and stops there.
    /// </summary>
    [Fact]
    public void HeightGrows()
    {
        Assert.Equal(0.2f, Inheritance.Height(0.2f, 1, 0));
        Assert.Equal(0.6f, Inheritance.Height(0.2f, 1, 0.5f), 4);
        Assert.Equal(1f, Inheritance.Height(0.2f, 1, 2));
    }

    #endregion

    #region Save

    /// <summary>
    /// Everything in the book survives a save and load.
    /// </summary>
    [Fact]
    public void BookRoundTrips()
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        couple.RolledDay = 4;
        couple.Animation = "cuddle";
        couple.Off.Add("hug");
        couple.Swapped.UnionWith(["cuddle", "spoon"]);
        book.Pregnancies[Mum] = new Expecting(Mum, Dad, 12.5);
        book.Lineages[Kid] = new Lineage(Kid, Mum, Dad, 3) { StartHeight = 0.1f, AdultHeight = 0.9f, Shown = 0.4f };
        book.Lineages[Kid2] = new Lineage(Kid2, Mum, default, 4) { Grown = true };
        book.RestUntil[Dad] = 99;
        book.Overrides[Stranger] = new RoleOverride(null, true);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var loaded = new FamilyBook();
        loaded.Read(stream);

        var c = Assert.Single(loaded.Couples);
        Assert.Equal((Mum, Dad, true, 4L, "cuddle"), (c.A, c.B, c.Trying, c.RolledDay, c.Animation));
        Assert.Equal(["hug"], c.Off);
        Assert.Equal(["cuddle", "spoon"], c.Swapped.Order());
        Assert.Equal(book.Pregnancies[Mum], loaded.Pregnancies[Mum]);
        var kid = loaded.Lineages[Kid];
        Assert.Equal((Mum, Dad, 3.0, false, 0.1f, 0.9f, 0.4f), (kid.BirthParent, kid.OtherParent, kid.Born, kid.Grown, kid.StartHeight, kid.AdultHeight, kid.Shown));
        Assert.True(loaded.Lineages[Kid2].Grown);
        Assert.True(loaded.Lineages[Kid2].OtherParent.IsNone);
        Assert.Equal(99, loaded.RestUntil[Dad]);
        Assert.Equal(new RoleOverride(null, true), loaded.Overrides[Stranger]);
    }

    #endregion

    #region Races

    /// <summary>
    /// A database with three RACE records: one registered with women siring too, one not, and a robot race that sets the key anyway.
    /// </summary>
    static GameDatabase RaceData()
    {
        var registered = new FcsRecord { StringId = "1-race", Flags = 0x10, Name = "Wolf", RecordType = FcsRecordType.Race };
        registered.Bools[OffspringKeys.Registered] = true;
        registered.Bools[OffspringKeys.FemaleSires] = true;
        var plain = new FcsRecord { StringId = "2-race", Flags = 0x10, Name = "Plain", RecordType = FcsRecordType.Race };
        var robot = new FcsRecord { StringId = "3-race", Flags = 0x10, Name = "Robot", RecordType = FcsRecordType.Race };
        robot.Bools[OffspringKeys.Registered] = true;
        robot.Bools[OffspringKeys.Robot] = true;
        var file = new FcsFile();
        file.Records.AddRange([registered, plain, robot]);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db;
    }

    /// <summary>
    /// The RACE keys register a race, with men siring and women birthing unless a key says otherwise.
    /// </summary>
    [Fact]
    public void RaceKeysRegister()
    {
        var races = RaceBook.FromData(RaceData());

        var wolf = Assert.Single(races.All, r => !races.IsRestricted(r.Race));
        Assert.Equal("1-race", wolf.Race);
        Assert.Equal(OffspringRole.Sire, wolf.Male);
        Assert.Equal(OffspringRole.Sire | OffspringRole.Birth, wolf.Female);
        Assert.Equal(RaceBook.ChildPrefix + "1-race", races.ChildRecordOf("1-race"));
    }

    /// <summary>
    /// A robot race has children only with the Skeletons and Hive setting on, whether its keys or a code mod register it; its child record
    /// is made either way.
    /// </summary>
    [Fact]
    public void RobotsNeedTheSetting()
    {
        var races = RaceBook.FromData(RaceData());
        races.Register(new RaceOffspring("3-race", OffspringRole.Sire, OffspringRole.Birth));

        Assert.True(races.IsRestricted("3-race"));
        Assert.Null(races.Find("3-race"));
        Assert.Contains(RaceRecords.Children(RaceData()), c => c.StringId == RaceBook.ChildPrefix + "3-race");

        FamilySettings.Current.SkeletonsAndHive = true;
        try
        {
            Assert.NotNull(races.Find("3-race"));
        }
        finally
        {
            FamilySettings.Current.SkeletonsAndHive = false;
        }
    }

    /// <summary>
    /// The base game's Hive races are registered and marked restricted, so they too wait for the setting.
    /// </summary>
    [Fact]
    public void HiveRacesAreRestricted()
    {
        var hive = new FcsRecord { StringId = RaceRecords.OtherHiveRaces[0], Flags = 0x10, Name = "Hive Queen", RecordType = FcsRecordType.Race };
        var file = new FcsFile();
        file.Records.Add(hive);
        var db = new GameDatabase();
        db.Apply(file, "Newwworld.mod");

        var change = Assert.Single(RaceRecords.RegisterVanilla(db));
        Assert.True(change.Bools[OffspringKeys.Registered]);
        Assert.True(change.Bools[OffspringKeys.Restricted]);

        var after = new FcsFile();
        after.Records.Add(change);
        db.Apply(after, "repopulate.mod");
        var races = RaceBook.FromData(db);
        Assert.True(races.IsRestricted(hive.StringId));
        Assert.Null(races.Find(hive.StringId));
    }

    /// <summary>
    /// Each registered race gets a child record of that race, half girls.
    /// </summary>
    [Fact]
    public void ChildRecordPerRegisteredRace()
    {
        var child = Assert.Single(RaceRecords.Children(RaceData()), c => c.StringId == RaceBook.ChildPrefix + "1-race");

        Assert.Equal(RaceBook.ChildPrefix + "1-race", child.StringId);
        Assert.Equal(FcsRecordType.Character, child.RecordType);
        Assert.Equal("1-race", Assert.Single(child.References["race"]).TargetStringId);
        Assert.Equal(50, child.Ints["female chance"]);
    }

    /// <summary>
    /// A code mod's registration replaces the data's.
    /// </summary>
    [Fact]
    public void CodeRegistrationReplacesData()
    {
        var races = RaceBook.FromData(RaceData());
        races.Register(new RaceOffspring("1-race", OffspringRole.None, OffspringRole.Birth, "my-child"));

        Assert.Equal(OffspringRole.None, races.Find("1-race")!.Male);
        Assert.Equal("my-child", races.ChildRecordOf("1-race"));
    }

    #endregion
}
