import bpy

path = r"D:\G\Worst Class Ever\mod开发\梁武锋\_model\tripo_convert_e03da35d-7cef-4d25-adc2-ece85e1743e7.fbx"
bpy.ops.import_scene.fbx(filepath=path)
print("LiangWufeng FBX imported:", path)
