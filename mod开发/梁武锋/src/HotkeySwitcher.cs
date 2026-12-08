using UnityEngine;

namespace LiangWufeng
{
    /// <summary>
    /// 向「多角色切换键」核心注册自己的老师类型。
    /// 老师轮换与学生外观切换全部由核心统一调度。
    /// </summary>
    public static class WuFengHotkey
    {
        /// <summary>向「多角色切换键」注册老师类型的消息 ID。</summary>
        private const int RegisterTeacherMessage = 8902;

        public static void Register()
        {
            MsgCenter.Broadcast(RegisterTeacherMessage, ModEntry.UnitId);
        }
    }
}
