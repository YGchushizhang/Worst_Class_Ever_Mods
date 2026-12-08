import json
import struct

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\VRM\肥鱼克.vrm"
data = open(path, "rb").read()
json_len, json_type = struct.unpack_from("<II", data, 12)
gltf = json.loads(data[20:20 + json_len].decode("utf-8"))
nodes = gltf["nodes"]
ext = gltf["extensions"]["VRMC_vrm"]
hb = ext["humanoid"]["humanBones"]
for k, v in hb.items():
    idx = v["node"]
    print(f"{k:24s} node={idx:3d} name={nodes[idx].get('name')!r} children={len(nodes[idx].get('children', []))}")
print("--- mesh nodes ---")
for i, n in enumerate(nodes):
    if "mesh" in n:
        print(i, n.get("name"), "mesh", n["mesh"], "skin", n.get("skin"))
print("--- textures/images ---")
for i, im in enumerate(gltf.get("images", [])):
    print(i, im.get("name"), im.get("mimeType"), "bufferView", im.get("bufferView"))
print("--- materials detail ---")
for m in gltf.get("materials", []):
    pbr = m.get("pbrMetallicRoughness", {})
    print(m.get("name"), "baseColorTex", pbr.get("baseColorTexture"), "alphaMode", m.get("alphaMode"), "doubleSided", m.get("doubleSided"))
print("--- skeleton root ---")
skin = gltf["skins"][0]
print("skeleton", skin.get("skeleton"), "joints", len(skin["joints"]))
# print root nodes
childset = set()
for n in nodes:
    for c in n.get("children", []):
        childset.add(c)
roots = [i for i in range(len(nodes)) if i not in childset]
print("root nodes", [(i, nodes[i].get("name")) for i in roots])
