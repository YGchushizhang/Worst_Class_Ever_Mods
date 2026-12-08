# Worst Class Ever Mods

《Worst Class Ever（最差班级）》的 MOD 合集，包含 MOD 源码和编译好的成品。

## 目录

- `mod开发/`：各 MOD 的 C# 源码、配置覆盖、Blender/导出工具和构建脚本。
- `Mods/`：可直接复制到游戏 `Mods` 目录的成品 MOD。
- `MODELS.md`：第三方角色模型的来源、所需文件和补齐方式。
- `THIRD_PARTY.md`：第三方 MOD / 资源的版权说明。
- `LICENSE`：MIT，仅覆盖本仓库的原创代码。

## 安装

1. 备份游戏的 `Mods` 目录。
2. 把 `Mods/` 下需要的 MOD 文件夹复制到 `<游戏目录>/Worst Class Ever/Mods/`。
3. 如果使用「兰陵王道具」，必须同时安装前置 `MOD消息中枢`。
4. 角色模型未随仓库分发，按 [MODELS.md](MODELS.md) 自行补齐到对应 MOD 文件夹。

## 构建

- 需要 .NET SDK（工程目标为 `netstandard2.1`）。
- 各 MOD 的 `src/*.csproj` 通过 `GameManaged` 属性引用游戏 `Managed` DLL；换机器时需要改成自己的游戏路径。
- 进入对应 MOD 目录执行 `build.ps1`，加 `-Deploy` 可复制到本机游戏 `Mods`。

## 版权说明（重要）

- 本仓库包含 **梁武锋（梁圣）** 和 **Claude** 角色模型，均已获得作者允许二次配布的配布规则；使用时必须保留完整借物表、禁止商用。分别见 [MODEL_LICENSES/梁武锋.md](MODEL_LICENSES/梁武锋.md)、[MODEL_LICENSES/Claude.md](MODEL_LICENSES/Claude.md)。
- **大肥鱼**作者明确禁止二次配布，因此仓库只放下载链接，不包含 `model.vrm`；**奶龙**、**凑企鹅**、**牢大**因缺少明确的再分发许可，也未包含。补齐方式见 [MODELS.md](MODELS.md)。
- 除大肥鱼等需要自行补模型/音频的 MOD 外，`Mods/` 中的梁武锋、Claude、兰陵王道具、消息中枢等 MOD 下载后可直接使用。
- 本仓库**不包含**第三方音乐、音效（`.mp3`、`.wav` 等）。
- 「秘技隐匿」的 `item_icon.png` 和 `warning_icon.png` 由项目作者本人绘制，不是第三方素材，随仓库一并提供，可按本仓库的 MIT 许可使用。
- 第三方 MOD 的版权归原作者所有，本仓库仅作存档/兼容用途；如作者要求下架或调整署名，请提 Issue。
- MIT 许可证只覆盖本仓库中的原创代码，不覆盖任何第三方资源。

## 免责声明

本项目仅用于学习、研究和模组开发交流。使用第三方模型、音乐、游戏素材前请自行确认授权；请勿将本仓库中的内容用于商业用途。
