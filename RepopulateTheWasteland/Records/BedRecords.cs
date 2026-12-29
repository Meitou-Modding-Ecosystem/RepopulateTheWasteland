using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace RepopulateTheWasteland.Records;

/// <summary>
/// The Double Bed (docs/repopulate-the-wasteland.md "Double bed"): the look the structure import made from <c>Structures/double-bed.glb</c>, with
/// the game Bed's functionality and build cost, room for two (<c>max operators</c> 2) and a use node for each side of the mattress. Couples
/// try for a child only in this bed.
/// </summary>
public static class BedRecords
{
    /// <summary>
    /// How many lie in it at once.
    /// </summary>
    public const int Sleepers = 2;

    /// <summary>
    /// Ground units (0.1 m) each sleeper lies from the bed's middle, across it: the middle of each half of the model's mattress (0.42 m).
    /// </summary>
    public const float SideOffset = 4.2f;

    /// <summary>
    /// Ground units a sleeper lies above the game Bed's node. The Bed's nodes sit at ground height (y 0 in gamedata.base, 3460-otto.mod) and its
    /// sleeping clip lifts the body onto a mattress; this model's mattress lies at about the Bed's height, so no raise (4 units lay sleepers
    /// twice as high as the mattress in game).
    /// </summary>
    public const float LieRaise = 0;

    /// <summary>
    /// The Double Bed and the change to <c>_Default Start</c> that unlocks it; none when the data lacks the look (tests and tools that read
    /// the game without the deployed mod) or the game Bed.
    /// </summary>
    public static IReadOnlyList<FcsRecord> Build(GameDatabase game)
    {
        if (game.Find(Ids.DoubleBedLook) is not { Type: FcsRecordType.Building } look || GameBed(game) is not { } bed) return [];

        return [DoubleBed(look, bed), Unlock(Ids.DoubleBed)];
    }

    /// <summary>
    /// The Double Bed's mattress frame (docs/depending-on-repopulate-the-wasteland.md "Bed frames"): centred between its two use nodes, at their
    /// height (SurfaceCentre gives the mattress top separately), the pillows toward -X (its sleepers lie with their heads at -X); null without the bed
    /// or its nodes.
    /// </summary>
    public static Families.BedFrame? Frame(GameDatabase game)
    {
        if (game.Find(Ids.DoubleBed) is not { } bed) return null;

        var nodes = bed.Instances.Values.Where(i => i.Target == Ids.UseNode).Select(i => i.Position).ToArray();
        if (nodes.Length == 0) return null;

        var centre = nodes.Aggregate(System.Numerics.Vector3.Zero, (sum, n) => sum + n) / nodes.Length;
        return new Families.BedFrame(Ids.DoubleBed, centre, -System.Numerics.Vector3.UnitX, System.Numerics.Vector3.UnitY)
        {
            // Keep the historical node origin. Reserve a rectangle inside the model's rounded mattress edges.
            SurfaceCentre = new Vector3(0, 6, 0),
            WidthMetres = 1.68f,
            LengthMetres = 2f,
        };
    }

    /// <summary>
    /// The game Bed by id, else the first BUILDING named Bed with a use node; null without.
    /// </summary>
    internal static GameRecord? GameBed(GameDatabase game) =>
        game.Find(Ids.GameBed) is { Type: FcsRecordType.Building } byId
            ? byId
            : game.OfType(FcsRecordType.Building)
                .Where(r => r.Name == Ids.GameBedName && r.Instances.Values.Any(i => i.Target == Ids.UseNode))
                .OrderBy(r => r.StringId, StringComparer.Ordinal)
                .FirstOrDefault();

    /// <summary>
    /// The look's fields and parts with the Bed's work and cost, room for two and two use nodes.
    /// </summary>
    static FcsRecord DoubleBed(GameRecord look, GameRecord bed)
    {
        var record = Copy(look, Ids.DoubleBed, ModText.Get("Double Bed"));
        CopyLinks(bed, record, "functionality");
        CopyLinks(bed, record, "construction");
        if (bed.Ints.TryGetValue("build materials", out int bulk)) record.Ints["build materials"] = bulk;
        if (bed.Floats.TryGetValue("output rate", out float rate)) record.Floats["output rate"] = rate;

        record.Ints["max operators"] = Sleepers;
        record.Bools[Families.BedKeys.DoubleBed] = true;
        record.Strings["building category"] = look.GetString("building category") is { Length: > 0 } c ? c : "INTERIOR";
        record.Strings["Description"] = ModText.Get("A wide bed for two. Couples who share it may start a family.");
        AddNodes(bed, record);
        return record;
    }

    /// <summary>
    /// Two use nodes from the game Bed's node on its -Z side (the side whose sleeper lies with its head at -X, as the model lies), scaled as the
    /// Bed scales it, raised by <see cref="LieRaise"/> and moved <see cref="SideOffset"/> to each side across the bed.
    /// </summary>
    static void AddNodes(GameRecord bed, FcsRecord record)
    {
        var node = bed.Instances.Values
            .Where(i => i.Target == Ids.UseNode && !i.IsCleared)
            .OrderBy(i => i.Position.Z)
            .FirstOrDefault();
        if (node is null) return;

        float own = record.Floats.GetValueOrDefault("scale", 1);
        var at = node.Position * (bed.GetFloat("scale", 1) / own) + new Vector3(0, LieRaise, 0) / own;
        foreach (var (id, side) in (ReadOnlySpan<(string, float)>)[("usenodeleft", -1f), ("usenoderight", 1f)])
        {
            var spot = at + new Vector3(0, 0, side * SideOffset / own);
            record.Instances.Add(new FcsInstance { Id = id, Target = Ids.UseNode, Position = spot, Rotation = node.Rotation });
        }
    }

    /// <summary>
    /// The change to <c>_Default Start</c> that lists <paramref name="buildings"/> in its <c>enable buildings</c>, so they are known from the start
    /// (a data change adds its references to the record's, so each building's unlock stands on its own).
    /// </summary>
    internal static FcsRecord Unlock(params string[] buildings)
    {
        var record = new FcsRecord { StringId = Ids.DefaultStart, Flags = 0x11, RecordType = FcsRecordType.Research };
        record.References["enable buildings"] = [.. buildings.Select(b => new FcsReference(b, 0, 0, 0))];
        return record;
    }

    /// <summary>
    /// A new record under <paramref name="id"/> with every field and link of <paramref name="model"/>.
    /// </summary>
    internal static FcsRecord Copy(GameRecord model, string id, string name)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = name, RecordType = model.Type };
        foreach (var (key, value) in model.Bools) record.Bools[key] = value;
        foreach (var (key, value) in model.Floats) record.Floats[key] = value;
        foreach (var (key, value) in model.Ints) record.Ints[key] = value;
        foreach (var (key, value) in model.Vector3S) record.Vector3S[key] = value;
        foreach (var (key, value) in model.Vector4S) record.Vector4S[key] = value;
        foreach (var (key, value) in model.Strings) record.Strings[key] = value;
        foreach (var (key, value) in model.Filenames) record.Filenames[key] = value;
        foreach (string list in model.ReferenceLists) CopyLinks(model, record, list);
        return record;
    }

    /// <summary>
    /// Sets <paramref name="list"/> of <paramref name="record"/> to a copy of <paramref name="from"/>'s links in that list.
    /// </summary>
    internal static void CopyLinks(GameRecord from, FcsRecord record, string list) =>
        record.References[list] = [.. from.GetReferences(list).Select(l => new FcsReference(l.TargetStringId, l.Values.Value0, l.Values.Value1, l.Values.Value2))];
}
