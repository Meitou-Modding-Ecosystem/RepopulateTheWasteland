"""Copies named clips out of an Ogre .skeleton file into a new one under new names.

Usage: python3 -I copy-clips.py <source.skeleton> <out.skeleton> <old>=<new> [<old>=<new> ...]

Keeps the source's header, bones, bone parents and blend mode byte for byte; writes only the listed animations, renamed. Animation links
are dropped. Serializer versions 1.80 and 1.10 (what Kenshi and Kenshi Animations ship).
"""
import struct
import sys

HEADER, BLEND_MODE, BONE, BONE_PARENT, ANIMATION, ANIMATION_LINK = 0x1000, 0x1010, 0x2000, 0x3000, 0x4000, 0x5000
CHUNK = 6  # u16 id + u32 length
BONE_WITHOUT_SCALE = CHUNK + 2 + 12 + 16


def string_end(data, at):
    return data.index(b"\n", at)


def copy(source, wanted):
    data = open(source, "rb").read()
    (head,) = struct.unpack_from("<H", data, 0)
    if head != HEADER:
        raise SystemExit(f"{source}: not an Ogre skeleton")
    at = string_end(data, 2) + 1
    if data[2:at - 1] not in (b"[Serializer_v1.80]", b"[Serializer_v1.10]"):
        raise SystemExit(f"{source}: unsupported version {data[2:at - 1]!r}")

    kept = [data[:at]]
    found = {}
    while at < len(data):
        start = at
        cid, length = struct.unpack_from("<HI", data, at)
        at += CHUNK
        if cid == BONE:
            at = string_end(data, at) + 1 + 2 + 12 + 16 + (12 if length > BONE_WITHOUT_SCALE else 0)
            kept.append(data[start:at])
        elif cid == BONE_PARENT:
            at += 4
            kept.append(data[start:at])
        elif cid == BLEND_MODE:
            at += 2
            kept.append(data[start:at])
        elif cid == ANIMATION:
            end = start + length
            name_end = string_end(data, at)
            name = data[at:name_end].decode("utf-8")
            if name in wanted:
                found[name] = rename(data[start:end], name_end - start, wanted[name])
            at = end
        elif cid == ANIMATION_LINK:
            at = string_end(data, at) + 1 + 4
        else:
            raise SystemExit(f"{source}: unexpected chunk 0x{cid:04X} at {start}")

    missing = [n for n in wanted if n not in found]
    if missing:
        raise SystemExit(f"{source}: no clip {', '.join(missing)}")
    return b"".join(kept + [found[n] for n in wanted])


def rename(chunk, name_end, new):
    """The animation chunk with its name replaced and its length fixed."""
    body = new.encode("utf-8") + chunk[name_end:]
    return struct.pack("<HI", ANIMATION, CHUNK + len(body)) + body


def main(argv):
    if len(argv) < 4:
        raise SystemExit(__doc__)
    wanted = dict(pair.split("=", 1) for pair in argv[3:])
    out = copy(argv[1], wanted)
    with open(argv[2], "wb") as f:
        f.write(out)
    print(f"{argv[2]}: {len(wanted)} clips, {len(out)} bytes")


if __name__ == "__main__":
    main(sys.argv)
