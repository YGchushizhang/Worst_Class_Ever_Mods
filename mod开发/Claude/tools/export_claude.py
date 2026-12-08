"""把 Claude.pmx 转成游戏老师骨架可用的网格数据（CLD1），多材质分别输出贴图。"""
import os
import struct
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
from pmx import load

BASE = r"d:\G\Worst Class Ever\mod开发\Claude"
SRC = os.path.join(BASE, "_model", "Claude")
REST = r"d:\G\Worst Class Ever\mod开发\梁武锋\teacher_rest.json"
OUT_DIR = os.path.join(BASE, "src")
OUT_MESH = os.path.join(OUT_DIR, "claude.mesh")

import json

# 游戏老师骨架静止矩阵（Root 空间，Z 向上、面向 +Y）
rest = json.load(open(REST, encoding="utf-8"))["bones"]
name_to_mat = {k: np.array(v["matrix"], float).reshape(4, 4) for k, v in rest.items()}
name_to_pos = {k: m[:3, 3] for k, m in name_to_mat.items()}

BONE_ORDER = [
    "gupen", "spine1", "spine2", "neck", "head",
    "shoulder.L", "upper_arm.L", "forearm.L",
    "shoulder.R", "upper_arm.R", "forearm.R",
    "thigh.L", "shin.L", "thigh.R", "shin.R",
]
BONE_ORDER = [b for b in BONE_ORDER if b in name_to_pos]
BONE_INDEX = {b: i for i, b in enumerate(BONE_ORDER)}


def seg_dist(p, a, b):
    d = b - a
    dd = float(np.dot(d, d))
    t = 0.0 if dd < 1e-16 else float(np.clip(np.dot(p - a, d) / dd, 0.0, 1.0))
    return float(np.linalg.norm(p - (a + d * t)))


def build_segments():
    segs = []
    add = lambda a, b: segs.append((BONE_INDEX[a], np.array(name_to_pos[a]), np.array(name_to_pos[b])))
    if "head_end" in name_to_pos:
        add("neck", "head")
        add("head", "head_end")
    else:
        add("neck", "head")
    segs.append((BONE_INDEX["head"], np.array(name_to_pos["head"]),
                 np.array(name_to_pos["head"]) + np.array([0.0, 0.0, 0.0015])))
    segs.append((BONE_INDEX["gupen"], np.array(name_to_pos["gupen"]), np.array(name_to_pos["spine2"])))
    segs.append((BONE_INDEX["spine1"], np.array(name_to_pos["spine1"]), np.array(name_to_pos["spine2"])))
    segs.append((BONE_INDEX["spine2"], np.array(name_to_pos["spine2"]), np.array(name_to_pos["neck"])))
    for s in ("L", "R"):
        tip = "zhongzhi2." + s + "_end"
        add("shoulder." + s, "upper_arm." + s)
        add("upper_arm." + s, "forearm." + s)
        if "forearm." + s in BONE_INDEX and "shouzhang2." + s in name_to_pos and tip in name_to_pos:
            segs.append((BONE_INDEX["forearm." + s], np.array(name_to_pos["forearm." + s]),
                         np.array(name_to_pos[tip])))
        add("thigh." + s, "shin." + s)
        if "shin." + s in BONE_INDEX and "foot." + s in name_to_pos and "toe." + s + "_end" in name_to_pos:
            segs.append((BONE_INDEX["shin." + s], np.array(name_to_pos["shin." + s]),
                         np.array(name_to_pos["toe." + s + "_end"])))
    return segs


