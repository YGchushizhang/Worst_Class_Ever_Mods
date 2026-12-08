import re
import sys

path = r"d:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\FBX\肥鱼克.fbx"
data = open(path, "rb").read()
print("size", len(data), "head", data[:30])

# FBX binary: look for names following 'Model' records is hard; instead scan printable strings with prefix
names = re.findall(rb"Model::([^\x00]{1,80})", data)
print("Model:: count", len(names))
seen = []
for n in names:
    try:
        s = n.decode("utf-8")
    except UnicodeDecodeError:
        s = n.decode("utf-8", "replace")
    if s not in seen:
        seen.append(s)
print("unique model names", len(seen))
for s in seen[:200]:
    print(" ", s)
