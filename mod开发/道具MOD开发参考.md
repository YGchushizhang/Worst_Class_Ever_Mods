# 《Worst Class Ever》道具 MOD 开发参考

面向：需要在本游戏中新增「可拾取/可使用道具」的开发者或 AI。
本文以已完成的「秘技隐匿」道具为实例，路径均在 `d:\G\Worst Class Ever` 下。

---

## 1. 环境与目录

| 用途 | 路径 |
| --- | --- |
| 游戏根目录 | `Worst Class Ever\` |
| 游戏托管 DLL | `Worst Class Ever\Worst Class Ever_Data\Managed\` |
| MOD 安装目录 | `Worst Class Ever\Mods\<ModName>\` |
| 反编译参考 | `mod开发\_decomp\ACS\Assembly-CSharp.decompiled.cs` |
| 基础配置表提取 | `mod开发\_tools\config_extract\` |
| 道具实例工程 | `mod开发\兰陵王道具\` |
| 统一消息前置 | `mod开发\道具Mod消息中枢\`（mod id：`mod.message.hub`） |
| 老师/模型类 MOD 示例 | `mod开发\梁武锋\`、`mod开发\大肥鱼\`、`mod开发\看自己\` |

编译工程模板（`src\Xxx.csproj`）：

- `TargetFramework=netstandard2.1`、`LangVersion=9.0`
- 引用 `$(GameManaged)\*.dll`，排除 `mscorlib/netstandard/System*/Microsoft*`
- `Private=false`，不要复制游戏 DLL
- 编译脚本优先复用工程内的 `build.ps1`，支持 `-Deploy` 复制到游戏 Mods

MOD 包最小结构：

```
<ModName>/
  mod.json
  <Assembly>.dll
  <贴图>.png
  Overrides/Assets/Pack/Data/Config/
    tbitem.json
    tbunit.json
    tblanguage.json
    tbrandompool.json
