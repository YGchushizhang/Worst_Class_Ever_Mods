using UnityEngine;
using WorstClassEver.ModAPI;

namespace SelfView
{
    public sealed class ModEntry : IMod
    {
        public void OnLoad(ModContext context)
        {
            GameObject root = new GameObject("SelfViewRoot");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<SelfViewBehaviour>();
            context.Log("左上角建模姿态预览已启用");
        }
    }
}
