using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LanlingStealth
{
    /// <summary>把「秘技隐匿」的原有药水外观换成圆牌，原渲染器暂时隐藏。</summary>
    public sealed class LanlingItemVisual : MonoBehaviour
    {
        private const uint OutlineRenderingLayer = 2u;

        private struct RendererState
        {
            public Renderer renderer;
            public bool enabled;
        }

        private Unit owner;
        private GameObject plaqueRoot;
        private readonly List<RendererState> hiddenRenderers = new List<RendererState>();
        private readonly List<Renderer> plaqueRenderers = new List<Renderer>();
        private static readonly HashSet<Renderer> s_outlineTargets = new HashSet<Renderer>();

        public static void Ensure(Unit unit, ObjectModel model)
        {
            if (unit == null || model == null)
            {
                return;
            }
            LanlingItemVisual visual = model.GetComponent<LanlingItemVisual>();
            if (visual == null)
            {
                visual = model.gameObject.AddComponent<LanlingItemVisual>();
            }
            if (!visual.BelongsTo(unit) || visual.plaqueRoot == null)
            {
                visual.Initialize(unit, model);
            }
            else
            {
                // 选中状态可能在我们挂上圆牌之前就已生效，这里持续同步描边
                visual.SyncOutline();
            }
        }

        /// <summary>供 ObjectModel.HasOutlineTarget 判断圆牌是否正在描边。</summary>
        public static bool HasOutlineTarget(int cameraCullingMask)
        {
            foreach (Renderer renderer in s_outlineTargets)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if ((renderer.renderingLayerMask & OutlineRenderingLayer) == 0u)
                {
                    continue;
                }
                if ((cameraCullingMask & (1 << renderer.gameObject.layer)) == 0)
                {
                    continue;
                }
                return true;
            }
            return false;
        }

        private bool BelongsTo(Unit unit)
        {
            return owner == unit && plaqueRoot != null;
        }

        public void Initialize(Unit unit, ObjectModel model)
        {
            // Dispose 里的销毁要到帧末才生效，先记下旧圆牌，收集原渲染器时跳过它
            Transform oldPlaque = plaqueRoot != null ? plaqueRoot.transform : null;
            Dispose();

            PlaqueAssets assets = LanlingAssets.Plaque;
            if (assets == null || assets.BoardMaterial == null || assets.FaceMaterial == null)
            {
                return;
            }

            owner = unit;
            int layer = model.gameObject.layer;

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                {
                    continue;
                }
                if (oldPlaque != null && renderer.transform.IsChildOf(oldPlaque))
                {
                    continue;
                }
                layer = renderer.gameObject.layer;
                hiddenRenderers.Add(new RendererState
                {
                    renderer = renderer,
                    enabled = renderer.enabled,
                });
            }
            foreach (RendererState state in hiddenRenderers)
            {
                if (state.renderer != null)
                {
                    state.renderer.enabled = false;
                }
            }

            plaqueRoot = new GameObject("LanlingPlaque");
            plaqueRoot.layer = layer;
            plaqueRoot.transform.SetParent(model.transform, false);

            CreatePart("Board", assets.BoardMesh, assets.BoardMaterial,
                new Vector3(0f, LanlingAssets.GetBoardWorldOffsetY(), 0f), layer);
            CreatePart("Face", assets.FaceMesh, assets.FaceMaterial,
                new Vector3(0f, LanlingAssets.GetBoardWorldOffsetY(), 0f), layer);

            SyncOutline();
            Debug.Log("[秘技隐匿] 圆牌外观已挂载：" + unit.UID);
        }

        private void CreatePart(string name, Mesh mesh, Material material, Vector3 localPosition, int layer)
        {
            if (mesh == null || material == null)
            {
                return;
            }
            var part = new GameObject(name);
            part.layer = layer;
            part.transform.SetParent(plaqueRoot.transform, false);
            part.transform.localPosition = localPosition;

            var filter = part.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;

            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            plaqueRenderers.Add(renderer);
            s_outlineTargets.Add(renderer);
        }

        /// <summary>原版描边作用在被隐藏的药水渲染器上，这里把同样的描边层同步到圆牌。</summary>
        private void SyncOutline()
        {
            bool outlined = false;
            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                Renderer renderer = hiddenRenderers[i].renderer;
                if (renderer != null && (renderer.renderingLayerMask & OutlineRenderingLayer) != 0u)
                {
                    outlined = true;
                    break;
                }
            }
            for (int i = 0; i < plaqueRenderers.Count; i++)
            {
                Renderer renderer = plaqueRenderers[i];
                if (renderer == null)
                {
                    continue;
                }
                if (outlined)
                {
                    renderer.renderingLayerMask |= OutlineRenderingLayer;
                }
                else
                {
                    renderer.renderingLayerMask &= ~OutlineRenderingLayer;
                }
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                RendererState state = hiddenRenderers[i];
                if (state.renderer != null)
                {
                    state.renderer.enabled = state.enabled;
                }
            }
            hiddenRenderers.Clear();

            for (int i = 0; i < plaqueRenderers.Count; i++)
            {
                Renderer renderer = plaqueRenderers[i];
                if (renderer != null)
                {
                    renderer.renderingLayerMask &= ~OutlineRenderingLayer;
                }
                s_outlineTargets.Remove(renderer);
            }
            plaqueRenderers.Clear();

            if (plaqueRoot != null)
            {
                plaqueRoot.SetActive(false);
                Destroy(plaqueRoot);
                plaqueRoot = null;
            }
            owner = null;
        }

        private void OnDestroy()
        {
            Dispose();
        }
    }

    /// <summary>
    /// 原版只检查 Select 时缓存的渲染器，圆牌是后挂的；
    /// 这里让圆牌被选中时也能触发描边后处理。
    /// </summary>
    [HarmonyPatch(typeof(ObjectModel), "HasOutlineTarget")]
    internal static class PatchLanlingOutlineTarget
    {
        private static void Postfix(int cameraCullingMask, ref bool __result)
        {
            if (!__result)
            {
                __result = LanlingItemVisual.HasOutlineTarget(cameraCullingMask);
            }
        }
    }
}
