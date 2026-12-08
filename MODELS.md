# 第三方角色模型说明

为避免版权纠纷，本仓库**不包含**任何第三方角色模型及其派生文件，包括但不限于：

- `.blend` / `.blend1`
- `.vrm`
- `.fbx` / `.obj` / `.glb` / `.gltf`
- `.mesh` / `.bin` / `.pose`
- 模型贴图（`model.jpg`、`shark_tex.png`、`claude_tex*.png`、角色 PBR 贴图等）
- 第三方音乐和音效（`.mp3` / `.wav`）

这些文件只保留在作者本地，`.gitignore` 已阻止它们被再次提交。

## 补齐方式

从原模型作者处（大部分来自模之屋）下载对应模型，按下面的路径放到对应 MOD 文件夹即可。**不要把这些文件提交到本仓库。**

| MOD | 来源线索 | 需要放到 MOD 目录的文件 |
| --- | --- | --- |
| `Mods/梁武锋老师` | 模之屋「梁圣」by 糕冷阿影，源包 `梁圣_by_糕冷阿影_*.zip` | `model.mesh`、`model.jpg`、`fish.mesh`、`shark.mesh`、`shark_tex.png`、`shield.mesh`、`punch.pose`、`punch_verts.bin`、`exercise_verts.bin`、`walk_verts.bin`、`fire_body.bin`、`fire_hands.bin`、`fire_orb.bin`、`fire_anchors.bin` |
| `Mods/大肥鱼学生类型` | 模之屋「上班鱼」by 木子恶魔，源包 `上班鱼_by_木子恶魔_*.zip` | `model.vrm` |
| `Mods/Claude` | 模之屋「Claude」by SheepyLord，源包 `Claude_by_SheepyLord_*.7z` | `claude.mesh`、`claude_tex0.png` ~ `claude_tex7.png` |
| `Mods/奶龙` | 本地 `我是奶龙.blend` / 模之屋来源 | `nailong.vrm`、`textures/` 目录 |
| `Mods/凑企鹅` | 本地 `penguin.vrm` / 模之屋来源 | `penguin.vrm`、`凑企鹅建模/` 目录、`音效/` 目录 |
| `Mods/牢大` | 社区素材 | `牢大.png`、`牢大隐藏款.png`、`*.wav` |
| `Mods/WeatherBroadcast` | 第三方音乐 | `*.mp3` |

## 梁武锋的模型重建

梁武锋使用离线导出的 `.mesh` / `.bin`。如果本地没有现成文件，可在 `mod开发/梁武锋/tools/` 中使用 Blender 导出脚本，从自己下载的模型重新生成，然后复制到 `Mods/梁武锋老师/`。

## 占位图标

`Mods/兰陵王道具/item_icon.png` 和 `warning_icon.png` 是自制占位图，不属于任何第三方作品。替换成自己的图片时保持文件名不变即可。

## 下架 / 署名

如果你是某个模型或 MOD 的作者，认为本仓库的内容侵犯了你的权利，请提交 Issue 说明具体文件和诉求，我们会尽快删除或调整署名。
