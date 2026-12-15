using System.Numerics;
using Meitou.Simulation;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// A bed's mattress frame in its BUILDING's own coordinates (docs/depending-on-repopulate-the-wasteland.md "Bed frames"): ground units (0.1 m),
/// the game's axes (+Y up), before the building's <c>scale</c>, which the mod applies as the engine scales the building's parts and use nodes.
/// </summary>
/// <param name="Building">The BUILDING's string id.</param>
/// <param name="Centre">The mattress's centre on its top surface.</param>
/// <param name="Pillows">The direction toward the pillows (any length).</param>
/// <param name="Up">The mattress's up (any length; +Y for a level bed).</param>
public sealed record BedFrame(string Building, Vector3 Centre, Vector3 Pillows, Vector3 Up)
{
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
public sealed record PlacedPartner(CharacterId Character, LastingId Id, string Race, Vector3 World, float Yaw, Vector3? InFrame, Vector3? FacingInFrame);

/// <summary>
/// What a couple animation's placement is asked each time the couple lies together (<see cref="CoupleAnimation.Place"/>): the bed, its frame,
/// both partners by role, and which clips the loaded game has.
/// </summary>
/// <param name="Building">The bed's BUILDING string id.</param>
/// <param name="Frame">The bed's mattress frame; null when none is registered.</param>
/// <param name="Sire">The partner in the siring role (<see cref="Conception.BirthClipFirst"/>).</param>
/// <param name="Birth">The partner in the birthing role.</param>
/// <param name="HasClip">Whether the loaded game has a clip of that name.</param>
public sealed record CouplePlacement(string Building, BedFrame? Frame, PlacedPartner Sire, PlacedPartner Birth, Func<string, bool> HasClip);

/// <summary>
/// The two clips a placement chose: one for the siring partner, one for the birthing partner.
/// </summary>
public sealed record CouplePlay(string SireClip, string BirthClip);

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
    public static (CouplePlay? Play, string? Why) Resolve(CoupleAnimation animation, CouplePlacement placement, bool swapped)
    {
        CouplePlay? play;
        try
        {
            play = animation.Place is { } place ? place(placement) : new CouplePlay(animation.SireClip, animation.BirthClip);
        }
        catch (Exception e)
        {
            return (null, $"its placement failed ({e.GetType().Name})");
        }

        if (play is null) return (null, "not for this bed or pair");
        if (swapped) play = new CouplePlay(play.BirthClip, play.SireClip);
        if (!placement.HasClip(play.SireClip)) return (null, $"clip {play.SireClip} is missing");
        if (!placement.HasClip(play.BirthClip)) return (null, $"clip {play.BirthClip} is missing");

        return (play, null);
    }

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
