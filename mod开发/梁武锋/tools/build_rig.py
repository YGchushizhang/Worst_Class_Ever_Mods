import struct
import zlib
import json
import os
import numpy as np
from PIL import Image

BASE = r"d:\G\Worst Class Ever\mod开发\梁武锋"
FBX = os.path.join(BASE, "_model", "tripo_convert_e03da35d-7cef-4d25-adc2-ece85e1743e7.fbx")
TEX = os.path.join(BASE, "_model",
                   "tripo_convert_e03da35d-7cef-4d25-adc2-ece85e1743e7.fbm",
                   "tripo_rgb_5aecbd0c-9cde-4db0-9708-8bf3792ef110.jpg")
REST = os.path.join(BASE, "teacher_rest.json")
OUT_MESH = os.path.join(BASE, "src", "model.mesh")
OUT_TEX = os.path.join(BASE, "src", "model.jpg")


def read_props(buf, off, count):
    out = []
    for _ in range(count):
        t = chr(buf[off]); off += 1
        if t == "Y":
            v = struct.unpack_from("<h", buf, off)[0]; off += 2
        elif t == "C":
            v = buf[off]; off += 1
        elif t == "I":
            v = struct.unpack_from("<i", buf, off)[0]; off += 4
        elif t == "F":
            v = struct.unpack_from("<f", buf, off)[0]; off += 4
        elif t == "D":
            v = struct.unpack_from("<d", buf, off)[0]; off += 8
        elif t == "L":
            v = struct.unpack_from("<q", buf, off)[0]; off += 8
        elif t in "fdlib":
            ln, enc, clen = struct.unpack_from("<III", buf, off); off += 12
            raw = buf[off:off + clen]; off += clen
            if enc == 1:
                raw = zlib.decompress(raw)
            if t == "f":
                v = list(struct.unpack("<%df" % ln, raw))
            elif t == "d":
                v = list(struct.unpack("<%dd" % ln, raw))
            elif t == "l":
                v = list(struct.unpack("<%dq" % ln, raw))
            elif t == "i":
                v = list(struct.unpack("<%di" % ln, raw))
            else:
                v = raw
        elif t in "SR":
            ln, = struct.unpack_from("<I", buf, off); off += 4
            raw = buf[off:off + ln]; off += ln
            v = raw.decode("utf-8", "replace") if t == "S" else raw
        else:
            raise ValueError("prop %r at %d" % (t, off))
        out.append(v)
    return out, off


def parse_fbx(path):
    data = open(path, "rb").read()
    nodes = []

    def parse(buf, off, depth, out):
        if off + 13 > len(buf):
            return None
        end, num, plen, nlen = struct.unpack_from("<IIIB", buf, off)
        if end == 0:
            return None
        name = buf[off + 13:off + 13 + nlen].decode("ascii", "replace")
        p = off + 13 + nlen
        pr, _ = read_props(buf, p, num)
        out.append((depth, name, pr))
        co = p + plen
        while co < end - 13:
            r = parse(buf, co, depth + 1, out)
            if r is None:
                break
            co = r
        return end

    off = 27
    while off < len(data) - 200:
        before = off
        r = parse(data, off, 0, nodes)
        if r is None or r <= before:
            break
        off = r
    return nodes


