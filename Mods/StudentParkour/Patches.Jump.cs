using HarmonyLib;

namespace StudentParkour;

/// <summary>
/// 空格键（eCmdType.Jump）接管 —— 学生和老师都可以跳。
///
/// 原版学生按空格只会“从坐姿站起来 / 退出匍匐”，老师按空格没有任何反应。
/// 这里在游戏原有处理之后补一次真正的起跳：
///   - 用 Postfix 而不是 Prefix，是为了保留学生原版的坐姿/匍匐退出逻辑
///   - 老师原本没有任何 Jump 处理，所以这里加上就是唯一入口
/// </summary>
[HarmonyPatch(typeof(InputComponent), "GetCmdInput")]
internal static class PlayerJumpInputPatch
{
    private static void Postfix(InputComponent __instance, eCmdType cmdType, eClickType clickType)
    {
        if (cmdType != eCmdType.Jump || clickType != eClickType.Down)
        {
            return;
        }
        Unit unit = __instance.owner;
        if (unit == null || !unit.isLocalPlayer || !__instance.IsActive)
        {
            return;
        }
        if (!unit.IsStudent && !unit.IsTeacher)
        {
            return;
        }
        JumpController.TryJump(unit);
    }
}