```

`mod.json` 关键字段：

```json
{
  "id": "lanling.stealth",
  "name": "兰陵王道具",
  "version": "1.0.0",
  "apiVersion": 1,
  "assembly": "LanlingStealth.dll",
  "entryType": "LanlingStealth.ModEntry"
}
```

入口：

```csharp
public sealed class ModEntry : IMod
{
    public void OnLoad(ModContext context)
    {
        LanlingAssets.Configure(context.ModDirectory);
        Harmony harmony = new Harmony("worstclassever.lanlingstealth");
        harmony.PatchAll(typeof(ModEntry).Assembly);
        // 手动 Patch 内部类型、注册 UI/Watcher...
    }
}
```

---

## 2. 道具 = 配置表里的「单位」

游戏里道具同时是 `cfg.Item` 和 `cfg.Unit`，**两张表使用同一个 ID**。

### 2.1 选 ID

- 在 `tbitem.json` 和 `tbunit.json` 中都不能重复。
- 现有道具区间约 6001–6121，6102/6108/6109 曾经空缺（本 MOD 用了 6102）。
- 必须同时检查单位表，避免撞到场景单位。

### 2.2 tbunit.json

```json
[
  {
    "id": 6102,
    "name": "秘技隐匿",
    "Type": 6,
    "SubType": 614,
    "modelPath": "Assets/Pack/Model/Content/SimpleObject/cola/prefab/YinShen.prefab",
    "iconPath": "",
    "ExtraInterectDistance": 0
  }
]
```

- `Type = 6` → 学生捣蛋道具（StudentTrickItem）。
- `SubType` 决定自动挂载的组件，常用值：
  - `601` Food → `FoodComponent`
  - `602` BubbleGum
  - `603` Phone
  - `604` Smoke
  - `606` Flashbang
  - `607` Ink
  - `613` Taser
  - `614` InvisibilityPotion → `FoodComponent + InvisibilityPotionComponent`
  - `616` ShrinkPotion
  - `617` FakeClassBell
  - `618` Drone
  - `620` Pliers
- 具体分组逻辑在反编译文件 `UnitManager`/组件创建处（约 137595 行）：`case EUnitSubType.InvisibilityPotion`。
- `modelPath` 必须是游戏内已有 prefab 路径；MOD 不能直接塞入新 prefab 资源，通常先借用原版模型，再在运行时替换外观。

### 2.3 tbitem.json

```json
[
  {
    "Id": 6102,
    "Name": "item_name6102",
    "UseType1": true,
    "UseType2": false,
    "UseType1Duration": 1.6,
    "UseType2Duration": 0,
    "Durability": 1,
    "Effect": [1, 1, 10],
    "NeedLookToTarget": true,
    "LockCameraOnUsing": true,
    "MountPos": 1,
    "OperationCmds": [
      ["UseItem", "0", "item_OperationCmds2"],
      ["ThrowItem", "0", "item_OperationCmds0"]
    ]
  }
]
```

- 新行必须写全所有必填字段；缺一个都会导致配置表反序列化失败。
- `Effect` 是 `List<float>`，很多属性按索引取值（`cfg.Item`）：
  - `BuffDuration = Effect[2]`
  - `MoveSpeedIncrease / ShrinkScale = Effect[3]`
  - `SmokeActivationDelay = Effect[1]`
  - 其他见 `cfg.Item` 的 `EffectValue(index)` 调用。
- `Durability = 1` 表示一次性；用完后 `StudentItemComponent` 会走消耗/销毁流程。
- `MountPos = 1` 手持；`15` 是嘴部（如吹箭）。
- 直接复制一个相近原版道具的字段最稳。

### 2.4 tblanguage.json

```json
[
  {
    "id": "item_name6102",
    "chinese": "秘技隐匿",
    "English": "Secret Stealth",
    "Japanese": "Secret Stealth",
    "Korean": "Secret Stealth",
    "French": "Secret Stealth",
    "German": "Secret Stealth",
    "Russian": "Secret Stealth",
    "Tchinese": "秘技隐匿",
    "chinese_sprite": "",
    "English_sprite": "",
    "Japanese_sprite": "",
    "Korean_sprite": "",
    "French_sprite": "",
    "German_sprite": "",
    "Russian_sprite": "",
    "Tchinese_sprite": "",
    "Vietnamese": "Secret Stealth",
    "Indonesian": "Secret Stealth",
    "Thai": "Secret Stealth",
    "Malay": "Secret Stealth",
    "Filipino": "Secret Stealth",
    "Hindi": "Secret Stealth",
    "SpanishSpain": "Secret Stealth",
    "PortugueseBrazil": "Secret Stealth",
    "Polish": "Secret Stealth",
    "Italian": "Secret Stealth",
    "SpanishLatinAmerica": "Secret Stealth",
    "Ukrainian": "Secret Stealth"
  }
]
```

- 语言表的构造函数要求**所有语言字段都是字符串**，缺字段会整个表加载失败。
- `tbitem.Name` 写 `item_name<ID>`，此处必须对应。

### 2.5 tbrandompool.json（让道具能刷出来）

Override 的合并规则：**只覆盖写出的字段，数组会整体替换**。所以给池子加道具必须把原 `Pool`/`Weights` 全量复制后追加。

本游戏按楼层/学生数取池：

- 抽屉初始：`<floor>0001`、`<floor>0002`
- 抽屉补货：`<floor>0003`（9 层是 `90002`）
- 传送带：`90001` / `90002`
- 贩卖机/冰箱：`50001`–`50004`
- 10 层：`100001`–`100004`

推荐做法（和原版隐身药水一致）：加到所有含 `6101` 的补货/贩卖池，权重参考 `6101`。

```json
[
  {
    "Id": 90002,
    "Pool": [ ...原数组..., 6102 ],
    "Weights": [ ...原数组..., 42900 ]
  }
]
```

权重最终会乘以房间设置里的道具权重倍率：

`RoomRuleDataManager.ItemWeightMultipliers` → `StudentItemWeights.GetCurrentMultipliers()` → `RandomUtil.GetRandomWithCfgWithCount`。

---

## 3. 道具行为

### 3.1 复用原版行为

以 614（隐身药水）为例，完整流程已由游戏实现：

1. `StudentItemUseComponent` 负责拿取/长按使用。
2. 使用完成 → `StudentItemComponent` 通知 `StudentPotionComponent.OnDrinkFinished`。
3. 联机时客户端发 `DrinkInvisibilityPotion_C2S`，服务器执行 `DrinkIfHeldBy`，再调用 `InvisibilityPotionComponent.ApplyEffect`。
4. 原版 `ApplyEffect` 调 `PlayerInvisibilityComponent.DrinkPotion(BuffDuration)`。
5. 消耗由 `Durability` 驱动。

只要 `tbitem/tbunit` 配好，这个流程不用写任何代码。

### 3.2 替换成自定义效果（只对自己的道具生效）

用 Harmony 前缀拦截并跳过原版逻辑：

```csharp
[HarmonyPatch(typeof(InvisibilityPotionComponent), "ApplyEffect")]
internal static class PatchMyItemEffect
{
    private static bool Prefix(InvisibilityPotionComponent __instance, Unit user)
    {
        if (__instance?.owner == null || __instance.owner.ID != ModEntry.ItemId)
        {
            return true; // 其它道具走原版
        }
        MyState.Activate(user, cfg.Tables.TbItem.GetOrDefault(__instance.owner.ID)?.BuffDuration ?? 10f);
        return false;
    }
}
```

要点：

- `ApplyEffect` 在**服务器/房主**执行；客户端会走 `RequestDrink` 消息。
- 一定要按 `owner.ID` 过滤，避免影响原版道具。
- 持续时间从 `cfg.Item.BuffDuration`（即 `Effect[2]`）读取。

### 3.3 联机消息：统一使用前置 ModMessageHub

不要自己抢改名消息前缀，统一依赖前置 `mod.message.hub`（工程：`mod开发\道具Mod消息中枢`），由它集中处理前缀、房主广播、客户端转发和频道分发。

前置声明：

```json
"dependencies": [
  { "id": "mod.message.hub" }
]
```

编译引用（按自己的 src 目录调整相对路径）：

```xml
<Reference Include="ModMessageHub">
  <HintPath>..\..\道具Mod消息中枢\道具Mod消息中枢\ModMessageHub.dll</HintPath>
  <Private>false</Private>
