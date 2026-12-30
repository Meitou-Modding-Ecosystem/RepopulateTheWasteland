"""Adds clips that hold a pose and breathe to an Ogre .skeleton file.

Usage: python3 -I pose-clips.py <pose.json> <in.skeleton> <out.skeleton> <figure>=<clip>[@dx,dy,dz][~phase] [...]

The pose file (tools/spooning-pose.json) holds each figure's posed bones in Ogre terms: per bone its rotation (w, x, y, z) and position relative
to its parent, the root bone's relative to the frame the figures share (units of 0.1 m, Y up). Each clip holds its figure's pose for one
breath (BREATH seconds, looped): every bone keeps the pose's rotation on the target skeleton's own bone lengths, the root keeps its place
(moved by @dx,dy,dz, in the shared frame's axes), a bone the pose lacks keeps its bind pose, and only the spine, collarbones and neck move (BREATHING). ~phase starts the breath that
many seconds in, so two partners don't breathe in step. Keeps the input's bones and clips byte for byte; refuses a clip name it already has.
Serializer versions 1.80 and 1.10 (what Kenshi and Kenshi Animations ship).
"""
import json
import math
import struct
import sys

HEADER, BLEND_MODE, BONE, BONE_PARENT, ANIMATION, ANIMATION_LINK = 0x1000, 0x1010, 0x2000, 0x3000, 0x4000, 0x5000
TRACK, KEY_FRAME = 0x4100, 0x4110
CHUNK = 6  # u16 id + u32 length
BONE_WITHOUT_SCALE = CHUNK + 2 + 12 + 16

BREATH = 4.0
"""Seconds per breath: about 15 a minute, a sleeping adult's pace."""

STEPS = 32
"""Keys per breath."""

BREATHING = {
    "Bip01 Spine": ("arch", 0.3),
    "Bip01 Spine1": ("arch", 0.45),
    "Bip01 Spine2": ("arch", 0.45),
    "Bip01 L Clavicle": ("lift", 1.0),
    "Bip01 R Clavicle": ("lift", 1.0),
    "Bip01 Neck": ("arch", -0.8),
}
"""Degrees each bone turns at the top of a breath: "arch" bends the back (the chest rises, the neck takes most of it back so the head stays
nearly still), "lift" raises a collarbone toward the head."""


def qmul(a, b):
    """Hamilton product of (w, x, y, z) quaternions: b first, then a."""
    aw, ax, ay, az = a
    bw, bx, by, bz = b
    return (aw * bw - ax * bx - ay * by - az * bz, aw * bx + ax * bw + ay * bz - az * by,
            aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw)


def qinv(q):
    n = sum(c * c for c in q)
    return (q[0] / n, -q[1] / n, -q[2] / n, -q[3] / n)


def qrot(q, v):
    """v turned by q."""
    _, x, y, z = qmul(qmul(q, (0.0, *v)), qinv(q))
    return (x, y, z)


def axis_angle(axis, degrees):
    half = math.radians(degrees) / 2
    s = math.sin(half)
    return (math.cos(half), axis[0] * s, axis[1] * s, axis[2] * s)


def add(a, b):
    return tuple(a[i] + b[i] for i in range(3))


def sub(a, b):
    return tuple(a[i] - b[i] for i in range(3))


def dot(a, b):
    return sum(a[i] * b[i] for i in range(3))


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def unit(v):
    n = math.sqrt(dot(v, v))
    return tuple(c / n for c in v)


#region Reading the skeleton

def read(source):
    """(header and bone chunks, clip names, {handle: (name, bind position, bind rotation)}, {child: parent}) of an Ogre skeleton."""
    data = open(source, "rb").read()
    (head,) = struct.unpack_from("<H", data, 0)
    if head != HEADER:
        raise SystemExit(f"{source}: not an Ogre skeleton")
    at = data.index(b"\n", 2) + 1
    if data[2:at - 1] not in (b"[Serializer_v1.80]", b"[Serializer_v1.10]"):
        raise SystemExit(f"{source}: unsupported version {data[2:at - 1]!r}")

    names, bones, parents = [], {}, {}
    while at < len(data):
        start = at
        cid, length = struct.unpack_from("<HI", data, at)
        at += CHUNK
        if cid == BONE:
            name_end = data.index(b"\n", at)
            (handle,) = struct.unpack_from("<H", data, name_end + 1)
            p = struct.unpack_from("<3f4f", data, name_end + 3)
            # Ogre's serializer stores quaternions as x, y, z, w.
            bones[handle] = (data[at:name_end].decode("utf-8"), p[:3], (p[6], p[3], p[4], p[5]))
            at = name_end + 1 + 2 + 12 + 16 + (12 if length > BONE_WITHOUT_SCALE else 0)
        elif cid == BONE_PARENT:
            child, parent = struct.unpack_from("<HH", data, at)
            parents[child] = parent
            at += 4
        elif cid == BLEND_MODE:
            at += 2
        elif cid == ANIMATION:
            names.append(data[at:data.index(b"\n", at)].decode("utf-8"))
            at = start + length
        elif cid == ANIMATION_LINK:
            at = data.index(b"\n", at) + 1 + 4
        else:
            raise SystemExit(f"{source}: unexpected chunk 0x{cid:04X} at {start}")
    return data, names, bones, parents

