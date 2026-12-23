"""Prune DeepFish3D to the CC0 character + six CC0 base clips before bundling it.

The upstream GLB also contains four dance clips whose choreography is not CC0.
Usage: python Tools/prune_deepfish_glb.py <upstream dafeiyu.glb> <out.glb>
"""
import json
import struct
import sys

KEEP = {"idle", "wave", "nod", "jump", "spin", "tilt"}


def read_glb(path):
    data = open(path, "rb").read()
    magic, version, total = struct.unpack_from("<4sII", data, 0)
    assert magic == b"glTF" and version == 2
    off = 12
    doc = None
    binary = b""
    while off < total:
        n, kind = struct.unpack_from("<I4s", data, off)
        chunk = data[off + 8:off + 8 + n]
        if kind == b"JSON":
            doc = json.loads(chunk)
        elif kind == b"BIN\0":
            binary = chunk
        off += 8 + n + ((4 - n % 4) % 4)
    return doc, binary


def write_glb(path, doc, binary):
    payload = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    payload += b" " * ((4 - len(payload) % 4) % 4)
    binary += b"\0" * ((4 - len(binary) % 4) % 4)
    total = 12 + 8 + len(payload) + 8 + len(binary)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(payload), b"JSON"))
        f.write(payload)
        f.write(struct.pack("<I4s", len(binary), b"BIN\0"))
        f.write(binary)


def main(src, dst):
    doc, binary = read_glb(src)
    anims = [a for a in doc.get("animations", []) if a.get("name") in KEEP]
    assert len(anims) == len(KEEP), [a.get("name") for a in anims]
    doc["animations"] = anims

    used_accessors = set()
    for mesh in doc.get("meshes", []):
        for prim in mesh.get("primitives", []):
            used_accessors.update(prim.get("attributes", {}).values())
            if "indices" in prim:
                used_accessors.add(prim["indices"])
            for target in prim.get("targets", []):
                used_accessors.update(target.values())
    for skin in doc.get("skins", []):
        if "inverseBindMatrices" in skin:
            used_accessors.add(skin["inverseBindMatrices"])
    for anim in anims:
        for sampler in anim.get("samplers", []):
            used_accessors.add(sampler["input"])
            used_accessors.add(sampler["output"])

    old_accessors = doc.get("accessors", [])
    old_to_new_accessor = {}
    new_accessors = []
    for old in sorted(used_accessors):
        old_to_new_accessor[old] = len(new_accessors)
        new_accessors.append(old_accessors[old])
    doc["accessors"] = new_accessors

    def re_acc(i):
        return old_to_new_accessor[i]

    for mesh in doc.get("meshes", []):
        for prim in mesh.get("primitives", []):
            prim["attributes"] = {k: re_acc(v) for k, v in prim.get("attributes", {}).items()}
            if "indices" in prim:
                prim["indices"] = re_acc(prim["indices"])
            for target in prim.get("targets", []):
                for k, v in list(target.items()):
                    target[k] = re_acc(v)
    for skin in doc.get("skins", []):
        if "inverseBindMatrices" in skin:
            skin["inverseBindMatrices"] = re_acc(skin["inverseBindMatrices"])
    for anim in anims:
        for sampler in anim.get("samplers", []):
            sampler["input"] = re_acc(sampler["input"])
            sampler["output"] = re_acc(sampler["output"])

    used_views = set()
    for acc in new_accessors:
        if "bufferView" in acc:
            used_views.add(acc["bufferView"])
        assert "sparse" not in acc
    for image in doc.get("images", []):
        if "bufferView" in image:
            used_views.add(image["bufferView"])

    old_views = doc.get("bufferViews", [])
    old_to_new_view = {}
    new_views = []
    out = bytearray()
    for old in sorted(used_views):
        view = dict(old_views[old])
        data = binary[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]
        while len(out) % 4:
            out.append(0)
        old_to_new_view[old] = len(new_views)
        view["byteOffset"] = len(out)
        view["buffer"] = 0
        new_views.append(view)
        out += data
    doc["bufferViews"] = new_views
    doc["buffers"] = [{"byteLength": len(out)}]
    for acc in new_accessors:
        if "bufferView" in acc:
            acc["bufferView"] = old_to_new_view[acc["bufferView"]]
    for image in doc.get("images", []):
        if "bufferView" in image:
            image["bufferView"] = old_to_new_view[image["bufferView"]]
    write_glb(dst, doc, bytes(out))
    print("kept animations:", [a.get("name") for a in anims])
    print("accessors:", len(old_accessors), "->", len(new_accessors))
    print("bufferViews:", len(old_views), "->", len(new_views))
    print("bytes:", len(binary), "->", len(out))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
