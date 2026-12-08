using HarmonyLib;

namespace NailongTeacher;

/// <summary>客户端收到改名广播：如果是奶龙 mod 的同步标记，应用形象状态，不显示为名字。</summary>
[HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameResponse")]
internal static class PatchSetNameResponse
{
    private static bool Prefix(SetNameResponse_S2C response)
    {
        if (!NailongSync.IsModMessage(response.Name))
        {
            return true;
        }
        if (NailongSync.TryDecodeToggle(response.Name, out ulong uid, out bool nailong))
        {
            NailongSync.Set(uid, nailong);
        }
        else
        {
            NailongSync.TryApplyAll(response.Name);
        }
        return false;
    }
}
