using HarmonyLib;
using ModMessageHub;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace LanlingStealth
{
    public sealed class ModEntry : IMod
    {
        /// <summary>「秘技隐匿」道具编号（tbitem / tbunit 覆盖表里新增）。</summary>
        public const int ItemId = 6102;

        public void OnLoad(ModContext context)
        {
            LanlingAssets.Configure(context.ModDirectory);

            Harmony harmony = new Harmony("worstclassever.lanlingstealth");
            harmony.PatchAll(typeof(ModEntry).Assembly);
            LanlingHudDuration.Install(harmony);
            LanlingRoomRule.Install();
            ModNet.Register(LanlingInvisibility.Channel, LanlingInvisibility.OnMessage);

            GameObject root = new GameObject("LanlingStealthRoot");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<LanlingWatcher>();
            root.AddComponent<TeacherWarningUI>();

            context.Log("秘技隐匿已加载：使用后完全隐身 10 秒（模型消失），靠近老师时老师屏幕底部会闪烁感叹号");
        }
    }
}
