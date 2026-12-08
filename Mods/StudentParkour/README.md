# 学生老师跑跳（StudentParkour）

学生能奔跑、能跳跃；**老师能跳跃，但奔跑保持原版、不加任何速度加成**。

## 操作

| 角色 | 左 Shift（按住） | 空格 |
| --- | --- | --- |
| **学生** | 奔跑 | 起跳 |
| **老师** | 奔跑（游戏原版，本 mod 不改变速度） | 起跳 |

**跳跃通用规则**

- 必须先站在地上，空中不能连跳
- 0.25 秒冷却，防止狂按
- 保留水平速度，可以跳远

**各角色的额外规则**

- 学生：坐着按空格会先站起来再跳；匍匐时按空格站起来并起跳
- 老师：只在**站立/移动**状态下能跳。抓人(202)和看表(203)状态下不会触发，
  避免手里的人质被一起弹飞

## 老师的奔跑没有被改动

老师原本就能跑，而且原版奔跑**会消耗体力**。本 mod 对老师：

- 奔跑判定**完全走游戏原逻辑**（体力消耗、状态限制都不变）
- **不加任何速度加成**
- 只额外提供了跳跃能力

## 配置

改 `%USERPROFILE%\AppData\LocalLow\Funcore Games\Worst Class Ever\Mods\Config\student.parkour\config.json`，**改完重启游戏生效**：

```json
{
  "runEnabled": true,           // 学生奔跑开关
  "runSpeedMultiplier": 1.45,   // 学生奔跑倍率（1.0 ~ 5.0）
  "runAnimation": true,         // 播放冲刺动画
  "jumpEnabled": true,          // 跳跃开关（学生和老师共用）
  "jumpHeight": 1.2,            // 学生跳跃高度，米（0.3 ~ 5.0）
  "teacherJumpHeight": 1.2,     // 老师跳跃高度，米（0.3 ~ 5.0）
  "jumpCooldown": 0.25,         // 两次跳跃间隔，秒
  "jumpFromCrawl": true,        // 匍匐时能直接跳（仅学生）
  "keepMomentum": true          // 跳跃保留水平速度
}
```

学生和老师可以分别调跳跃高度。

## 联机说明

- 奔跑和跳跃都在**本机**计算，位置通过游戏自带同步组件发给房主，其他人能看到。
- **房主和所有玩家都装效果最好**；只有你装了也能用。

## 和其他角色 mod 的兼容性

已核对 `大肥鱼`、`凑企鹅`、`奶龙`、`梁武锋`：

- 它们对 `InputComponent` / `isRunning` / 移动速度的引用数为 **0**，补丁点与本 mod 不重叠
- 它们只给角色挂外观子模型，不替换物理根节点，跑跳不受影响
- 大肥鱼的单位行是 `SubType: 202`(Student_NPC)，游戏 `IsStudent` 包含 201 和 202，所以同样能跑能跳

观感差异：企鹅/奶龙模型没有 `Sprint` 动画，此时速度照常，只是没有冲刺动作（已做容错）。

## 原理（给想改的人看）

- **学生奔跑**：原版 `InputComponent.UpdateSprintState()` 里 `isRunning` 取决于
  `TeacherSprintComponent.CanSprint`，学生没这个组件所以永远跑不起来。用 Harmony Prefix 只接管学生这一支。
- **跳跃**：调用游戏自带的 `InputComponent.PauseGroundConstraint(秒)` 临时解除贴地锁定，
  再给刚体一个 `v = √(2gh)` 的向上速度。这是游戏自己用于"暂时离地"的通道。
- **老师跳跃的安全处理**：老师没有 `StudentCrawlComponent`，取组件时已判空；
  老师在抓人状态不触发跳跃。

## 重新编译

```powershell
cd "D:\Game\zcdyj\Worst Class Ever\Mods\StudentParkour"
dotnet build StudentParkour.csproj -c Release
```

游戏装在别处时加参数：`-p:ManagedDir="你的路径\Worst Class Ever_Data\Managed"`。

## 卸载

删掉 `Mods\StudentParkour` 文件夹，并在游戏内模组菜单取消勾选。没有修改任何游戏原文件。
