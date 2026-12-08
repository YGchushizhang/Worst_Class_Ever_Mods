using UnityEngine;

namespace LaoDa;

/// <summary>负责注入道具/随机池配置，以及本机状态维护。</summary>
internal sealed class LaoDaWatcher : MonoBehaviour
{
    private Unit cachedLocalPlayer;

    private void Update()
    {
        ConfigInjector.TryInject();
        DrawerPoolInjector.TryInject();
        RoomRuleInjector.EnsureInstalled();
        LaoDaNet.MaintainRegistration();

        Unit localPlayer = MonoSingletonT<UnitManager>.IsSingletonActive()
            ? MonoSingletonT<UnitManager>.Instance.localPlayer
            : null;
        if (localPlayer != cachedLocalPlayer)
        {
            cachedLocalPlayer = localPlayer;
            LaoDaAbility.Reset();
        }
        if (localPlayer != null && localPlayer.IsStudent)
        {
            LaoDaAbility.EnsureDashComponent();
        }

        LaoDaKeyBind.EnsureActiveMacBinding();
    }
}
