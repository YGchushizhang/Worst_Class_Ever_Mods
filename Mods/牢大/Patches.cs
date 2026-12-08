using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Rewired;
using UnityEngine;
using UnityEngine.UI;

namespace LaoDa;

/// <summary>「牢大水」牌面外观：读取 png，隐藏原模型，挂一块双面牌子（普通款与隐藏款各一张图）。</summary>
internal static class LaoDaItemVisual
{
    private sealed class Variant
    {
        public Texture2D Texture;

        public Material Material;

        public bool LoadAttempted;
    }

    private static readonly Variant NormalVariant = new Variant();

    private static readonly Variant HiddenVariant = new Variant();

    public static void Attach(Unit unit)
    {
        if (unit == null || unit.transform == null)
        {
            return;
        }
        Transform root = unit.transform;
        if (root.Find("LaoDaSign") != null)
        {
            return;
        }
        bool hidden = unit.ID == ConfigInjector.HiddenItemId;
        Variant variant = hidden ? HiddenVariant : NormalVariant;
        Material sharedMaterial = GetMaterial(variant, hidden ? ModEntry.HiddenSignTexturePath : ModEntry.SignTexturePath);
        if (sharedMaterial == null)
        {
            return;
        }

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = TryGetLocalBounds(root, out Bounds localBounds);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = false;
            }
        }

        // 和其它道具一样小小个地躺在抽屉里：厚度只有几毫米，按原模型占地大小自适应
        float width = hasBounds ? Mathf.Max(localBounds.size.x, localBounds.size.z) : 0.12f;
        width = Mathf.Clamp(width, 0.06f, 0.25f);
        float aspect = (variant.Texture != null && variant.Texture.width > 0) ? (float)variant.Texture.height / variant.Texture.width : 1f;
        float depth = Mathf.Clamp(width * aspect, 0.04f, width * 2f);
        const float thickness = 0.008f;

        GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sign.name = "LaoDaSign";
        Collider collider = sign.GetComponent<Collider>();
        if (collider != null)
        {
            UnityEngine.Object.Destroy(collider);
        }
        sign.layer = root.gameObject.layer;
        sign.transform.SetParent(root, false);
        Vector3 center = hasBounds ? localBounds.center : new Vector3(0f, 0f, 0f);
        float bottom = hasBounds ? localBounds.min.y : 0f;
        sign.transform.localPosition = new Vector3(center.x, bottom + thickness * 0.5f + 0.002f, center.z);
        sign.transform.localRotation = Quaternion.identity;
        sign.transform.localScale = new Vector3(width, thickness, depth);
        MeshRenderer meshRenderer = sign.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.sharedMaterial = sharedMaterial;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }
    }

    /// <summary>按原模型的网格算出道具根节点本地空间的包围盒，用来决定牌子的大小和摆放位置。</summary>
    private static bool TryGetLocalBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool has = false;
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter filter = filters[i];
            if (filter == null || filter.sharedMesh == null)
            {
                continue;
            }
            Bounds meshBounds = filter.sharedMesh.bounds;
            Vector3 min = meshBounds.min;
            Vector3 max = meshBounds.max;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector3 local = root.InverseTransformPoint(filter.transform.TransformPoint(point));
                if (!has)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }
        }
        return has;
    }

    private static Material GetMaterial(Variant variant, string path)
    {
        if (variant.LoadAttempted)
        {
            return variant.Material;
        }
        variant.LoadAttempted = true;
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                ModEntry.Log("找不到牌面图片：" + path);
                return null;
            }
            Texture2D loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!loaded.LoadImage(File.ReadAllBytes(path)))
            {
                ModEntry.Log("牌面图片解码失败：" + path);
                return null;
            }
            loaded.wrapMode = TextureWrapMode.Clamp;
            loaded.filterMode = FilterMode.Bilinear;
            variant.Texture = loaded;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                ModEntry.Log("找不到可用的无光照 shader，牌子无法显示");
                return null;
            }
            Material created = new Material(shader);
            if (created.HasProperty("_BaseMap"))
            {
                created.SetTexture("_BaseMap", variant.Texture);
            }
            if (created.HasProperty("_BaseColor"))
            {
                created.SetColor("_BaseColor", Color.white);
            }
            created.mainTexture = variant.Texture;
            variant.Material = created;
        }
        catch (Exception exception)
        {
            ModEntry.Log("加载牌面贴图失败：" + exception.Message);
        }
        return variant.Material;
    }
}

