"""在 Blender 中生成 Claude 的可编辑绑定工程（模型 + 游戏老师骨架 + 权重 + 贴图）。

用法：blender.exe -b -P build_blend.py
输出：d:/G/Worst Class Ever/mod开发/Claude/claude_绑定.blend
"""
import json
import os
import struct

import bpy
import numpy as np
from mathutils import Matrix, Vector

BASE = r"d:/G/Worst Class Ever/mod开发/Claude"
MESH_PATH = os.path.join(BASE, "src", "claude.mesh")
REST_PATH = r"d:/G/Worst Class Ever/mod开发/梁武锋/teacher_rest.json"
OUT_PATH = os.path.join(BASE, "claude_绑定.blend")

# 游戏骨架坐标只有约 0.017 米高，放大到米级方便在 Blender 里编辑动作
SCALE = 100.0

BONE_ORDER = [
    "gupen", "spine1", "spine2", "neck", "head",
    "shoulder.L", "upper_arm.L", "forearm.L",
    "shoulder.R", "upper_arm.R", "forearm.R",
    "thigh.L", "shin.L", "thigh.R", "shin.R",
]


def read_mesh(path):
    d = open(path, "rb").read()
    o = 4
    nv, nt, nb, ns = struct.unpack_from("<4i", d, o)
    o += 16
    names = []
    for _ in range(nb):
        ln = struct.unpack_from("<i", d, o)[0]
        o += 4
        names.append(d[o:o + ln].decode("utf-8"))
        o += ln + 64
    P = np.frombuffer(d, dtype="<f4", count=nv * 3, offset=o).reshape(-1, 3).copy()
    o += nv * 12
    N = np.frombuffer(d, dtype="<f4", count=nv * 3, offset=o).reshape(-1, 3).copy()
    o += nv * 12
    UV = np.frombuffer(d, dtype="<f4", count=nv * 2, offset=o).reshape(-1, 2).copy()
    o += nv * 8
    idx = np.frombuffer(d, dtype="<i4", count=nv * 4, offset=o).reshape(-1, 4).copy()
    o += nv * 16
    w = np.frombuffer(d, dtype="<f4", count=nv * 4, offset=o).reshape(-1, 4).copy()
    o += nv * 16
    subs = []
    for _ in range(ns):
        tri_count, tex = struct.unpack_from("<ii", d, o)
        o += 8
        tri = np.frombuffer(d, dtype="<i4", count=tri_count * 3, offset=o).reshape(-1, 3).copy()
        o += tri_count * 12
        subs.append((tri, tex))
    return names, P, N, UV, idx, w, subs


