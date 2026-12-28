using System.Numerics;
using System.Text.Json;
using Meitou.Data.Ogre;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// The spooning clips hold the pose in tools/spooning-pose.json and only breathe (tools/pose-clips.py): one looped breath, the body still but
/// for the spine, collarbones and neck, each variant lying where the pose puts it on the Double Bed, the partners half a breath apart.
/// </summary>
public sealed class SpooningClipsTests
{
    /// <summary>
    /// Seconds per breath, the clips' length.
    /// </summary>
    const float Breath = 4f;

    /// <summary>
    /// The bones that move with a breath.
    /// </summary>
    static readonly string[] Breathing =
        ["Bip01 Spine", "Bip01 Spine1", "Bip01 Spine2", "Bip01 L Clavicle", "Bip01 R Clavicle", "Bip01 Neck"];

    /// <summary>
    /// Each spoon clip with its figure in the pose file and how far its root lies from the pose's (the node it plays at, else the plain
    /// spoons' place: tools/make-couple-clips.sh).
    /// </summary>
    public static TheoryData<string, string, string, float, float, float> Spoons()
    {
        var data = new TheoryData<string, string, string, float, float, float>();
        foreach (string file in new[] { "rtw_couple_male.skeleton", "rtw_couple_female.skeleton" })
        {
            data.Add(file, OwnClips.BigSpoonNear, "big", -7.95f, 0, 0);
            data.Add(file, OwnClips.BigSpoonFar, "big", -16.35f, 0, 0);
            data.Add(file, OwnClips.LittleSpoonNear, "little", -7.95f, 0, 0);
            data.Add(file, OwnClips.LittleSpoonFar, "little", -16.35f, 0, 0);
            data.Add(file, OwnClips.BigSpoon, "big", 1.75f, -5.3f, 1.5f);
            data.Add(file, OwnClips.LittleSpoon, "little", -1.25f, -5.3f, 1.5f);
        }
        return data;
    }

    /// <summary>
    /// A spoon clip is one breath that ends where it starts; its root stays where the pose puts it, moved to its node; every bone but the
    /// breathing ones holds still.
    /// </summary>
    [Theory]
    [MemberData(nameof(Spoons))]
    public void HoldsThePoseAndBreathes(string file, string clip, string figure, float dx, float dy, float dz)
    {
        var skeleton = Skeleton(file);
        var animation = skeleton.Animations.Single(a => a.Name == clip);
        Assert.Equal(Breath, animation.Length);

        var (rootRotation, rootPlace) = PoseRoot(figure);
        var root = skeleton.Bones.Single(b => b.Parent is null);
        foreach (var track in animation.Tracks)
        {
            var bone = skeleton.FindBone(track.Bone)!;
            var first = track.KeyFrames[0];
            var last = track.KeyFrames[^1];
            Assert.Equal(0, first.Time);
            Assert.Equal(Breath, last.Time, 3);
            AssertSame(first.Rotation, last.Rotation);

            bool moves = track.KeyFrames.Any(k => Quaternion.Dot(k.Rotation, first.Rotation) < 0.999999f);
            Assert.Equal(Breathing.Contains(bone.Name), moves);
            Assert.All(track.KeyFrames, k => Assert.True(Vector3.Distance(k.Translation, first.Translation) < 1e-5f));
            if (bone != root) continue;

            Assert.True(Vector3.Distance(rootPlace + new Vector3(dx, dy, dz), root.Position + first.Translation) < 1e-3f);
            AssertSame(rootRotation, root.Orientation * first.Rotation);
        }
    }

    /// <summary>
    /// The big spoon starts breathed out and the little spoon at the top of a breath, so they never rise and fall together.
    /// </summary>
    [Fact]
    public void PartnersBreatheHalfABreathApart()
    {
        var skeleton = Skeleton("rtw_couple_female.skeleton");
        var spine = skeleton.Bones.Single(b => b.Name == "Bip01 Spine1").Handle;
        Quaternion Key(string clip, int at) => skeleton.Animations.Single(a => a.Name == clip).Tracks.Single(t => t.Bone == spine).KeyFrames[at].Rotation;
        int keys = skeleton.Animations.Single(a => a.Name == OwnClips.BigSpoonNear).Tracks[0].KeyFrames.Count;

        float big = Angle(Key(OwnClips.BigSpoonNear, 0), Key(OwnClips.BigSpoonNear, keys / 2));
        float little = Angle(Key(OwnClips.LittleSpoonNear, 0), Key(OwnClips.LittleSpoonNear, keys / 2));
        Assert.InRange(big, 0.3f, 1f);
        Assert.InRange(little, 0.3f, 1f);

        var pose = PoseBone("big", "Bip01 Spine1");
        var bind = skeleton.FindBone(spine)!.Orientation;
        AssertSame(pose, bind * Key(OwnClips.BigSpoonNear, 0));
        Assert.True(Angle(PoseBone("little", "Bip01 Spine1"), bind * Key(OwnClips.LittleSpoonNear, 0)) > 0.3f);
    }

    /// <summary>
    /// The pose file's figures both have every bone the female skeleton file has.
    /// </summary>
    [Fact]
    public void PoseCoversTheSkeleton()
    {
        var skeleton = Skeleton("rtw_couple_female.skeleton");
        foreach (var figure in new[] { "big", "little" })
            Assert.All(skeleton.Bones, b => Assert.True(Pose().GetProperty("figures").GetProperty(figure).GetProperty("bones").TryGetProperty(b.Name, out _)));
    }

    static OgreSkeleton Skeleton(string file) =>
        OgreSkeletonReader.Read(File.ReadAllBytes(Path.Combine(OwnClipsTests.RepoRoot(), "RepopulateTheWasteland", "items", "animations", file)));

    static JsonElement Pose() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(OwnClipsTests.RepoRoot(), "tools", "spooning-pose.json"))).RootElement;

    static (Quaternion Rotation, Vector3 Place) PoseRoot(string figure)
    {
        var bone = Pose().GetProperty("figures").GetProperty(figure).GetProperty("bones").GetProperty("Bip01");
        var p = bone.GetProperty("position").EnumerateArray().Select(v => v.GetSingle()).ToArray();
        return (PoseBone(figure, "Bip01"), new Vector3(p[0], p[1], p[2]));
    }

    static Quaternion PoseBone(string figure, string name)
    {
        var bone = Pose().GetProperty("figures").GetProperty(figure).GetProperty("bones").GetProperty(name);
        var r = bone.GetProperty("rotation").EnumerateArray().Select(v => v.GetSingle()).ToArray();
        return new Quaternion(r[1], r[2], r[3], r[0]);
    }

    /// <summary>
    /// Degrees between two rotations.
    /// </summary>
    static float Angle(Quaternion a, Quaternion b) =>
        float.RadiansToDegrees(2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))), 0, 1)));

    /// <summary>
    /// The two rotations are the same to float precision (within about 0.2 degrees).
    /// </summary>
    static void AssertSame(Quaternion expected, Quaternion actual) =>
        Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(expected), Quaternion.Normalize(actual))) > 0.999998f, $"{expected} vs {actual}");
}
