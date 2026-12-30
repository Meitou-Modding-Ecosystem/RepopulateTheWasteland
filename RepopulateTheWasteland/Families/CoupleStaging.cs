using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Characters;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A bed's mattress frame in its BUILDING's own coordinates (docs/depending-on-repopulate-the-wasteland.md "Bed frames"): ground units (0.1 m),
/// the game's axes (+Y up), before the building's <c>scale</c>, which the mod applies as the engine scales the building's parts and use nodes.
/// </summary>
/// <param name="Building">The BUILDING's string id.</param>
/// <param name="Centre">The frame's origin: for a bed of your own, the mattress's centre on its top surface. The Double Bed's is the point between
/// its two use nodes, on the floor 12.15 units beside its mattress middle (its mattress top is 6 units up): docs/depending-on-repopulate-the-wasteland.md
/// "Lining clips up with the Double Bed".</param>
/// <param name="Pillows">The direction toward the pillows (any length).</param>
/// <param name="Up">The mattress's up (any length; +Y for a level bed).</param>
public sealed record BedFrame(string Building, Vector3 Centre, Vector3 Pillows, Vector3 Up)
{
    /// <summary>
    /// Surface kind matched by placement callbacks. Existing frames describe a mattress.
    /// </summary>
    public string Surface { get; init; } = "mattress";

    /// <summary>
    /// Centre of the usable top in building coordinates, before scale. Null uses Centre, the original placement origin.
    /// </summary>
    public Vector3? SurfaceCentre { get; init; }

    /// <summary>
    /// Usable width across the surface in metres before building scale. Null when unspecified.
    /// </summary>
    public float? WidthMetres { get; init; }

    /// <summary>
    /// Usable length along the surface in metres before building scale. Null when unspecified.
    /// </summary>
    public float? LengthMetres { get; init; }

    /// <summary>
    /// The frame's axes, orthonormal and right-handed: X across the mattress (<c>Up × Pillows</c>), Y up, Z toward the pillows.
    /// </summary>
    public (Vector3 Across, Vector3 Up, Vector3 Pillows) Axes()
    {
        var up = Vector3.Normalize(Up);
        var pillows = Vector3.Normalize(Pillows - Vector3.Dot(Pillows, up) * up);
        return (Vector3.Cross(up, pillows), up, pillows);
    }
}

/// <summary>
/// One partner where they actually lie, handed to a couple animation's placement (<see cref="CouplePlacement"/>).
/// </summary>
/// <param name="Character">The character.</param>
/// <param name="Id">Their lasting id.</param>
/// <param name="Race">Their RACE string id.</param>
/// <param name="World">Where they lie in the world.</param>
/// <param name="Yaw">Their yaw about +Y, radians.</param>
/// <param name="InFrame">Where they lie in the bed's mattress frame (X across, Y up, Z toward the pillows); null for a bed with no frame.</param>
/// <param name="FacingInFrame">The direction their yaw turns +Z to, in the mattress frame; null for a bed with no frame.</param>
public sealed record PlacedPartner(CharacterId Character, LastingId Id, string Race, Vector3 World, float Yaw, Vector3? InFrame, Vector3? FacingInFrame)
{
    /// <summary>
    /// The base appearance the engine uses to select the body's animation files, before display-only layers. Null without a body.
    /// </summary>
    public CharacterAppearance? Appearance { get; init; }

    /// <summary>
    /// Whether the partner has started getting out of bed.
    /// </summary>
    public bool LeavingBed { get; init; }
}

/// <summary>
/// What a couple animation's placement is asked each time the couple lies together (<see cref="CoupleAnimation.Place"/>): the bed, its frame,
/// both partners by role, and which clips the loaded game has.
/// </summary>
/// <param name="Building">The bed's BUILDING string id.</param>
/// <param name="Frame">The bed's mattress frame; null when none is registered.</param>
/// <param name="Sire">The partner in the siring role (<see cref="Conception.BirthClipFirst"/>).</param>
/// <param name="Birth">The partner in the birthing role.</param>
/// <param name="HasClip">Whether the loaded game has a clip of that name.</param>
public sealed record CouplePlacement(string Building, BedFrame? Frame, PlacedPartner Sire, PlacedPartner Birth, Func<string, bool> HasClip)
{
    /// <summary>
    /// Whether the player's choices will exchange the clips and roots after placement. A rig-specific pair can decline before either plays.
    /// </summary>
    public bool Swapped { get; internal init; }

