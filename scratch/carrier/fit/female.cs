#:project ../../../engine/src/Meitou.Data/Meitou.Data.csproj
// Where ArmourImport put the carrier on the woman: its male and female meshes' vertices in each skeleton's Bip01 Spine2 frame (bind pose).
// Same vertex order in both; prints how far apart they are in that frame.
using System.Numerics;
using Meitou.Data.Ogre;

string items = args[0], skel = args[1];
var spine = new[] { "male", "female" }.Select(s =>
{
    var sk = OgreSkeletonReader.Read(File.ReadAllBytes(Path.Combine(skel, $"{s}_skeleton", $"{s}_skeleton.skeleton")));
    return World(sk, sk.Bones.First(b => b.Name == "Bip01 Spine2"));
}).ToArray();
var local = new[] { "male", "female" }.Select((s, i) =>
{
    var mesh = OgreMeshReader.Read(File.ReadAllBytes(Path.Combine(items, $"rtw_baby_carrier_{s}.mesh")));
    var data = mesh.SubMeshes[0].UseSharedVertices ? mesh.SharedVertexData! : mesh.SubMeshes[0].VertexData!;
    var inv = Quaternion.Conjugate(spine[i].Rot);
    return data.ReadPositions()!.Select(p => Vector3.Transform(p - spine[i].Pos, inv)).ToArray();
}).ToArray();
var d = local[0].Zip(local[1], (a, b) => (b - a).Length()).ToArray();
var mean = local[0].Zip(local[1], (a, b) => b - a).Aggregate(Vector3.Zero, (s, v) => s + v) / d.Length;
Console.WriteLine($"vertices {d.Length}/{local[1].Length}, in Spine2's frame female - male: mean {mean}, distance mean {d.Average():F3} max {d.Max():F3} units");

static (Vector3 Pos, Quaternion Rot) World(OgreSkeleton sk, OgreBone b)
{
    if (b.Parent is not { } p) return (b.Position, b.Orientation);
    var (pp, pr) = World(sk, sk.FindBone(p)!);
    return (pp + Vector3.Transform(b.Position, pr), Quaternion.Normalize(pr * b.Orientation));
}