def main():
    m = load(os.path.join(SRC, "Claude.pmx"))
    P0 = m.positions
    N0 = m.normals
    UV = m.uvs

    # PMX(Y 上，面向 -Z，左手 +X) -> 游戏 Root 空间(Z 上，面向 +Y，左手 +X)
    # game = (x, -z, y)
    R = np.array([[1.0, 0.0, 0.0],
                  [0.0, 0.0, -1.0],
                  [0.0, 1.0, 0.0]])
    y_min, y_max = P0[:, 1].min(), P0[:, 1].max()
    target_feet, target_top = 0.0010, 0.0180
    s = (target_top - target_feet) / (y_max - y_min)
    offset = np.array([0.0, 0.0, target_feet - y_min * s])
    P = (P0 @ R.T) * s + offset
    N = N0 @ R.T
    print("scale", s, "height", (y_max - y_min) * s)
    print("bounds", P.min(axis=0), P.max(axis=0))

    tris = m.triangles
    # 材质 -> 子网格
    subs = []
    start = 0
    for mi, mat in enumerate(m.materials):
        end = start + mat.index_count
        sub = tris[start // 3:end // 3]
        start = end
        if len(sub) == 0:
            continue
        subs.append((mi, sub))
    print("submeshes", [(m.materials[mi].name, len(t)) for mi, t in subs])

    segs = build_segments()
    num_v = len(P)

    # 每个顶点所属材质：用于限制裙摆、头发可用的骨骼，避免被腿骨拉扯
    vert_mat = np.full(num_v, -1, np.int32)
    for mi, sub in subs:
        vert_mat[sub.reshape(-1)] = mi

    def allowed(mat_index, z):
        name = m.materials[mat_index].name if mat_index >= 0 else ""
        if name in ("face", "头饰"):
            return {"head", "neck"}
        if name == "前发":
            return {"head", "neck", "spine2"}
        if name == "后长发":
            return {"head", "neck", "spine2", "spine1", "gupen"}
        if name in ("下装", "裙装饰"):
            if z < 0.0065:
                return {"gupen"}
            return {"gupen", "spine1", "thigh.L", "thigh.R"}
        if name == "上衣":
            return {"gupen", "spine1", "spine2", "neck",
                    "shoulder.L", "upper_arm.L", "forearm.L",
                    "shoulder.R", "upper_arm.R", "forearm.R"}
        if name == "鞋子":
            return {"thigh.L", "shin.L", "thigh.R", "shin.R"}
        return None

    weights = np.zeros((num_v, len(BONE_ORDER)), np.float32)
    for i in range(num_v):
        p = P[i]
        limit = allowed(vert_mat[i], p[2])
        seg_list = segs if limit is None else [s for s in segs if BONE_ORDER[s[0]] in limit]
        if not seg_list:
            seg_list = segs
        best = []
        for bi, p0, p1 in seg_list:
            best.append((seg_dist(p, p0, p1), bi))
        best.sort(key=lambda x: x[0])
        total = 0.0
        ws = []
        for dist, bi in best[:4]:
            w = 1.0 / ((dist + 1e-6) ** 4)
            ws.append((bi, w))
            total += w
        for bi, w in ws:
            weights[i, bi] += w / total

    os.makedirs(OUT_DIR, exist_ok=True)
    with open(OUT_MESH, "wb") as f:
        f.write(b"CLD1")
        f.write(struct.pack("<iii", num_v, len(tris), len(BONE_ORDER)))
        f.write(struct.pack("<i", len(subs)))
        for b in BONE_ORDER:
            nb = b.encode("utf-8")
            f.write(struct.pack("<i", len(nb)))
            f.write(nb)
            bind = np.linalg.inv(name_to_mat[b])
            f.write(bind.astype("<f4").tobytes(order="C"))
        f.write(P.astype("<f4").tobytes(order="C"))
        f.write(N.astype("<f4").tobytes(order="C"))
        f.write(UV.astype("<f4").tobytes(order="C"))
        idx = np.zeros((num_v, 4), np.int32)
        wt = np.zeros((num_v, 4), np.float32)
        order = np.argsort(-weights, axis=1)
        for i in range(num_v):
            for k in range(4):
                idx[i, k] = int(order[i, k])
                wt[i, k] = float(weights[i, order[i, k]])
        f.write(idx.astype("<i4").tobytes(order="C"))
        f.write(wt.astype("<f4").tobytes(order="C"))
        for mi, sub in subs:
            mat = m.materials[mi]
            f.write(struct.pack("<ii", len(sub), mat.texture))
            f.write(sub.astype("<i4").tobytes(order="C"))

    # 贴图：每张单独压缩，控制体积
    tex_files = []
    for ti, rel in enumerate(m.textures):
        path = os.path.join(SRC, rel.replace("/", os.sep))
        img = Image.open(path).convert("RGBA")
        if max(img.size) > 1024:
            img.thumbnail((1024, 1024), Image.LANCZOS)
        name = "claude_tex%d.png" % ti
        img.save(os.path.join(OUT_DIR, name))
        tex_files.append((name, img.size))
        print("texture", name, img.size)
    print("mesh", OUT_MESH, os.path.getsize(OUT_MESH))

    # 验证渲染：从 +Y（游戏正面）看
    def render(axis, out_name):
        W, H = 420, 700
        if axis == "front":
            u, v = P[:, 0], P[:, 2]
            depth = P[:, 1]
        else:
            u, v = P[:, 1], P[:, 2]
            depth = -P[:, 0]
        tex_cache = {}
        for ti, rel in enumerate(m.textures):
            img = Image.open(os.path.join(SRC, rel.replace("/", os.sep))).convert("RGB")
            tex_cache[ti] = np.array(img)
        umin, umax = u.min(), u.max()
        vmin, vmax = v.min(), v.max()
        sc = min((W - 20) / (umax - umin), (H - 20) / (vmax - vmin))
        cu, cv = (umin + umax) / 2, (vmin + vmax) / 2
        canvas = np.full((H, W, 3), 245, np.uint8)
        zbuf = np.full((H, W), -1e9)
        for mi, sub in subs:
            mat = m.materials[mi]
            tex = tex_cache.get(mat.texture)
            for t in sub:
                p0, p1, p2 = P[t[0]], P[t[1]], P[t[2]]
                if axis == "front":
                    x0, y0, x1, y1, x2, y2 = p0[0], p0[2], p1[0], p1[2], p2[0], p2[2]
                    d0, d1, d2 = p0[1], p1[1], p2[1]
                else:
                    x0, y0, x1, y1, x2, y2 = p0[1], p0[2], p1[1], p1[2], p2[1], p2[2]
                    d0, d1, d2 = -p0[0], -p1[0], -p2[0]
                a = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
                if abs(a) < 1e-12:
                    continue
                if a < 0:
                    x1, y1, x2, y2 = x2, y2, x1, y1
                    d1, d2 = d2, d1
                    a = -a
                xs = [x0, x1, x2]
                ys = [y0, y1, y2]
                minx = max(int((min(xs) - cu) * sc + W / 2), 0)
                maxx = min(int((max(xs) - cu) * sc + W / 2) + 1, W - 1)
                miny = max(int(H / 2 - (max(ys) - cv) * sc), 0)
                maxy = min(int(H / 2 - (min(ys) - cv) * sc) + 1, H - 1)
                if maxx < 0 or minx >= W or maxy < 0 or miny >= H:
                    continue
                uv0, uv1, uv2 = UV[t[0]], UV[t[1]], UV[t[2]]
                for py in range(miny, maxy + 1):
                    yy = cv + (H / 2 - py) / sc
                    for px in range(minx, maxx + 1):
                        xx = cu + (px - W / 2) / sc
                        w0 = ((x1 - xx) * (y2 - yy) - (x2 - xx) * (y1 - yy)) / a
                        w1 = ((x2 - xx) * (y0 - yy) - (x0 - xx) * (y2 - yy)) / a
                        w2 = 1 - w0 - w1
                        if w0 < 0 or w1 < 0 or w2 < 0:
                            continue
                        dd = w0 * d0 + w1 * d1 + w2 * d2
                        if dd <= zbuf[py, px]:
                            continue
                        zbuf[py, px] = dd
                        uu = w0 * uv0[0] + w1 * uv1[0] + w2 * uv2[0]
                        vv = w0 * uv0[1] + w1 * uv1[1] + w2 * uv2[1]
                        if tex is None:
                            color = np.array([180, 180, 180], np.uint8)
                        else:
                            th, tw = tex.shape[:2]
                            tx = int(np.clip(uu, 0, 0.9999) * tw)
                            ty = int((1 - np.clip(vv, 0, 0.9999)) * th)
                            color = tex[ty, tx]
                        canvas[py, px] = color
        Image.fromarray(canvas).save(os.path.join(BASE, out_name))
        print("render", out_name)

    render("front", "check_front.png")
    render("side", "check_side.png")


if __name__ == "__main__":
    main()
