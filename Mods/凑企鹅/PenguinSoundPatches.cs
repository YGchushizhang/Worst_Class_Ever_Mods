using HarmonyLib;

namespace PenguinStudent;

/// <summary>受击：学生被打晕（粉笔/剑/电击枪等）时触发受击音效。</summary>
[HarmonyPatch(typeof(StudentStunComponent), "ApplyStun")]
internal static class PatchStunForHitSound
{
    private static void Postfix(StudentStunComponent __instance)
    {
        if (__instance != null)
        {
            PenguinAudio.HandleHit(__instance.owner);
        }
    }
}

/// <summary>绑柱：进入罚站状态时播放咕咕嘎嘎。</summary>
[HarmonyPatch(typeof(UnitStateStudentPunished), nameof(UnitStateStudentPunished.OnActive))]
internal static class PatchPunishedForSound
{
    private static void Postfix(UnitStateStudentPunished __instance)
    {
        if (__instance != null)
        {
            PenguinAudio.HandlePillar(__instance.owner);
        }
    }
}

/// <summary>表情：凑企鹅实际开始播放表情动画时播放营销号小曲。</summary>
[HarmonyPatch(typeof(StudentExpressionComponent), "TryPlayLocalExpression")]
internal static class PatchExpressionForSound
{
    private static void Postfix(StudentExpressionComponent __instance, bool __result)
    {
        if (__result && __instance != null)
        {
            PenguinAudio.HandleExpression(__instance.owner);
        }
    }
}

/// <summary>胜负：课堂结算界面构建时（主机与客户端都会触发）播放对应音效。</summary>
[HarmonyPatch(typeof(UIClassFinishData), MethodType.Constructor, typeof(ClassEndMessageResponse_S2C))]
internal static class PatchClassEndForSound
{
    private static void Postfix(UIClassFinishData __instance)
    {
        if (__instance != null)
        {
            PenguinAudio.HandleClassEnd(__instance.isTeacherWin);
        }
    }
}
