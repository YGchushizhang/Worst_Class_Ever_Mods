using System;
using System.Reflection;
using UnityEngine;

namespace LiangWufeng
{
    /// <summary>无人机（6106）受击处理。DroneComponent.Hit 是 internal 且只在服务器生效，
    /// 客户端命中时通过改名通道把请求转给房主执行。</summary>
    public static class WuFengDrone
    {
        public const int UnitId = 6106;

        private static MethodInfo s_hitMethod;
        private static bool s_hitResolved;

        public static DroneComponent GetDrone(Unit unit)
        {
            if (unit == null || unit.ID != UnitId)
            {
                return null;
            }
            return unit.GetComponent<DroneComponent>();
        }

        public static bool TryHit(Unit droneUnit, Unit attacker, bool whale)
        {
            DroneComponent drone = GetDrone(droneUnit);
            if (drone == null || !drone.IsFlying || attacker == null)
            {
                return false;
            }
            ulong attackerUid = attacker.UID;
            if (NetRuntime.IsServer)
            {
                return InvokeHit(drone, attackerUid);
            }
            WuFengSync.NotifyDroneHit(attacker, droneUnit.UID);
            return true;
        }

        /// <summary>房主收到客户端的命中请求后执行。</summary>
        public static bool ApplyHitRequest(ulong droneUid, ulong attackerUid)
        {
            if (!NetRuntime.IsServer || droneUid == 0uL)
            {
                return false;
            }
            Unit droneUnit = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.GetUnitByUID(droneUid)
                : null;
            DroneComponent drone = GetDrone(droneUnit);
            if (drone == null)
            {
                return false;
            }
            return InvokeHit(drone, attackerUid);
        }

        private static bool InvokeHit(DroneComponent drone, ulong attackerUid)
        {
            try
            {
                if (!s_hitResolved)
                {
                    s_hitResolved = true;
                    s_hitMethod = typeof(DroneComponent).GetMethod("Hit",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                }
                if (s_hitMethod == null)
                {
                    return false;
                }
                s_hitMethod.Invoke(drone, new object[] { attackerUid });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 无人机击落失败：" + ex.Message);
                return false;
            }
        }
    }
}
