using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PenguinStudent;

/// <summary>
/// 企鹅模型挂载与逐帧骨骼驱动：把 VRM 的 humanoid 骨骼绑到游戏学生骨架上，
/// 每帧把游戏骨骼的旋转增量转发给企鹅骨骼，并隐藏原版身体部件。
/// </summary>
public sealed class PenguinVisual : MonoBehaviour
{
    private sealed class Binding
    {
        public Transform Source;

        public Transform Target;

        public Quaternion SourceRest;

        public Quaternion TargetRest;

        /// <summary>目标骨骼的静息本地旋转，坐姿时为腿部还原用。</summary>
        public Quaternion TargetRestLocal;

        /// <summary>是否为腿骨（thigh/shin/foot/toe）。</summary>
        public bool IsLeg;
    }

    private static readonly string[] AvatarPartPrefixes = { "Body", "Hair", "Cloth", "Hand" };

    /// <summary>全体企鹅统一缩放比例：NPC(202) 骨架优先、其次玩家(201)，所有客户端共用同一参考，保证各端大小完全一致。</summary>
    private static float s_sharedRatio;

    private static int s_sharedSubType;

    private static readonly List<PenguinVisual> s_live = new List<PenguinVisual>();

    private readonly List<Binding> bindings = new List<Binding>();

    private readonly Dictionary<Transform, bool> originalPartStates = new Dictionary<Transform, bool>();

    private Transform role00;

    private bool? ownerIsLocal;

    private Unit ownerUnit;

    private AnimationComponent ownerAnim;

    private StudentNPCComponent ownerNpc;

    private bool? lastSeated;

    /// <summary>髋部对齐时的本地位置（站立与坐下共用的基准）。</summary>
    private Vector3 baseLocalPos;

    /// <summary>模型 hips（位于企鹅模型底端，用于每帧按游戏脚底动态贴地）。</summary>
    private Transform modelHips;

    /// <summary>游戏角色的脚/趾骨，用于确定脚底高度。</summary>
    private Transform[] gameFeet;

