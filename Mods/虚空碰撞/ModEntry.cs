using UnityEngine;
using WorstClassEver.ModAPI;

namespace VoidCollision;

public sealed class ModEntry : IMod
{
    public void OnLoad(ModContext context)
    {
        GameObject watcher = new GameObject("VoidCollisionWatcher");
        UnityEngine.Object.DontDestroyOnLoad(watcher);
        watcher.AddComponent<SnackCollisionWatcher>();
        context.Log("虚空碰撞 mod 已加载：学生和老师将无视掉落在地上的零食碰撞");
    }
}
