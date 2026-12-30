using System.Numerics;
using Meitou.Simulation;
using RepopulateTheWasteland.Records;

namespace RepopulateTheWasteland.Families;

/// <summary>
/// The baby in a worn Baby Carrier (docs/repopulate-the-wasteland.md "Babies"): whoever wears a carrier holding a Baby item shows that baby's
/// own look in the basket on their back, the held mesh of its look (<see cref="Ids.HeldMesh"/>) hung on the upper spine where the carrier's
/// Blender file seats its baby (<see cref="Offset"/>, <see cref="Turn"/>). An empty carrier shows none, and neither does one whose baby the
/// wearer rocks in their arms (<see cref="Cradling"/>). Display only and not saved: it is found again at the first family check.
/// </summary>
public sealed class CarrierBaby
{
    /// <summary>
    /// The baby's bone mesh: its key among the character's, and the bone it hangs on (the carrier is bound to it alone).
    /// </summary>
    public const string Key = "rtw.carrier", Bone = "Bip01 Spine2";

    /// <summary>
    /// Where the held mesh's origin (the middle of its base) sits in the bone's frame, in game units, and how it is turned there: fitted so
    /// the held mesh's middle lies on the middle of the ninja baby in the carrier's Blender file, facing as it does (backwards, upright). The same for women: the carrier's female mesh keeps its place on her own spine, so the
    /// baby stays in her basket.
    /// </summary>
    public static readonly Vector3 Offset = new(-0.538f, 0.046f, 2.565f);

    /// <summary>
    /// How the held mesh is turned in the bone's frame (see <see cref="Offset"/>).
    /// </summary>
    public static readonly Quaternion Turn = Quaternion.Normalize(new(-0.08609f, 0.08609f, -0.70185f, 0.70185f));

    /// <summary>
    /// The held mesh each wearer's carrier shows by the last family check.
    /// </summary>
    readonly Dictionary<CharacterId, string> _wanted = [];

    /// <summary>
    /// The held mesh each wearer shows now.
    /// </summary>
    readonly Dictionary<CharacterId, string> _shown = [];

    /// <summary>
    /// The held mesh each wearer shows now, by character.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, string> Shown => _shown;

    /// <summary>
    /// Finds who wears a carrier with a baby in it (the family check).
    /// </summary>
    public void Refresh(World world)
    {
        _wanted.Clear();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s)?.Inventory is not { } inventory) continue;
            if (inventory.Backpack is not { } pack || Mesh(pack.Record, pack.Contents?.All().Select(i => i.Record)) is not { } mesh) continue;

            _wanted[table.IdOf(s)] = mesh;
        }
    }

    /// <summary>
    /// The held mesh a worn backpack shows: its baby's when it is a Baby Carrier with a Baby item in it, else none.
    /// </summary>
    public static string? Mesh(string? backpack, IEnumerable<string>? contents) =>
        backpack == Ids.BabyCarrier && contents?.FirstOrDefault(Babies.Holds) is { } baby ? Ids.HeldMesh(baby) : null;

    /// <summary>
    /// Shows or hides each wearer's baby on a tick: shown while the carrier holds one and the wearer isn't rocking a baby in their arms.
    /// </summary>
    public void Step(World world, IReadOnlyDictionary<CharacterId, Cradling.Cradle> cradles)
    {
        if (_wanted.Count == 0 && _shown.Count == 0) return;

        foreach (var who in _wanted.Keys.Union(_shown.Keys).ToArray())
        {
            string? mesh = Showing(_wanted.GetValueOrDefault(who), cradles.GetValueOrDefault(who));
            if (mesh == _shown.GetValueOrDefault(who)) continue;

            Apply(world, who, mesh);
        }
    }

    /// <summary>
    /// What a wearer shows: the carrier's baby (<paramref name="wanted"/>, null for none) unless a baby is in their arms in
    /// <paramref name="cradle"/>.
    /// </summary>
    public static string? Showing(string? wanted, Cradling.Cradle? cradle) => cradle is { Phase: Cradling.Phase.Hold } ? null : wanted;

    /// <summary>
    /// Hangs <paramref name="mesh"/> on the wearer's spine, or takes it off (null).
    /// </summary>
    void Apply(World world, CharacterId who, string? mesh)
    {
        if (mesh is null) _shown.Remove(who);
        else _shown[who] = mesh;
        if (!world.Characters.TryResolveNext(who, out int slot) || world.Characters.Cold(slot) is not { } cold) return;

        if (mesh is null) cold.RemoveBoneMesh(Key);
        else cold.SetBoneMesh(new BoneMesh(Key, mesh, Bone, Offset, Turn));
    }
}