    /// <summary>
    /// Scale applied by the engine to the building, including its surface dimensions.
    /// </summary>
    public float BuildingScale { get; init; } = 1;
}

/// <summary>
/// The two clips a placement chose: one for the siring partner, one for the birthing partner, and optionally where each clip's root is drawn
/// in the bed's mattress frame (needs a Meitou whose mod clips have a drawn pose; elsewhere each is drawn where it lies).
/// </summary>
public sealed record CouplePlay(string SireClip, string BirthClip)
{
    /// <summary>
    /// Where the sire clip's root is drawn, in the mattress frame (null: where the partner lies).
    /// </summary>
    public FramePose? SireRoot { get; init; }

    /// <summary>
    /// Where the birth clip's root is drawn, in the mattress frame (null: where the partner lies).
    /// </summary>
    public FramePose? BirthRoot { get; init; }

    /// <summary>
    /// The two clips' rate, seconds of clip a second (null: the bed's 0.1). Needs a Meitou whose mod clips have a rate.
    /// </summary>
    public float? Rate { get; init; }

    /// <summary>
    /// The sounds played while the clips play (null: the animation's <see cref="CoupleAnimation.Sounds"/>).
    /// </summary>
    public AnimationSounds? Sounds { get; init; }

    /// <summary>
    /// This play with the parts traded: each clip, its root and the sounds at it go to the other partner.
    /// </summary>
    public CouplePlay Swapped() => this with
    {
        SireClip = BirthClip, BirthClip = SireClip, SireRoot = BirthRoot, BirthRoot = SireRoot, Sounds = Sounds?.Swapped(),
    };
}

/// <summary>
/// A clip's root in a bed's mattress frame (<see cref="BedFrame.Axes"/>: X across, Y up, Z toward the pillows), in world units from the
/// frame's centre (the building's scale applied; on the Double Bed that centre is on the floor beside the mattress, so a root on its mattress
/// is about (12.15, 6, 0) plus the root's own place: docs/depending-on-repopulate-the-wasteland.md "Lining clips up with the Double Bed").
/// </summary>
/// <param name="Position">The root's place in the frame.</param>
/// <param name="Facing">The way the model's +Z points, in the frame (any length). A lying clip of the game's skeletons has its head toward the
/// model's -Z, so a head on the pillows needs -Z here.</param>
public readonly record struct FramePose(Vector3 Position, Vector3 Facing);

/// <summary>
/// Picks the clips a couple plays in bed (docs/repopulate-the-wasteland.md "Couple animations"): the animation's placement when it has one,
/// else its two clips; both or neither, never one partner alone.
/// </summary>
public static class CoupleStaging
{
    /// <summary>
    /// The clips to play, or null with why both sleep as usual.
    /// </summary>
    public static (CouplePlay? Play, string? Why) Resolve(CoupleAnimation animation, CouplePlacement placement) =>
        Resolve(animation, placement, swapped: false);

    /// <summary>
    /// As <see cref="Resolve(CoupleAnimation, CouplePlacement)"/>; <paramref name="swapped"/> (the player's choice) gives the sire clip to the
    /// one who births and the birth clip to the one who sires.
    /// </summary>
    public static (CouplePlay? Play, string? Why) Resolve(CoupleAnimation animation, CouplePlacement placement, bool swapped) =>
        Resolve(animation, placement, swapped, forced: false);

    /// <summary>
    /// As <see cref="Resolve(CoupleAnimation, CouplePlacement, bool)"/>; <paramref name="forced"/> (the player put the animation on this furniture,
    /// <see cref="AnimationBook.Forced"/>) plays it on a surface it is not made for: its placement is shown the bed as the surface it is made
    /// for, and where that still gives nothing (or fails) the pair plays its own two clips at the partners' use nodes, however that looks.
    /// </summary>
    public static (CouplePlay? Play, string? Why) Resolve(CoupleAnimation animation, CouplePlacement placement, bool swapped, bool forced)
    {
        if ((swapped && !animation.AllowSwap) || (!forced && !AnimationBook.MadeFor(animation, placement.Frame?.Surface ?? "mattress")))
            return (null, ModText.Get("not for this bed or pair"));

        if (placement.Swapped != swapped) placement = placement with { Swapped = swapped };
        var (play, failed) = Placed(animation, forced ? AsMadeFor(animation, placement) : placement);
        if (forced && play is null) (play, failed) = (new CouplePlay(animation.SireClip, animation.BirthClip), null);
        if (failed is not null) return (null, ModText.Format("its placement failed ({1})", failed));
        if (play is null) return (null, ModText.Get("not for this bed or pair"));
        if (play.Sounds is null && animation.Sounds is not null) play = play with { Sounds = animation.Sounds };
        if (swapped) play = play.Swapped();
        if (!placement.HasClip(play.SireClip)) return (null, ModText.Format("clip {1} is missing", play.SireClip));
        if (!placement.HasClip(play.BirthClip)) return (null, ModText.Format("clip {1} is missing", play.BirthClip));

        return (play, null);
    }