</Reference>
```

收消息：

```csharp
using ModMessageHub;

ModNet.Register("my.mod.channel", OnMessage);

private static void OnMessage(ulong senderUid, string payload)
{
    // payload 由频道自己编码
}
```

发消息：

```csharp
ModNet.Broadcast(channel, payload);   // 房主 -> 所有客户端，同时触发本机监听
ModNet.SendToHost(channel, payload);  // 客户端 -> 房主
ModNet.SendToAll(channel, payload);   // 客户端 -> 所有人（房主负责转发）
```

规则：

- 频道名建议直接使用调用方 mod id（只允许字母、数字、`_ . -`）。
- 单个 payload 建议小于 8KB，协议层会拒绝超长消息。
- 回调在主线程执行，处理函数自己 try/catch 或保证不抛异常。
- 重开一局仍需在自己的 `UnitManager.ClearRoomState` Prefix 里清空状态。
- 前置不提供中途加入快照；长时状态需要频道自己补发。
- 联机双方都必须安装前置和对应 MOD，否则依赖检查会阻止加载。

为什么必须集中管理：
- 底层不再借用游戏的改名消息，而是使用前置自己的 Mirror 自定义 `NetworkMessage`（与「牢大」「遥控器」等 MOD 相同的做法），序列化由前置手写，不依赖 Mirror Weaver。
- 早期版本借用改名消息时，部分 MOD 的 `IsModMessage` 只判断 `name.StartsWith(两字符前缀)`，会把以该前缀开头的更长消息吞掉，表现为“只有房主本地生效，其他客户端完全收不到”。自定义 NetworkMessage 没有这个问题，也不需要再抢零宽字符前缀。
- 新 MOD 不要再绕开前置去改 `OnSetNameRequest`/`OnSetNameResponse` 做自定义同步，统一走 `ModNet`。
- 每局开始游戏会重新注册自己的消息 Handler；前置已挂 `RoomMessageHandler.RegisterClientMessageHandlers` / `RegisterServerMessageHandlers` 的 Postfix 自动重注册，调用方无需关心。

---

## 4. 道具模型（运行时替换）

### 4.1 基本流程

`modelPath` 先指向原版 prefab。模型由 `ModelComponent.LoadModel` 异步加载，并且按路径对象池复用，因此不能只在生成时替换一次。

推荐模式：一个常驻 `Watcher`，每 0.1–0.2 秒扫描 `UnitManager.Instance.unitsDict`：

- `unit.ID == 自己的道具 ID` → 确保圆盘外观已挂到 `unit.model`。
- 其它 ID 且模型上残留外观组件 → 还原原渲染器并清理。

外观组件挂在 `ObjectModel.gameObject` 上，创建子物体挂在 `model.transform` 下。

### 4.2 隐藏原模型 / 还原

```csharp
Renderer[] all = model.GetComponentsInChildren<Renderer>(true);
// 记录每个 renderer.enabled，然后设为 false
// 创建自己的圆盘 MeshRenderer
```

- 只关 `renderer.enabled`，不要 SetActive 父物体。
- 对象池复用模型时，必须在下次绑定时还原（否则别的道具变成透明）。
- `Destroy` 到帧末才生效，重新初始化时要跳过旧的圆盘子物体，避免把旧渲染器状态记进去。

### 4.3 程序化圆盘网格

Unity 正面绕序：**从正面看是顺时针**。常用结果：

- +Y（朝上）面：`(center, i+1, i)`
- -Y（朝下）面：`(center, i, i+1)`
- 侧边：`(top_i, top_i+1, bottom_i+1)` 和 `(top_i, bottom_i+1, bottom_i)`

UV：`(0.5 + 0.5*cos, 0.5 + 0.5*sin)`；背面把 U 镜像 `0.5 - 0.5*cos`，保证从下面看图案不是反的。

常见错误：

- 绕序反了 → 正面被剔除，只能看到底板（表现为“黑的”）。
- 贴图面离底板太近 → 面片埋在底板里，看不到。
- 平放模型的面片必须放在底板外表面上（`FaceOffset > BoardHalfThickness`）。

### 4.4 材质

优先使用 `Universal Render Pipeline/Unlit`：

- 贴图：`_BaseMap`；兼容回退再设 `_MainTex`
- 颜色：`_BaseColor`；兼容回退再设 `_Color`
- 图标直接铺在圆形网格里时，**不需要 AlphaClip**；用了反而可能因为运行时关键字配置不完整发黑。
- 根据游戏经验，学生/道具材质用 Unlit 平涂，关闭自发光，避免过亮。

### 4.5 拾取描边（重要）

原版描边流程：

- `ObjectModel.Select(true)`：把所有子 `Renderer` 的 `renderingLayerMask |= 2`，并把它们记进静态 `outlineOwners`。
- `OutlineFeature` 只在 `ObjectModel.HasOutlineTarget(cameraCullingMask)` 为真时才执行后处理；
- `HasOutlineTarget` 只遍历 **`outlineOwners` 里且 enabled 的渲染器**。

替换模型后会出现两个问题：

1. 原版渲染器被隐藏（enabled=false），`HasOutlineTarget` 找不到有效目标 → 整个描边后处理被跳过。
2. 圆盘是后挂的，如果选中发生在挂载之前，圆盘没拿到 `renderingLayerMask` 的描边层。

正确做法：

- 记录圆盘的所有 `Renderer`，每次 Watcher 同步时，从**被隐藏的原渲染器**读取 `renderingLayerMask & 2`，同步到圆盘。
- `[HarmonyPatch(typeof(ObjectModel), "HasOutlineTarget")]` Postfix：如果原结果为 false，再检查圆盘渲染器是否 enabled、activeInHierarchy、带描边层、且在当前相机 cullingMask 中，是则返回 true。
- 不要直接改 `outlineOwners` 的引用计数；原版 `ClearOutline` 会直接按下标取值，删错会抛 `KeyNotFoundException`。

另外：

- 描边是后处理，作用于所有带描边层的渲染器。若希望描边落在圆盘最外圈，**贴图面半径要和底板半径一致**（贴图面铺满整个圆盘），否则描边会落在较小的贴图面上，看起来“只有图片有描边”。

---

## 5. UI

### 5.1 左下角 buff 时间条

原版类：`PlayerHudDurationSource`（internal static，不能直接 `typeof`）。

```csharp
var type = AccessTools.TypeByName("PlayerHudDurationSource");
var method = AccessTools.Method(type, "Collect");
harmony.Patch(method, postfix: new HarmonyMethod(typeof(MyHud), nameof(Postfix)));
```

Postfix 参数：

```csharp
private static void Postfix(Unit player, List<HudDurationEntry> entries, List<ExamInspirationNet> inspirations)
```

添加条目：

```csharp
entries.Add(new HudDurationEntry
{
    Kind = HudDurationKind.ItemEffect,
    ID = itemId,
    Title = SingletonT<LocalizationMgr>.Instance.GetText(item.Name),
    Remaining = remaining,
    Duration = duration,
    AcquiredAt = startTime,
});
```

- `HudDurationPanel` 每帧调用 `Collect`，随后按 `AcquiredAt` 排序显示。
- `Remaining / Duration` 驱动进度条与倒计时。
- 只给本地玩家添加，避免显示别人的 buff。

### 5.2 屏幕警示图标

- 新建 `Canvas`（ScreenSpaceOverlay，`sortingOrder=30000`）+ `CanvasScaler`（1920×1080）。
- `RawImage.texture` 直接使用运行时加载的 PNG；`raycastTarget=false`。
- 锚点：顶部居中 `anchorMin/Max=(0.5,1)`，`pivot=(0.5,1)`，`anchoredPosition=(0,-TopMargin)`。
- 闪烁用硬开关：

```csharp
bool visible = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f;
image.enabled = visible;
```

- 触发条件必须是本地玩家身份（例如 `localPlayer.IsTeacher`）+ 目标状态 + 距离，避免全屏误显示。

---

## 6. 房间设置里的道具权重

原版：`RoomRuleConfig`（ScriptableObject，Resources 路径 `Config/RoomRuleConfig`）里有 `List<RoomRuleData> mRules`，其中 `Category=Props` 的项就是各道具权重滑条。

运行时注册步骤：

1. 取 `ConfigManager.RoomRuleConfig`。
2. 反射拿私有字段 `mRules`。
3. 找一个已有的 Props 滑条规则作为模板，克隆：
   - `RuleId = ERoomRuleId.None`
   - `Category = ERoomRuleCategory.Props`
   - `ItemID = 自己的道具 ID`
   - 复制 `ValueType/MinValue/MaxValue/DefaultValue/WholeNumbers`
   - 反射复制私有 `mIsPercentage`
4. 把新规则加入 `mRules`。
5. **重新调用** `SingletonT<RoomRuleDataManager>.Instance.InitData(config)`。
   - 游戏的 InitData 在 MOD 加载之前已经跑过一次，不重新跑的话 `mItemRuleDataDic` 里没有新道具。
6. 之后滑条值会进 `ItemWeightMultipliers`，自动作用于随机池抽取。

注意：

- `RoomRuleValue` 同步时带 `ItemID`；`TryApplyRuleValues` 会校验 `values.Count == mRuleDataDic.Count + mItemRuleDataDic.Count`，所以**联机双方都必须装这个 MOD**。
- 道具必须已经出现在随机池里，权重倍率才有意义。

---

## 7. 完全隐身类效果（可选实现）

如果不想复用原版 `PlayerInvisibilityComponent` 的半透明/折射视觉，而是“模型完全消失”：

1. 自己的状态表：`uid → (startTime, endTime)`，用 `Time.timeAsDouble`。
2. 服务器/房主执行效果时本地写入 + 广播。
3. 每个客户端每 0.1–0.2 秒：
   - 对自己隐身的单位：隐藏 `unit.model` 下所有 Renderer。
   - 对被隐身玩家持有的单位（`RoleData.NetData.MountingPointNet.MountingUID == 隐身玩家 UID`）也隐藏，否则手里的道具会暴露。
   - 状态结束或单位死亡/模型重绑时恢复。
4. 只记录 `enabled=true` 的渲染器；模型重绑后重新扫描。
5. 老师警示、buff 时间条等都读这个自定义状态，不要误用原版 `IsInvisible`。

---

## 8. 调试

- 游戏自带 Debug 面板的「手持道具」列表来自 `GetSpecialItemConfigs`，会包含所有 `Type=6` 且带 Effect/UseType 的新道具，可直接生成测试。
- 配置改完必须重启游戏（JSON 在启动时加载）。
- MOD 加载失败先看 `Player.log` / `Debug.LogError`：
  - Harmony 方法名/参数不匹配会导致整个 MOD 加载中断。
  - 新配置行缺必填字段会在 ModJsonOverrides 校验时报错。
- 联机测试至少两人，且双方 MOD 文件完全一致。

---

## 9. 高频坑清单

1. `tbitem` / `tbunit` / `tblanguage` 新行必须字段齐全。
2. `tbitem.Name` 要对应 `item_name<ID>` 语言键。
3. 随机池数组是整体替换，必须复制原值再追加。
4. 模型异步加载 + 对象池复用，外观必须用 Watcher 持续校正，并在复用给别的道具时还原。
5. 绕序反了会黑面；贴图面要放在底板外侧。
6. 隐藏原渲染器会关掉描边目标；要自己同步描边层并补 `HasOutlineTarget`。
7. 描边只到贴图面时，把贴图面半径放大到和底板一致。
8. 借用名字通道同步时，前缀必须与已有 MOD 完全错开；注意有些 MOD 用 `StartsWith(两字符前缀)` 判断，长前缀会被误吞。解析失败要放行。
9. 房间权重规则要在 MOD 加载后重新 `InitData` 才会生效。
10. 联机效果以服务器/房主为准；客户端只做请求和本地表现。
11. 自定义持久状态要考虑重开一局（`UnitManager.ClearRoomState`）和中途加入。
12. 不要修改游戏原版道具的行为，补丁里按 `owner.ID` 过滤。

---

## 10. 新增道具检查表

- [ ] 选定未占用 ID
- [ ] `tbunit.json`：Type=6、SubType、modelPath
- [ ] `tbitem.json`：使用方式、时长、耐久、Effect、MountPos
- [ ] `tblanguage.json`：`item_name<ID>` 全语言字段
- [ ] `tbrandompool.json`：加入目标池（含补货/贩卖机）
- [ ] 程序集：MOD 入口、Harmony、Watcher
- [ ] 声明 `mod.message.hub` 前置并引用其 DLL，联机消息走 `ModNet`
- [ ] 模型替换：隐藏原渲染器、圆盘网格、材质、对象池还原
- [ ] 拾取描边：描边层同步 + `HasOutlineTarget` 补丁
- [ ] 使用效果：服务器执行、自定义状态、联机广播
- [ ] 左下角 buff 时间条
- [ ] 房间设置权重滑条
- [ ] `build.ps1 -Deploy`
- [ ] 单人 + 双人联机验证
