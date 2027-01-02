using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using RepopulateTheWasteland.Bonds;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The close remark in a running talk check: a couple together with one partner courting a third says it, teed up or by the day's chance.
/// </summary>
public sealed class CloseRemarkTalkTests
{
    /// <summary>
    /// Invex and Berdo are a couple; Berdo is also paired with Meilan (and encouraged with her) and courting Lemon. Teed up, the remark comes
    /// once they have been together a while, naming Lemon.
    /// </summary>
    [Fact]
    public void TeedUpRemarkIsSaid()
    {
        var scene = new Scene();
        scene.Talk.TeeUpRemark(BondBook.Key(scene.Invex.Lasting, scene.Berdo.Lasting));

        var said = scene.Run(60);

        Assert.Contains(said, s => s.Contains("Lemon"));
    }

    /// <summary>
    /// A teed-up remark waits while Berdo courts nobody (a bond short of Courting), and comes once he does.
    /// </summary>
    [Fact]
    public void TeedUpRemarkWaitsForCourting()
    {
        var scene = new Scene();
        var lemon = scene.Bonds.Get(scene.Berdo.Lasting, scene.Lemon.Lasting);
        lemon.Days = scene.Settings.CourtingDays - 1;
        scene.Talk.TeeUpRemark(BondBook.Key(scene.Invex.Lasting, scene.Berdo.Lasting));

        Assert.DoesNotContain(scene.Run(60), s => s.Contains("Lemon"));

        lemon.Days = scene.Settings.CourtingDays;
        Assert.Contains(scene.Run(60), s => s.Contains("Lemon"));
    }

    /// <summary>
    /// A teed-up remark is said once: its bubble shows once, and the rest of the day brings no second one.
    /// </summary>
    [Fact]
    public void TeedUpRemarkIsSaidOnce()
    {
        var scene = new Scene();
        scene.Talk.TeeUpRemark(BondBook.Key(scene.Invex.Lasting, scene.Berdo.Lasting));

        var said = scene.Run(600);
        int shown = said.Where((s, i) => s.Contains("Lemon") && (i == 0 || !said[i - 1].Contains("Lemon"))).Count();

        Assert.Equal(1, shown);
    }

    /// <summary>
    /// A remark late one day doesn't come again just after midnight, even on a day whose chance would let it: a partner waits a full day.
    /// </summary>
    [Fact]
    public void NoSecondRemarkAfterMidnight()
    {
        var scene = new Scene();
        long day = Enumerable.Range(1, 50).First(d => CloseRemarks.Rolls(scene.World.Seed, scene.Invex.Lasting, scene.Berdo.Lasting, d, RngPurpose.Test));
        scene.Talk.TeeUpRemark(BondBook.Key(scene.Invex.Lasting, scene.Berdo.Lasting));

        var said = scene.Run(120, day * 24 - 0.5);
        int shown = said.Where((s, i) => s.Contains("Lemon") && (i == 0 || !said[i - 1].Contains("Lemon"))).Count();

        Assert.Equal(1, shown);
    }

    /// <summary>
    /// The rule: a remark waits a full day after the last, and a partner who never remarked may remark now.
    /// </summary>
    [Fact]
    public void RemarksWaitAFullDay()
    {
        Assert.True(CloseRemarks.Rested(double.NegativeInfinity, 0));
        Assert.False(CloseRemarks.Rested(23.65, 24.2));
        Assert.True(CloseRemarks.Rested(23.65, 47.65));
    }

    /// <summary>
    /// On a day whose chance lets it, the remark comes at once in bed together or at a shared meal, with no wait for a while together.
    /// </summary>
    [Theory]
    [InlineData("bed")]
    [InlineData("meal")]
    public void RemarkInBedOrAtAMeal(string moment)
    {
        var scene = new Scene();
        long day = scene.RolledDay();
        scene.Invex = scene.Invex with { Asleep = moment == "bed", Dining = moment == "meal" };
        scene.Berdo = scene.Berdo with { Asleep = moment == "bed", Dining = moment == "meal" };

        Assert.Contains(scene.Run(3, day * 24 + 10), s => s.Contains("have gotten close"));
    }

    /// <summary>
    /// Awake and apart from a meal, the same few checks bring no remark: it waits for a while together.
    /// </summary>
    [Fact]
    public void NoRemarkBeforeAWhileTogether()
    {
        var scene = new Scene();
        long day = scene.RolledDay();

        Assert.DoesNotContain(scene.Run(3, day * 24 + 10), s => s.Contains("have gotten close"));
    }

