import json
import struct
from collections import Counter

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\VRM\肥鱼克.vrm"
data = open(path, "rb").read()
json_len = struct.unpack_from("<I", data, 12)[0]
gltf = json.loads(data[20:20 + json_len].decode("utf-8"))
bin_header = 20 + json_len
bin_len = struct.unpack_from("<I", data, bin_header)[0]
bin_data = data[bin_header + 8: bin_header + 8 + bin_len]

acc = gltf["accessors"]
views = gltf["bufferViews"]

comp_names = {5120: "i8", 5121: "u8", 5122: "i16", 5123: "u16", 5125: "u32", 5126: "f32"}
type_count = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
comp_size = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}


def read(acc_idx, comp_type=None):
    a = acc[acc_idx]
    ct = a["componentType"]
    n = if_comp = type_count[a["type"]]
    csize = comp_size[ct]
    v = views[a["bufferView"]]
    base = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = v.get("byteStride") or n * csize
    out = []
    fmt = {5121: "B", 5123: "H", 5125: "I", 5126: "f", 5120: "b", 5122: "h"}[ct]
    for i in range(a["count"]):
        off = base + i * stride
        vals = struct.unpack_from("<" + fmt * n, bin_data, off)
        out.extend(vals)
    return out


print("=== sparse accessors:", [i for i, a in enumerate(acc) if "sparse" in a])
print("=== node matrix count:", sum(1 for n in gltf["nodes"] if "matrix" in n))
print("=== byteStride views:", [(i, v.get("byteStride")) for i, v in enumerate(views) if v.get("byteStride")])

joints_count = len(gltf["skins"][0]["joints"])
for mi, mesh in enumerate(gltf["meshes"]):
    for pi, prim in enumerate(mesh["primitives"]):
        attrs = prim["attributes"]
        pos = acc[attrs["POSITION"]]
        idx = acc[prim["indices"]]
        print(f"mesh{mi} prim{pi} mode={prim.get('mode', 4)} verts={pos['count']} idx={idx['count']} "
              f"posType={comp_names[pos['componentType']]} attrs={ {k: comp_names[acc[v]['componentType']] for k, v in attrs.items()} }")
        if "JOINTS_0" in attrs:
            j = read(attrs["JOINTS_0"])
            w = read(attrs["WEIGHTS_0"])
            print("   joints max", max(j), "skin joints", joints_count)
            sums = [sum(w[i:i + 4]) for i in range(0, len(w), 4)]
            print("   weight sum min/max", min(sums), max(sums))
            break_me = [x for x in j if x >= joints_count]
            if break_me:
                print("   !! joints out of range", break_me[:5])
    if mi > 9:
        break

# UV range of first prim
uv = read(gltf["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"])
print("uv sample", uv[:8], "min", min(uv), "max", max(uv))
