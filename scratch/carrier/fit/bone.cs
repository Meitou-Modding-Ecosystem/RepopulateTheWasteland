#:project ../../../engine/src/Meitou.Data/Meitou.Data.csproj
// Prints a bone's bind pose in model space (game units) from a .skeleton: position and orientation (x, y, z, w), chained from the root.
using System.Numerics;
using Meitou.Data.Ogre;

foreach (var path in args[1..])
{
    var sk = OgreSkeletonReader.Read(File.ReadAllBytes(path));
    var bone = sk.Bones.First(b => b.Name == args[0]);
    var (pos, rot, scaled) = World(sk, bone);
    Console.WriteLine($"{Path.GetFileName(path)} {args[0]} pos {pos.X:F6} {pos.Y:F6} {pos.Z:F6} rot {rot.X:F6} {rot.Y:F6} {rot.Z:F6} {rot.W:F6} scaled {scaled}");
}

static (Vector3 Pos, Quaternion Rot, bool Scaled) World(OgreSkeleton sk, OgreBone b)
{
    if (b.Parent is not { } p) return (b.Position, b.Orientation, b.HasScale);
    var (pp, pr, ps) = World(sk, sk.FindBone(p)!);
    return (pp + Vector3.Transform(b.Position, pr), Quaternion.Normalize(pr * b.Orientation), ps || b.HasScale);
}
