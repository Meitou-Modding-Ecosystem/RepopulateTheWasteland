using System.Numerics;
using Meitou.Data;
using Meitou.Modding;
using RepopulateTheWasteland.Families;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Ui;

/// <summary>
/// Draws the baby lying in each crib that holds one (docs/repopulate-the-wasteland.md "Babies"): the mesh of the Baby item in that crib (its
/// look) on the crib's mattress. Display only: called from the mod's frame on the host thread, reading only the nursery's published <see cref="NurseryView"/>.
/// </summary>
public sealed class CribDrawing(Func<FamilySystem?> system, IReadOnlyDictionary<string, string> meshes)
{
    /// <summary>
    /// Where the baby lies in a crib of <paramref name="record"/>'s own space, in game units: on the middle of its mattress, as high as
    /// <see cref="Ids.Cribs"/> has it for that look (the plain crib's for a record not listed).
    /// </summary>
    public static Vector3 Rest(string record) =>
        new(0, Ids.Cribs.FirstOrDefault(c => c.Crib == record, Ids.Cribs[0]).Mattress, 0);

    /// <summary>
    /// The mesh each look of the Baby item is drawn with, by record: its ground mesh, else its mesh; a look whose record has neither is left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> MeshesOf(GameDatabase data)
    {
        var meshes = new Dictionary<string, string>();
        foreach (var (item, _, _, _) in Ids.Newborns)
        {
            if (data.Find(item) is not { } baby) continue;

            string mesh = baby.GetPath("ground mesh") is { Length: > 0 } ground ? ground : baby.GetPath("mesh");
            if (mesh.Length > 0) meshes[item] = mesh;
        }

        return meshes;
    }

    /// <summary>
    /// Draws this frame's babies in their cribs, but not in a crib on a floor above the one the interior view shows; a crib emptied or hidden
    /// since the last frame is no longer drawn (a key not drawn in a frame is gone).
    /// </summary>
    public void Draw(ModFrame frame, ModMeshes drawn)
    {
        if (meshes.Count == 0 || system()?.Nursery.View is not { } view) return;

        foreach (var (site, crib) in view.Cribs)
        {
            if (Hidden(frame.InteriorAt(crib.At + Lift), frame.ShownFloors) || !meshes.TryGetValue(crib.Item, out string? mesh)) continue;

            drawn.Draw("crib-baby/" + site, [new ModMesh(mesh, Transform(crib))]);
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
    /// The baby's world transform in <paramref name="crib"/>: turned with the crib and laid at its look's <see cref="Rest"/>.
    /// </summary>
    public static Matrix4x4 Transform(CribView crib) =>
        Matrix4x4.CreateFromQuaternion(crib.Turn) * Matrix4x4.CreateTranslation(crib.At + Vector3.Transform(Rest(crib.Record), crib.Turn));
}
