import os
import sys
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
from pmx import load

BASE = r"d:\G\Worst Class Ever\mod开发\Claude\_model\Claude"
m = load(os.path.join(BASE, "Claude.pmx"))
print("name", m.name, "version", m.version)
print("verts", len(m.positions), "tris", len(m.triangles), "bones", len(m.bones))
P = m.positions
print("bounds min", P.min(axis=0), "max", P.max(axis=0))
print("textures:")
for i, t in enumerate(m.textures):
    print("  ", i, t)
print("materials:")
start = 0
for mat in m.materials:
    end = start + mat.index_count
    sub = m.triangles[start // 3:end // 3]
    if len(sub):
        vp = P[sub.reshape(-1)]
        print("  %-8s tex=%d(%s) tris=%d ymin=%.3f ymax=%.3f zmin=%.3f zmax=%.3f xmin=%.3f xmax=%.3f alpha=%.2f flags=%d"
              % (mat.name, mat.texture, m.textures[mat.texture] if 0 <= mat.texture < len(m.textures) else "-",
                 len(sub), vp[:, 1].min(), vp[:, 1].max(), vp[:, 2].min(), vp[:, 2].max(),
                 vp[:, 0].min(), vp[:, 0].max(), mat.diffuse[3], mat.flags))
    start = end

key = ["全ての親", "センター", "上半身", "上半身2", "首", "頭", "左足", "右足", "左腕", "右腕", "左ひじ", "右ひじ",
       "左肩", "右肩", "下半身", "左足首", "右足首", "左目", "右目", "左もも", "右もも"]
mb = load(os.path.join(BASE, "Claude.pmx"), with_bones=True)
print("bones:", len(mb.bones))
for i, b in enumerate(mb.bones):
    if b.name in key:
        print("  %-8s idx=%d pos=%s parent=%s" % (b.name, i, np.round(b.position, 3),
                                                  mb.bones[b.parent].name if b.parent >= 0 else "-"))
