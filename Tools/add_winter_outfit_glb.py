"""Append the CC0 winter wardrobe from Tianhang-Cheng/DeepFish3D to our pruned dafeiyu GLB.

Usage: python Tools/add_winter_outfit_glb.py base.glb winter_geometry.json out.glb
The geometry JSON is produced by running the upstream src/winter.js builders in Node
(decode('sweater', sweater), winterSkirt(), decode('hat', hat), decode('bag', satchel),
 boot(1), boot(-1, mirror), strap(top)); vertex XYZ are the already-rig-transformed values.
Textures are separate PNG/JPG resources in Assets/Resources/DeepFish3D.
"""
import json
import math
import struct
import sys
from array import array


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
    return doc, bytearray(binary)


def write_glb(path, doc, binary):
    while len(binary) % 4:
        binary.append(0)
    doc["buffers"][0]["byteLength"] = len(binary)
    payload = json.dumps(doc, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    payload += b" " * ((4 - len(payload) % 4) % 4)
    total = 12 + 8 + len(payload) + 8 + len(binary)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(payload), b"JSON"))
        f.write(payload)
        f.write(struct.pack("<I4s", len(binary), b"BIN\0"))
        f.write(binary)


PARTS = [
    ("WinterSweater", "WinterSweater", "winter_sweater", 0),
    ("WinterSkirt", "WinterSkirt", "winter_skirt", 1),
    ("WinterHat", "WinterHat", "winter_hat", 2),
    ("WinterBag", "WinterBag", "winter_bag", 3),
    ("WinterStrap", "WinterStrap", "winter_strap", 4),
    ("WinterBootL", "WinterBootL", "winter_shoes", 5),
    ("WinterBootR", "WinterBootR", "winter_shoes", 6),
]


def main(base, geom_path, dst):
    doc, binary = read_glb(base)
    geo = json.load(open(geom_path, "r", encoding="utf-8"))
    old_nodes = len(doc["nodes"])
    old_meshes = len(doc["meshes"])
    old_mats = len(doc["materials"])
    old_accessors = len(doc["accessors"])
    old_views = len(doc["bufferViews"])

    # Materials are replaced by DeepFish3DModel.ApplyAvatarMaterials after glTFast instantiates the prefab.
    # Giving each winter material a valid unlit PBR description lets glTFast build a loadable scene first.
    for i, (_, _, mat_name, _) in enumerate(PARTS):
        doc["materials"].append({"name": mat_name, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1], "metallicFactor": 0, "roughnessFactor": 1},
                                  "doubleSided": True, "extensions": {"KHR_materials_unlit": {}}})

    def add_view(blob, target=None):
        while len(binary) % 4:
            binary.append(0)
        v = {"buffer": 0, "byteOffset": len(binary), "byteLength": len(blob)}
        if target is not None:
            v["target"] = target
        doc["bufferViews"].append(v)
        binary.extend(blob)
        return len(doc["bufferViews"]) - 1

    def add_acc(values, typ, comp, count, normalized=False, minmax=False, target=34962):
        arr = array("f", values) if comp == 5126 else array("H", values) if comp == 5123 else array("B", values)
        if comp == 5123 and values:
            arr = array("H", values)
        blob = arr.tobytes()
        view = add_view(blob, target)
        acc = {"bufferView": view, "componentType": comp, "count": count, "type": typ}
        if normalized:
            acc["normalized"] = True
        if minmax:
            if typ == "VEC3":
                acc["min"] = [min(values[i::3]) for i in range(3)]
                acc["max"] = [max(values[i::3]) for i in range(3)]
            elif typ == "VEC2":
                acc["min"] = [min(values[i::2]) for i in range(2)]
                acc["max"] = [max(values[i::2]) for i in range(2)]
        doc["accessors"].append(acc)
        return len(doc["accessors"]) - 1

    for idx, (name, mesh_name, mat_name, _) in enumerate(PARTS):
        g = geo[name]
        pos = g["position"]
        vc = len(pos) // 3
        assert vc > 0 and len(g["index"]) % 3 == 0
        attrs = {}
        attrs["POSITION"] = add_acc(pos, "VEC3", 5126, vc, minmax=True)
        if g.get("normal"):
            attrs["NORMAL"] = add_acc(g["normal"], "VEC3", 5126, vc)
        if g.get("uv"):
            attrs["TEXCOORD_0"] = add_acc(g["uv"], "VEC2", 5126, vc)
        if g.get("joints"):
            # upstream weights use skin joint indices 0..24; the pruned GLB's skin[0].joints has the same order.
            attrs["JOINTS_0"] = add_acc([min(255, max(0, int(v))) for v in g["joints"]], "VEC4", 5121, vc)
        if g.get("weights"):
            attrs["WEIGHTS_0"] = add_acc(g["weights"], "VEC4", 5126, vc)
        if g.get("color"):
            # skirt cloth dye / occlusion from winterSkirt(); other parts stay white.
            attrs["COLOR_0"] = add_acc(g["color"], "VEC3", 5126, vc)
        idx_acc = add_acc(g["index"], "SCALAR", 5123, len(g["index"]), target=34963)
        doc["meshes"].append({"name": mesh_name, "primitives": [{"attributes": attrs, "indices": idx_acc, "material": old_mats + idx, "mode": 4}]})
        doc["nodes"].append({"name": name, "mesh": old_meshes + idx, "skin": 0})
        doc["scenes"][0]["nodes"].append(old_nodes + idx)
        print(name, vc, "verts", len(g["index"]) // 3, "tris")

    doc["buffers"][0]["byteLength"] = len(binary)
    write_glb(dst, doc, binary)
    print("wrote", dst, "bytes", len(binary), "accessors", old_accessors, "->", len(doc["accessors"]), "nodes", old_nodes, "->", len(doc["nodes"]))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3])
