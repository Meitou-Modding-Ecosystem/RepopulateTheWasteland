using System.Numerics;
using Meitou.Simulation;
using RepopulateTheWasteland.Families;

namespace RepopulateTheWasteland.Tests;

/// <summary>
/// Couple animations staged for a bed and pair: placements, both-or-neither, and spots in a mattress frame.
/// </summary>
public sealed class CoupleStagingTests
{
    /// <summary>
    /// A frame centred 2 up and 1 toward -Z of its building, pillows toward -X.
    /// </summary>
    static readonly BedFrame Frame = new("1-bed.mod", new Vector3(0, 2, -1), -Vector3.UnitX, Vector3.UnitY);

    /// <summary>
    /// A placement on <see cref="Frame"/> where the siring partner lies on the frame's +X side.
    /// </summary>
    static CouplePlacement Placement(Func<string, bool>? has = null) => new(Frame.Building, Frame,
        new PlacedPartner(CharacterId.None, new LastingId(1), "human", default, 0, new Vector3(4, 0, 0), Vector3.UnitY),
        new PlacedPartner(CharacterId.None, new LastingId(2), "human", default, 0, new Vector3(-4, 0, 0), Vector3.UnitY),
        has ?? (_ => true));

    /// <summary>
    /// An animation the player put on furniture it is not made for plays there: its placement is shown the bed as the surface it is made for,
    /// and where it still declines or throws, the pair's own clips play. Unforced, it stays off that furniture.
    /// </summary>
    [Fact]
    public void ForcedFurnitureStillPlays()
    {
        var couch = Placement() with { Frame = Frame with { Surface = "couch" } };
        var mattressOnly = new CoupleAnimation("m.spoon", "Spoon", "big", "little")
        {
            Place = p => p.Frame?.Surface == "mattress" ? new CouplePlay("lined_big", "lined_little") : null,
        };
        Assert.Null(CoupleStaging.Resolve(mattressOnly, couch, swapped: false, forced: false).Play);
        Assert.Equal(new CouplePlay("lined_big", "lined_little"), CoupleStaging.Resolve(mattressOnly, couch, swapped: false, forced: true).Play);

        var declining = mattressOnly with { Place = _ => null };
        Assert.Equal(new CouplePlay("big", "little"), CoupleStaging.Resolve(declining, couch, swapped: false, forced: true).Play);
        var failing = mattressOnly with { Place = _ => throw new InvalidOperationException() };
        Assert.Equal(new CouplePlay("big", "little"), CoupleStaging.Resolve(failing, couch, swapped: false, forced: true).Play);
        Assert.Equal("clip little is missing", CoupleStaging.Resolve(declining, Placement(c => c != "little") with { Frame = couch.Frame },
            swapped: false, forced: true).Why);
    }

    /// <summary>
    /// Without a placement the pair's own clips play; with one, its choice; a decline, a throw or a missing clip leaves both sleeping, with why.
    /// </summary>
    [Fact]
    public void PlaysBothOrNeither()
    {
        var plain = new CoupleAnimation("m.spoon", "Spoon", "big", "little");
        var couch = Placement() with { Frame = Frame with { Surface = "couch" } };
        Assert.Null(CoupleStaging.Resolve(plain, couch).Play);
        Assert.Null(CoupleStaging.Resolve(plain with { Surface = "couch" }, Placement()).Play);
        Assert.NotNull(CoupleStaging.Resolve(plain with { Surface = "couch" }, couch).Play);
        Assert.NotNull(CoupleStaging.Resolve(plain with { Surface = null }, couch).Play);
        Assert.Equal(new CouplePlay("big", "little"), CoupleStaging.Resolve(plain, Placement()).Play);

        var sided = plain with { Place = p => p.Sire.InFrame!.Value.X > 0 ? new CouplePlay("big_right", "little_left") : new("big_left", "little_right") };
        Assert.Equal(new CouplePlay("big_right", "little_left"), CoupleStaging.Resolve(sided, Placement()).Play);

        var declining = plain with { Place = _ => null };
        Assert.Equal((null, "not for this bed or pair"), CoupleStaging.Resolve(declining, Placement()));

        var failing = plain with { Place = _ => throw new InvalidOperationException() };
        Assert.Null(CoupleStaging.Resolve(failing, Placement()).Play);

        var (play, why) = CoupleStaging.Resolve(plain, Placement(clip => clip != "little"));
        Assert.Null(play);
        Assert.Equal("clip little is missing", why);
    }

    [Fact]
    public void PlacementSeesTheEffectiveSwapBeforeEitherClipStarts()
    {
        var p = Placement();
        var fixedRoles = new CoupleAnimation("pair", "Pair", "a", "b")
        {
            Place = input => input.Swapped ? null : new CouplePlay("a", "b"),
        };
        Assert.Null(CoupleStaging.Resolve(fixedRoles, p, swapped: true).Play);
        Assert.False(p.Swapped);
        var locked = new CoupleAnimation("fixed", "Fixed", "a", "b") { AllowSwap = false };
        Assert.Null(CoupleStaging.Resolve(locked, p, swapped: true).Play);
        Assert.Equal(new CouplePlay("a", "b"), CoupleStaging.Resolve(locked, p).Play);
        Assert.Equal("mattress", p.Frame!.Surface);
        Assert.Null(p.Frame.SurfaceCentre);
        Assert.Null(p.Frame.WidthMetres);
        Assert.Equal(1f, p.BuildingScale);
        Assert.Equal(new CouplePlay("a", "b"), CoupleStaging.Resolve(fixedRoles, p).Play);
        var flexible = fixedRoles with { Place = _ => new CouplePlay("a", "b") };
        Assert.Equal(new CouplePlay("b", "a"), CoupleStaging.Resolve(flexible, p, swapped: true).Play);
    }

    /// <summary>
    /// The frame's axes: X across (up × pillows), Y up, Z toward the pillows, orthonormal even for a tilted pillows direction.
    /// </summary>
    [Fact]
    public void FrameAxesAreRightHanded()
    {
        var (across, up, pillows) = (Frame with { Pillows = new Vector3(-2, 0.5f, 0) }).Axes();

        Assert.Equal(Vector3.UnitY, up);
        Assert.Equal(-Vector3.UnitX, pillows);
        Assert.Equal(Vector3.UnitZ, across);
    }

    /// <summary>
    /// A sleeper lying at the same spot of the mattress has the same spot and facing in its frame however the bed is placed, turned or scaled.
    /// </summary>
    [Fact]
    public void SpotsInTheFrameFollowTheBed()
    {
        var spot = new Vector3(0.5f, 0, 3);
        foreach (var (at, yaw, scale) in new[] { (Vector3.Zero, 0f, 1f), (new Vector3(100, 5, -40), 1.2f, 1f), (new Vector3(-7, 0, 9), -2.5f, 1.5f) })
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
            var local = Frame.Centre * scale + spot.Z * -Vector3.UnitX + spot.X * Vector3.UnitZ;
            var world = at + Vector3.Transform(local, turn);

            var (point, facing) = CoupleStaging.InFrame(Frame, scale, at, turn, world, yaw);

            Assert.True(Vector3.Distance(new Vector3(spot.X, 0, spot.Z), point) < 1e-3f, $"{point} at yaw {yaw}");
            Assert.True(Vector3.Distance(new Vector3(1, 0, 0), facing) < 1e-3f, $"{facing} at yaw {yaw}");
        }
    }
}
