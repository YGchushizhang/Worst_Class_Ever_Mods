using HarmonyLib;
using Mirror;

namespace NailongTeacher;

/// <summary>拦截客户端改名请求：如果是奶龙 mod 的同步标记，由房主处理并广播，不走游戏原始改名。</summary>
[HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameRequest")]
internal static class PatchSetNameRequest
{
    private static bool Prefix(NetworkConnectionToClient connectionToClient, SetNameRequest_C2S request)
    {
        if (!NailongSync.TryDecodeToggle(request.Name, out ulong uid, out bool nailong))
        {
            return true;
        }
        if (!ModEntry.CanToggleAppearance())
        {
            NailongSync.Log("上课中，已忽略形象切换请求");
            return false;
        }
        RoomManager roomManager = MonoSingletonT<RoomManager>.Instance;
        ulong realUid = roomManager.GetPlayerUIDByConnection(connectionToClient);
        if (realUid == 0L)
        {
            realUid = uid;
        }
        NailongSync.Set(realUid, nailong);
        roomManager.BroadcastToAllExcept<SetNameResponse_S2C>(new SetNameResponse_S2C
        {
            UID = NailongSync.BroadcastUid,
            Name = NailongSync.EncodeToggle(realUid, nailong)
        }, connectionToClient, true, 0);
        NailongSync.Log("已同步玩家 " + realUid + " 的形象：" + (nailong ? "奶龙" : "原版老师"));
        return false;
    }
}