    public static PenguinVisual TryAttach(Transform role00, Unit owner)
    {
        if (role00 == null)
        {
            return null;
        }
        bool isLocalOwner = owner != null && owner.isLocalPlayer;
        Transform rigRoot = role00.Find("Role00/Root");
        if (rigRoot == null)
        {
            return null;
        }
        if (GltfLoader.ShaderOverride == null)
        {
            SkinnedMeshRenderer templateRenderer = role00.GetComponentInChildren<SkinnedMeshRenderer>(true);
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
        Transform hips = PenguinVisual.FindDeep(rigRoot, "gupen");
        Transform modelHips = model.Bone("hips");
        Transform head = PenguinVisual.FindDeep(rigRoot, "head");
        Transform modelHead = model.Bone("head");
        if (hips == null || modelHips == null)
        {
            UnityEngine.Object.Destroy(model.Root.gameObject);
            return null;
        }
        Transform root = model.Root;
        root.SetParent(role00, false);
        root.localPosition = role00.InverseTransformPoint(hips.position);
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;
        // 按游戏骨骼头臀距离与模型头臀距离的比例自动缩放，再乘配置里的手动缩放
        if (head != null && modelHead != null)
        {
            float gameLen = (head.position - hips.position).magnitude;
            float modelLen = (modelHead.position - modelHips.position).magnitude;
            if (gameLen > 0.001f && modelLen > 0.001f)
            {
                float ratio = gameLen / modelLen * PenguinConfig.Scale;
                // 各客户端必须以同一骨架为参考，否则先挂载的企鹅不同会导致各端企鹅大小不一致。
                // 统一以 NPC(202) 学生骨架为准，其次玩家(201)，参考确定后刷新所有已挂载企鹅。
                int subType = owner != null && owner.UnitTable != null ? owner.UnitTable.SubType : 0;
                if (s_sharedRatio <= 0f || (subType == 202 && s_sharedSubType != 202))
                {
                    s_sharedRatio = ratio;
                    s_sharedSubType = subType;
                    for (int i = 0; i < s_live.Count; i++)
                    {
                        PenguinVisual live = s_live[i];
                        if (live != null)
                        {
                            live.transform.localScale = new Vector3(s_sharedRatio, s_sharedRatio, s_sharedRatio);
                        }
                    }
                }
                ratio = s_sharedRatio;
                root.localScale = new Vector3(ratio, ratio, ratio);
            }
        }
        root.position += hips.position - modelHips.position;
        // 记录髋部对齐的本地位置作为基准：坐下时直接用这个位置；站立/走路时再按游戏脚底动态贴地
        Vector3 baseLocal = root.localPosition;
        PenguinVisual visual = root.gameObject.AddComponent<PenguinVisual>();
        visual.role00 = role00;
        visual.ownerUnit = owner != null ? owner : role00.GetComponentInParent<Unit>(true);
        if (visual.ownerUnit != null)
        {
            visual.ownerAnim = visual.ownerUnit.GetComponent<AnimationComponent>();
            visual.ownerNpc = visual.ownerUnit.GetComponent<StudentNPCComponent>();
        }
        visual.baseLocalPos = baseLocal;
        visual.modelHips = modelHips;
        visual.gameFeet = new Transform[]
        {
            PenguinVisual.FindDeep(rigRoot, "toe.L"),
            PenguinVisual.FindDeep(rigRoot, "toe.R"),
            PenguinVisual.FindDeep(rigRoot, "foot.L"),
            PenguinVisual.FindDeep(rigRoot, "foot.R"),
        };
        visual.Build(model, rigRoot);
        s_live.Add(visual);
        visual.SyncOwnerVisibility(isLocalOwner);
        visual.KeepHidden();
        return visual;
    }

    public static bool Remove(Transform role00)
    {
        if (role00 == null)
        {
            return false;
        }
        Transform modelRoot = role00.Find("PenguinModel");
        if (modelRoot == null)
        {
            return false;
        }
        PenguinVisual visual = modelRoot.GetComponent<PenguinVisual>();
        if (visual != null)
        {
            visual.RestoreParts();
        }
        UnityEngine.Object.Destroy(modelRoot.gameObject);
        return true;
    }

    private void Build(GltfModel model, Transform srcRoot)
    {
        foreach (BoneRest.Entry entry in BoneRest.Entries)
        {
            Transform source = PenguinVisual.FindDeep(srcRoot, entry.Source);
            Transform target = model.Bone(entry.Target);
            if (source != null && target != null)
            {
                bindings.Add(new Binding
                {
                    Source = source,
                    Target = target,
                    SourceRest = entry.Rest,
                    TargetRest = Quaternion.Inverse(role00.rotation) * target.rotation,
                    TargetRestLocal = target.localRotation,
                    IsLeg = IsLegSource(entry.Source)
                });
            }
        }
    }

    private static bool IsLegSource(string name)
    {
        return name.StartsWith("thigh", StringComparison.Ordinal)
            || name.StartsWith("shin", StringComparison.Ordinal)
            || name.StartsWith("foot", StringComparison.Ordinal)
            || name.StartsWith("toe", StringComparison.Ordinal);
    }

    private void OnDestroy()
    {
        s_live.Remove(this);
    }

    private void LateUpdate()
    {
        if (role00 == null)
        {
            return;
        }
        // 坐下时直接用髋部对齐基准；站立/走路时先回到基准，再按游戏脚底动态贴地，避免悬空
        bool seated = IsSeated();
        if (lastSeated != seated)
        {
            lastSeated = seated;
            Debug.Log("[凑企鹅] 坐姿检测=" + seated);
        }
        transform.localPosition = baseLocalPos;
        Quaternion roleRot = role00.rotation;
        for (int i = 0; i < bindings.Count; i++)
        {
            Binding binding = bindings[i];
            if (binding.Source == null || binding.Target == null)
            {
                continue;
            }
            // 坐姿下腿部沿用静息姿势：游戏弯腿动作套到企鹅比例不协调（腿会甩到椅子后面）
            if (seated && binding.IsLeg)
            {
                binding.Target.localRotation = binding.TargetRestLocal;
                continue;
            }
            Quaternion delta = Quaternion.Inverse(roleRot) * binding.Source.rotation * Quaternion.Inverse(binding.SourceRest);
            binding.Target.rotation = roleRot * (delta * binding.TargetRest);
        }
        if (!seated)
        {
            GroundByFeet();
        }
    }

    /// <summary>按游戏角色脚底高度动态贴地：把企鹅模型底端（hips）对齐到游戏当前最低的脚/趾骨。</summary>
    private void GroundByFeet()
    {
        if (role00 == null || modelHips == null || gameFeet == null)
        {
            return;
        }
        float gameY = LowestY(gameFeet);
        if (float.IsNaN(gameY))
        {
            return;
        }
        float delta = gameY - modelHips.position.y;
        transform.localPosition += role00.InverseTransformVector(Vector3.up * delta);
    }

    private static float LowestY(Transform[] bones)
    {
        float min = float.MaxValue;
        bool found = false;
        for (int i = 0; i < bones.Length; i++)
        {
            Transform bone = bones[i];
            if (bone == null)
            {
                continue;
            }
            found = true;
            if (bone.position.y < min)
            {
                min = bone.position.y;
            }
        }
        return found ? min : float.NaN;
    }

    /// <summary>判断当前是否处于坐姿：教室里坐着不一定是状态 100，也可能只是动画机的 IsSitting 为 true。</summary>
    private bool IsSeated()
    {
        if (ownerUnit != null && (ownerUnit.IsSitting || ownerUnit.currentSitUnit != null))
        {
            return true;
        }
        if (ownerNpc != null && ownerNpc.IsSitting)
        {
            return true;
        }
        if (ownerAnim != null && ownerAnim.animator != null && ownerAnim.animator.isInitialized && ownerAnim.animator.GetBool("IsSitting"))
        {
            return true;
        }
        return false;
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
        int layer = role00.gameObject.layer;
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

    /// <summary>隐藏原版身体部件（Body/Hair/Cloth/Hand 前缀），换回时恢复。</summary>
    public void KeepHidden()
    {
        if (role00 == null)
        {
            return;
        }
        for (int i = 0; i < role00.childCount; i++)
        {
            Transform child = role00.GetChild(i);
            if (child == transform || !IsAvatarPart(child.name))
            {
                continue;
            }
            if (child.gameObject.activeSelf)
            {
                originalPartStates[child] = true;
                child.gameObject.SetActive(false);
            }
            else if (!originalPartStates.ContainsKey(child))
            {
                originalPartStates[child] = false;
            }
        }
    }

    private void RestoreParts()
    {
        foreach (KeyValuePair<Transform, bool> pair in originalPartStates)
        {
            if (pair.Key != null)
            {
                pair.Key.gameObject.SetActive(pair.Value);
            }
        }
        originalPartStates.Clear();
    }

    private static bool IsAvatarPart(string name)
    {
        foreach (string prefix in AvatarPartPrefixes)
        {
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.Length != prefix.Length)
            {
                char c = name[prefix.Length];
                if (c >= '0' && c <= '9')
                {
                    return true;
                }
            }
        }
        return false;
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
