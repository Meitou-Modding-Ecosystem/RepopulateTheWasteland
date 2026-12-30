# Fits RTW's held ninja baby mesh (ItemModels/baby-ninja.glb, as StructureImport's "held" import makes it) onto the ninja baby in the carrier
# file, and gives the BoneMesh Offset and Rotation on Bip01 Spine2.
#   blender -b carrier.blend --python fit.py -- <baby-ninja.glb> <out.json> <bone px,py,pz> <bone qx,qy,qz,qw> [<name> <px,py,pz> <qx,qy,qz,qw>...]
# Bone poses: model space at bind pose, game units, from OgreSkeletonReader (bone.cs). Ogre model space = 10 x (bx, bz, -by) of Blender world.
import bpy, sys, json
import numpy as np
from mathutils import Matrix, Quaternion, Vector
a = sys.argv[sys.argv.index('--') + 1:]
glb, out = a[0], a[1]
bones = [(a[i], [float(x) for x in a[i + 1].split(',')], [float(x) for x in a[i + 2].split(',')]) for i in range(2, len(a), 3)]
HELD = 0.43

def ogre(p): return np.array([10 * p[0], 10 * p[2], -10 * p[1]])          # Blender world (m) -> Ogre model (units)
def blender(o): return np.array([o[0] / 10, -o[2] / 10, o[1] / 10])

# the carrier's baby at rest, Ogre model space, with UVs
sk = bpy.data.objects['Skeleton']; sk.data.pose_position = 'REST'; bpy.context.view_layer.update()
tb = bpy.data.objects['knn_000000.001']; ev = tb.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
T = np.array([ogre(tb.matrix_world @ v.co) for v in me.vertices])
tuv = {}
for l in me.loops: tuv.setdefault(l.vertex_index, tuple(np.round(me.uv_layers.active.data[l.index].uv, 4)))
ev.to_mesh_clear()

# the held mesh: glTF space (Y up, metres; Blender's import is (x, -z, y)), node transforms applied, scaled so its longest side is 0.43 m,
# centred on X and Z, its base at y = 0 (StructureImport Importer.WriteHeld, MeshMath.Place); game units
before = set(bpy.data.objects.keys())
bpy.ops.import_scene.gltf(filepath=glb)
new = [bpy.data.objects[n] for n in bpy.data.objects.keys() if n not in before and bpy.data.objects[n].type == 'MESH']
G, guv = [], {}
for o in new:
    m = o.data
    for l in m.loops:
        guv.setdefault((o.name, l.vertex_index), tuple(np.round(m.uv_layers.active.data[l.index].uv, 4)))
    for i, v in enumerate(m.vertices):
        p = o.matrix_world @ v.co; G.append(((o.name, i), np.array([p.x, p.z, -p.y])))
keys = [k for k, _ in G]; G = np.array([g for _, g in G])
lo, hi = G.min(0), G.max(0); s = HELD * 10 / (hi - lo).max()
c = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
H = s * (G - c)
hlo, hhi = H.min(0), H.max(0)

# correspondence by UV, then the best similarity (Umeyama) taking the held mesh onto the carrier's baby
byuv = {}
for k, h in zip(keys, H): byuv.setdefault(guv[k], []).append(h)
P, Q = [], []
for i, t in enumerate(T):
    if tuv.get(i) in byuv: P.append(np.mean(byuv[tuv[i]], 0)); Q.append(t)
P, Q = np.array(P), np.array(Q)
mp, mq = P.mean(0), Q.mean(0); X, Y = P - mp, Q - mq
U, S, Vt = np.linalg.svd(Y.T @ X / len(P)); D = np.eye(3); D[2, 2] = np.sign(np.linalg.det(U @ Vt))
R = U @ D @ Vt; k = np.trace(np.diag(S) @ D) / X.var(0).sum(); t = mq - k * R @ mp
resid = np.sqrt(((k * (R @ P.T).T + t - Q) ** 2).sum(1))

# place: the turn R, the held box's centre on where the similarity puts it (the carrier baby's centre), no scale
hc = (hlo + hhi) / 2
target_c = k * R @ hc + t
tlo, thi = T.min(0), T.max(0)
trans = target_c - R @ hc
qR = Matrix(R.tolist()).to_quaternion()
res = {'held_size_units': (hhi - hlo).round(4).tolist(), 'held_scale': s, 'matched_vertices': len(P), 'of': len(T),
       'similarity_scale': k, 'residual_units_mean_max': [float(resid.mean()), float(resid.max())],
       'target_box_ogre': [tlo.round(4).tolist(), thi.round(4).tolist()], 'target_box_centre_ogre': ((tlo + thi) / 2).round(4).tolist(),
       'held_centre_placed_ogre': target_c.round(4).tolist(),
       'turn_model_xyzw': [qR.x, qR.y, qR.z, qR.w], 'translation_model': trans.round(5).tolist(), 'bones': {}}
corners = np.array([[x, y, z] for x in (hlo[0], hhi[0]) for y in (hlo[1], hhi[1]) for z in (hlo[2], hhi[2])])
for name, bp, bq in bones:
    qb = Quaternion((bq[3], bq[0], bq[1], bq[2])); pb = Vector(bp)
    off = qb.inverted() @ (Vector(trans) - pb)
    turn = qb.inverted() @ qR; turn.normalize()
    if turn.w < 0: turn.negate()
    # check: held corners -> model (pb + qb (off + turn v)) -> Blender world
    wc = np.array([blender(np.array(pb + qb @ (off + turn @ Vector(v)))) for v in corners])
    res['bones'][name] = {'offset': [round(x, 3) for x in off], 'rotation_xyzw': [round(turn.x, 5), round(turn.y, 5), round(turn.z, 5), round(turn.w, 5)],
                          'held_corners_blender_world': wc.round(4).tolist(),
                          'held_corners_box_blender_world': [wc.min(0).round(4).tolist(), wc.max(0).round(4).tolist()],
                          'held_corners_centre_blender_world': ((wc.min(0) + wc.max(0)) / 2).round(4).tolist()}
tw = np.array([blender(x) for x in (tlo, thi)])
res['carrier_baby_box_blender_world'] = [tw.min(0).round(4).tolist(), tw.max(0).round(4).tolist()]
res['carrier_baby_centre_blender_world'] = ((tw.min(0) + tw.max(0)) / 2).round(4).tolist()
json.dump(res, open(out, 'w'), indent=1)
print('FIT', json.dumps({k: res[k] for k in ('matched_vertices', 'of', 'similarity_scale', 'residual_units_mean_max')}))