/// <summary>原生键位：复用未使用的 ActiveMac 指令槽，默认 G。</summary>
internal static class LaoDaKeyBind
{
    private static bool warned;

    private static float nextCheckTime;

    public static void EnsureActiveMacBinding(bool force = false)
    {
        if (!force)
        {
            if (Time.unscaledTime < nextCheckTime)
            {
                return;
            }
            nextCheckTime = Time.unscaledTime + 1f;
        }
        try
        {
            if (!ReInput.isReady)
            {
                return;
            }
            int actionId = ReInput.mapping.GetActionId("ActiveMac");
            if (actionId < 0)
            {
                if (!warned)
                {
                    warned = true;
                    ModEntry.Log("游戏输入里没有 ActiveMac 指令槽，冲刺按键将回退为 G");
                }
                return;
            }
            Player player = ReInput.players.GetPlayer(0);
            if (player == null)
            {
                return;
            }
            bool changed = false;
            foreach (ControllerMap map in player.controllers.maps.GetAllMaps(ControllerType.Keyboard))
            {
                if (map == null || map.categoryId != 0)
                {
                    continue;
                }
                bool hasBinding = false;
                foreach (ActionElementMap elementMap in map.ElementMapsWithAction(actionId))
                {
                    hasBinding = true;
                    break;
                }
                if (hasBinding)
                {
                    continue;
                }
                map.CreateElementMap(actionId, Pole.Positive, KeyCode.G, ModifierKeyFlags.None);
                changed = true;
            }
            if (changed)
            {
                ReInput.userDataStore?.Save();
            }
        }
        catch (Exception exception)
        {
            if (!warned)
            {
                warned = true;
                ModEntry.Log("初始化冲刺默认按键失败：" + exception.Message);
            }
        }
    }
}

/// <summary>使用「牢大水」成功后授予 15 秒能力。</summary>
[HarmonyPatch(typeof(StudentItemUseComponent), "UseItemSuccess")]
internal static class PatchUseItemSuccess
{
    private static void Postfix(StudentItemUseComponent __instance)
    {
        Unit item = __instance.currentHoldUnit;
        if (item == null || !ConfigInjector.IsLaoDaItem(item.ID))
        {
            return;
        }
        Unit user = __instance.owner;
        if (user == null || !user.isLocalPlayer || !user.IsStudent)
        {
            return;
        }
        LaoDaAbility.Grant(item.ID == ConfigInjector.HiddenItemId);
        item.GetComponent<StudentItemComponent>()?.ReduceItemDurability();
    }
}

/// <summary>道具模型绑定完成后换成牌子外观。</summary>
[HarmonyPatch(typeof(StudentItemComponent), "OnBindObj")]
internal static class PatchItemBind
{
    private static void Postfix(StudentItemComponent __instance)
    {
        Unit item = __instance.owner;
        if (item != null && ConfigInjector.IsLaoDaItem(item.ID))
        {
            LaoDaItemVisual.Attach(item);
        }
    }
}

/// <summary>抽屉刷出「牢大水」时，99% 概率换成隐藏款（只改 ID，功能与音效不变）。</summary>
[HarmonyPatch(typeof(UnitManager), "CreateUnitNetData")]
internal static class PatchHiddenVariant
{
    private const float HiddenChance = 0.1f;

