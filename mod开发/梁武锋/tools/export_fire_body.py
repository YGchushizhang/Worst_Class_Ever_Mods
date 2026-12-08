"""用梁武锋的人物网格做底座，完全按 火焰特效.blend 的球体流程烘焙：

    Displace（Voronoi + 空物体上升） -> Remesh(Smooth) -> Subsurf

Remesh 会把人物融成一整块封闭曲面，Subsurf 再把棱角磨圆，
所以得到的是“人物形状的一坨火焰”，和 blend 里球体的处理方式一致。

底座取 punch_verts.bin 第 0 帧（蓄力时的姿势）。
另外计算左右拳头在蓄力姿势下的位置，写入 fire_hands.bin，供游戏里放手部火球。
"""
import bpy
import struct

ROOT = r"d:\G\Worst Class Ever\mod开发\梁武锋"
BLEND = ROOT + r"\火焰特效\火焰特效.blend"
MODEL = ROOT + r"\src\model.mesh"
PUNCH = ROOT + r"\src\punch_verts.bin"
OUT = ROOT + r"\src\fire_body.bin"
OUT_HANDS = ROOT + r"\src\fire_hands.bin"
OUT_ANCHORS = ROOT + r"\src\fire_anchors.bin"
FRAME_START = 1
FRAME_COUNT = 32
FRAME_STEP = 2
FPS = 24
DISPLACE_STRENGTH = -0.32
# 身体火焰比人物略大一圈；不再整体向上拉伸（各部位火球自己拉高）
SCALE_XY = 1.07
SCALE_Z = 1.0
ANCHOR_BONES = ["head", "spine2", "upper_arm.L", "upper_arm.R",
                "thigh.L", "thigh.R", "shin.L", "shin.R"]
REMESH_OCTREE = 5
SUBSURF_LEVELS = 1


def read_model_mesh(path):
    with open(path, "rb") as fp:
        raw = fp.read()
    if raw[:4] != b"LWF1":
        raise RuntimeError("model.mesh magic mismatch")
    offset = 4
    vertex_count, tri_count, hand_tri_count, bone_count = struct.unpack_from("<iiii", raw, offset)
    offset += 16

    bone_names = []
    bindposes = []
    for _ in range(bone_count):
        name_len = struct.unpack_from("<i", raw, offset)[0]
        offset += 4
        bone_names.append(raw[offset:offset + name_len].decode("utf-8"))
        offset += name_len
        bindposes.append(struct.unpack_from("<16f", raw, offset))
        offset += 64

    verts = [struct.unpack_from("<3f", raw, offset + i * 12) for i in range(vertex_count)]
    offset += vertex_count * 12
    offset += vertex_count * 12  # normals
    offset += vertex_count * 8   # uvs

    bone_indices = []
    for i in range(vertex_count):
        bone_indices.append(struct.unpack_from("<4i", raw, offset + i * 16))
    offset += vertex_count * 16
    bone_weights = []
    for i in range(vertex_count):
        bone_weights.append(struct.unpack_from("<4f", raw, offset + i * 16))
    offset += vertex_count * 16

    tris = list(struct.unpack_from("<%di" % (tri_count * 3), raw, offset))
    return vertex_count, verts, tris, bone_names, bindposes, bone_indices, bone_weights


def read_punch_pose(path, frame_index=0):
    with open(path, "rb") as fp:
        raw = fp.read()
    vertex_count, frame_count = struct.unpack_from("<ii", raw, 0)
    if frame_index >= frame_count:
        raise RuntimeError("punch frame out of range")
    offset = 8 + frame_index * vertex_count * 12
    flat = struct.unpack_from("<%df" % (vertex_count * 3), raw, offset)
    return [tuple(flat[i * 3:i * 3 + 3]) for i in range(vertex_count)]


def bone_rest_position(bindpose):
    # bindpose = 网格空间 -> 骨骼空间，所以骨骼在世界（网格）空间的位置 = bindpose 逆矩阵的平移
    m = bindpose
    r00, r01, r02, tx = m[0], m[1], m[2], m[3]
    r10, r11, r12, ty = m[4], m[5], m[6], m[7]
    r20, r21, r22, tz = m[8], m[9], m[10], m[11]
    # 逆矩阵的平移 = -R^T * t
    return (
        -(r00 * tx + r10 * ty + r20 * tz),
        -(r01 * tx + r11 * ty + r21 * tz),
        -(r02 * tx + r12 * ty + r22 * tz),
    )


