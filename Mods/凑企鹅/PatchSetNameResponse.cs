using HarmonyLib;

namespace PenguinStudent;

/// <summary>客户端收到改名广播：如果是企鹅 mod 的同步标记，应用形象状态，不显示为名字。</summary>
[HarmonyPatch(typeof(RoomMessageHandler), "OnSetNameResponse")]
internal static class PatchSetNameResponse
{
    private static bool Prefix(SetNameResponse_S2C response)
    {
        if (!PenguinSync.IsModMessage(response.Name))
        {
            return true;
        }
        if (PenguinSync.TryDecodeToggle(response.Name, out ulong uid, out bool penguin))
        {
            PenguinSync.Set(uid, penguin);
        }
        else
        {
            PenguinSync.TryApplyAll(response.Name);
        }
        return false;
    }
}
