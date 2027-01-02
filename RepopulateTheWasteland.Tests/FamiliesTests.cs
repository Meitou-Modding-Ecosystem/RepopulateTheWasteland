using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Ui;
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
        var couple = book.CoupleOf(a, b)!;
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

        Assert.True(book.Conceive(new Expecting(Dad, Mum, 0)));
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
    /// The debug row's new night gives either partner's couple today's chance again, and does nothing for someone with no couple.
    /// </summary>
    [Fact]
    public void ANewNightGivesTodaysChanceBack()
    {
        var book = new FamilyBook();
        var couple = Trying(book, Mum, Dad);
        couple.RolledDay = Conception.Day(22 * 24 + 3.2);

        Assert.True(FamilySystem.NewNight(book, Dad));
        Assert.NotEqual(Conception.Day(22 * 24 + 3.2), couple.RolledDay);
        Assert.False(FamilySystem.NewNight(book, Stranger));
    }

    /// <summary>
    /// The notice for a day already rolled names both partners and says when the next chance comes, without dashes or semicolons.
    /// </summary>
    [Fact]
    public void ADayAlreadyRolledSaysWhenTheNextChanceComes()
    {
        Assert.Contains("{1}", FamilySystem.TriedToday);
        Assert.Contains("{2}", FamilySystem.TriedToday);
        Assert.Contains("midnight", FamilySystem.TriedToday);
        Assert.DoesNotContain(";", FamilySystem.TriedToday);
    }

    /// <summary>
    /// Every way a night brings no child has a notice of its own naming both partners, the chance missing included, in player text without
    /// dashes or semicolons.
    /// </summary>
    [Fact]
    public void EachNightWithoutAChildSaysWhy()
    {
        var texts = Enum.GetValues<Refusal>().Select(Conception.NoChild).ToList();

        Assert.Equal(texts.Count, texts.Distinct().Count());
        Assert.All(texts, t => Assert.Contains("{1}", t));
        Assert.All(texts, t => Assert.Contains("{2}", t));
        Assert.All(texts, t => Assert.DoesNotContain(";", t));
        Assert.All(texts, t => Assert.DoesNotContain(" - ", t));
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

        Assert.True(book.Conceive(new Expecting(Mum, Dad, 0)));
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
    /// Pairing someone already paired keeps their other couples: a character may have several partners. Pairing a couple again adds nothing,
    /// and unpairing ends only that couple.
    /// </summary>
    [Fact]
    public void PairingKeepsOtherCouples()
    {
        var book = new FamilyBook();
        Assert.True(book.Pair(Mum, Dad));
        Assert.True(book.Pair(Mum, Stranger));
        Assert.True(book.Pair(Dad, Mum));

        Assert.Equal(2, book.Couples.Count);
        Assert.Equal(new[] { Dad, Stranger }.OrderBy(i => i.Value), book.PartnersOf(Mum));
        Assert.Equal([Mum], book.PartnersOf(Dad));
        Assert.NotNull(book.CoupleOf(Stranger, Mum));
        Assert.Null(book.CoupleOf(Dad, Stranger));

        book.Unpair(Dad, Mum);
        Assert.Equal([Stranger], book.PartnersOf(Mum));
        Assert.Empty(book.PartnersOf(Dad));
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

    /// <summary>
    /// With "Any bed in the same building", two beds count when they are the same bed or stand in one house; beds outside any building only
    /// when shared.
    /// </summary>
    [Theory]
    [InlineData("house@bed0", "house", "house@bed1", "house", true)]
    [InlineData("bed1@bed0", "house", "bed2@bed0", "house", true)]
    [InlineData("bed1@bed0", "house", "bed2@bed0", "shack", false)]
    [InlineData("roll1@bed0", null, "roll2@bed0", null, false)]
    [InlineData("roll1@bed0", null, "roll1@bed0", null, true)]
    [InlineData("bed1@bed0", "house", "roll2@bed0", null, false)]
    public void SameBuildingNeedsOneHouseOrOneBed(string bedA, string? houseA, string bedB, string? houseB, bool expected) =>
        Assert.Equal(expected, Conception.SameBuilding(bedA, houseA, bedB, houseB));

    /// <summary>
    /// Conception needs a shared double bed unless the player turns on any bed in the same building.
    /// </summary>
    [Fact]
    public void AnyBedInBuildingIsOffByDefault() => Assert.False(new FamilySettings().AnyBedInBuilding);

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
    /// A child inherits no Athletics, however fit its parents, so its first steps are not cut short at age up; other stats still inherit.
    /// </summary>
    [Fact]
    public void AthleticsIsNeverInherited()
    {
        Assert.Equal(0f, Inheritance.SkillOf(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Athletics, 100, 100));
        Assert.Equal(40f, Inheritance.SkillOf(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Strength, 100, 100), 3);
        Assert.Contains(Meitou.Data.Gameplay.Bodies.StatsEnumerated.Athletics, Inheritance.Stats());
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
    /// A leaning slider sits 80% toward the favoured parent; the others land between 40% and 60%.
    /// </summary>
    [Fact]
    public void SlidersLeanTowardTheFavouredParent()
    {
        Assert.Equal(0.8f, Inheritance.Mix(Parent.Other, true, 0.9f), 4);
        Assert.Equal(0.2f, Inheritance.Mix(Parent.Birth, true, 0.9f), 4);
        Assert.Equal(0.4f, Inheritance.Mix(Parent.Birth, false, 0), 4);
        Assert.Equal(0.5f, Inheritance.Mix(Parent.Other, false, 0.5f), 4);
        Assert.InRange(Inheritance.Mix(Parent.Other, false, 0.999f), 0.4f, 0.6f);
    }

    /// <summary>
    /// Exactly half the sliders lean (rounded), those with the lowest rolls.
    /// </summary>
    [Fact]
    public void HalfTheSlidersLean()
    {
        float[] rolls = [0.9f, 0.1f, 0.5f, 0.3f, 0.7f, 0.2f];

        Assert.Equal([1, 3, 5], Inheritance.Leaning(6, i => rolls[i]).Order());
        Assert.Equal(3, Inheritance.Leaning(5, i => rolls[i]).Count);
        Assert.Empty(Inheritance.Leaning(0, _ => 0));
    }

    /// <summary>
    /// Head and hair come from the favoured parent when they fit the child, else from the other, else stay the child's own; an unset pick is
    /// passed over. A parent's beard is never picked.
    /// </summary>
    [Fact]
    public void PickersComeFromTheFavouredParent()
    {
        var child = new FcsRecord { StringId = "c", RecordType = FcsRecordType.Character };
        child.Strings["head"] = "own head";
        child.Strings["hair style"] = "own hair";
        child.Strings["beard"] = "own beard";
        var mum = new FcsRecord { StringId = "m", RecordType = FcsRecordType.Character };
        mum.Strings["head"] = "mum head";
        mum.Strings["hair style"] = "mum hair";
        mum.Strings["beard"] = "";
        var dad = new FcsRecord { StringId = "d", RecordType = FcsRecordType.Character };
        dad.Strings["head"] = "dad head";
        dad.Strings["hair style"] = "dad hair";
        dad.Strings["beard"] = "dad beard";
        bool Fits(FcsRecord look, string key, string id) => id != "mum head";

        var toMum = Inheritance.Pick(child, mum, dad, Parent.Birth, Fits);
        var toDad = Inheritance.Pick(child, mum, dad, Parent.Other, Fits);
        var none = Inheritance.Pick(child, mum, dad, Parent.Birth, (_, _, _) => false);

        Assert.Equal(["dad head", "mum hair"], Inheritance.PickedKeys.Select(k => toMum.Strings[k]));
        Assert.Equal(["dad head", "dad hair"], Inheritance.PickedKeys.Select(k => toDad.Strings[k]));
        Assert.Equal(["own head", "own hair"], Inheritance.PickedKeys.Select(k => none.Strings[k]));
        Assert.DoesNotContain(Inheritance.BeardKey, Inheritance.PickedKeys);
    }

    /// <summary>
    /// A growing child's look has no beard, whatever it rolled or its parents wear.
    /// </summary>
    [Fact]
    public void AChildHasNoBeard()
    {
        var look = new FcsRecord { StringId = "c", RecordType = FcsRecordType.Character };
        look.Strings["beard"] = "own beard";
        look.Strings["hair style"] = "own hair";

        var child = Inheritance.Beardless(look);

        Assert.Equal("", child.Strings["beard"]);
        Assert.Equal("own hair", child.Strings["hair style"]);
    }

    /// <summary>
    /// Hair hue blends the short way round the wheel: red and blue never meet at green, and the result stays in 0..100.
    /// </summary>
    [Fact]
    public void HairHueBlendsTheShortWay()
    {
        Assert.Equal(50, Inheritance.Hue(40, 60, 0.5f), 4);
        Assert.Equal(1, Inheritance.Hue(90, 10, 0.55f), 4);
        Assert.Equal(95, Inheritance.Hue(90, 10, 0.25f), 4);
        Assert.Equal(83, Inheritance.Hue(0, 66, 0.5f), 4);

        var child = new FcsRecord { StringId = "c", RecordType = FcsRecordType.Character };
        child.Floats[Inheritance.HueSlider] = 30;
        var mum = new FcsRecord { StringId = "m", RecordType = FcsRecordType.Character };
        mum.Floats[Inheritance.HueSlider] = 0;
        var dad = new FcsRecord { StringId = "d", RecordType = FcsRecordType.Character };
        dad.Floats[Inheritance.HueSlider] = 66;

        Assert.Equal(83, Inheritance.Blend(child, mum, dad, _ => 0.5f).Floats[Inheritance.HueSlider], 4);
    }

    /// <summary>
    /// A version 4 book (before the toddler body) reads, its children growing only in height.
    /// </summary>
    [Fact]
    public void AnOlderBookReadsWithNoToddlerBody()
    {
        var book = new FamilyBook();
        book.Lineages[Kid] = new Lineage(Kid, Mum, Dad, 3) { StartHeight = 80, AdultHeight = 100 };
        book.Lineages[Kid].Body["Stomach"] = (135, 95);
        using var stream = new MemoryStream();
        book.Write(stream);
        var bytes = stream.ToArray();
        BitConverter.GetBytes(4).CopyTo(bytes, 0);

        var loaded = new FamilyBook();
        loaded.Read(new MemoryStream(bytes));

        Assert.Equal(80, loaded.Lineages[Kid].StartHeight);
        Assert.Empty(loaded.Lineages[Kid].Body);
    }

    /// <summary>
    /// A child stands up with the chosen toddler body (variant 5e): short and short-legged, slim and soft, big-headed, flat-chested.
    /// </summary>
    [Fact]
    public void AChildStandsUpWithTheToddlerBody()
    {
        Assert.Equal(new Dictionary<string, float>
        {
            ["Height"] = 55, ["Leg length"] = 88, ["Frame"] = 72, ["Shoulders"] = 68, ["Arm bulk"] = 92, ["Legs bulk"] = 98, ["Stomach"] = 118,
            ["Waist"] = 105, ["Hands"] = 70, ["Feet"] = 70, ["Neck length"] = 70, ["Head size"] = 120, ["Chest"] = 80, ["Hips"] = 92,
            ["Breast size"] = 40, ["Breast height"] = 100, ["Breast spacing"] = 100,
        }, ToddlerBody.Start.OrderBy(s => s.Key).ToDictionary());

        var look = new FcsRecord { StringId = "c", RecordType = FcsRecordType.Character };
        look.Floats["Stomach"] = 90;
        look.Floats["Head size"] = 104;
        look.Floats["Eye colour"] = 3;
        var toddler = ToddlerBody.Toddler(look);
        Assert.Equal(118, toddler.Floats["Stomach"]);
        Assert.Equal(120, toddler.Floats["Head size"]);
        Assert.Equal(3, toddler.Floats["Eye colour"]);
    }

    /// <summary>
    /// The toddler's sliders grow to the adult's: the body's where the adult look has them (a man's has no bust sliders), height, head size,
    /// chest and hips always (from 100 when the look leaves them out), and the face poses from the adult's moved by the toddler's offsets.
    /// </summary>
    [Fact]
    public void AToddlerGrowsItsBodyAndFaceToTheAdults()
    {
        var man = new FcsRecord { StringId = "m", RecordType = FcsRecordType.Character };
        man.Floats["Arm bulk"] = 118;
        man.Floats["big_eyes"] = 0.35f;

        var growing = ToddlerBody.Growing(man);

        Assert.Equal((92f, 118f), growing["Arm bulk"]);
        Assert.Equal((120f, 100f), growing["Head size"]);
        Assert.Equal((80f, 100f), growing["Chest"]);
        Assert.False(growing.ContainsKey("Breast size"));
        Assert.False(growing.ContainsKey("Leg length"));
        Assert.Equal(0.35f + 0.9f, growing["big_eyes"].Start, 4);
        Assert.Equal(0.35f, growing["big_eyes"].Adult);
        Assert.Equal((-0.9f, 0f), growing["long_nose"]);
        Assert.Equal(ToddlerBody.Face.Keys.Order(), growing.Keys.Where(k => k == k.ToLowerInvariant()).Order());
    }

    /// <summary>
    /// A Shek child stands up with the shortest horns its editor allows, the end of each horn length slider (a woman's body length goes to 200),
    /// and grows them to its adult's; the curve and thickness sliders are no lengths and stay as inherited. A race without horns gets none.
    /// </summary>
    [Fact]
    public void AShekChildStartsWithTheShortestHorns()
    {
        var limits = new Meitou.Data.Characters.AppearanceLimits();
        foreach (var (pose, max) in new[] { ("bone_horns_curved", 100), ("bone_horns_top_short", 100), ("bone_horns_bottom_short", 100),
                     ("bone_horns_body_short", 200) })
            limits.Ranges.Add(new(pose, Meitou.Data.Characters.AppearanceCategory.Face, 0, max, max / 2, -1, 0) { Target = pose });
        limits.Ranges.Add(new("Horns thickness", Meitou.Data.Characters.AppearanceCategory.Face, -100, 100, 0, -1, 0)
            { Target = "bone_horns_thin", TargetOpposite = "bone_horns_thick" });
        var shek = new FcsRecord { StringId = "s", RecordType = FcsRecordType.Character };
        shek.Floats["bone_horns_top_short"] = 0.2f;
        shek.Floats["bone_horns_curved"] = 0.7f;

        var growing = ToddlerBody.Growing(shek, ToddlerBody.ShortestHorns(limits));

        Assert.Equal((1f, 0.2f), growing["bone_horns_top_short"]);
        Assert.Equal((1f, 0f), growing["bone_horns_bottom_short"]);
        Assert.Equal((2f, 0f), growing["bone_horns_body_short"]);
        Assert.False(growing.ContainsKey("bone_horns_curved"));
        Assert.False(growing.ContainsKey("bone_horns_thin"));
        Assert.Empty(ToddlerBody.ShortestHorns(null));
        Assert.DoesNotContain(ToddlerBody.Growing(shek).Keys, k => k.Contains("horns"));
    }

    /// <summary>
    /// A child growing from the older Chubby body moves onto the current one: what it grew keeps its adult value from the current toddler's
    /// start, and the new sliders grow from the toddler's to the look it has now (which they never changed). It is moved only once.
    /// </summary>
    [Fact]
    public void AChildOnTheOlderToddlerBodyMovesOntoTheCurrentOne()
    {
        var line = new Lineage(Kid, default, default, 0);
        line.Body["Arm bulk"] = (120, 110);
        line.Body["Breast size"] = (0, 130);
        var now = new FcsRecord { StringId = "k", RecordType = FcsRecordType.Character };
        now.Floats["Arm bulk"] = 115;
        now.Floats["Breast size"] = 65;
        now.Floats["Head size"] = 97;
        now.Floats["wide_cheeks"] = 0.2f;
        Assert.True(ToddlerBody.Older(line));

        ToddlerBody.Upgrade(line, now);

        Assert.Equal((92f, 110f), line.Body["Arm bulk"]);
        Assert.Equal((40f, 130f), line.Body["Breast size"]);
        Assert.Equal((120f, 97f), line.Body["Head size"]);
        Assert.Equal(0.95f, line.Body["wide_cheeks"].Start, 4);
        Assert.Equal(0.2f, line.Body["wide_cheeks"].Adult);
        Assert.False(line.Body.ContainsKey("Height"));
        Assert.False(ToddlerBody.Older(line));
        Assert.False(ToddlerBody.Older(new Lineage(Kid, default, default, 0)));
    }

    /// <summary>
    /// Each toddler slider grows evenly to the adult's and stops there.
    /// </summary>
    [Fact]
    public void TheToddlerBodyGrowsIntoTheAdults()
    {
        Assert.Equal(135, ToddlerBody.At(135, 95, 0));
        Assert.Equal(115, ToddlerBody.At(135, 95, 0.5f), 4);
        Assert.Equal(95, ToddlerBody.At(135, 95, 1.5f));
    }

    /// <summary>
    /// The pinned engine has the look builder that goes past the editor's limits (a toddler is smaller than they allow).
    /// </summary>
    [Fact]
    public void TheEngineCanBuildALookPastTheEditorsLimits()
    {
        var assembly = typeof(Meitou.Simulation.CharacterCold).Assembly;
        var type = assembly.GetType("Meitou.Simulation.Bodies.CharacterAssembly");
        Assert.True(type is not null, "The engine no longer has Meitou.Simulation.Bodies.CharacterAssembly: toddlers would be held to the editor's limits.");

        var found = type!.GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Where(m => m.Name == "ApplyLook")
            .Select(m => $"{m.ReturnType.Name} ApplyLook({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))})");
        Assert.True(ToddlerBody.PastLimits, "The engine's internal CharacterAssembly.ApplyLook changed: ToddlerBody expects static bool "
            + "ApplyLook(PopulationData, CharacterCold, FcsRecord, GameRecord) and found: " + string.Join("; ", found.DefaultIfEmpty("none"))
            + ". Toddlers would be held to the editor's limits until ToddlerBody follows it.");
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
        Assert.True(book.Conceive(new Expecting(Mum, Dad, 12.5)));
        book.Lineages[Kid] = new Lineage(Kid, Mum, Dad, 3) { StartHeight = 0.1f, AdultHeight = 0.9f, Shown = 0.4f };
        book.Lineages[Kid].Body["Leg length"] = (88, 104);
        book.Lineages[Kid].Body["Stomach"] = (135, 95);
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
        Assert.Equal([("Leg length", (88f, 104f)), ("Stomach", (135f, 95f))], kid.Body.OrderBy(b => b.Key).Select(b => (b.Key, b.Value)));
        Assert.Empty(loaded.Lineages[Kid2].Body);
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
    /// A playable RACE (on a race group, with editor limits) of the given name.
    /// </summary>
    static FcsRecord PlayableRace(string id, string name)
    {
        var race = new FcsRecord { StringId = id, Flags = 0x10, Name = name, RecordType = FcsRecordType.Race };
        race.Filenames["editor limits"] = "data/editor/" + id + ".xml";
        return race;
    }

    /// <summary>
    /// A modded database: a person race, a robot, a child race, an animal's race, an opted-out race (all playable), and a person race the
    /// editor doesn't offer.
    /// </summary>
    static GameDatabase ModdedRaceData()
    {
        var person = PlayableRace("10-mod", "Leoma");
        var robot = PlayableRace("11-mod", "Beepbot");
        robot.Bools[OffspringKeys.Robot] = true;
        var child = PlayableRace("12-mod", "Leoma Child");
        var animal = PlayableRace("13-mod", "Bonedog");
        var optedOut = PlayableRace("14-mod", "Wraith");
        optedOut.Bools[OffspringKeys.Registered] = false;
        var hidden = new FcsRecord { StringId = "15-mod", Flags = 0x10, Name = "Ghost", RecordType = FcsRecordType.Race };
        var group = new FcsRecord { StringId = "16-mod", Flags = 0x10, Name = "Modded", RecordType = FcsRecordType.RaceGroup };
        group.References["races"] = [.. new[] { person, robot, child, animal, optedOut, hidden }.Select(r => new FcsReference(r.StringId, 0, 0, 0))];
        var dog = new FcsRecord { StringId = "17-mod", Flags = 0x10, Name = "Bonedog", RecordType = FcsRecordType.AnimalCharacter };
        dog.References["race"] = [new FcsReference(animal.StringId, 0, 0, 0)];
        var file = new FcsFile();
        file.Records.AddRange([person, robot, child, animal, optedOut, hidden, group, dog]);
        var db = new GameDatabase();
        db.Apply(file, "modded.mod");
        return db;
    }

    /// <summary>
    /// Every playable race of any mod has children by default, with men siring and women carrying; robots, child races, animals' races, a race
    /// whose key says no and a race the editor doesn't offer are left out.
    /// </summary>
    [Fact]
    public void ModdedPlayableRacesHaveChildrenByDefault()
    {
        var db = ModdedRaceData();

        var change = Assert.Single(RaceRecords.RegisterDefaults(db));
        Assert.Equal("10-mod", change.StringId);
        Assert.True(change.Bools[OffspringKeys.Registered]);
        Assert.False(change.Bools.ContainsKey(OffspringKeys.Restricted));

        var after = new FcsFile();
        after.Records.Add(change);
        db.Apply(after, "repopulate.mod");
        var races = RaceBook.FromData(db);
        var leoma = Assert.Single(races.All);
        Assert.Equal(OffspringRole.Sire, leoma.Male);
        Assert.Equal(OffspringRole.Birth, leoma.Female);
        Assert.Contains(RaceRecords.Children(db), c => c.StringId == RaceBook.ChildPrefix + "10-mod");
        Assert.Empty(RaceRecords.RegisterDefaults(db));
    }

    /// <summary>
    /// A child race never has children: not by its own keys, not by a code mod, not with the Skeletons and Hive setting on, and it gets no
    /// child record.
    /// </summary>
    [Fact]
    public void ChildRacesNeverHaveChildren()
    {
        var child = PlayableRace("20-mod", "Shek Child");
        child.Bools[OffspringKeys.Registered] = true;
        var file = new FcsFile();
        file.Records.Add(child);
        var db = new GameDatabase();
        db.Apply(file, "kids.mod");

        var races = RaceBook.FromData(db);
        races.Register(new RaceOffspring("20-mod", OffspringRole.Sire, OffspringRole.Birth));
        races.Register(new RaceOffspring("21-toddler", OffspringRole.Sire, OffspringRole.Birth));

        Assert.True(races.IsChildRace("20-mod"));
        Assert.Empty(races.All);
        Assert.Empty(RaceRecords.Children(db));
        FamilySettings.Current.SkeletonsAndHive = true;
        try
        {
            Assert.Null(races.Find("20-mod"));
            Assert.Null(races.Find("21-toddler"));
        }
        finally
        {
            FamilySettings.Current.SkeletonsAndHive = false;
        }
    }

    /// <summary>
    /// The player's race choices read back as written, skip what they can't read, and drop a race set back to all default.
    /// </summary>
    [Fact]
    public void RaceChoicesRoundTrip()
    {
        var choices = RaceChoices.Parse("b-mod=ydndy;a-mod=nnnnn;bad=yy;odd=yxyyy");

        Assert.Equal(2, choices.Count);
        Assert.Equal(new RaceChoice(true, null, false, null, true), choices.Of("b-mod"));
        Assert.Equal("a-mod=nnnnn;b-mod=ydndy", choices.Format());
        Assert.Equal("b-mod=ydndy", choices.With("a-mod", RaceChoice.None).Format());
        Assert.Equal(choices.Format(), RaceChoices.Parse(choices.Format()).Format());
    }

    /// <summary>
    /// The player's choices sit on top of everything else: a race left out by default turned on gets the default roles, a robot turned on needs
    /// no setting, a registered race turned off has none, roles change one flag at a time, and a child race stays without children whatever is
    /// chosen.
    /// </summary>
    [Fact]
    public void RaceChoicesOverrideTheDefaults()
    {
        var db = ModdedRaceData();
        var after = new FcsFile();
        after.Records.AddRange(RaceRecords.RegisterDefaults(db));
        db.Apply(after, "repopulate.mod");
        var races = RaceBook.FromData(db);

        var on = RaceChoices.Parse("14-mod=ydddd;11-mod=ydddd;12-mod=yyyyy");
        Assert.Equal(new RaceOffspring("14-mod", OffspringRole.Sire, OffspringRole.Birth), races.Find("14-mod", on));
        Assert.NotNull(races.Find("11-mod", on));
        Assert.Null(races.Find("11-mod", RaceChoices.None));
        Assert.Null(races.Find("12-mod", on));

        Assert.Null(races.Find("10-mod", RaceChoices.Parse("10-mod=ndddd")));
        var roles = races.Find("10-mod", RaceChoices.Parse("10-mod=dnyyd"))!;
        Assert.Equal(OffspringRole.Birth, roles.Male);
        Assert.Equal(OffspringRole.Sire | OffspringRole.Birth, roles.Female);
    }

    /// <summary>
    /// The Races tab lists the people races, not the animals' or the editor's hidden ones; each listed race that isn't a child race gets a child
    /// record, so one turned on has children at once.
    /// </summary>
    [Fact]
    public void ListedRacesGetChildRecords()
    {
        var db = ModdedRaceData();
        var races = RaceBook.FromData(db);

        Assert.Equal(["11-mod", "10-mod", "12-mod", "14-mod"], races.Listed.Select(r => r.Id));
        var children = RaceRecords.Children(db).Select(c => c.StringId).ToList();
        Assert.Equal(["10-mod", "11-mod", "14-mod"], children.Select(c => c[RaceBook.ChildPrefix.Length..]));
    }

    /// <summary>
    /// A child race's row shows never and has nothing to click; another race's shows the default and what it comes to, then the choice.
    /// </summary>
    [Fact]
    public void RaceRowsShowDefaultsAndChoices()
    {
        var races = RaceBook.FromData(ModdedRaceData());

        var rows = BoardWindow.RaceRows(races, RaceChoices.Parse("14-mod=yyddd"));
        var child = rows[races.Listed.ToList().FindIndex(r => r.Id == "12-mod")];
        Assert.Equal(3, child.Cells.Count);
        Assert.Null(child.Cells[2].Argument);
        var wraith = rows[races.Listed.ToList().FindIndex(r => r.Id == "14-mod")];
        Assert.Equal(["yes", "yes", "default: no", "default: no", "default: yes"], wraith.Cells.Skip(2).Select(c => c.Text));
        Assert.Equal("race|children|14-mod", wraith.Cells[2].Argument);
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