def main():
    nodes = parse_fbx(FBX)
    V = PI = UV = UVI = None
    for d, n, p in nodes:
        if n == "Vertices" and p:
            V = np.array(p[0], float).reshape(-1, 3)
        elif n == "PolygonVertexIndex" and p:
            PI = np.array(p[0], int)
        elif n == "UV" and p and UV is None:
            UV = np.array(p[0], float).reshape(-1, 2)
        elif n == "UVIndex" and p and UVI is None:
            UVI = np.array(p[0], int)
    print("verts", V.shape, "poly", PI.shape, "uv", UV.shape, "uvi", UVI.shape)

    # 三角形化（FBX 负数表示多边形结尾）
    tris = []
    tris_uv = []
    tris_pv = []
    poly = []
    poly_uv = []
    poly_pv = []
    for idx, pv in enumerate(PI):
        poly.append(pv if pv >= 0 else ~pv)
        poly_uv.append(UVI[idx])
        poly_pv.append(idx)
        if pv < 0:
            for k in range(1, len(poly) - 1):
                tris.append((poly[0], poly[k], poly[k + 1]))
                tris_uv.append((poly_uv[0], poly_uv[k], poly_uv[k + 1]))
                tris_pv.append((poly_pv[0], poly_pv[k], poly_pv[k + 1]))
            poly = []
            poly_uv = []
            poly_pv = []
    tris = np.array(tris, np.int64)
    tris_uv = np.array(tris_uv, np.int64)
    tris_pv = np.array(tris_pv, np.int64)
    print("tris", len(tris))

    # 法线（按多边形顶点索引）；没有的话用面法线累加
    normals = None
    normals_index = None
    for d, n, p in nodes:
        if n == "Normals" and p and normals is None:
            normals = np.array(p[0], float).reshape(-1, 3)
        elif n == "NormalsIndex" and p and normals_index is None:
            normals_index = np.array(p[0], int)
    if normals is None:
        normals = np.zeros_like(V)
        for t in tris:
            a, b, c = V[t[0]], V[t[1]], V[t[2]]
            fn = np.cross(b - a, c - a)
            normals[t[0]] += fn; normals[t[1]] += fn; normals[t[2]] += fn
        ln = np.linalg.norm(normals, axis=1, keepdims=True)
        normals = normals / np.clip(ln, 1e-9, None)

    # 按 (位置, UV, 法线) 拆分顶点，修复贴图接缝
    if normals_index is None or len(normals_index) != len(PI):
        use_normal_index = False
    else:
        use_normal_index = True
    split_map = {}
    split_tris = np.zeros_like(tris)
    split_uv = np.zeros((len(tris), 3, 2), np.float32)
    split_normals = np.zeros((len(tris), 3, 3), np.float32)
    split_pos_index = []
    split_vertices = []
    split_normals_out = []
    split_uvs = []
    flat = tris.reshape(-1)
    flat_uv = tris_uv.reshape(-1)
    for t in range(len(tris)):
        for k in range(3):
            vi = int(tris[t][k])
            ui = int(tris_uv[t][k])
            ni = int(normals_index[tris_pv[t][k]]) if use_normal_index else vi
            key = (vi, ui, ni)
            new_idx = split_map.get(key)
            if new_idx is None:
                new_idx = len(split_vertices)
                split_map[key] = new_idx
                split_pos_index.append(vi)
                split_vertices.append(V[vi])
                split_uvs.append(UV[ui % len(UV)])
                split_normals_out.append(normals[ni % len(normals)])
            split_tris[t][k] = new_idx
    V = np.array(split_vertices, float)
    normals = np.array(split_normals_out, float)
    tris = split_tris
    tris_uv = None
    print("split verts", V.shape)

    # 原始模型：Z 上、面向 +X、手臂沿 ±Y；老师骨架 Root 空间：Z 上、面向 +Y、手臂沿 ±X。
    # 只需绕 Z 轴 +90°：x' = -y, y' = x, z' = z
    R = np.array([[0.0, -1.0, 0.0],
                  [1.0, 0.0, 0.0],
                  [0.0, 0.0, 1.0]])
    SCALE = 0.0170
    feet_z = 0.0003
    offset = np.array([0.0, -0.0001 - 0.044 * SCALE, feet_z + 0.5 * SCALE])
    P = (V @ R.T) * SCALE + offset
    N = normals @ R.T

    # 老师骨架静止矩阵
    rest = json.load(open(REST, encoding="utf-8"))["bones"]
    name_to_mat = {k: np.array(v["matrix"], float).reshape(4, 4) for k, v in rest.items()}
    name_to_pos = {k: m[:3, 3] for k, m in name_to_mat.items()}

    # 注意：老师骨架里 shouzhang2（手掌）和 foot（脚）的父节点都是 Root 而不是
    # forearm / shin，若把手脚权重分给这些骨，抬臂/抬腿时手脚会留在原地。
    # 因此手部统一绑到 forearm，脚部统一绑到 shin。
    bone_order = [
        "gupen", "spine1", "spine2", "neck", "head",
        "shoulder.L", "upper_arm.L", "forearm.L",
        "shoulder.R", "upper_arm.R", "forearm.R",
        "thigh.L", "shin.L",
        "thigh.R", "shin.R",
    ]
    bone_order = [b for b in bone_order if b in name_to_pos]
    bone_index = {b: i for i, b in enumerate(bone_order)}

    segs = []
    def add_seg(a, b=None, tip=0.0):
        if a not in name_to_pos:
            return
        pa = name_to_pos[a]
        if b is not None and b in name_to_pos:
            pb = name_to_pos[b]
            d = pb - pa
            n = np.linalg.norm(d)
            segs.append((a, pa, pa + d / max(n, 1e-9) * (n + tip * 0.0)))
        else:
            segs.append((a, pa, pa))
    add_seg("gupen", "spine2")
    add_seg("spine2", "neck")
    add_seg("neck", "head")
    add_seg("head", "head_end" if "head_end" in name_to_pos else None)
    for s in ("L", "R"):
        add_seg("shoulder." + s, "upper_arm." + s)
        add_seg("upper_arm." + s, "forearm." + s)
        add_seg("forearm." + s, "shouzhang2." + s)
        # 手掌到指尖也归前臂骨，保证手和胳膊是一体的
        tip = "zhongzhi2." + s + "_end"
        if "forearm." + s in bone_index and "shouzhang2." + s in name_to_pos and tip in name_to_pos:
            segs.append(("forearm." + s, name_to_pos["shouzhang2." + s], name_to_pos[tip]))
        add_seg("thigh." + s, "shin." + s)
        add_seg("shin." + s, "foot." + s)
        # 脚掌到脚尖也归小腿骨，保证脚和腿是一体的
        toe_tip = "toe." + s + "_end"
        if "shin." + s in bone_index and "foot." + s in name_to_pos and toe_tip in name_to_pos:
            segs.append(("shin." + s, name_to_pos["foot." + s], name_to_pos[toe_tip]))

    # 骨盆向裆部延伸一段，让大腿根与腰部平滑过渡，避免抬腿时裤裆撕裂
    if "gupen" in name_to_pos and "thigh.L" in name_to_pos and "thigh.R" in name_to_pos:
        crotch = (name_to_pos["thigh.L"] + name_to_pos["thigh.R"]) * 0.5
        crotch = np.array([crotch[0], crotch[1], crotch[2] - 0.0004])
        segs.append(("gupen", name_to_pos["gupen"], crotch))

    seg_arr = [(bone_index[a], np.array(p0), np.array(p1)) for a, p0, p1 in segs if a in bone_index]
    if not seg_arr:
        raise RuntimeError("no bone segments")

    # 每个顶点到各骨骼线段的距离，取最近四个
    def seg_dist(p, a, b):
        d = b - a
        dd = float(np.dot(d, d))
        t = 0.0 if dd < 1e-16 else float(np.clip(np.dot(p - a, d) / dd, 0.0, 1.0))
        return float(np.linalg.norm(p - (a + d * t)))

    num_v = len(P)
    weights = np.zeros((num_v, len(bone_order)), np.float32)
    for i in range(num_v):
        p = P[i]
        best = []
        for bi, p0, p1 in seg_arr:
            d = p1 - p0
            dd = float(np.dot(d, d))
            t = 0.0 if dd < 1e-16 else float(np.clip(np.dot(p - p0, d) / dd, 0.0, 1.0))
            dist = float(np.linalg.norm(p - (p0 + d * t)))
            best.append((dist, bi))
        best.sort(key=lambda x: x[0])
        best = best[:4]
        ws = []
        for dist, bi in best:
            ws.append((bi, 1.0 / ((dist + 1e-5) ** 4)))
        total = sum(w for _, w in ws)
        for bi, w in ws:
            weights[i, bi] += w / total

    # 风衣下摆：全部绑到骨盆 gupen（腰），这样动腿时腰部不会被下摆带着走；
    # 下摆与裤腿的分界按到腿骨的距离判断，贴身部分也算下摆。
    if "gupen" in bone_index:
        # 整条腿/鞋在模型里可能是独立网格分量，这些分量内的顶点绝不能当衣摆
        key = {}
        node = np.zeros(num_v, int)
        for i in range(num_v):
            k = (int(round(P[i][0] * 1e6)), int(round(P[i][1] * 1e6)), int(round(P[i][2] * 1e6)))
            if k not in key:
                key[k] = len(key)
            node[i] = key[k]
        parent = list(range(len(key)))

        def find(a):
            while parent[a] != a:
                parent[a] = parent[parent[a]]
                a = parent[a]
            return a

        for tri in tris:
            a, b, c = node[tri[0]], node[tri[1]], node[tri[2]]
            ra, rb, rc = find(a), find(b), find(c)
            if ra != rb:
                parent[rb] = ra
            ra, rc = find(a), find(c)
            if ra != rc:
                parent[rc] = ra

        bounds = {}
        for i in range(num_v):
            r = find(node[i])
            b = bounds.get(r)
            if b is None:
                bounds[r] = [P[i][0], P[i][0], P[i][2], P[i][2]]
            else:
                b[0] = min(b[0], P[i][0]); b[1] = max(b[1], P[i][0])
                b[2] = min(b[2], P[i][2]); b[3] = max(b[3], P[i][2])
        leg_comp = set()
        shoe_comp = set()
        for r, b in bounds.items():
            if b[2] < 0.0025 and b[3] > 0.0060 and max(abs(b[0]), abs(b[1])) < 0.0035:
                leg_comp.add(r)
            if b[3] < 0.0025:
                shoe_comp.add(r)
        print("leg components", len(leg_comp), "shoe components", len(shoe_comp))

        leg_dist = np.full(num_v, 1e9, np.float32)
        foot_dist = np.full(num_v, 1e9, np.float32)
        for s in ("L", "R"):
            if "thigh." + s in name_to_pos and "shin." + s in name_to_pos:
                a, b = name_to_pos["thigh." + s], name_to_pos["shin." + s]
                for i in range(num_v):
                    leg_dist[i] = min(leg_dist[i], seg_dist(P[i], a, b))
            if "foot." + s in name_to_pos and "toe." + s + "_end" in name_to_pos:
                a, b = name_to_pos["foot." + s], name_to_pos["toe." + s + "_end"]
                for i in range(num_v):
                    foot_dist[i] = min(foot_dist[i], seg_dist(P[i], a, b))
        skirt = np.zeros(num_v, bool)
        for i in range(num_v):
            z = P[i][2]
            # z 下限覆盖到脚踝上方的下摆末端；离腿骨太近的才算裤腿
            if z < 0.0014 or z > 0.0096 or leg_dist[i] < 0.0010:
                continue
            r = find(node[i])
            if r in leg_comp or r in shoe_comp:
                continue  # 独立腿/鞋网格不参与衣摆
            if z < 0.0025 and foot_dist[i] < 0.0018:
                continue  # 裤脚/脚踝
            skirt[i] = True
        weights[skirt] = 0.0
        weights[skirt, bone_index["gupen"]] = 1.0
        print("skirt verts", int(skirt.sum()))

        # 臀部裤料跟大腿走，判定范围上移；中线附近仍留一点给腰部
        hip_thigh = np.zeros(num_v, bool)
        for i in range(num_v):
            z = P[i][2]
            if z < 0.0085 or z > 0.0095 or skirt[i]:
                continue
            if leg_dist[i] > 0.0018 or abs(P[i][0]) < 0.0005:
                continue
            hip_thigh[i] = True
        for i in np.where(hip_thigh)[0]:
            side = "L" if P[i][0] >= 0 else "R"
            ti = bone_index["thigh." + side]
            weights[i] = 0.0
            weights[i, ti] = 1.0
        print("hip thigh verts", int(hip_thigh.sum()))

        # 髋关节以上的腰胯、裤腰、上衣下摆全部跟 gupen，
        # 让腰和腿彻底分开，动腿时不会把腰往后带。
        gi = bone_index["gupen"]
        waist = (P[:, 2] >= 0.0095) & (P[:, 2] <= 0.0100)
        weights[waist] = 0.0
        weights[waist, gi] = 1.0
        print("waist verts", int(waist.sum()))

    # 手部三角形：按到手掌线段的距离判定（手骨已不参与蒙皮）
    hand_lines = []
    for s in ("L", "R"):
        a = name_to_pos.get("shouzhang2." + s)
        b = name_to_pos.get("zhongzhi2." + s + "_end")
        if a is not None and b is not None:
            hand_lines.append((a, b))
    hand_dist = np.full(num_v, 1e9, np.float32)
    for a, b in hand_lines:
        for i in range(num_v):
            hand_dist[i] = min(hand_dist[i], seg_dist(P[i], a, b))
    hand_tris = []
    for t in tris:
        if (hand_dist[t[0]] + hand_dist[t[1]] + hand_dist[t[2]]) / 3.0 < 0.0006:
            hand_tris.append(t)
    hand_tris = np.array(hand_tris, np.int64) if hand_tris else np.zeros((0, 3), np.int64)
    print("hand tris", len(hand_tris))

    # 保存
    os.makedirs(os.path.dirname(OUT_MESH), exist_ok=True)
    with open(OUT_MESH, "wb") as f:
        f.write(b"LWF1")
        f.write(struct.pack("<iiii", num_v, len(tris), len(hand_tris), len(bone_order)))
        for b in bone_order:
            nb = b.encode("utf-8")
            f.write(struct.pack("<i", len(nb)))
            f.write(nb)
            bind = np.linalg.inv(name_to_mat[b])
            f.write(bind.astype("<f4").tobytes(order="C"))
        vert_uv = np.array(split_uvs, np.float32)
        f.write(P.astype("<f4").tobytes(order="C"))
        f.write(N.astype("<f4").tobytes(order="C"))
        f.write(vert_uv.astype("<f4").tobytes(order="C"))
        idx = np.zeros((num_v, 4), np.int32)
        wt = np.zeros((num_v, 4), np.float32)
        for i in range(num_v):
            order = np.argsort(weights[i])[::-1][:4]
            for k in range(4):
                idx[i, k] = int(order[k])
                wt[i, k] = float(weights[i, order[k]])
        f.write(idx.astype("<i4").tobytes(order="C"))
        f.write(wt.astype("<f4").tobytes(order="C"))
        f.write(tris.astype("<i4").tobytes(order="C"))
        f.write(hand_tris.astype("<i4").tobytes(order="C"))

    # 贴图：原图 8K 太大（显存约 200MB+），压到 2K 足够游戏内使用
    tex_img = Image.open(TEX).convert("RGB")
    if max(tex_img.size) > 2048:
        tex_img.thumbnail((2048, 2048), Image.LANCZOS)
    tex_img.save(OUT_TEX, quality=88)
    print("saved", OUT_MESH, OUT_TEX, os.path.getsize(OUT_MESH), os.path.getsize(OUT_TEX))

    # 验证渲染（Root 空间，正面 = 从 +Y 看）
    tex = Image.open(OUT_TEX).convert("RGB")
    tw, th = tex.size
    texnp = np.array(tex)
    uv_for_tri = vert_uv[tris]
    W, H = 600, 800
    xmin, xmax = P[:, 0].min(), P[:, 0].max()
    zmin, zmax = P[:, 2].min(), P[:, 2].max()
    sc = min((W - 20) / (xmax - xmin), (H - 20) / (zmax - zmin))
    cx, cz = (xmin + xmax) / 2, (zmin + zmax) / 2
    img = np.full((H, W, 3), 255, np.uint8)
    zb = np.full((H, W), -1e9)
    order = np.argsort(P[tris[:, 0]][:, 1] + P[tris[:, 1]][:, 1] + P[tris[:, 2]][:, 1])
    for ti in order:
        t = tris[ti]
        p0, p1, p2 = P[t[0]], P[t[1]], P[t[2]]
        y0, y1, y2 = p0[1], p1[1], p2[1]
        a = (p1[0] - p0[0]) * (p2[2] - p0[2]) - (p1[2] - p0[2]) * (p2[0] - p0[0])
        if abs(a) < 1e-14:
            continue
        if a < 0:
            p1, p2 = p2, p1; y1, y2 = y2, y1
            a = -a
            uv0, uv1, uv2 = uv_for_tri[ti][0], uv_for_tri[ti][2], uv_for_tri[ti][1]
        else:
            uv0, uv1, uv2 = uv_for_tri[ti][0], uv_for_tri[ti][1], uv_for_tri[ti][2]
        xs = [p0[0], p1[0], p2[0]]; zs = [p0[2], p1[2], p2[2]]
        minx = max(int((min(xs) - cx) * sc + W / 2), 0)
        maxx = min(int((max(xs) - cx) * sc + W / 2) + 1, W - 1)
        miny = max(int(H / 2 - (max(zs) - cz) * sc), 0)
        maxy = min(int(H / 2 - (min(zs) - cz) * sc) + 1, H - 1)
        for py in range(miny, maxy + 1):
            zz = cz + (H / 2 - py) / sc
            for px in range(minx, maxx + 1):
                xx = cx + (px - W / 2) / sc
                w0 = ((p1[0] - xx) * (p2[2] - zz) - (p2[0] - xx) * (p1[2] - zz)) / a
                w1 = ((p2[0] - xx) * (p0[2] - zz) - (p0[0] - xx) * (p2[2] - zz)) / a
                w2 = 1 - w0 - w1
                if w0 < 0 or w1 < 0 or w2 < 0:
                    continue
                yy = w0 * y0 + w1 * y1 + w2 * y2
                if yy <= zb[py, px]:
                    continue
                zb[py, px] = yy
                u = w0 * uv0[0] + w1 * uv1[0] + w2 * uv2[0]
                v = w0 * uv0[1] + w1 * uv1[1] + w2 * uv2[1]
                tx = int(np.clip(u, 0, 0.999) * tw)
                ty = int((1 - np.clip(v, 0, 0.999)) * th)
                img[py, px] = texnp[ty, tx]
    Image.fromarray(img).save(os.path.join(BASE, "rig_check.png"))
    print("rig_check saved")


if __name__ == "__main__":
    main()
