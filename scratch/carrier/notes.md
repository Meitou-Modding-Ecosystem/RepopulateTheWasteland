# Baby carrier: model notes

Source: Matthew's `armour-rig.blend` (CRE armour-rig template), worked on a copy. Blender 5.0 (the file does not open in 4.3).

The carrier is a **back basket**, not a front sling. A wicker basket on a frame with two shoulder straps and a hip belt. The baby sits in it, on the wearer's back,
facing backwards (away from the wearer). See `renders/grid-rest.png` and `renders/grid-idle.png`: with the baby, then without, front / side / back.

## 1. Objects

| Object | Type | Parent | What it is |
|---|---|---|---|
| `Skeleton` | armature, 30 bones | none | the man's skeleton (rest = the game's bind pose); action `walk` set, pose position Pose |
| `Body` | mesh, 15504 verts / 5168 tris | Skeleton (object) | the man, Armature modifier + three Mask modifiers (`hidden upper`, `hidden hips`, `hidden regions`), material `skin` (`human_male_body_diffuse.dds`, `human_male_head_diffuse_HI.dds`, external) |
| `knn_000000` | mesh, 2187 verts / 3000 tris | Skeleton (object), no parent bone | **the carrier**: Armature modifier (Skeleton), 30 vertex groups, custom props `fit`, `name`; material `knn_000000` (Image_0/1/2, packed, 1024²) |
| `knn_000000.001` | mesh, 1779 verts / 3000 tris | Skeleton (object), no parent bone | **the ninja baby** (swaddled, black ninja hood): Armature modifier (Skeleton), 30 vertex groups, custom prop `fit`; material `knn_000000.001` (Image_0.001/1.001/2.001, packed, 1024²) |
| `Body.001` | mesh, 42 verts, no material | none | a stray 2 m sphere left over in the file; not part of anything |
| `Node_0` | empty | none | a glTF import root, at (0, 0.149, 1.415); nothing is parented to it |

Actions in the file: A-pose, T-pose, crouch walk, idle_stand_normal, jog, run, sitting chair, walk.

**How they're attached.** Both the carrier and the baby are a **rigid bind on one bone**: every vertex has weight 1.0 on `Bip01 Spine2` and nothing else
(the 29 other groups are empty). Neither uses a parent bone (`parent_type` OBJECT, `parent_bone` empty); they follow Spine2 through the Armature
modifier. So the carrier never bends: it turns with the upper chest.

World bounds at rest (metres, Blender axes: X left/right, -Y the man's front, Z up):

| | min | max | size |
|---|---|---|---|
| carrier | (-0.2246, -0.1421, 1.0521) | (0.2244, 0.4425, 1.7776) | 0.449 x 0.585 x 0.726 |
| baby | (-0.1122, 0.1974, 1.1989) | (0.1124, 0.4086, 1.6777) | 0.225 x 0.211 x 0.479 |

## 2. The ninja baby against Bip01 Spine2, at rest

The baby's object frame is the armature's own (identity object transform, the vertices hold the bind-pose positions). Relative to `Bip01 Spine2`'s rest
frame (`bone.matrix_local`, Blender bone space: Y along the bone):

- object origin: location **(-1.30756, 0.00446, 0.07562)** m, rotation wxyz **(0.468954, 0.529227, 0.529229, 0.468953)**, scale **(1, 1, 1)**
  (the inverse of the bone's rest frame, since the object sits at the armature origin)
- the baby's bounding-box centre in Spine2 space: **(0.15676, 0.00458, 0.20331)** m. Bone X points up (+Z world) and bone Z points backwards (+Y world)
  here, so the centre is about 0.16 m above and 0.20 m behind the Spine2 head
- Spine2 rest head, world: (-0.00446, 0.08227, 1.30716) m; its rest rotation, world wxyz (0.468954, -0.529227, -0.529229, -0.468953)
- world bounding box at rest: (-0.1122, 0.1974, 1.1989) to (0.1124, 0.4086, 1.6777); **height 0.479 m**

Bone space here is Blender's. The game's Ogre bone frame can differ by a fixed axis swap (the same one the cradling baby's numbers went through).

## 3. Export

Fresh CRE beta (436b4f0) with submodules. A second copy of the file had the baby and the stray sphere deleted and the carrier renamed `carrier`,
then:

    blender -b export.blend --python tools\ArmourImport\blender\export.py -- out
    dotnet run --project tools\ArmourImport -c Release -- rtw_baby_carrier out\items 2048 out\carrier.json out\carrier.glb

Textures were already packed. Output: `rtw_baby_carrier_male.mesh` and `_female.mesh` (2187 vertices, 3000 triangles each), `_d.dds`, `_n.dds`.
`rtw_baby_carrier.piece.json` is export.py's piece file (weights all on Bip01 Spine2). `measure.json` has the raw numbers above.

## 4. Renders

`renders/`: Blender workbench renders of the man wearing the carrier, at rest and in idle_stand_normal frame 1, front / side / back, each with the
baby (`with-baby`) and without (`carrier`). The grids put the six of each pose in one row.
