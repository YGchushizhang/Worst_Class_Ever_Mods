"""导出杀鲸霸拳用的鲸鱼/能量罩网格（修正三角形绕序，适配 Unity 右手->左手镜像）。"""
import bpy, os, struct, math
import numpy as np
from mathutils import Matrix, Vector

BASE = r"D:\G\Worst Class Ever\mod开发\梁武锋"
SRC_FX = os.path.join(BASE, "杀鲸霸拳", "PF_PlayerSharkMoby")
FBX = os.path.join(SRC_FX, "PF_PlayerSharkMoby.fbx")
OUT_DIR = os.path.join(BASE, "src")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)

RZ = Matrix.Rotation(math.radians(-90.0), 4, "Z")


def bake_object(obj):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    me = bpy.data.meshes.new_from_object(ev, depsgraph=deps)
    me.transform(obj.matrix_world)
    verts = np.array([v.co[:] for v in me.vertices], np.float64)
    me.calc_loop_triangles()
    nrm = np.array([v.normal[:] for v in me.vertices], np.float64)
    uv_layer = me.uv_layers.active
    uvs = np.zeros((len(me.vertices), 2), np.float64)
    seen = np.zeros(len(me.vertices), bool)
    if uv_layer is not None:
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                if not seen[vi]:
                    uvs[vi] = uv_layer.data[li].uv
                    seen[vi] = True
    tris = np.array([list(t.vertices) for t in me.loop_triangles], np.int64)
    # Unity 映射会翻转手性，交换后两个顶点把绕序转回来
    tris = tris[:, [0, 2, 1]]

    center = (verts.min(0) + verts.max(0)) * 0.5
    v = verts - center
    v = np.array([(RZ @ Vector(p))[:] for p in v])
    n = np.array([(RZ.to_3x3() @ Vector(p))[:] for p in nrm])
    vu = np.stack([v[:, 0], v[:, 2], v[:, 1]], axis=1)
    nu = np.stack([n[:, 0], n[:, 2], n[:, 1]], axis=1)
    bpy.data.meshes.remove(me)
    return vu, nu, uvs, tris


def save_mesh(path, vu, nu, uvs, tris):
    with open(path, "wb") as f:
        f.write(b"WFX1")
        f.write(struct.pack("<ii", len(vu), len(tris)))
        f.write(vu.astype("<f4").tobytes(order="C"))
        f.write(nu.astype("<f4").tobytes(order="C"))
        f.write(uvs.astype("<f4").tobytes(order="C"))
        f.write(tris.astype("<i4").tobytes(order="C"))
    print("saved", path, os.path.getsize(path))


for name, out in (("moby-dick", "shark.mesh"), ("PowerUpShield", "shield.mesh")):
    obj = bpy.data.objects.get(name)
    if obj is None:
        print("missing", name)
        continue
    vu, nu, uvs, tris = bake_object(obj)
    print(name, "verts", len(vu), "tris", len(tris),
          "bbox", np.round(vu.min(0), 4), np.round(vu.max(0), 4))
    # 校验绕序：取第一个三角形，法线与到中心的方向是否一致
    a, b, c = vu[tris[0][0]], vu[tris[0][1]], vu[tris[0][2]]
    n = np.cross(b - a, c - a)
    print("  tri normal", np.round(n / (np.linalg.norm(n) + 1e-9), 3),
          "center dir", np.round((a + b + c) / 3 / (np.linalg.norm((a + b + c) / 3) + 1e-9), 3))
    save_mesh(os.path.join(OUT_DIR, out), vu, nu, uvs, tris)

print("done")
