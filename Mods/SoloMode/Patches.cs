using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SoloMode;

/// <summary>
/// 单人开局：绕过按铃时“人数不足无法开始上课”的限制，直接走房主 ClassPrepare 开课流程。
/// 仅在房内只有 1 名玩家时接管，多人联机完全走原版逻辑。
/// </summary>
[HarmonyPatch(typeof(ClassroomManager), "SendStartClassMsg")]
internal static class SendStartClassMsgPatch
{
    private static bool Prefix(ulong ringUID)
    {
        if (!MonoSingletonT<NetManager>.Instance.IsHost()
            || !MonoSingletonT<UnitManager>.IsSingletonActive()
            || MonoSingletonT<UnitManager>.Instance.playerList.Count > 1)
        {
            return true;
        }
        Debug.Log("[SoloMode] 单人开局：跳过人数检查，直接准备上课");
        MonoSingletonT<ClassroomManager>.Instance.ClassPrepare(ringUID);
        return false;
    }
}

/// <summary>
/// 单人身份分配：原版要求至少两名玩家分配老师/学生。
/// 单人时按玩家在房间里选择的角色决定——选了老师就传送到讲台当老师，选了学生就不分配老师。
/// </summary>
[HarmonyPatch(typeof(ClassroomManager), "AssignClassTeacher")]
internal static class AssignClassTeacherPatch
{
    private static bool Prefix(ClassroomManager __instance, List<Unit> players, Vector3 teacherPosition, ref bool __result)
    {
        if (players == null || players.Count != 1 || players[0] == null || !players[0].isPlayer)
        {
            return true;
        }
        Unit player = players[0];
        if (player.IsTeacher)
        {
            Traverse.Create(__instance).Method("TeleportClassPlayer", player, teacherPosition, Vector3.zero, 0).GetValue();
            Debug.Log("[SoloMode] 单人老师局：玩家担任老师，已传送到讲台");
        }
        else
        {
            Debug.Log("[SoloMode] 单人学生局：不分配老师");
        }
        __result = true;
        return false;
    }
}

/// <summary>
/// 单人老师局胜利判定：原版要求所有“真人”学生被绑上罚站柱才算老师胜，
/// 单人老师局里只有 NPC 学生，永远无法触发。这里改为绑住任意一名学生即判老师胜。
/// </summary>
[HarmonyPatch(typeof(ClassroomManager), "OnStudentGetCatched")]
internal static class StudentCatchedPatch
{
    private static void Postfix(ClassroomManager __instance, Unit student)
    {
        if (student == null
            || !student.IsStudent
            || !NetRuntime.IsServer
            || __instance.curState != EClassroomState.Classing
            || !MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        List<Unit> players = MonoSingletonT<UnitManager>.Instance.playerList;
        if (players.Count != 1 || players[0] == null || !players[0].IsTeacher)
        {
            return;
        }
        Debug.Log("[SoloMode] 单人老师局：已绑住一名学生，判定老师获胜");
        Traverse.Create(__instance).Method("FinishClass", true, SteamMatchOutcome.TeacherCatch).GetValue();
    }
}
