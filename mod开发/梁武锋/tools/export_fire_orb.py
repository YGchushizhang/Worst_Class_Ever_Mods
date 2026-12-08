"""把 火焰特效.blend 里球体的置换动画烘焙成游戏用的顶点序列（WFF1）。

固定拓扑版本：先对球体做一次 Remesh + Subsurf 得到圆润底座，
再逐帧做 Displace。这样每帧拓扑一致，游戏里可以帧间插值，不会闪。
"""
import bpy
import struct

BLEND = r"d:\G\Worst Class Ever\mod开发\梁武锋\火焰特效\火焰特效.blend"
OUT = r"d:\G\Worst Class Ever\mod开发\梁武锋\src\fire_orb.bin"
FRAME_START = 1
FRAME_END = 32
FPS = 24
EXPORT_SUBSURF_LEVELS = 1

bpy.ops.wm.open_mainfile(filepath=BLEND)
scene = bpy.context.scene
obj = bpy.data.objects["球体"]

# 记住原来的位移设置
displace_source = None
for mod in obj.modifiers:
    if mod.type == "DISPLACE":
        displace_source = mod
        break
if displace_source is None:
    raise RuntimeError("球体上没有 Displace 修改器")

saved = {
    "texture": displace_source.texture,
    "coords": displace_source.texture_coords,
    "coords_object": displace_source.texture_coords_object,
    "direction": displace_source.direction,
    "mid_level": displace_source.mid_level,
    "strength": displace_source.strength,
}
displace_source.show_viewport = False
displace_source.show_render = False

for mod in obj.modifiers:
    if mod.type == "SUBSURF":
        mod.levels = EXPORT_SUBSURF_LEVELS
        mod.render_levels = EXPORT_SUBSURF_LEVELS

# 固定拓扑：Remesh + Subsurf 只做一次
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
print("rounded orb verts", len(obj.data.vertices), "polys", len(obj.data.polygons))

displace = obj.modifiers.new("FireDisplace", "DISPLACE")
displace.texture = saved["texture"]
displace.texture_coords = saved["coords"]
displace.texture_coords_object = saved["coords_object"]
displace.direction = saved["direction"]
displace.mid_level = saved["mid_level"]
displace.strength = saved["strength"]

frames = []
for f in range(FRAME_START, FRAME_END + 1):
    scene.frame_set(f)
    deps.update()
    ev = obj.evaluated_get(deps)
    me = ev.to_mesh()
    me.calc_loop_triangles()

    verts = []
    for v in me.vertices:
        x, y, z = v.co
        # Blender Z 向上 -> Unity Y 向上
        verts.extend((x, z, -y))
    normals = []
    for v in me.vertices:
        x, y, z = v.normal
        normals.extend((x, z, -y))
    indices = []
    for tri in me.loop_triangles:
        indices.extend(tri.vertices)

    frames.append((len(me.vertices), verts, normals, indices))
    ev.to_mesh_clear()
    if f % 8 == 0:
        print("baked frame", f, "verts", frames[-1][0])

with open(OUT, "wb") as fp:
    fp.write(b"WFF1")
    fp.write(struct.pack("<ii", len(frames), FPS))
    for count, verts, normals, indices in frames:
        fp.write(struct.pack("<ii", count, len(indices)))
        fp.write(struct.pack("<%df" % len(verts), *verts))
        fp.write(struct.pack("<%df" % len(normals), *normals))
        fp.write(struct.pack("<%di" % len(indices), *indices))
print("written", OUT, "frames", len(frames))
