using System.Numerics;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Clip roots placed in a bed's mattress frame and drawn in the world, and mod clips made for whatever engine is running.
/// </summary>
public sealed class CoupleRootsTests
{
    static readonly BedFrame Frame = new("1-bed.mod", new Vector3(0, 2, -1), -Vector3.UnitX, Vector3.UnitY);

    static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{expected} vs {actual}");

    /// <summary>
    /// A root at the frame's origin facing the pillows lands on the mattress centre, its front toward the pillows and its up the mattress's,
    /// for a bed turned and scaled anywhere.
    /// </summary>
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(1.1f, 1f)]
    [InlineData(-2.4f, 1.5f)]
    public void RootFollowsTheBed(float yaw, float scale)
    {
        var at = new Vector3(100, 5, -40);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        var (position, rotation) = CoupleStaging.ToWorld(Frame, scale, at, turn, new FramePose(Vector3.Zero, Vector3.UnitZ));

        Near(at + Vector3.Transform(Frame.Centre * scale, turn), position);
        Near(Vector3.Transform(-Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitZ, rotation));
        Near(Vector3.UnitY, Vector3.Transform(Vector3.UnitY, rotation));
    }

    /// <summary>
    /// Frame coordinates are across, up and toward the pillows, and a root read back into the frame gives the authored spot and facing.
    /// </summary>
    [Fact]
    public void RootRoundTripsThroughTheFrame()
    {
        var at = new Vector3(3, 0, 7);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f);
        var root = new FramePose(new Vector3(1.5f, 0.2f, -3), new Vector3(1, 0, 0));
        var (position, rotation) = CoupleStaging.ToWorld(Frame, 1, at, turn, root);
        float yaw = MathF.Atan2(Vector3.Transform(Vector3.UnitZ, rotation).X, Vector3.Transform(Vector3.UnitZ, rotation).Z);

        var (point, facing) = CoupleStaging.InFrame(Frame, 1, at, turn, position, yaw);
        Near(root.Position, point);
        Near(Vector3.UnitX, facing);
    }

    /// <summary>
    /// A swapped play trades clips and roots together.
    /// </summary>
    [Fact]
    public void SwapTradesRootsToo()
    {
        var play = new CouplePlay("big", "little") { SireRoot = new FramePose(Vector3.UnitX, Vector3.UnitZ), Rate = 1 };
        Assert.Equal(new CouplePlay("little", "big") { BirthRoot = play.SireRoot, Rate = 1 }, play.Swapped());
    }

    /// <summary>
    /// On an engine without the shared clock or drawn pose (the pinned upstream), a mod clip is the plain name and end.
    /// </summary>
    [Fact]
    public void PlainClipWithoutTheEngineParts()
    {
        var clip = ModClips.Make("big", 40, start: 10, rate: 1, drawn: (Vector3.One, Quaternion.Identity));
        Assert.Equal(("big", 40L), (clip.Name, clip.Until));
        Assert.Equal(ModClips.HasClock ? 10 : null, ModClips.StartOf(clip));
    }
}