    /// <summary>
    /// The animation's clips for <paramref name="placement"/>: its placement's, else its own two; null with the exception's name when the
    /// placement throws.
    /// </summary>
    static (CouplePlay? Play, string? Failed) Placed(CoupleAnimation animation, CouplePlacement placement)
    {
        try
        {
            return (animation.Place is { } place ? place(placement) : new CouplePlay(animation.SireClip, animation.BirthClip), null);
        }
        catch (Exception e)
        {
            return (null, e.GetType().Name);
        }
    }

    /// <summary>
    /// <paramref name="placement"/> with its bed's frame marked as the surface <paramref name="animation"/> is made for, so a placement that
    /// checks the surface still tries its own lining up on furniture the player put it on.
    /// </summary>
    static CouplePlacement AsMadeFor(CoupleAnimation animation, CouplePlacement placement) =>
        animation.Surface is { } surface && placement.Frame is { } frame && frame.Surface != surface
            ? placement with { Frame = frame with { Surface = surface } }
            : placement;

    /// <summary>
    /// <paramref name="world"/> (a point) and <paramref name="yaw"/> in the frame of a bed placed at <paramref name="at"/> turned by
    /// <paramref name="turn"/> with <paramref name="scale"/>: the point, and the direction the yaw turns +Z to.
    /// </summary>
    public static (Vector3 Point, Vector3 Facing) InFrame(BedFrame frame, float scale, Vector3 at, Quaternion turn, Vector3 world, float yaw)
    {
        var (across, up, pillows) = frame.Axes();
        var toLocal = Quaternion.Inverse(turn);
        var local = Vector3.Transform(world - at, toLocal) - frame.Centre * scale;
        var facing = Vector3.Transform(Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw)), toLocal);
        return (Project(local, across, up, pillows), Project(facing, across, up, pillows));
    }

    /// <summary>
    /// A frame pose of a bed placed at <paramref name="at"/> turned by <paramref name="turn"/> with <paramref name="scale"/>, in the world: the
    /// root's place, and the whole rotation that turns the model's +Z to the pose's facing and its +Y to the mattress's up.
    /// </summary>
    public static (Vector3 Position, Quaternion Rotation) ToWorld(BedFrame frame, float scale, Vector3 at, Quaternion turn, FramePose pose)
    {
        var (across, up, pillows) = frame.Axes();
        var local = frame.Centre * scale + across * pose.Position.X + up * pose.Position.Y + pillows * pose.Position.Z;
        var flat = across * pose.Facing.X + pillows * pose.Facing.Z;
        var forward = Vector3.Transform(flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : pillows, turn);
        var worldUp = Vector3.Transform(up, turn);
        var side = Vector3.Cross(worldUp, forward);
        var basis = new Matrix4x4(
            side.X, side.Y, side.Z, 0,
            worldUp.X, worldUp.Y, worldUp.Z, 0,
            forward.X, forward.Y, forward.Z, 0,
            0, 0, 0, 1);
        return (at + Vector3.Transform(local, turn), Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis)));
    }

    /// <summary>
    /// <paramref name="v"/> on the frame's axes.
    /// </summary>
    static Vector3 Project(Vector3 v, Vector3 across, Vector3 up, Vector3 pillows) =>
        new(Vector3.Dot(v, across), Vector3.Dot(v, up), Vector3.Dot(v, pillows));
}

/// <summary>
/// The registered mattress frames by BUILDING (<see cref="IRepopulateApi.AddBedFrame"/>), a later one replacing an earlier.
/// </summary>
public sealed class BedFrameBook
{
    /// <summary>
    /// The frames by BUILDING string id.
    /// </summary>
    readonly Dictionary<string, BedFrame> _frames = [];

    /// <summary>
    /// Registers a frame, replacing the building's earlier one.
    /// </summary>
    public void Add(BedFrame frame) => _frames[frame.Building] = frame;

    /// <summary>
    /// The building's frame, null for none.
    /// </summary>
    public BedFrame? Find(string? building) => building is null ? null : _frames.GetValueOrDefault(building);
}
