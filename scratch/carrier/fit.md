# The ninja baby in the carrier: BoneMesh fit on Bip01 Spine2

The fit puts RTW's held ninja baby mesh where the ninja baby sits in the carrier file. The held mesh is `ItemModels/baby-ninja.glb` as StructureImport's held import makes it: unturned, 0.43 m along its longest side, centred, its base at y = 0. It is fitted the same way as the cradling baby (`Families/Cradling.cs` `Offset` / `Turn`).

## Result

```csharp
public const string Bone = "Bip01 Spine2";
public static readonly Vector3 Offset = new(-0.538f, 0.046f, 2.565f);
public static readonly Quaternion Turn = Quaternion.Normalize(new(-0.08609f, 0.08609f, -0.70185f, 0.70185f));
```

Use these numbers on **both skeletons** (reasons below). The baby sits upright in the basket, facing backwards, as in the file.

## How

1. **The bone.** `fit/bone.cs` reads `Bip01 Spine2`'s bind pose from the game's `male_skeleton.skeleton` with `OgreSkeletonReader`, chaining from the root. It gives position (-0.044616, 13.071565, -0.822700) and orientation xyzw (-0.705821, -0.705821, 0.042621, -0.042619), with no scale. That position is the Blender rest head (-0.00446, 0.08227, 1.30716) m under Ogre = 10 x (bx, bz, -by). The axis mapping holds.
2. **The held mesh.** `fit/fit.py` reads the glb's vertices in glTF space (node transforms applied) and scales them by 4.6006 so the longest side is 4.3 units. It then centres X and Z and puts the base at y = 0, as `Importer.WriteHeld` / `MeshMath.Place` do. Its size is 1.99 x 4.30 x 1.68 units.
3. **Matching.** The carrier file's baby is the same model: all 1779 vertices match by UV. The best similarity transform from the held mesh onto it has scale 1.1279 and residual below 1e-6 units, so the turn is exact.
4. **Placement.** The turn is that similarity's rotation, without its scale. The held mesh's box centre goes where the similarity puts it: (0.0012, 14.3625, -3.0393) in Ogre model space. That's the centre of the carrier baby's own box. Its axis-aligned world box centre is (0.0012, 14.3831, -3.0297): the baby leans a little, so the two differ by about 2 mm.
5. **Into the bone's frame.** `Offset = conj(q_bone) (T - p_bone)` and `Turn = conj(q_bone) R`. This assumes the BoneMesh places a vertex `v` at `p_bone + q_bone (Offset + Turn v)` in model space.

## Check: held mesh corners in Blender world (metres, rest)

The 8 corners of the held mesh's box, through Offset and Turn on the male Spine2 and back to Blender world:

| | min | max | centre |
|---|---|---|---|
| held mesh (0.43 m), placed | (-0.0995, 0.1943, 1.2126) | (0.0997, 0.4136, 1.6599) | (0.0001, 0.3039, 1.4362) |
| carrier file's baby (0.479 m) | (-0.1122, 0.1974, 1.1989) | (0.1124, 0.4086, 1.6777) | (0.0001, 0.3030, 1.4383) |

The centres agree within about 2 mm. The held box is smaller because it's 0.43 m against 0.479 m. The corners are at the same tilt as the file's baby: the long side runs up and slightly towards the man's back. Every corner is in `fit/fit.json`.

## The woman's skeleton

The woman's `Bip01 Spine2` **does differ**. Its position is (-0.043577, 13.091582, -0.329639), about 0.49 units (5 cm) further forward. Its orientation is (-0.707107, -0.707107, -0.000123, 0.000123), about 4.9° less tilted.

That doesn't change the numbers. ArmourImport keeps the rigid carrier where it is in Spine2's frame: `fit/female.cs` puts both carrier meshes' vertices into each skeleton's Spine2 frame. They agree to 0.03 units on average, and 0.10 units mean distance. So on a woman the basket moves with her Spine2, and the **same Offset and Turn** keep the baby in it.

A fit to the same place in model space as on the man would leave the baby about 5 cm out of the basket. For the record, that fit is Offset (-0.864, 0.045, 2.974), Turn (-0.04351, 0.04351, -0.70577, 0.70577). It's in `fit/fit.json` under "female"; don't use it.

## Files

- `fit/fit.py`: the fit (Blender 5.0). Usage: `blender -b <carrier .blend> --python fit.py -- <baby-ninja.glb> <out.json> <name> <px,py,pz> <qx,qy,qz,qw> ...`
- `fit/bone.cs`: a bone's bind pose from a `.skeleton`, using `dotnet run bone.cs -- "Bip01 Spine2" <male_skeleton.skeleton> <female_skeleton.skeleton>`
- `fit/female.cs`: the carrier's male and female meshes compared in Spine2's frame
- `fit/fit.json`: every number above
