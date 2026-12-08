using HarmonyLib;
using WorstClassEver.ModAPI;

namespace KeepSelection;

public sealed class ModEntry : IMod
{
    public void OnLoad(ModContext context)
    {
        RuleMemory.Configure(context.ConfigDirectory);
        new Harmony("worstclassever.keepselection").PatchAll(typeof(ModEntry).Assembly);
        context.Log("保持选择 mod 已加载：创建房间时会自动恢复上一次使用的房间规则");
    }
}
