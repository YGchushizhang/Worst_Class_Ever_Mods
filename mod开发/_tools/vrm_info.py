import json
import struct
import sys

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\VRM\肥鱼克.vrm"
with open(path, "rb") as f:
    data = f.read()

magic, version, length = struct.unpack_from("<4sII", data, 0)
print("magic", magic, "version", version, "length", length, "filesize", len(data))
offset = 12
chunks = []
while offset < len(data):
    clen, ctype = struct.unpack_from("<II", data, offset)
    chunks.append((ctype.to_bytes(4, "little"), clen, offset + 8))
    offset += 8 + clen
print("chunks", [(c[0], c[1]) for c in chunks])

json_chunk = next(c for c in chunks if c[0] == b"JSON")
gltf = json.loads(data[json_chunk[2]:json_chunk[2] + json_chunk[1]].decode("utf-8"))

print("extensionsUsed", gltf.get("extensionsUsed"))
print("nodes", len(gltf.get("nodes", [])), "meshes", len(gltf.get("meshes", [])), "skins", len(gltf.get("skins", [])))
print("animations", len(gltf.get("animations", [])))
print("materials", [m.get("name") for m in gltf.get("materials", [])])
print("mesh names", [m.get("name") for m in gltf.get("meshes", [])][:20])

vrm_ext = gltf.get("extensions", {}).get("VRM")
if vrm_ext:
    spec = vrm_ext.get("specVersion", "0.x")
    print("VRM spec", spec)
    hb = vrm_ext.get("humanoid", {}).get("humanBones")
    if isinstance(hb, list):
        for b in hb:
            print("  humanBone", b.get("bone"), "->", b.get("node"))
    else:
        for k, v in (hb or {}).items():
            print("  humanBone", k, "->", v.get("node"))
    meta = vrm_ext.get("meta", {})
    print("meta", {k: meta.get(k) for k in ("title", "author", "version") if k in meta})
elif "VRMC_vrm" in gltf.get("extensions", {}):
    ext = gltf["extensions"]["VRMC_vrm"]
    print("VRM 1.0 humanoid bones:")
    for k, v in ext.get("humanoid", {}).get("humanBones", {}).items():
        print("  ", k, "->", v.get("node"))
    print("meta", ext.get("meta"))

names = [n.get("name") for n in gltf.get("nodes", [])]
print("node names sample:", names[:60])
print("skeleton root guess (skins):")
for s in gltf.get("skins", []):
    print("  skin joints:", len(s.get("joints", [])), "skeleton:", s.get("skeleton"))
