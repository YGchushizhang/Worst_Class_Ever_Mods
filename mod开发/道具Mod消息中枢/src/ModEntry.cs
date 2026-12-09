using HarmonyLib;
using WorstClassEver.ModAPI;

namespace ModMessageHub
{
    public sealed class ModEntry : IMod
    {
        public void OnLoad(ModContext context)
        {
            ModNet.Initialize();
            Harmony harmony = new Harmony("mod.message.hub");
            harmony.PatchAll(typeof(ModEntry).Assembly);
            context.Log("MOD消息中枢已加载：其它 MOD 通过 ModMessageHub.ModNet 统一收发消息");
        }
    }
}
