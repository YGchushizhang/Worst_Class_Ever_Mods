import json
import struct

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\VRM\肥鱼克.vrm"
data = open(path, "rb").read()
json_len = struct.unpack_from("<I", data, 12)[0]
gltf = json.loads(data[20:20 + json_len].decode("utf-8"))
bin_header = 20 + json_len
bin_len = struct.unpack_from("<I", data, bin_header)[0]
bin_data = data[bin_header + 8: bin_header + 8 + bin_len]

nodes = gltf["nodes"]

def node_trs(i):
    n = nodes[i]
    return n.get("translation"), n.get("rotation"), n.get("scale")

for idx in (181, 180, 116, 171):
    print("node", idx, nodes[idx].get("name"), node_trs(idx), "children", nodes[idx].get("children", [])[:5])

accessors = gltf["accessors"]
views = gltf["bufferViews"]
comp_size = {5121: 1, 5123: 2, 5125: 4, 5126: 4}

# mesh0 position min/max from accessor
for mi in (0, 2, 5):
    prim = gltf["meshes"][mi]["primitives"][0]
    a = accessors[prim["attributes"]["POSITION"]]
    print("mesh", mi, "pos min", a.get("min"), "max", a.get("max"))

# compute hips world position by walking parents
parent = {}
for i, n in enumerate(nodes):
    for c in n.get("children", []):
        parent[c] = i

import math

def quat_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    )

def quat_rotate(q, v):
    x, y, z, w = q
    vx, vy, vz = v
    # t = 2 * cross(q.xyz, v)
    tx = 2 * (y * vz - z * vy)
    ty = 2 * (z * vx - x * vz)
    tz = 2 * (x * vy - y * vx)
    return (
        vx + w * tx + (y * tz - z * ty),
        vy + w * ty + (z * tx - x * tz),
        vz + w * tz + (x * ty - y * tx),
    )

def world(i):
    chain = []
    p = i
    while p is not None:
        chain.append(p)
        p = parent.get(p)
    chain.reverse()
    pos = (0.0, 0.0, 0.0)
    rot = (0.0, 0.0, 0.0, 1.0)
    scl = (1.0, 1.0, 1.0)
    for nidx in chain:
        t = nodes[nidx].get("translation", [0, 0, 0])
        r = nodes[nidx].get("rotation", [0, 0, 0, 1])
        s = nodes[nidx].get("scale", [1, 1, 1])
        pos = tuple(pos[k] + scl[k] * t[k] for k in range(3))
        rot = quat_mul(rot, tuple(r))
        scl = tuple(scl[k] * s[k] for k in range(3))
    return pos, rot, scl

for idx in (180, 116, 173, 172, 181):
    print("world", idx, nodes[idx].get("name"), world(idx))
