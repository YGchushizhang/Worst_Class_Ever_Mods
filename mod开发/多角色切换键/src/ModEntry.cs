using HarmonyLib;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace MultiRoleKey
{
    public sealed class ModEntry : IMod
    {
        public void OnLoad(ModContext context)
        {
            RoleSwitchKey.Load(context.ConfigDirectory);
            // 角色 mod 用消息把自己的老师单位注册进核心，切换逻辑全部由 Core 统一执行
            MsgCenter.Register<int>(Core.RegisterTeacherMessage, id => Core.RegisterTeacher(id));

            Harmony harmony = new Harmony("worstclassever.multirolekey");
            harmony.PatchAll(typeof(ModEntry).Assembly);

            GameObject watcher = new GameObject("MultiRoleKeyWatcher");
            UnityEngine.Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<RoleSwitchWatcher>();

            context.Log("多角色切换键已加载：在「键位设置」里修改「切换角色键」");
        }
    }
}
