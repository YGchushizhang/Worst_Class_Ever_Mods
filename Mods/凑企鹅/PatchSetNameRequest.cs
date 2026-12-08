using HarmonyLib;
using Mirror;

namespace PenguinStudent;

/// <summary>拦截客户端改名请求：如果是企鹅 mod 的同步标记，由房主处理并广播，不走游戏原始改名。</summary>
[HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameRequest")]
internal static class PatchSetNameRequest
{
    private static bool Prefix(NetworkConnectionToClient connectionToClient, SetNameRequest_C2S request)
    {
        if (!PenguinSync.TryDecodeToggle(request.Name, out ulong uid, out bool penguin))
        {
            return true;
        }
        if (!ModEntry.CanToggleAppearance())
        {
            PenguinSync.Log("上课中，已忽略形象切换请求");
            return false;
        }
        RoomManager roomManager = MonoSingletonT<RoomManager>.Instance;
        ulong realUid = roomManager.GetPlayerUIDByConnection(connectionToClient);
        if (realUid == 0L)
        {
            realUid = uid;
        }
        PenguinSync.Set(realUid, penguin);
        roomManager.BroadcastToAllExcept<SetNameResponse_S2C>(new SetNameResponse_S2C
        {
            UID = PenguinSync.BroadcastUid,
            Name = PenguinSync.EncodeToggle(realUid, penguin)
        }, connectionToClient, true, 0);
        PenguinSync.Log("已同步玩家 " + realUid + " 的形象：" + (penguin ? "凑企鹅" : "原版学生"));
        return false;
    }
}