#endregion

#region Breathing

def world(pose, parents_by_name):
    """Each posed bone's (rotation, position) in the shared frame."""
    placed = {}

    def place(name):
        if name in placed:
            return placed[name]
        rot, pos = pose[name]
        parent = parents_by_name.get(name)
        if parent is None:
            placed[name] = (rot, pos)
        else:
            prot, ppos = place(parent)
            placed[name] = (qmul(prot, rot), add(ppos, qrot(prot, pos)))
        return placed[name]

    for name in pose:
        place(name)
    return placed


def breath_axes(pose, parents_by_name):
    """{bone: axis in the bone's own frame, degrees} for the BREATHING bones the pose has, turning the right way for its body."""
    placed = world(pose, parents_by_name)
    side = unit(sub(placed["Bip01 R Clavicle"][1], placed["Bip01 L Clavicle"][1]))
    up = unit(sub(placed["Bip01 Neck"][1], placed["Bip01 Spine"][1]))
    front = unit(cross(up, side))
    axes = {}
    for name, (kind, degrees) in BREATHING.items():
        if name not in placed:
            continue
        rot, pos = placed[name]
        if kind == "arch":
            # A positive turn about +side swings up toward side x up; the back arches when the chest's up swings toward its back.
            sign = 1 if dot(cross(side, up), front) < 0 else -1
            turn = tuple(c * sign for c in side)
        else:
            child = next(n for n, p in parents_by_name.items() if p == name)
            along = unit(sub(placed[child][1], pos))
            turn = unit(cross(along, up))
        axes[name] = (qrot(qinv(rot), turn), degrees)
    return axes


def breathing(t, phase):
    """How far into a breath at t seconds: 0 breathed out, 1 at the top, smooth both ways."""
    return (1 - math.cos(2 * math.pi * (t + phase) / BREATH)) / 2

#endregion

#region Writing clips

def clip(name, pose, offset, phase, bones, parents):
    """An animation chunk holding the pose on these bones for one breath."""
    parents_by_name = {bones[c][0]: bones[p][0] for c, p in parents.items()}
    axes = breath_axes(pose, parents_by_name)
    tracks = []
    for handle in sorted(bones):
        bone, bind_pos, bind_rot = bones[handle]
        root = handle not in parents
        if root and bone not in pose:
            raise SystemExit(f"the pose has no root bone {bone}")
        # A bone the posed skeleton lacks (the male jaw) keeps its bind pose.
        rot, pos = pose.get(bone, (bind_rot, bind_pos))
        keys = []
        for step in range(STEPS + 1):
            t = BREATH * step / STEPS
            turned = rot
            if bone in axes:
                axis, degrees = axes[bone]
                turned = qmul(rot, axis_angle(axis, degrees * breathing(t, phase)))
            # The bone's rotation in its parent is bind * key and its place bind + key; other bones keep the skeleton's own lengths.
            key = qmul(qinv(bind_rot), turned)
            move = sub(add(pos, offset), bind_pos) if root else (0.0, 0.0, 0.0)
            body = struct.pack("<f4f3f", t, key[1], key[2], key[3], key[0], *move)
            keys.append(struct.pack("<HI", KEY_FRAME, CHUNK + len(body)) + body)
        body = struct.pack("<H", handle) + b"".join(keys)
        tracks.append(struct.pack("<HI", TRACK, CHUNK + len(body)) + body)
    body = name.encode("utf-8") + b"\n" + struct.pack("<f", BREATH) + b"".join(tracks)
    return struct.pack("<HI", ANIMATION, CHUNK + len(body)) + body


def load_pose(path):
    """{figure: {bone: (rotation, position)}} from the pose file."""
    figures = json.load(open(path, encoding="utf-8"))["figures"]
    return {
        figure: {bone: (tuple(v["rotation"]), tuple(v["position"])) for bone, v in body["bones"].items()}
        for figure, body in figures.items()
    }


def parse(spec):
    """figure=clip[@dx,dy,dz][~phase] as (figure, clip, offset, phase)."""
    figure, rest = spec.split("=", 1)
    rest, _, phase = rest.partition("~")
    name, _, at = rest.partition("@")
    offset = tuple(float(v) for v in at.split(",")) if at else (0.0, 0.0, 0.0)
    if len(offset) != 3:
        raise SystemExit(f"{spec}: the offset needs three numbers")
    return figure, name, offset, float(phase) if phase else 0.0


def main(argv):
    if len(argv) < 5:
        raise SystemExit(__doc__)
    poses = load_pose(argv[1])
    data, names, bones, parents = read(argv[2])
    out = [data]
    for figure, name, offset, phase in (parse(spec) for spec in argv[4:]):
        if figure not in poses:
            raise SystemExit(f"{argv[1]}: no figure {figure}")
        if name in names:
            raise SystemExit(f"{argv[2]}: already has a clip {name}")
        names.append(name)
        out.append(clip(name, poses[figure], offset, phase, bones, parents))
    with open(argv[3], "wb") as f:
        f.write(b"".join(out))
    print(f"{argv[3]}: {len(argv) - 4} posed clips")

#endregion


if __name__ == "__main__":
    main(sys.argv)
