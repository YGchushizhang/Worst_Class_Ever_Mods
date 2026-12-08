"""导出大肥鱼模型作为杀鲸霸拳的飞行虚影网格（双臂上举、头朝 +Z、尺寸对齐原鲸鱼）。"""
import bpy, os, struct, math
import numpy as np
from mathutils import Matrix, Vector

BASE = r"D:\G\Worst Class Ever\mod开发\梁武锋"
SRC = r"D:\G\Worst Class Ever\mod开发\大肥鱼\上班鱼_by_木子恶魔_f2d5f0024ae8b34c6543bb82896791ac\FBX\肥鱼克.fbx"
OUT_DIR = os.path.join(BASE, "src")
TARGET_MAX = 0.16  # 与原鲸鱼网格同量级，配合 36 倍生成约 5.8m 的虚影

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)

# 1) 双臂向上举起（外倾 45°，避免穿进头发）
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode='POSE')


def raise_arm(name, sign):
    pb = arm.pose.bones.get(name)
    if pb is None:
        print("missing bone", name)
        return
    rest = pb.bone.matrix_local  # armature 空间
    head = rest.translation.copy()
    ydir = (rest.to_3x3() @ Vector((0, 1, 0))).normalized()
    target = Vector((sign * 0.7071, 0.0, 0.7071))
    rot = ydir.rotation_difference(target)
    Rw = rot.to_matrix().to_4x4()
    pb.matrix = Matrix.Translation(head) @ Rw @ Matrix.Translation(-head) @ rest


raise_arm('upper_arm.L', 1.0)
raise_arm('upper_arm.R', -1.0)
bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')

# 2) 合并全部网格（姿态已烘焙）
deps = bpy.context.evaluated_depsgraph_get()
allv, alln, alluv, allt = [], [], [], []
offset = 0
for obj in bpy.data.objects:
    if obj.type != 'MESH':
        continue
    ev = obj.evaluated_get(deps)
    me = bpy.data.meshes.new_from_object(ev, depsgraph=deps)
    me.transform(obj.matrix_world)
    verts = np.array([v.co[:] for v in me.vertices], np.float64)
    nrm = np.array([v.normal[:] for v in me.vertices], np.float64)
    uvs = np.zeros((len(me.vertices), 2), np.float64)
    uv_layer = me.uv_layers.active
    seen = np.zeros(len(me.vertices), bool)
    if uv_layer is not None:
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                if not seen[vi]:
                    uvs[vi] = uv_layer.data[li].uv
                    seen[vi] = True
    me.calc_loop_triangles()
    tris = np.array([list(t.vertices) for t in me.loop_triangles], np.int64) + offset
    allv.append(verts)
    alln.append(nrm)
    alluv.append(uvs)
    allt.append(tris)
    offset += len(verts)
    bpy.data.meshes.remove(me)

verts = np.concatenate(allv)
nrm = np.concatenate(alln)
uvs = np.concatenate(alluv)
tris = np.concatenate(allt)

# 3) 归一化尺寸并居中
dim = verts.max(0) - verts.min(0)
scale = TARGET_MAX / float(dim.max())
center = (verts.min(0) + verts.max(0)) * 0.5
verts = (verts - center) * scale

# 4) Blender Z-up -> Unity：绕 Z 转 -90°，再交换 y/z（与鲸鱼导出一致）
RZ = np.array(Matrix.Rotation(math.radians(-90.0), 3, "Z"))
v = verts @ RZ.T
n = nrm @ RZ.T
vu = np.stack([v[:, 0], v[:, 2], v[:, 1]], axis=1)
nu = np.stack([n[:, 0], n[:, 2], n[:, 1]], axis=1)
# Unity 映射翻转手性，交换后两个顶点把绕序转回来
tris = tris[:, [0, 2, 1]]

path = os.path.join(OUT_DIR, "fish.mesh")
with open(path, "wb") as f:
    f.write(b"WFX1")
    f.write(struct.pack("<ii", len(vu), len(tris)))
    f.write(vu.astype("<f4").tobytes(order="C"))
    f.write(nu.astype("<f4").tobytes(order="C"))
    f.write(uvs.astype("<f4").tobytes(order="C"))
    f.write(tris.astype("<i4").tobytes(order="C"))

mn = vu.min(0)
mx = vu.max(0)
print("saved", path, os.path.getsize(path))
print("verts", len(vu), "tris", len(tris))
print("Unity bbox", np.round(mn, 4), np.round(mx, 4))
# 头应在 +Y 顶端，脚在 -Y 底端
ys = vu[:, 1]
print("top(y max) sample", np.round(vu[ys.argmax()], 4), "bottom", np.round(vu[ys.argmin()], 4))
print("done")
