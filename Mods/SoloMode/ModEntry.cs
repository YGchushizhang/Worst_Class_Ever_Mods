using HarmonyLib;
using WorstClassEver.ModAPI;

namespace SoloMode;

public sealed class ModEntry : IMod
{
    public void OnLoad(ModContext context)
    {
        new Harmony("worstclassever.solomode").PatchAll(typeof(ModEntry).Assembly);
        context.Log("单人模式已加载：单人可按上课铃开课；单人老师局把任意一名学生绑上罚站柱即获胜");
    }
}