def make_material(tex_index):
    mat = bpy.data.materials.new(name="Claude_%d" % tex_index)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        return mat
    tex_path = os.path.join(BASE, "src", "claude_tex%d.png" % tex_index)
    if os.path.exists(tex_path):
        img = bpy.data.images.load(tex_path, check_existing=True)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        tex.location = (-400, 200)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if "Roughness" in bsdf.inputs:
        bsdf.inputs["Roughness"].default_value = 0.85
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def main():
    rest = json.load(open(REST_PATH, encoding="utf-8"))["bones"]
    bone_pos = {}
    bone_parent = {}
    bone_matrix = {}
    for name in BONE_ORDER:
        if name not in rest:
            continue
        m = np.array(rest[name]["matrix"], float).reshape(4, 4)
        # 与网格一致地镜像 X，得到 Blender 中的骨骼世界矩阵
        mirror = np.diag([-1.0, 1.0, 1.0, 1.0])
        bone_matrix[name] = mirror @ m @ mirror
        bone_pos[name] = Vector((-float(m[0, 3]) * SCALE, float(m[1, 3]) * SCALE, float(m[2, 3]) * SCALE))
        bone_parent[name] = rest[name].get("parent")

    names, P, N, UV, idx, w, subs = read_mesh(MESH_PATH)

    # 清空默认场景
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30

    # 骨架：位置镜像 X，保持 Z 上、面向 +Y
    arm_data = bpy.data.armatures.new("ClaudeRig")
    arm_obj = bpy.data.objects.new("ClaudeRig", arm_data)
    scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    children = {name: [] for name in BONE_ORDER}
    for name in BONE_ORDER:
        parent = bone_parent.get(name)
        if parent in children:
            children[parent].append(name)

    # 骨骼沿肢体摆放：头在关节，尾巴指向下一个关节，roll 让局部 Z 轴朝角色前方，
    # 这样骨架形状与模型的 T-pose 完全对应，方便在 Blender 里摆动作。
    edit_bones = {}
    for name in BONE_ORDER:
        if name not in bone_pos:
            continue
        eb = arm_data.edit_bones.new(name)
        eb.head = bone_pos[name]
        edit_bones[name] = eb
    for name, eb in edit_bones.items():
        parent = bone_parent.get(name)
        if parent in edit_bones:
            eb.parent = edit_bones[parent]
        kids = [k for k in children.get(name, []) if k in edit_bones]
        if kids:
            direction = bone_pos[kids[0]] - bone_pos[name]
        elif parent in bone_pos:
            direction = bone_pos[name] - bone_pos[parent]
        else:
            direction = Vector((0.0, 0.0, 0.15))
        if direction.length < 1e-6:
            direction = Vector((0.0, 0.0, 0.15))
        eb.tail = eb.head + direction.normalized() * max(direction.length, 0.15)
        try:
            forward = Vector((0.0, -1.0, 0.0))
            # 骨骼方向与前向平行时改用世界上方做 roll 参考，避免退化
            ref = Vector((0.0, 0.0, 1.0)) if abs(direction.normalized().dot(forward)) > 0.95 else forward
            eb.align_roll(ref)
        except Exception:
            pass
    bpy.ops.object.mode_set(mode="OBJECT")

    # 网格：镜像 X 保持左右正确，绕序翻转
    verts = [(-float(p[0]) * SCALE, float(p[1]) * SCALE, float(p[2]) * SCALE) for p in P]
    norms = [(-float(n[0]), float(n[1]), float(n[2])) for n in N]
    faces = []
    face_mats = []
    for si, (tri, tex) in enumerate(subs):
        for t in tri:
            faces.append((int(t[0]), int(t[2]), int(t[1])))
            face_mats.append(si)

    mesh = bpy.data.meshes.new("ClaudeMesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    try:
        mesh.normals_split_custom_set_from_vertices(norms)
    except Exception:
        pass
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        uv = UV[loop.vertex_index]
        uv_layer.data[loop.index].uv = (float(uv[0]), float(uv[1]))

    obj = bpy.data.objects.new("Claude", mesh)
    scene.collection.objects.link(obj)

    tex_seen = []
    for _, tex in subs:
        if tex not in tex_seen:
            tex_seen.append(tex)
    for si, (_, tex) in enumerate(subs):
        mesh.materials.append(make_material(tex))
    poly_index = 0
    for si, (tri, _) in enumerate(subs):
        for _ in range(len(tri)):
            mesh.polygons[poly_index].material_index = si
            poly_index += 1

    # 权重：按 (骨骼, 量化权重) 批量写入，避免逐顶点调用导致极慢
    groups = {}
    for name in names:
        groups[name] = obj.vertex_groups.new(name=name)
    from collections import defaultdict
    buckets = defaultdict(list)
    for vi in range(len(P)):
        for k in range(4):
            weight = float(w[vi][k])
            if weight <= 0.0001:
                continue
            bi = int(idx[vi][k])
            if 0 <= bi < len(names):
                buckets[(names[bi], round(weight, 3))].append(vi)
    for (bone_name, weight), verts_list in buckets.items():
        groups[bone_name].add(verts_list, weight, "REPLACE")

    # 绑定
    obj.parent = arm_obj
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj

    # 模型是 A-pose（手臂下垂），游戏骨架是 T-pose，按权重顶点把手臂骨骼摆到模型的实际方向，
    # 再应用为静止姿势，网格保持不变。
    def verts_of(bone_name, threshold=0.35):
        if bone_name not in names:
            return []
        bi = names.index(bone_name)
        result = []
        for vi in range(len(P)):
            for k in range(4):
                if int(idx[vi][k]) == bi and float(w[vi][k]) > threshold:
                    result.append(vi)
                    break
        return result

    def to_blender(point):
        return Vector((-float(point[0]) * SCALE, float(point[1]) * SCALE, float(point[2]) * SCALE))

    def set_pose_bone(bone_name, head, direction, roll_ref=Vector((0.0, 0.0, 1.0))):
        pb = arm_obj.pose.bones.get(bone_name)
        if pb is None or direction.length < 1e-6:
            return
        y_axis = direction.normalized()
        z_axis = roll_ref - y_axis * roll_ref.dot(y_axis)
        if z_axis.length < 1e-6:
            z_axis = Vector((0.0, -1.0, 0.0)) - y_axis * Vector((0.0, -1.0, 0.0)).dot(y_axis)
        if z_axis.length < 1e-6:
            z_axis = Vector((1.0, 0.0, 0.0)) - y_axis * y_axis.x
        z_axis.normalize()
        x_axis = y_axis.cross(z_axis)
        pb.matrix = Matrix((
            (x_axis.x, y_axis.x, z_axis.x, head.x),
            (x_axis.y, y_axis.y, z_axis.y, head.y),
            (x_axis.z, y_axis.z, z_axis.z, head.z),
            (0.0, 0.0, 0.0, 1.0),
        ))

    def adjust_arm(side):
        upper_name = "upper_arm." + side
        fore_name = "forearm." + side
        if upper_name not in edit_bones or fore_name not in edit_bones:
            return
        upper_verts = [to_blender(P[i]) for i in verts_of(upper_name)]
        fore_verts = [to_blender(P[i]) for i in verts_of(fore_name)]
        if not upper_verts or not fore_verts:
            return
        shoulder = bone_pos[upper_name]
        upper_center = sum(upper_verts, Vector()) / len(upper_verts)
        fore_center = sum(fore_verts, Vector()) / len(fore_verts)
        elbow = (upper_center + fore_center) * 0.5
        wrist = max(fore_verts, key=lambda p: (p - shoulder).length)
        set_pose_bone(upper_name, shoulder, elbow - shoulder)
        bpy.context.view_layer.update()
        set_pose_bone(fore_name, elbow, wrist - elbow)
        bpy.context.view_layer.update()

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    adjust_arm("L")
    adjust_arm("R")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    # 视图设置：骨架显示在模型之上，方便编辑动作
    arm_data.display_type = "OCTAHEDRAL"
    arm_obj.show_in_front = True
    obj.show_in_front = False

    bpy.ops.wm.save_as_mainfile(filepath=OUT_PATH)
    print("saved", OUT_PATH)


if __name__ == "__main__":
    main()
