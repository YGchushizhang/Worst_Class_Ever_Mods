import sys
sys.path.insert(0, r"d:\G\Worst Class Ever\mod开发\_tools\pylibs")
import UnityPy

BUNDLE = r"d:\G\Worst Class Ever\Worst Class Ever\Worst Class Ever_Data\StreamingAssets\b67b3dad88224671e4e267be312feab9.unity3d"
env = UnityPy.load(BUNDLE)

objs = list(env.objects)
print("objects:", len(objs))
from collections import Counter
print(Counter(o.type.name for o in objs))

for o in objs:
    try:
        d = o.read()
    except Exception as e:
        print("ERR", o.path_id, o.type.name, e)
        continue
    if o.type.name == "GameObject":
        comps = []
        for c in d.m_Component:
            try:
                comps.append(c.component.read().m_Script if False else c.type.name)
            except Exception:
                comps.append("?")
        print("GO", o.path_id, repr(d.m_Name), "children:", [c.component.path_id if False else "" for c in []], comps)
