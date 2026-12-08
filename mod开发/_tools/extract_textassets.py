import os
import sys

sys.path.insert(0, r"d:\G\Worst Class Ever\mod开发\_tools\pylibs")
import UnityPy

BUNDLE = r"d:\G\Worst Class Ever\Worst Class Ever\Worst Class Ever_Data\StreamingAssets\24b4de9c7085b2d07f5d8054f58377e3.unity3d"
OUT = r"d:\G\Worst Class Ever\mod开发\_tools\config_extract"

os.makedirs(OUT, exist_ok=True)
env = UnityPy.load(BUNDLE)
count = 0
for obj in env.objects:
    if obj.type.name != "TextAsset":
        continue
    data = obj.read()
    name = data.m_Name
    raw = data.m_Script
    if isinstance(raw, str):
        raw = raw.encode("utf-8")
    with open(os.path.join(OUT, name + ".json"), "wb") as f:
        f.write(raw)
    count += 1
    print(name, len(raw))
print("total", count)
