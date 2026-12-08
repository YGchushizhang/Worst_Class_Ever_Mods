using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NailongTeacher;

/// <summary>
/// 奶龙模型挂载与动画驱动：模型姿势完全由 vrm 内嵌动画（立正/走路）驱动，不再跟随游戏骨骼。
/// </summary>
public sealed class NailongVisual : MonoBehaviour
{
    private readonly Dictionary<Renderer, bool> originalRendererStates = new Dictionary<Renderer, bool>();

    private Transform modelRoot;

    private Transform rigRoot;

    private GltfModel boundModel;

    private bool? ownerIsLocal;

    private NailongClip idleClip;

    private NailongClip walkClip;

    private NailongClip currentClip;

    private float clipTime;

    private Vector3 lastRootPos;

    /// <summary>移动速度阈值（米/秒），高于此值播放「走路」。</summary>
    private const float WalkSpeedThreshold = 0.35f;

    public static NailongVisual TryAttach(Transform modelRoot, bool isLocalOwner)
    {
        if (modelRoot == null)
        {
            return null;
        }
        // 找骨架根：名为 Root 且带 gupen 子骨骼的变换（老师骨架 Model_Teacher(Clone)/Teacher1/Teacher01/Root/gupen）
        Transform gupen = NailongVisual.FindDeep(modelRoot, "gupen");
        Transform rigRoot = gupen != null ? gupen.parent : null;
        if (gupen == null || rigRoot == null || rigRoot.name != "Root")
        {
            return null;
        }
        if (GltfLoader.ShaderOverride == null)
        {
            SkinnedMeshRenderer templateRenderer = modelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (templateRenderer != null && templateRenderer.sharedMaterial != null)
            {
                GltfLoader.ShaderOverride = templateRenderer.sharedMaterial.shader;
            }
        }
        GltfModel model = VrmAssets.Acquire();
        if (model == null)
        {
            return null;
        }
        Transform modelHips = model.Bone("hips");
        Transform modelHead = model.Bone("head");
        Transform gameHead = NailongVisual.FindDeep(rigRoot, "head") ?? gupen;
        if (modelHips == null)
        {
            UnityEngine.Object.Destroy(model.Root.gameObject);
            return null;
        }
        Transform root = model.Root;
        // 挂载前快照：模板在原点的站立姿态（hips 相对 root 的世界偏移与头髋距离）
        Vector3 hipOffset = modelHips.position - root.position;
        float ratio = 1f;
        if (gameHead != null)
        {
            float gameLen = (gameHead.position - gupen.position).magnitude;
            float modelLen = (modelHead != null ? (modelHead.position - modelHips.position).magnitude : 0f);
            if (gameLen > 0.001f && modelLen > 0.001f)
            {
                ratio = gameLen / modelLen;
            }
        }
        // 挂到模型根（诊断确认其世界旋转仅含 Y 朝向、缩放为 1，是竖直参考系），
        // 老师骨架 Root/gupen 等骨骼的世界旋转是躺系（gupen worldE X=270°）且带大缩放链，不能作挂载父级
        root.SetParent(modelRoot, true);
        root.rotation = modelRoot.rotation;
        root.localScale = new Vector3(ratio, ratio, ratio);
        // hips 世界对齐：root.position + modelRoot.rotation * (hipOffset * ratio) = gupen.position
        root.position = gupen.position - modelRoot.rotation * (hipOffset * ratio);
        NailongVisual visual = root.gameObject.AddComponent<NailongVisual>();
        visual.modelRoot = modelRoot;
        visual.rigRoot = rigRoot;
        visual.boundModel = model;
        visual.InitAnimations();
        visual.SyncOwnerVisibility(isLocalOwner);
        visual.KeepHidden();
        visual.DumpDiagnostics(gupen, modelHips);
        return visual;
    }

    /// <summary>从 vrm 内嵌动画中找出「立正」（待机）与「走路」（移动）片段。</summary>
    private void InitAnimations()
    {
        List<NailongClip> clips = VrmAssets.Clips;
        foreach (NailongClip clip in clips)
        {
            if (clip.Name.Contains("走路") || clip.Name.Contains("walk"))
            {
                walkClip = clip;
            }
            else if (clip.Name.Contains("立正") || clip.Name.Contains("待机") || clip.Name.Contains("idle"))
            {
                idleClip = clip;
            }
        }
        if (idleClip != null || walkClip != null)
        {
            currentClip = idleClip ?? walkClip;
            NailongSync.Log("动画模式已启用：立正=" + (idleClip != null ? idleClip.Name : "无") + "，走路=" + (walkClip != null ? walkClip.Name : "无"));
        }
        else
        {
            NailongSync.Log("vrm 中未找到「立正/走路」动画，模型保持静息姿态");
        }
    }

    private void Update()
    {
        if (currentClip == null || modelRoot == null)
        {
            return;
        }
        // 依模型根的移动速度切换片段：静止 -> 立正，移动 -> 走路（联机各端按相同状态自行判定，天然同步）
        float dt = Time.deltaTime;
        Vector3 pos = modelRoot.position;
        float speed = dt > 1e-4f ? (pos - lastRootPos).magnitude / dt : 0f;
        lastRootPos = pos;
        NailongClip want = speed > WalkSpeedThreshold ? (walkClip ?? currentClip) : (idleClip ?? currentClip);
        if (!ReferenceEquals(want, currentClip))
        {
            currentClip = want;
            clipTime = 0f;
        }
        clipTime += dt;
    }

