using System.Numerics;
using Meitou.Data;
using Meitou.Modding;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// Draws the baby lying in each crib that holds one (docs/repopulate-the-wasteland.md "Babies"): the Baby item's mesh (the Bread's for now) on
/// the crib's mattress. Display only: called from the mod's frame on the host thread, reading only the nursery's published <see cref="NurseryView"/>.
/// </summary>
public sealed class CribDrawing(Func<FamilySystem?> system, string? mesh)
{
    /// <summary>
    /// Where the baby lies in the crib's own space, in game units: on the middle of the mattress. <c>Structures/crib.glb</c> is 0.906 model
    /// units tall, its mattress top at 0.458 above its lowest point, and it is scaled to 1.1 m (11 units), so the mattress lies 5.56 units up.
    /// </summary>
    public static readonly Vector3 Rest = new(0, 5.6f, 0);

    /// <summary>
    /// The mesh a Baby item is drawn with: its record's ground mesh, else its mesh; null when the data has neither.
    /// </summary>
    public static string? MeshOf(GameDatabase data) =>
        data.Find(Ids.Newborn) is not { } baby ? null
            : baby.GetPath("ground mesh") is { Length: > 0 } ground ? ground
            : baby.GetPath("mesh") is { Length: > 0 } plain ? plain
            : null;

    /// <summary>
    /// Draws this frame's babies in their cribs, but not in a crib on a floor above the one the interior view shows; a crib emptied or hidden
    /// since the last frame is no longer drawn (a key not drawn in a frame is gone).
    /// </summary>
    public void Draw(ModFrame frame, ModMeshes meshes)
    {
        if (mesh is null || system()?.Nursery.View is not { } view) return;

        foreach (var (site, crib) in view.Cribs)
        {
            if (Hidden(frame.InteriorAt(crib.At + Lift), frame.ShownFloors)) continue;

            meshes.Draw("crib-baby/" + site, [new ModMesh(mesh, Transform(crib))]);
        }
    }

    /// <summary>
    /// How far above a crib's base its floor is looked up: a little over the floor, so the point lies inside the storey the crib stands on.
    /// </summary>
    static readonly Vector3 Lift = new(0, 1, 0);

    /// <summary>
    /// Whether a crib at <paramref name="inside"/> (null: outdoors) is hidden: its building is in the interior view showing a lower floor.
    /// </summary>
    public static bool Hidden(ModInterior? inside, IReadOnlyDictionary<string, int> shown) =>
        inside is not null && shown.TryGetValue(inside.Building, out int floor) && inside.Floor > floor;

    /// <summary>
    /// The baby's world transform in <paramref name="crib"/>: turned with the crib and laid at <see cref="Rest"/>.
    /// </summary>
    public static Matrix4x4 Transform(CribView crib) =>
        Matrix4x4.CreateFromQuaternion(crib.Turn) * Matrix4x4.CreateTranslation(crib.At + Vector3.Transform(Rest, crib.Turn));
}
