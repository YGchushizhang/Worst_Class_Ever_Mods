import json

SRC = r"d:\G\Worst Class Ever\mod开发\_tools\rest_pose.json"
OUT = r"d:\G\Worst Class Ever\mod开发\大肥鱼\src\BoneRest.cs"

data = json.load(open(SRC, encoding="utf-8"))

MAP = [
    ("gupen", "hips"),
    ("spine1", "spine"),
    ("spine2", "chest"),
    ("neck", "neck"),
    ("head", "head"),
    ("shoulder.L", "leftShoulder"),
    ("upper_arm.L", "leftUpperArm"),
    ("forearm.L", "leftLowerArm"),
    ("shouzhang2.L", "leftHand"),
    ("shizhi1.L", "leftIndexProximal"),
    ("shizhi2.L", "leftIndexIntermediate"),
    ("zhongzhi1.L", "leftMiddleProximal"),
    ("zhongzhi2.L", "leftMiddleIntermediate"),
    ("xiaozhi1.L", "leftLittleProximal"),
    ("xiaozhi2.L", "leftLittleIntermediate"),
    ("muzhi.L", "leftThumbProximal"),
    ("shoulder.R", "rightShoulder"),
    ("upper_arm.R", "rightUpperArm"),
    ("forearm.R", "rightLowerArm"),
    ("shouzhang2.R", "rightHand"),
    ("shizhi1.R", "rightIndexProximal"),
    ("shizhi2.R", "rightIndexIntermediate"),
    ("zhongzhi1.R", "rightMiddleProximal"),
    ("zhongzhi2.R", "rightMiddleIntermediate"),
    ("xiaozhi1.R", "rightLittleProximal"),
    ("xiaozhi2.R", "rightLittleIntermediate"),
    ("muzhi.R", "rightThumbProximal"),
    ("thigh.L", "leftUpperLeg"),
    ("shin.L", "leftLowerLeg"),
    ("foot.L", "leftFoot"),
    ("toe.L", "leftToes"),
    ("thigh.R", "rightUpperLeg"),
    ("shin.R", "rightLowerLeg"),
    ("foot.R", "rightFoot"),
    ("toe.R", "rightToes"),
]

lines = []
lines.append("using UnityEngine;")
lines.append("")
lines.append("namespace FatFishStudent")
lines.append("{")
lines.append("    // 原版学生骨架相对 role00 的绑定姿态（从 Model_StudentNPC.prefab 导出）")
lines.append("    public static class BoneRest")
lines.append("    {")
lines.append("        public readonly struct Entry")
lines.append("        {")
lines.append("            public readonly string Source;")
lines.append("            public readonly string Target;")
lines.append("            public readonly Quaternion Rest;")
lines.append("")
lines.append("            public Entry(string source, string target, Quaternion rest)")
lines.append("            {")
lines.append("                Source = source;")
lines.append("                Target = target;")
lines.append("                Rest = rest;")
lines.append("            }")
lines.append("        }")
lines.append("")
lines.append("        public static readonly Entry[] Entries = new Entry[]")
lines.append("        {")
for src, dst in MAP:
    b = data["bones"].get(src)
    if b is None:
        raise SystemExit("missing " + src)
    x, y, z, w = b["rel"]
    lines.append(
        '            new Entry("%s", "%s", new Quaternion(%sf, %sf, %sf, %sf)),'
        % (src, dst, repr(float(x)), repr(float(y)), repr(float(z)), repr(float(w)))
    )
lines.append("        };")
lines.append("    }")
lines.append("}")
lines.append("")

open(OUT, "w", encoding="utf-8").write("\n".join(lines))
print("wrote", OUT, "entries", len(MAP))