    /// <summary>挂载诊断：转储游戏骨架与奶龙骨架的关键变换，用于定位朝向/位置问题。</summary>
    private void DumpDiagnostics(Transform gupen, Transform modelHips)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[奶龙][诊断] === 挂载快照 ===");
        sb.AppendFormat("挂载链: {0}\n", NailongVisual.PathOf(rigRoot));
        for (Transform t = modelRoot; t != null; t = t.parent)
        {
            if (t == modelRoot || t.name == "Teacher1" || t.name == "Teacher01" || t.name == "Root" || t.name == "gupen")
            {
                sb.AppendFormat("游戏[{0}] localE={1} localS={2} worldE={3}\n",
                    t.name, ToStr(t.localEulerAngles), ToStr(t.lossyScale), ToStr(t.eulerAngles));
            }
        }
        sb.AppendFormat("游戏 gupen worldPos={0} worldE={1}\n", ToStr(gupen.position), ToStr(gupen.eulerAngles));
        sb.AppendFormat("奶龙 root parent={0} localPos={1} localS={2}\n", NailongVisual.PathOf(transform.parent), ToStr(transform.localPosition), ToStr(transform.localScale));
        if (boundModel != null)
        {
            foreach (KeyValuePair<string, int> pair in boundModel.HumanBones)
            {
                if (pair.Key != "hips" && pair.Key != "head" && pair.Key != "leftUpperArm" && pair.Key != "leftFoot")
                {
                    continue;
                }
                if (pair.Value >= 0 && pair.Value < boundModel.Nodes.Length && boundModel.Nodes[pair.Value] != null)
                {
                    Transform t = boundModel.Nodes[pair.Value];
                    sb.AppendFormat("奶龙[{0}] localE={1} worldE={2} worldPos={3}\n",
                        pair.Key, ToStr(t.localEulerAngles), ToStr(t.eulerAngles), ToStr(t.position));
                }
            }
        }
        sb.AppendFormat("modelHips worldPos={0}\n", ToStr(modelHips.position));
        Debug.Log(sb.ToString());
    }

    private static string ToStr(Vector3 v)
    {
        return string.Format("({0:0.000},{1:0.000},{2:0.000})", v.x, v.y, v.z);
    }

    private static string PathOf(Transform t)
    {
        var sb = new System.Text.StringBuilder();
        while (t != null)
        {
            sb.Insert(0, "/" + t.name);
            t = t.parent;
        }
        return sb.ToString();
    }

    public static bool Remove(Transform modelRoot)
    {
        if (modelRoot == null)
        {
            return false;
        }
        // 奶龙挂在骨架 Root 下（Teacher01 的子级），不在模型根的直接子级里，需全树搜索
        Transform modelNode = FindDeep(modelRoot, "NailongModel");
        if (modelNode == null)
        {
            return false;
        }
        NailongVisual visual = modelNode.GetComponent<NailongVisual>();
        if (visual != null)
        {
            visual.RestoreParts();
        }
        UnityEngine.Object.Destroy(modelNode.gameObject);
        return true;
    }

    private void LateUpdate()
    {
        // 姿势完全由内嵌动画驱动
        if (currentClip != null && boundModel != null)
        {
            currentClip.Sample(clipTime, boundModel.Nodes);
        }
    }

    private void ApplyOwnerVisibility(bool isLocalOwner)
    {
        Transform[] children;
        Renderer[] renderers;
        if (isLocalOwner)
        {
            int selfLayer = LayerMask.NameToLayer("PlayerSelf");
            if (selfLayer >= 0)
            {
                children = GetComponentsInChildren<Transform>(true);
                foreach (Transform child in children)
                {
                    child.gameObject.layer = selfLayer;
                }
            }
            renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            return;
        }
        int layer = modelRoot.gameObject.layer;
        children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            child.gameObject.layer = layer;
        }
        renderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
            {
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }
        }
    }

    public void SyncOwnerVisibility(bool isLocalOwner)
    {
        if (!ownerIsLocal.HasValue || ownerIsLocal.Value != isLocalOwner)
        {
            ownerIsLocal = isLocalOwner;
            ApplyOwnerVisibility(isLocalOwner);
        }
    }

    /// <summary>隐藏原版老师身体渲染器（模型根下、奶龙根之外的全部 Renderer），换回时恢复。</summary>
    public void KeepHidden()
    {
        if (modelRoot == null)
        {
            return;
        }
        // 只隐藏老师自己的渲染器；挂到老师身上的其他单位（如被抓的学生）不能被一起隐藏
        ObjectModel selfModel = modelRoot.GetComponent<ObjectModel>();
        Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || renderer.transform.IsChildOf(transform))
            {
                continue;
            }
            if (selfModel != null)
            {
                ObjectModel owner = renderer.GetComponentInParent<ObjectModel>(true);
                if (owner != null && owner != selfModel && owner.UID != selfModel.UID)
                {
                    continue;
                }
            }
            if (!originalRendererStates.ContainsKey(renderer))
            {
                originalRendererStates[renderer] = renderer.enabled;
                renderer.enabled = false;
            }
        }
    }

    private void RestoreParts()
    {
        foreach (KeyValuePair<Renderer, bool> pair in originalRendererStates)
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = pair.Value;
            }
        }
        originalRendererStates.Clear();
    }

    public static Transform FindDeep(Transform root, string name)
    {
        if (root == null)
        {
            return null;
        }
        if (root.name == name)
        {
            return root;
        }
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child.name == name)
            {
                return child;
            }
        }
        return null;
    }
}
