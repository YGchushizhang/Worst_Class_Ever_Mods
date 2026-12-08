using System.Collections.Generic;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>
    /// 模型是异步加载/对象池复用的，定时把圆牌外观同步到「秘技隐匿」道具上；
    /// 同时维护完全隐身单位的渲染器隐藏。
    /// </summary>
    public sealed class LanlingWatcher : MonoBehaviour
    {
        private float nextCheck;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + 0.12f;
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return;
            }
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit unit = pair.Value;
                if (unit == null || !unit.isActived)
                {
                    continue;
                }
                ObjectModel model = unit.model;
                if (model == null)
                {
                    continue;
                }

                if (unit.ID == ModEntry.ItemId)
                {
                    LanlingItemVisual.Ensure(unit, model);
                }
                else
                {
                    LanlingItemVisual visual = model.GetComponent<LanlingItemVisual>();
                    if (visual != null)
                    {
                        visual.Dispose();
                    }
                }

                if (ShouldHide(unit))
                {
                    LanlingInvisibleVisual.Enforce(unit, model);
                }
                else
                {
                    LanlingInvisibleVisual invisible = model.GetComponent<LanlingInvisibleVisual>();
                    if (invisible != null)
                    {
                        invisible.Restore();
                    }
                }
            }
        }

        private static bool ShouldHide(Unit unit)
        {
            if (unit.IsDead)
            {
                return false;
            }
            if (LanlingInvisibility.IsInvisible(unit.UID))
            {
                return true;
            }
            RoleData role = unit.GetData<RoleData>();
            if (role == null)
            {
                return false;
            }
            MountingPointDataNet mounting = role.NetData.MountingPointNet;
            if (!mounting.HaveValue || mounting.MountingUID == 0uL)
            {
                return false;
            }
            return LanlingInvisibility.IsInvisible(mounting.MountingUID);
        }
    }
}