def dominant_bone(bone_indices, bone_weights, i):
    best = -1
    best_w = -1.0
    for k in range(4):
        if bone_weights[i][k] > best_w:
            best_w = bone_weights[i][k]
            best = bone_indices[i][k]
    return best, best_w


vertex_count, base_verts, tris, bone_names, bindposes, bone_indices, bone_weights = read_model_mesh(MODEL)
punch_verts = read_punch_pose(PUNCH, 0)
print("body verts", vertex_count, "tris", len(tris) // 3)
print("bones", bone_names)

hand_positions = {}
for side in ("R", "L"):
    arm_name = "forearm." + side
    if arm_name not in bone_names:
        continue
    arm_index = bone_names.index(arm_name)
    bone_pos = bone_rest_position(bindposes[arm_index])
    candidates = []
    for i in range(vertex_count):
        dom, weight = dominant_bone(bone_indices, bone_weights, i)
        if dom != arm_index or weight < 0.5:
            continue
        p = base_verts[i]
        d = ((p[0] - bone_pos[0]) ** 2 + (p[1] - bone_pos[1]) ** 2 + (p[2] - bone_pos[2]) ** 2) ** 0.5
        candidates.append((d, i))
    if not candidates:
        continue
    candidates.sort(reverse=True)
    take = max(6, len(candidates) // 10)
    chosen = [i for _, i in candidates[:take]]
    cx = sum(punch_verts[i][0] for i in chosen) / len(chosen)
    cy = sum(punch_verts[i][1] for i in chosen) / len(chosen)
    cz = sum(punch_verts[i][2] for i in chosen) / len(chosen)
    hand_positions[side] = (cx, cy, cz)
    print("hand", side, "verts", len(chosen), "pos", round(cx, 3), round(cy, 3), round(cz, 3))

with open(OUT_HANDS, "wb") as fp:
    fp.write(b"WFH1")
    right = hand_positions.get("R", (0.0, 0.0, 0.0))
    left = hand_positions.get("L", (0.0, 0.0, 0.0))
    fp.write(struct.pack("<6f", right[0], right[1], right[2], left[0], left[1], left[2]))
print("written", OUT_HANDS)

# 身体各部位的火球锚点
anchors = []
for name in ANCHOR_BONES:
    if name == "head":
        # 头部顶点权重被 neck/spine2 占主导，直接取最高处 3% 顶点
        zs = sorted(p[2] for p in punch_verts)
        cut = zs[int(len(zs) * 0.97)]
        chosen = [i for i, p in enumerate(punch_verts) if p[2] >= cut]
    else:
        if name not in bone_names:
            continue
        bone_index = bone_names.index(name)
        chosen = []
        for i in range(vertex_count):
            dom, weight = dominant_bone(bone_indices, bone_weights, i)
            if dom == bone_index and weight >= 0.5:
                chosen.append(i)
    if len(chosen) >= 4:
        cx = sum(punch_verts[i][0] for i in chosen) / len(chosen)
        cy = sum(punch_verts[i][1] for i in chosen) / len(chosen)
        cz = sum(punch_verts[i][2] for i in chosen) / len(chosen)
    else:
        cx, cy, cz = bone_rest_position(bindposes[bone_names.index(name)])
    anchors.append((cx, cy, cz))
    print("anchor", name, "verts", len(chosen), "pos", round(cx, 3), round(cy, 3), round(cz, 3))

bpy.ops.wm.open_mainfile(filepath=BLEND)
scene = bpy.context.scene

mesh = bpy.data.meshes.new("WuFengBodyFire")
mesh.from_pydata(punch_verts, [], [tuple(tris[i:i + 3]) for i in range(0, len(tris), 3)])
mesh.validate()
for poly in mesh.polygons:
    poly.use_smooth = True
obj = bpy.data.objects.new("WuFengBodyFire", mesh)
scene.collection.objects.link(obj)

texture = bpy.data.textures["纹理"]
empty = bpy.data.objects["空物体"]

# 先固定拓扑：Remesh + Subsurf 只做一次，得到一整块圆润的底座。
# 如果每帧都 Remesh，体素拓扑会变化，游戏里逐帧切换就会闪。
remesh = obj.modifiers.new("FireRemesh", "REMESH")
remesh.mode = "SMOOTH"
remesh.octree_depth = REMESH_OCTREE
remesh.scale = 0.9
subsurf = obj.modifiers.new("FireSubsurf", "SUBSURF")
subsurf.levels = SUBSURF_LEVELS
subsurf.render_levels = SUBSURF_LEVELS

deps = bpy.context.evaluated_depsgraph_get()
deps.update()
evaluated = obj.evaluated_get(deps)
rounded = bpy.data.meshes.new_from_object(evaluated)
obj.modifiers.clear()
old_mesh = obj.data
obj.data = rounded
bpy.data.meshes.remove(old_mesh)
for poly in obj.data.polygons:
    poly.use_smooth = True
print("rounded base verts", len(obj.data.vertices), "polys", len(obj.data.polygons))
BOTTOM_Z = min(v.co.z for v in obj.data.vertices)
BASE_MAX_Z = max(v.co.z for v in obj.data.vertices)
print("bottom z", round(BOTTOM_Z, 4))

# 锚点跟随身体火焰一起缩放，保证火球落在放大后的身体上；
# 头部锚点压到圆润后的头顶附近，避免悬空
with open(OUT_ANCHORS, "wb") as fp:
    fp.write(b"WFA1")
    fp.write(struct.pack("<i", len(anchors)))
    for index, a in enumerate(anchors):
        x, y, z = a
        if index == 0 and z > BASE_MAX_Z - 0.08:
            z = BASE_MAX_Z - 0.08
        x *= SCALE_XY
        y *= SCALE_XY
        z = BOTTOM_Z + (z - BOTTOM_Z) * SCALE_Z
        fp.write(struct.pack("<3f", x, y, z))
print("written", OUT_ANCHORS)

# 再对固定拓扑的底座逐帧做 Displace
displace = obj.modifiers.new("FireDisplace", "DISPLACE")
displace.texture = texture
displace.texture_coords = "OBJECT"
displace.texture_coords_object = empty
displace.direction = "NORMAL"
displace.mid_level = 0.5
displace.strength = DISPLACE_STRENGTH

frames = []
for i in range(FRAME_COUNT):
    f = FRAME_START + i * FRAME_STEP
    scene.frame_set(f)
    deps.update()
    ev = obj.evaluated_get(deps)
    me = ev.to_mesh()
    me.calc_loop_triangles()

    flat_verts = []
    for v in me.vertices:
        x = v.co.x * SCALE_XY
        y = v.co.y * SCALE_XY
        z = BOTTOM_Z + (v.co.z - BOTTOM_Z) * SCALE_Z
        flat_verts.extend((x, y, z))
    flat_normals = []
    for v in me.vertices:
        nx = v.normal.x / SCALE_XY
        ny = v.normal.y / SCALE_XY
        nz = v.normal.z / SCALE_Z
        length = (nx * nx + ny * ny + nz * nz) ** 0.5
        if length > 1e-6:
            nx /= length
            ny /= length
            nz /= length
        flat_normals.extend((nx, ny, nz))
    indices = []
    for tri in me.loop_triangles:
        indices.extend(tri.vertices)
    frames.append((len(me.vertices), flat_verts, flat_normals, indices))
    ev.to_mesh_clear()
    if f % 8 == 0:
        print("baked frame", f, "verts", frames[-1][0])

with open(OUT, "wb") as fp:
    fp.write(b"WFF1")
    fp.write(struct.pack("<ii", len(frames), FPS))
    for count, flat_verts, flat_normals, indices in frames:
        fp.write(struct.pack("<ii", count, len(indices)))
        fp.write(struct.pack("<%df" % len(flat_verts), *flat_verts))
        fp.write(struct.pack("<%df" % len(flat_normals), *flat_normals))
        fp.write(struct.pack("<%di" % len(indices), *indices))
print("written", OUT, "frames", len(frames))
