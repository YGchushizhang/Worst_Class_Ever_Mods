# 第三方角色模型说明

## 已包含的模型

### Claude（`Mods/Claude`）

- 模型提供：SheepyLord；原始角色设计：ZipZipPipe。
- 许可：CC BY-NC-SA 4.0（原 readme 也声明 CC BY-NC 4.0，允许再分发）。
- 仓库包含运行所需文件：`claude.mesh`、`claude_tex0.png` ~ `claude_tex7.png`，以及开发目录中的绑定文件和贴图。
- 完整授权与署名见 [MODEL_LICENSES/Claude.md](MODEL_LICENSES/Claude.md)。
- 使用时必须保留署名，不得商用；再分发模型派生文件需继续使用 CC BY-NC-SA 4.0。

## 未包含的模型

以下模型因作者条款或缺少明确许可，**未随仓库分发**。请自行从原作者处获取并放到对应目录，不要提交回仓库。

| MOD | 来源线索 | 未包含原因 | 需要放到 MOD 目录的文件 |
| --- | --- | --- | --- |
| `Mods/大肥鱼学生类型` | 模之屋「上班鱼」by 木子恶魔，[下载页](https://www.aplaybox.com/details/model/GEpblLG297r7)，源包 `上班鱼_by_木子恶魔_*.zip` | 作者的《模型分享免责声明》明确写明**禁止二次配布**，不允许把模型文件再次上传/分享 | `model.vrm` |
| `Mods/梁武锋老师` | 模之屋「梁圣」by 糕冷阿影，[下载页](https://www.aplaybox.com/details/model/D7ZxEWGZw5Pm)，源包 `梁圣_by_糕冷阿影_*.zip` | 源包内没有授权/使用条款文件，无法确认是否允许再分发，需先取得作者许可 | `model.mesh`、`model.jpg`、`fish.mesh`、`shark.mesh`、`shark_tex.png`、`shield.mesh`、`punch.pose`、`punch_verts.bin`、`exercise_verts.bin`、`walk_verts.bin`、`fire_body.bin`、`fire_hands.bin`、`fire_orb.bin`、`fire_anchors.bin` |
| `Mods/奶龙` | 本地 `我是奶龙.blend` / 模之屋来源 | 没有作者许可文件，无法确认再分发权限 | `nailong.vrm`、`textures/` 目录 |
| `Mods/凑企鹅` | 本地 `penguin.vrm` / 模之屋来源 | 没有作者许可文件，无法确认再分发权限 | `penguin.vrm`、`凑企鹅建模/` 目录、`音效/` 目录 |
| `Mods/牢大` | 社区素材 | 图片/音频来源不明，无法确认再分发权限 | `牢大.png`、`牢大隐藏款.png`、`*.wav` |
| `Mods/WeatherBroadcast` | 第三方音乐 | 音乐版权归原权利人，未包含 | `*.mp3` |

## 原版模型下载地址

- 大肥鱼（蓝色大肥鱼 中转站上班版，作者：木子恶魔 / MZEM）  
  https://www.aplaybox.com/details/model/GEpblLG297r7
- 梁武锋（梁圣，作者：糕冷阿影）  
  https://www.aplaybox.com/details/model/D7ZxEWGZw5Pm

对应 MOD 文件夹内也附带了 `模型下载地址.txt`，请从原页面下载并仅作本地自用。

## 补齐方式

1. 从原模型作者处（大部分来自模之屋）下载对应模型。
2. 按上表路径放入对应 MOD 文件夹。
3. **不要把这些文件提交到本仓库**；`.gitignore` 已阻止大部分模型/音频扩展名。

## 梁武锋的模型重建

梁武锋使用离线导出的 `.mesh` / `.bin`。如果本地没有现成文件，可在 `mod开发/梁武锋/tools/` 中使用 Blender 导出脚本，从自己下载的模型重新生成，然后复制到 `Mods/梁武锋老师/`。

## 占位图标

`Mods/兰陵王道具/item_icon.png` 和 `warning_icon.png` 是自制占位图，不属于任何第三方作品。替换成自己的图片时保持文件名不变即可。

## 下架 / 署名

如果你是某个模型或 MOD 的作者，认为本仓库的内容侵犯了你的权利，请提交 Issue 说明具体文件和诉求，我们会尽快删除或调整署名。
