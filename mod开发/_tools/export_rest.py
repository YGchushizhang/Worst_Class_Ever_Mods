import json
import sys
from collections import defaultdict

sys.path.insert(0, r"d:\G\Worst Class Ever\mod开发\_tools\pylibs")
import UnityPy

BUNDLE = r"d:\G\Worst Class Ever\Worst Class Ever\Worst Class Ever_Data\StreamingAssets\b67b3dad88224671e4e267be312feab9.unity3d"
OUT = r"d:\G\Worst Class Ever\mod开发\_tools\rest_pose.json"

env = UnityPy.load(BUNDLE)

transforms = {}
names = {}
for o in env.objects:
    if o.type.name in ("Transform", "RectTransform"):
        try:
            transforms[o.path_id] = o.read()
        except Exception:
            pass
for pid, t in transforms.items():
    try:
        names[pid] = t.m_GameObject.read().m_Name
    except Exception:
        names[pid] = "?"

children = defaultdict(list)
father = {}
for pid, t in transforms.items():
    f = getattr(t, "m_Father", None)
    fid = f.path_id if f is not None and hasattr(f, "path_id") else 0
    father[pid] = fid
    if fid:
        children[fid].append(pid)

roots = [pid for pid in transforms if father[pid] == 0]

def find_top(name):
    return [pid for pid in roots if names.get(pid) == name]

def find_child(pid, name):
    for c in children[pid]:
        if names.get(c) == name:
            return c
    return None

npc_roots = find_top("Model_StudentNPC")
print("npc roots", npc_roots, [names.get(getattr(transforms[p], 'm_GameObject', None), '?') for p in npc_roots] if npc_roots else None)
# top GameObject name may be Model_StudentNPC via GameObject, not transform name; try all roots
print("all root transform names", [names.get(p) for p in roots])

target_root = None
for p in roots:
    go_name = names.get(p)
    if go_name == "Model_StudentNPC":
        target_root = p
if target_root is None:
    # search any transform named Model_StudentNPC
    for pid in transforms:
        if names.get(pid) == "Model_StudentNPC":
            target_root = pid
            break
print("target root", target_root, names.get(target_root))

role00 = find_child(target_root, "role00")
print("role00", role00)
role = find_child(role00, "Role00")
print("Role00", role)
root = find_child(role, "Root")
print("Root", root)

KEYS = [
    "gupen", "spine1", "spine2", "neck", "head",
    "shoulder.L", "upper_arm.L", "forearm.L", "shouzhang2.L",
    "shoulder.R", "upper_arm.R", "forearm.R", "shouzhang2.R",
    "thigh.L", "shin.L", "foot.L", "toe.L",
    "thigh.R", "shin.R", "foot.R", "toe.R",
    "shizhi1.L", "shizhi2.L", "zhongzhi1.L", "zhongzhi2.L", "xiaozhi1.L", "xiaozhi2.L", "muzhi.L",
    "shizhi1.R", "shizhi2.R", "zhongzhi1.R", "zhongzhi2.R", "xiaozhi1.R", "xiaozhi2.R", "muzhi.R",
]
by_name = {}
for pid, n in names.items():
    by_name.setdefault(n, []).append(pid)

def is_descendant(pid, ancestor):
    p = pid
    while p:
        if p == ancestor:
            return True
        p = father[p]
    return False

result = {"root": {}, "bones": {}}
def tinfo(pid):
    t = transforms[pid]
    return {
        "pos": [t.m_LocalPosition.x, t.m_LocalPosition.y, t.m_LocalPosition.z],
        "rot": [t.m_LocalRotation.x, t.m_LocalRotation.y, t.m_LocalRotation.z, t.m_LocalRotation.w],
        "scale": [t.m_LocalScale.x, t.m_LocalScale.y, t.m_LocalScale.z],
    }

def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return [
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ]

def rel_rot(pid, stop):
    q = [0.0, 0.0, 0.0, 1.0]
    p = pid
    while p and p != stop:
        q = qmul(tinfo(p)["rot"], q)
        p = father[p]
    if p != stop:
        raise SystemExit("bone %s not under role00" % names.get(pid))
    return q

result["root"] = tinfo(root)
result["role"] = tinfo(role)
result["role00_pid"] = role00
for k in KEYS:
    cands = [p for p in by_name.get(k, []) if is_descendant(p, root)]
    if not cands:
        print("MISSING", k)
        continue
    pid = cands[0]
    entry = tinfo(pid)
    entry["parent"] = names.get(father[pid])
    entry["children"] = [names.get(c) for c in children[pid]]
    entry["rel"] = rel_rot(pid, role00)
    result["bones"][k] = entry

with open(OUT, "w", encoding="utf-8") as f:
    json.dump(result, f, ensure_ascii=False, indent=2)
print("bones", len(result["bones"]))
print(json.dumps(result, ensure_ascii=False, indent=1)[:1500])