    /// <summary>
    /// Meilan, paired with Berdo but never near him, says her away line once three days have passed since she could first remark, and not before.
    /// </summary>
    [Fact]
    public void AwayLineAfterThreeDays()
    {
        var scene = new Scene();
        const string away = "I hope Berdo and Lemon are getting along okay.";

        Assert.DoesNotContain(scene.Run(3, 30), s => s.Contains(away));
        Assert.DoesNotContain(scene.Run(3, 30 + CloseRemarks.AwayHours - 1), s => s.Contains(away));
        Assert.Contains(scene.Run(3, 30 + CloseRemarks.AwayHours + 0.1), s => s.Contains(away));

        var bond = scene.Bonds.Find(scene.Berdo.Lasting, scene.Meilan.Lasting)!;
        Assert.Equal(double.NegativeInfinity, bond.RemarkWait(scene.Meilan.Lasting));
    }

    /// <summary>
    /// The away line waits while the partner is near, and is forgotten when the partner courts no one.
    /// </summary>
    [Fact]
    public void AwayLineWaitsForAPartnerOutOfReach()
    {
        var scene = new Scene();
        var bond = scene.Bonds.Find(scene.Invex.Lasting, scene.Berdo.Lasting)!;
        scene.Run(1, 30);
        Assert.Equal(30, bond.RemarkWait(scene.Invex.Lasting));

        scene.Run(3, 30 + CloseRemarks.AwayHours + 0.1);
        Assert.Equal(30, bond.RemarkWait(scene.Invex.Lasting));

        scene.Bonds.Get(scene.Berdo.Lasting, scene.Lemon.Lasting).Days = 0;
        scene.Bonds.Encourage(scene.Berdo.Lasting, scene.Meilan.Lasting, false);
        scene.Run(60, 200);
        Assert.Equal(double.NegativeInfinity, bond.RemarkWait(scene.Invex.Lasting));
    }

    sealed class Scene
    {
        public readonly World World;
        public readonly DialogueSystem Speech;
        public readonly BondTalk Talk = new(BondLines.Empty, RngPurpose.Test);
        public readonly BondBook Bonds = new();
        public readonly FamilyBook Families = new();
        public readonly FamilySettings Settings = new();
        public BondMember Invex, Berdo, Meilan, Lemon;

        public Scene()
        {
            var data = PopulationData.Create(Db(), []);
            Speech = new DialogueSystem(data);
            var ground = new OpenGroundWalkability((_, _) => WorldWater.Height + 100);
            World = new World(new WorldSettings { Seed = 5, Threads = 1, PublishSnapshots = false }, ground,
                [new MovementSystem(new PathService(ground, true)), Speech]);
            Invex = Member("Invex", 0);
            Berdo = Member("Berdo", 10);
            Meilan = Member("Meilan", 200);
            Lemon = Member("Lemon", 400);

            Families.Pair(Invex.Lasting, Berdo.Lasting);
            Families.Pair(Berdo.Lasting, Meilan.Lasting);
            Bonds.Get(Invex.Lasting, Berdo.Lasting).PairedDay = 0;
            Bonds.Get(Berdo.Lasting, Meilan.Lasting).PairedDay = 0;
            Bonds.Encourage(Berdo.Lasting, Meilan.Lasting, true);
            Bonds.Get(Berdo.Lasting, Lemon.Lasting).Days = Settings.CourtingDays;
        }

        /// <summary>
        /// A day on which Invex's chance lets the remark come.
        /// </summary>
        public long RolledDay() =>
            Enumerable.Range(1, 50).First(d => CloseRemarks.Rolls(World.Seed, Invex.Lasting, Berdo.Lasting, d, RngPurpose.Test));

        /// <summary>
        /// Runs <paramref name="checks"/> talk checks a game minute apart, returning every line the chains showed.
        /// </summary>
        public List<string> Run(int checks, double from = 30)
        {
            var said = new List<string>();
            for (int i = 0; i < checks; i++)
            {
                Talk.Check(World, Speech, Bonds, Families, [Invex, Berdo, Meilan, Lemon], Settings, from + i / 60.0);
                for (int t = 0; t < 10; t++) World.RunTick();
                said.Add(string.Join(" | ", Speech.PublishSpeech().Select(b => b.Text)));
            }

            return said;
        }

        BondMember Member(string name, float x)
        {
            var cold = new CharacterCold { Name = name, IsPlayer = true, Medical = new MedicalState([]), Stats = new CharacterStats() };
            var at = new Vector3(1000 + x, 0, 1000);
            var id = World.Characters.Spawn(new CharacterHot { Position = at }, cold, World.Tick);
            var lasting = World.LastingIds.GetOrGive(id);
            return new BondMember(id, lasting, name, at, true, false, false, false, false, false, CharacterId.None, default, default);
        }

        static GameDatabase Db()
        {
            var file = new FcsFile();
            file.Records.Add(new FcsRecord { StringId = "204-gamedata.base", Flags = 0x10, Name = "Nameless", RecordType = FcsRecordType.Faction });
            var db = new GameDatabase();
            db.Apply(file, "test.mod");
            return db;
        }
    }
}
