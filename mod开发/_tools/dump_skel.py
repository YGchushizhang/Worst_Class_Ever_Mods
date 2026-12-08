import sys
from collections import defaultdict

sys.path.insert(0, r"d:\G\Worst Class Ever\mod开发\_tools\pylibs")
import UnityPy

BUNDLE = r"d:\G\Worst Class Ever\Worst Class Ever\Worst Class Ever_Data\StreamingAssets\b67b3dad88224671e4e267be312feab9.unity3d"
OUT = r"d:\G\Worst Class Ever\mod开发\_tools\npc_skeleton.txt"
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
root_ids = []
for pid, t in transforms.items():
    f = getattr(t, "m_Father", None)
    fid = f.path_id if f is not None and hasattr(f, "path_id") else 0
    if fid:
        children[fid].append(pid)
    else:
        root_ids.append(pid)

# locate Model_StudentNPC -> role00 -> Role00
def find(name):
    return [pid for pid, n in names.items() if n == name]

lines = []

def dump(pid, depth, maxdepth=8):
    lines.append("  " * depth + names.get(pid, "?"))
    if depth >= maxdepth:
        return
    for c in children[pid]:
        dump(c, depth + 1, maxdepth)

for start in find("Role00"):
    lines.append("=== Role00 under " + names.get(getattr(transforms[start], "m_Father", None).path_id if False else 0, "?"))
    dump(start, 0, 10)
    lines.append("")

for start in find("role00"):
    lines.append("=== role00 tree")
    dump(start, 0, 4)
    lines.append("")

with open(OUT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("wrote", len(lines))
print("\n".join(lines[:100]))
