using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClaudeMod
{
    internal static class ClaudeUtil
    {
        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }
            return null;
        }
    }

    /// <summary>把离线蒙皮的 Claude 网格挂到原版老师骨架上，并隐藏原版外观。</summary>
    public sealed class ClaudeSkin : MonoBehaviour
    {
        public Unit Owner { get; private set; }
        public Transform SkeletonRoot { get; private set; }

        private readonly List<Renderer> vanillaRenderers = new List<Renderer>();
        private SkinnedMeshRenderer bodyRenderer;
        private int vanillaLayer;
        private ulong ownerUid;
        private bool? ownerIsLocal;

        public static ClaudeSkin Attach(Unit unit, ObjectModel model)
        {
            if (unit == null || model == null)
            {
                return null;
            }
            ClaudeSkin existing = model.gameObject.GetComponent<ClaudeSkin>();
            if (existing != null && existing.IsValid())
            {
                return existing;
            }
            ClaudeModel assets = ClaudeAssets.Acquire();
            if (assets == null)
            {
                return null;
            }

            Transform hips = ClaudeUtil.FindDeep(model.transform, "gupen");
            if (hips == null)
            {
                return null;
            }
            Transform skeletonRoot = hips;
            while (skeletonRoot.parent != null && skeletonRoot.parent != model.transform
                && skeletonRoot.name != "Root")
            {
                skeletonRoot = skeletonRoot.parent;
            }

            ClaudeSkin skin = existing != null ? existing : model.gameObject.AddComponent<ClaudeSkin>();
            skin.Initialize(unit, model, skeletonRoot, assets);
            return skin;
        }

        public bool IsValid()
        {
            if (bodyRenderer == null || bodyRenderer.sharedMesh == null || SkeletonRoot == null)
            {
                return false;
            }
            Transform[] bones = bodyRenderer.bones;
            return bones != null && bones.Length > 0 && bones[0] != null;
        }

        private void Initialize(Unit unit, ObjectModel model, Transform skeletonRoot, ClaudeModel assets)
        {
            vanillaRenderers.Clear();
            bodyRenderer = null;
            vanillaLayer = 0;
            ownerIsLocal = null;

            Owner = unit;
            ownerUid = unit.UID;
            SkeletonRoot = skeletonRoot;

            Transform[] bones = new Transform[assets.BoneNames.Length];
            for (int i = 0; i < assets.BoneNames.Length; i++)
            {
                Transform bone = ClaudeUtil.FindDeep(model.transform, assets.BoneNames[i]);
                bones[i] = bone != null ? bone : skeletonRoot;
            }

            // 隐藏原版外观，只保留名字标签与特效
            foreach (Renderer renderer in model.transform.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }
                if (renderer.gameObject.name.StartsWith("Claude", StringComparison.Ordinal))
                {
                    continue;
                }
                if (renderer.gameObject.name == "NameLable" || renderer.gameObject.name == "NameLabel")
                {
                    continue;
                }
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer))
                {
                    continue;
                }
                vanillaRenderers.Add(renderer);
                string n = renderer.gameObject.name;
                if (vanillaLayer == 0 && n.StartsWith("Body", StringComparison.Ordinal))
                {
                    vanillaLayer = renderer.gameObject.layer;
                }
                renderer.enabled = false;
                renderer.forceRenderingOff = true;
            }

            for (int i = skeletonRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = skeletonRoot.GetChild(i);
                if (child.name == "ClaudeBody")
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            var go = new GameObject("ClaudeBody");
            go.transform.SetParent(SkeletonRoot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            bodyRenderer = go.AddComponent<SkinnedMeshRenderer>();
            bodyRenderer.sharedMesh = assets.Mesh;
            bodyRenderer.bones = bones;
            bodyRenderer.rootBone = SkeletonRoot;
            bodyRenderer.sharedMaterials = assets.Materials;
            bodyRenderer.updateWhenOffscreen = true;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
            bodyRenderer.receiveShadows = true;

            SyncOwner(unit);
        }

        public void SyncOwner(Unit unit)
        {
            if (unit == null)
            {
                return;
            }
            Owner = unit;
            ownerUid = unit.UID;
            bool isLocal = unit.isLocalPlayer;
            if (ownerIsLocal.HasValue && ownerIsLocal.Value == isLocal)
            {
                return;
            }
            ownerIsLocal = isLocal;

            if (isLocal)
            {
                int selfLayer = LayerMask.NameToLayer("PlayerSelf");
                if (bodyRenderer != null)
                {
                    bodyRenderer.gameObject.layer = selfLayer >= 0 ? selfLayer : vanillaLayer;
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            else
            {
                // 远程玩家必须用对其他人可见的 Player 层
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer < 0)
                {
                    playerLayer = vanillaLayer != 0 ? vanillaLayer : 0;
                }
                if (bodyRenderer != null)
                {
                    bodyRenderer.gameObject.layer = playerLayer;
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        private void LateUpdate()
        {
            if (vanillaRenderers.Count > 0)
            {
                KeepHidden();
            }
        }

        /// <summary>游戏换装/刷新时会重新启用原版部件，持续压回去。</summary>
        public void KeepHidden()
        {
            for (int i = 0; i < vanillaRenderers.Count; i++)
            {
                Renderer renderer = vanillaRenderers[i];
                if (renderer == null)
                {
                    continue;
                }
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                }
                if (!renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = true;
                }
            }

            // 结算/第三人称相机看不到 PlayerSelf 层时切回常规层，避免整个人消失
            if (bodyRenderer != null && Owner != null && Owner.isLocalPlayer)
            {
                int selfLayer = LayerMask.NameToLayer("PlayerSelf");
                Camera cam = ResolveCamera();
                if (selfLayer >= 0 && cam != null && (cam.cullingMask & (1 << selfLayer)) == 0)
                {
                    int playerLayer = LayerMask.NameToLayer("Player");
                    bodyRenderer.gameObject.layer = playerLayer >= 0
                        ? playerLayer
                        : (vanillaLayer != 0 ? vanillaLayer : 0);
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
                }
                else
                {
                    bodyRenderer.gameObject.layer = selfLayer >= 0 ? selfLayer : vanillaLayer;
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                bodyRenderer.enabled = true;
            }
        }

        private static Camera ResolveCamera()
        {
            if (MonoSingletonT<SceneManager>.IsSingletonActive())
            {
                Camera cam = MonoSingletonT<SceneManager>.Instance.MainCamera;
                if (cam != null)
                {
                    return cam;
                }
            }
            return Camera.main;
        }

        public bool BelongsTo(Unit unit)
        {
            return unit != null && ownerUid == unit.UID;
        }

        /// <summary>恢复原版外观并销毁自定义模型。</summary>
        public void Dispose()
        {
            for (int i = 0; i < vanillaRenderers.Count; i++)
            {
                Renderer renderer = vanillaRenderers[i];
                if (renderer != null)
                {
                    renderer.forceRenderingOff = false;
                    renderer.enabled = true;
                }
            }
            // 组件仍留在模型上，必须清空列表，否则 LateUpdate 会继续隐藏原版部件
            vanillaRenderers.Clear();
            vanillaLayer = 0;
            if (bodyRenderer != null)
            {
                UnityEngine.Object.Destroy(bodyRenderer.gameObject);
            }
            bodyRenderer = null;
        }
    }
}
