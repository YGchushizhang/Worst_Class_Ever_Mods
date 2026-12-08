using HarmonyLib;

namespace KeepSelection;

/// <summary>房主创建房间、完成房主玩家初始化后，恢复上一次的房间规则。</summary>
[HarmonyPatch(typeof(RoomManager), nameof(RoomManager.CreateRoomPlayers))]
internal static class PatchCreateRoomPlayers
{
    private static void Postfix()
    {
        if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost())
        {
            return;
        }
        RuleMemory.Restore();
    }
}

/// <summary>房主保存房间规则后，把当前生效的规则记录到本地，供下次建房恢复。</summary>
[HarmonyPatch(typeof(RoomRuleDataManager), nameof(RoomRuleDataManager.TrySaveRules))]
internal static class PatchTrySaveRules
{
    private static void Postfix(RoomRuleDataManager __instance, bool __result)
    {
        if (!__result || __instance == null)
        {
            return;
        }
        if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost())
        {
            return;
        }
        RuleMemory.Capture(__instance.GetRuleValuesSnapshot(), __instance.CurrentTab == ERoomRuleTab.Custom);
    }
}
