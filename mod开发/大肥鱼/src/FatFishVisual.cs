using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FatFishStudent
{
    /// <summary>
    /// 挂在肥鱼模型根上：用世界空间增量重定向跟随原版学生骨架，并隐藏原版外观。
    /// </summary>
    public sealed class FatFishVisual : MonoBehaviour
    {
        private sealed class Binding
        {
            public Transform Source;
            public Transform Target;
            public Quaternion SourceRest;
            public Quaternion TargetRest;
        }

        private static readonly string[] AvatarPartPrefixes = { "Body", "Hair", "Cloth", "Hand" };

        private readonly struct FitPair
        {
            public readonly string FishBone;
            public readonly Vector3 Vanilla;

            public FitPair(string fishBone, Vector3 vanilla)
            {
                FishBone = fishBone;
                Vanilla = vanilla;
            }
        }

        // 原版学生骨架（Model_Student / Model_StudentNPC 完全一致）在 role00 空间的静止关节位置。
        // 只用躯干与双臂参与拟合，忽略腿和尾巴，避免肥鱼没有腿导致的整体偏移。
        private static readonly FitPair[] BodyFitPairs = new FitPair[]
        {
            new FitPair("hips", new Vector3(0f, 0.4100f, -0.0091f)),
            new FitPair("chest", new Vector3(0f, 0.5631f, 0.0007f)),
            new FitPair("neck", new Vector3(0f, 0.7610f, -0.0076f)),
            new FitPair("head", new Vector3(0f, 0.8312f, -0.0073f)),
            new FitPair("leftShoulder", new Vector3(-0.0146f, 0.7383f, 0.0380f)),
            new FitPair("leftUpperArm", new Vector3(-0.1092f, 0.7095f, -0.0065f)),
            new FitPair("leftLowerArm", new Vector3(-0.2719f, 0.7095f, -0.0161f)),
            new FitPair("leftHand", new Vector3(-0.3920f, 0.7095f, -0.0065f)),
            new FitPair("rightShoulder", new Vector3(0.0146f, 0.7383f, 0.0380f)),
            new FitPair("rightUpperArm", new Vector3(0.1092f, 0.7095f, -0.0065f)),
            new FitPair("rightLowerArm", new Vector3(0.2719f, 0.7095f, -0.0161f)),
            new FitPair("rightHand", new Vector3(0.3920f, 0.7095f, -0.0065f)),
        };

        private readonly List<Binding> bindings = new List<Binding>();
        private readonly List<SkinnedMeshRenderer> handRenderers = new List<SkinnedMeshRenderer>();
        private Transform role00;
        private bool? ownerIsLocal;

        public static FatFishVisual TryAttach(Transform role00, bool isLocalOwner)
        {
            if (role00 == null)
            {
                return null;
            }

            Transform srcRoot = role00.Find("Role00/Root");
            if (srcRoot == null)
            {
                return null;
            }

            if (GltfLoader.ShaderOverride == null)
            {
                SkinnedMeshRenderer sample = role00.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (sample != null && sample.sharedMaterial != null)
                {
                    GltfLoader.ShaderOverride = sample.sharedMaterial.shader;
                }
            }

            GltfModel model = VrmAssets.Acquire();
            if (model == null)
            {
                return null;
            }

            Transform srcHips = FindDeep(srcRoot, "gupen");
            Transform dstHips = model.Bone("hips");
            Transform srcHead = FindDeep(srcRoot, "head");
            Transform dstHead = model.Bone("head");
            if (srcHips == null || dstHips == null)
            {
                UnityEngine.Object.Destroy(model.Root.gameObject);
                return null;
            }

            Transform visual = model.Root;
            visual.SetParent(role00, false);
            // Role00 的旋转只是原版 MMD 骨架的坐标约定，VRM 模型自身已经直立，不能再叠加
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;

            float fitScale;
            Vector3 fitOffset;
            if (TryComputeBodyFit(role00, model, out fitScale, out fitOffset))
            {
                // 按躯干和双臂关键关节做最小二乘拟合，动作姿势与原版学生重合度最高
                visual.localScale = new Vector3(fitScale, fitScale, fitScale);
                visual.localPosition = fitOffset;
            }
            else if (srcHead != null && dstHead != null)
            {
                // 兜底：按髋-头高度缩放并对齐髋部
                float srcHeight = (srcHead.position - srcHips.position).magnitude;
                float dstHeight = (dstHead.position - dstHips.position).magnitude;
                if (srcHeight > 0.001f && dstHeight > 0.001f)
                {
                    float scale = srcHeight / dstHeight;
                    visual.localScale = new Vector3(scale, scale, scale);
                }
                visual.position += srcHips.position - dstHips.position;
            }

            FatFishVisual comp = visual.gameObject.AddComponent<FatFishVisual>();
            comp.role00 = role00;
            comp.Build(model, srcRoot);
            comp.CollectHandRenderers();
            comp.SyncOwnerVisibility(isLocalOwner);
            comp.KeepHidden();
            return comp;
        }

        /// <summary>
        /// 用躯干和双臂关键关节求最优「统一缩放 + 平移」：
        /// 最小化 Σ|scale * 肥鱼关节 + offset - 原版关节|²。
        /// </summary>
        private static bool TryComputeBodyFit(Transform role00, GltfModel model, out float scale, out Vector3 offset)
        {
            scale = 1f;
            offset = Vector3.zero;

            var fishPoints = new List<Vector3>(BodyFitPairs.Length);
            var vanillaPoints = new List<Vector3>(BodyFitPairs.Length);
            foreach (FitPair pair in BodyFitPairs)
            {
                Transform bone = model.Bone(pair.FishBone);
                if (bone == null)
                {
                    continue;
                }
                fishPoints.Add(role00.InverseTransformPoint(bone.position));
                vanillaPoints.Add(pair.Vanilla);
            }
            if (fishPoints.Count < 4)
            {
                return false;
            }

            Vector3 fishCenter = Vector3.zero;
            Vector3 vanillaCenter = Vector3.zero;
            for (int i = 0; i < fishPoints.Count; i++)
            {
                fishCenter += fishPoints[i];
                vanillaCenter += vanillaPoints[i];
            }
            fishCenter /= fishPoints.Count;
            vanillaCenter /= vanillaPoints.Count;

            float numerator = 0f;
            float denominator = 0f;
            for (int i = 0; i < fishPoints.Count; i++)
            {
                Vector3 fish = fishPoints[i] - fishCenter;
                Vector3 vanilla = vanillaPoints[i] - vanillaCenter;
                numerator += Vector3.Dot(fish, vanilla);
                denominator += fish.sqrMagnitude;
            }
            if (denominator < 0.000001f)
            {
                return false;
            }

            scale = numerator / denominator;
            if (scale <= 0.0001f)
            {
                scale = 1f;
                return false;
            }
            offset = vanillaCenter - scale * fishCenter;
            return true;
        }

        private void CollectHandRenderers()
        {
            handRenderers.Clear();
            foreach (SkinnedMeshRenderer renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer != null && renderer.gameObject.name.StartsWith("FatFishHand", StringComparison.Ordinal))
                {
                    handRenderers.Add(renderer);
                }
            }
        }

        /// <summary>只销毁肥鱼外观，原版部件由调用方恢复。</summary>
        public static bool Detach(Transform role00)
        {
            if (role00 == null)
            {
                return false;
            }
            Transform visual = role00.Find("FatFishModel");
            if (visual == null)
            {
                return false;
            }
            UnityEngine.Object.Destroy(visual.gameObject);
            return true;
        }

        /// <summary>
        /// 移除肥鱼外观，并让游戏按当前外观索引恢复唯一一套原版模型。
        /// 不能直接恢复进来时记录的部件状态：游戏在课堂流程里会换装，
        /// 旧记录里可能同时存在多套已被激活过的身体，恢复后会互相重叠。
        /// </summary>
        public static bool Remove(Unit unit)
        {
            if (unit == null || unit.model == null || unit.GetData<RoleData>() == null)
            {
                // 外观数据还没就绪时先保留肥鱼，等下轮轮询再恢复，避免原版部件恢复不出来
                return false;
            }
            Transform role00 = unit.model.transform.Find("role00");
            if (!Detach(role00))
            {
                return false;
            }
            unit.RefreshBodyMesh();
            return true;
        }

        private void Build(GltfModel model, Transform srcRoot)
        {
            foreach (BoneRest.Entry entry in BoneRest.Entries)
            {
                Transform src = FindDeep(srcRoot, entry.Source);
                Transform dst = model.Bone(entry.Target);
                if (src == null || dst == null)
                {
                    continue;
                }
                bindings.Add(new Binding
                {
                    Source = src,
                    Target = dst,
                    SourceRest = entry.Rest,
                    TargetRest = Quaternion.Inverse(role00.rotation) * dst.rotation
                });
            }
        }

        private void LateUpdate()
        {
            if (role00 == null)
            {
                return;
            }

            Quaternion roleRotation = role00.rotation;
            for (int i = 0; i < bindings.Count; i++)
            {
                Binding binding = bindings[i];
                if (binding.Source == null || binding.Target == null)
                {
                    continue;
                }

                // 世界空间增量：源骨骼相对绑定姿态的旋转差，叠加到目标骨骼的绑定姿态上
                Quaternion sourceRelative = Quaternion.Inverse(roleRotation) * binding.Source.rotation;
                Quaternion delta = sourceRelative * Quaternion.Inverse(binding.SourceRest);
                binding.Target.rotation = roleRotation * (delta * binding.TargetRest);
            }
        }

        /// <summary>
        /// 本地玩家的身体对主相机是不可见的（原版同样是 PlayerSelf 层 + 仅投影），
        /// 这里让肥鱼外观保持同样处理，避免挡住玩家画面。
        /// </summary>
        private void ApplyOwnerVisibility(bool isLocalOwner)
        {
            if (isLocalOwner)
            {
                int layer = LayerMask.NameToLayer("PlayerSelf");
                if (layer >= 0)
                {
                    foreach (Transform t in GetComponentsInChildren<Transform>(true))
                    {
                        if (IsHandObject(t))
                        {
                            continue;
                        }
                        t.gameObject.layer = layer;
                    }
                }
                foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                {
                    if (IsHandRenderer(renderer))
                    {
                        continue;
                    }
                    renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                ApplyHandVisibility(true);
                return;
            }

            // 模型对象池复用后可能残留本地玩家的「仅投影」状态，这里显式恢复
            int targetLayer = role00.gameObject.layer;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (IsHandObject(t))
                {
                    continue;
                }
                t.gameObject.layer = targetLayer;
            }
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (IsHandRenderer(renderer))
                {
                    continue;
                }
                if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
            }
            ApplyHandVisibility(false);
        }

        /// <summary>
        /// 本地玩家只额外显示手部网格：层级沿用原版 Hand 部件的可见层，
        /// 其余身体仍然压在 PlayerSelf 层，不会挡镜头。
        /// </summary>
        private void ApplyHandVisibility(bool isLocalOwner)
        {
            int layer = isLocalOwner ? ResolveHandLayer() : 0;
            foreach (SkinnedMeshRenderer renderer in handRenderers)
            {
                if (renderer == null)
                {
                    continue;
                }
                renderer.gameObject.layer = layer;
                renderer.enabled = isLocalOwner;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private int ResolveHandLayer()
        {
            if (role00 == null)
            {
                return 0;
            }
            Transform fallback = null;
            for (int i = 1; i <= 4; i++)
            {
                Transform part = role00.Find("Hand" + i);
                if (part == null)
                {
                    continue;
                }
                if (fallback == null)
                {
                    fallback = part;
                }
                if (part.gameObject.activeSelf)
                {
                    return part.gameObject.layer;
                }
            }
            return fallback != null ? fallback.gameObject.layer : role00.gameObject.layer;
        }

        private static bool IsHandObject(Transform t)
        {
            return t != null && t.name.StartsWith("FatFishHand", StringComparison.Ordinal);
        }

        private bool IsHandRenderer(Renderer renderer)
        {
            return renderer != null && IsHandObject(renderer.transform);
        }

        /// <summary>
        /// 同步「是否本地玩家」的可见性设置。
        /// 关卡初始化/模型对象池复用时，同一个模型可能从别的玩家转给本地玩家，
        /// 必须重新压掉，否则肥鱼的头会挡在自己镜头前。
        /// </summary>
        public void SyncOwnerVisibility(bool isLocalOwner)
        {
            if (ownerIsLocal.HasValue && ownerIsLocal.Value == isLocalOwner)
            {
                return;
            }
            ownerIsLocal = isLocalOwner;
            ApplyOwnerVisibility(isLocalOwner);
        }

        /// <summary>
        /// 持续隐藏原版外观。游戏在刷新身体/换装时会重新激活部件，
        /// 因此每次轮询都检查一遍，避免原版模型与肥鱼重叠。
        /// </summary>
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
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static bool IsAvatarPart(string name)
        {
            foreach (string prefix in AvatarPartPrefixes)
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
                {
                    continue;
                }
                char c = name[prefix.Length];
                if (c >= '0' && c <= '9')
                {
                    return true;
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
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }
            return null;
        }
    }
}
