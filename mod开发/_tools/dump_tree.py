import sys
from collections import defaultdict

sys.path.insert(0, r"d:\G\Worst Class Ever\mod开发\_tools\pylibs")
import UnityPy

BUNDLE = r"d:\G\Worst Class Ever\Worst Class Ever\Worst Class Ever_Data\StreamingAssets\b67b3dad88224671e4e267be312feab9.unity3d"
OUT = r"d:\G\Worst Class Ever\mod开发\_tools\student_prefab_tree.txt"

env = UnityPy.load(BUNDLE)
transforms = {}
gos = {}
component_owner = {}
skinned = {}
animators = []

for o in env.objects:
    if o.type.name in ("Transform", "RectTransform"):
        try:
            d = o.read()
        except Exception:
            continue
        transforms[o.path_id] = d
    elif o.type.name == "GameObject":
        try:
            gos[o.path_id] = o.read()
        except Exception:
            continue

def comp_type(c):
    return c.type.name

lines = []
roots = []
for pid, t in transforms.items():
    father = t.m_Father
    fid = father.path_id if father is not None and hasattr(father, "path_id") else 0
    t._father_id = fid
children = defaultdict(list)
for pid, t in transforms.items():
    children[t._father_id].append(pid)

def go_of(t):
    try:
        return t.m_GameObject.read()
    except Exception:
        return None

def comps_of(go):
    out = []
    for c in go.m_Component:
        try:
            out.append(c.type.name)
        except Exception:
            out.append("?")
    return out

def name_of(t):
    go = go_of(t)
    return go.m_Name if go is not None else "<none>"

def dump(pid, depth, maxdepth=6):
    t = transforms[pid]
    nm = name_of(t)
    comps = comps_of(go_of(t)) if go_of(t) else []
    extra = ""
    if "Animator" in comps:
        for o in env.objects:
            if o.type.name == "Animator":
                pass
    lines.append("  " * depth + f"- {nm} [{','.join(comps)}]")
    if depth >= maxdepth:
        if children[pid]:
            lines.append("  " * (depth + 1) + f"... ({len(children[pid])} children)")
        return
    for c in children[pid]:
        dump(c, depth + 1, maxdepth)

for pid, t in transforms.items():
    if t._father_id == 0:
        roots.append(pid)

lines.append("ROOTS: " + str([name_of(p) for p in roots]))
for r in roots:
    dump(r, 0)

# Animator info
for o in env.objects:
    if o.type.name == "Animator":
        try:
            a = o.read()
            go = a.m_GameObject.read().m_Name
            lines.append(f"ANIMATOR on {go}: avatar={getattr(a,'m_Avatar',None) and a.m_Avatar.path_id} controller={getattr(a,'m_Controller',None) and a.m_Controller.path_id}")
        except Exception as e:
            lines.append("ANIMATOR ERR " + str(e))

# SkinnedMeshRenderer info
for o in env.objects:
    if o.type.name == "SkinnedMeshRenderer":
        try:
            s = o.read()
            go = s.m_GameObject.read().m_Name
            meshname = "<none>"
            try:
                if s.m_Mesh is not None:
                    meshname = s.m_Mesh.read().m_Name
            except Exception:
                meshname = "?"
            bones = 0
            try:
                bones = len(s.m_Bones)
            except Exception:
                pass
            lines.append(f"SMR on {go}: mesh={meshname} bones={bones} rootBone={getattr(s,'m_RootBone',None) and s.m_RootBone.path_id}")
        except Exception as e:
            lines.append("SMR ERR " + str(e))

with open(OUT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("lines", len(lines))
print("\n".join(lines[:80]))
