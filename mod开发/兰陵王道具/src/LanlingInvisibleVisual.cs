using System.Collections.Generic;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>把处于完全隐身状态的单位所有渲染器直接关掉，模型完全消失。</summary>
    public sealed class LanlingInvisibleVisual : MonoBehaviour
    {
        private struct RendererState
        {
            public Renderer renderer;
            public bool enabled;
        }

        private readonly List<RendererState> hiddenRenderers = new List<RendererState>();
        private readonly HashSet<Renderer> hiddenSet = new HashSet<Renderer>();
        private Unit owner;
        private bool applied;

        public static void Enforce(Unit unit, ObjectModel model)
        {
            if (unit == null || model == null)
            {
                return;
            }
            LanlingInvisibleVisual visual = model.GetComponent<LanlingInvisibleVisual>();
            if (visual == null)
            {
                visual = model.gameObject.AddComponent<LanlingInvisibleVisual>();
            }
            if (!visual.applied || visual.owner != unit)
            {
                visual.Restore();
                visual.owner = unit;
                visual.applied = true;
            }
            visual.HideNewRenderers(model);
        }

        public void Restore()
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
            hiddenSet.Clear();
            owner = null;
            applied = false;
        }

        /// <summary>模型重绑或新挂载的渲染器也要一起隐藏。</summary>
        private void HideNewRenderers(ObjectModel model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || !renderer.enabled)
                {
                    continue;
                }
                if (!hiddenSet.Contains(renderer))
                {
                    hiddenRenderers.Add(new RendererState
                    {
                        renderer = renderer,
                        enabled = true,
                    });
                    hiddenSet.Add(renderer);
                }
                renderer.enabled = false;
            }
        }

        private void OnDestroy()
        {
            Restore();
        }
    }
}