    private static void Prefix(ref int id)
    {
        if (id != ConfigInjector.ItemId)
        {
            return;
        }
        if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost())
        {
            return;
        }
        if (UnityEngine.Random.value < HiddenChance)
        {
            id = ConfigInjector.HiddenItemId;
        }
    }
}

/// <summary>牢大水的模型实例不进对象池，避免改过的渲染状态影响其它道具。</summary>
[HarmonyPatch(typeof(UnitManager), "PushModel")]
internal static class PatchPushModel
{
    private static bool Prefix(ObjectModel model)
    {
        if (model == null || model.transform == null)
        {
            return true;
        }
        if (model.transform.Find("LaoDaSign") == null)
        {
            return true;
        }
        UnityEngine.Object.Destroy(model.gameObject);
        return false;
    }
}

/// <summary>在「键位设置」里追加「牢大冲刺」一行。</summary>
[HarmonyPatch(typeof(UI_KeyBindSettingContainer), "RefreshKeyBindList")]
internal static class PatchKeyBindList
{
    private static void Prefix(UI_KeyBindSettingContainer __instance)
    {
        if (__instance == null)
        {
            return;
        }
        AddCmd(__instance.keyBoardCmds);
        AddCmd(__instance.joyStickCmds);
        LaoDaKeyBind.EnsureActiveMacBinding(force: true);
    }

    private static void Postfix(UI_KeyBindSettingContainer __instance)
    {
        if (__instance == null || __instance.keyBindList == null)
        {
            return;
        }
        List<UILableCtrl> labels = __instance.keyBindList.m_Lables;
        for (int i = 0; i < labels.Count; i++)
        {
            if (labels[i] is UIKeyBindCell cell && cell.cmdType == eCmdType.ActiveMac)
            {
                cell.keyBindCtrl?.SetName("牢大冲刺");
            }
        }
    }

    private static void AddCmd(List<eCmdType> cmds)
    {
        if (cmds != null && !cmds.Contains(eCmdType.ActiveMac))
        {
            cmds.Add(eCmdType.ActiveMac);
        }
    }
}

/// <summary>能力剩余时间直接复用游戏原生的持续时间读条（HudDurationPanel）。</summary>
[HarmonyPatch("PlayerHudDurationSource", "Collect")]
internal static class PatchHudDurationCollect
{
    private static void Postfix(Unit player, List<HudDurationEntry> entries)
    {
        if (player == null || entries == null || !player.isLocalPlayer || !player.IsStudent)
        {
            return;
        }
        if (!LaoDaAbility.IsActive)
        {
            return;
        }
        double now = NetRuntime.HasSession ? NetRuntime.SessionTime : Time.timeAsDouble;
        double remaining = LaoDaAbility.Remaining;
        entries.Add(new HudDurationEntry
        {
            Kind = HudDurationKind.ItemEffect,
            ID = ConfigInjector.ItemId,
            Title = "man！",
            Remaining = remaining,
            Duration = LaoDaAbility.CurrentDuration,
            AcquiredAt = now + remaining - LaoDaAbility.CurrentDuration
        });
    }
}

/// <summary>能力「man！」期间被老师打晕（粉笔/剑）时播放台词音效。</summary>
[HarmonyPatch(typeof(StudentStunComponent), "DealStunEffect")]
internal static class PatchStunSound
{
    private static float lastPlayTime;

    private static void Postfix(StudentStunComponent __instance, EStunType stunType)
    {
        if (stunType != EStunType.Chalk && stunType != EStunType.Sword)
        {
            return;
        }
        Unit owner = __instance.owner;
        if (owner == null || !owner.isLocalPlayer || !LaoDaAbility.IsActive)
        {
            return;
        }
        if (Time.unscaledTime - lastPlayTime < 0.5f)
        {
            return;
        }
        lastPlayTime = Time.unscaledTime;
        LaoDaNet.BroadcastSound(LaoDaSoundKind.Stunned);
    }
}
