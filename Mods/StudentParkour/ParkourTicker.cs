using UnityEngine;

namespace StudentParkour;

/// <summary>常驻驱动：负责落地判定、掉线/切图后复位。</summary>
public sealed class ParkourTicker : MonoBehaviour
{
    private float accumulator;

    private void Awake()
    {
        Object.DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        // 20Hz 足够做落地判定，不用每帧跑
        accumulator += Time.unscaledDeltaTime;
        if (accumulator < 0.05f)
        {
            return;
        }
        accumulator = 0f;

        Unit player = LocalPlayer();
        if (player == null)
        {
            JumpController.Reset();
            SprintController.Reset();
            return;
        }
        JumpController.Tick(player);
    }

    private void OnApplicationQuit()
    {
        JumpController.Reset();
        SprintController.Reset();
    }

    internal static Unit LocalPlayer()
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return null;
        }
        Unit unit = MonoSingletonT<UnitManager>.Instance.localPlayer;
        if (unit == null || !unit.isActived || unit.IsDead || !unit.isPlayer)
        {
            return null;
        }
        return unit;
    }
}
