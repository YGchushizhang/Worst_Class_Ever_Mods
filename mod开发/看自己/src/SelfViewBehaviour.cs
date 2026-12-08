using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SelfView
{
    /// <summary>
    /// 左上角小窗：用独立相机渲染本地玩家当前的模型姿态，正面朝向屏幕，并叠加描边。
    /// </summary>
    public sealed class SelfViewBehaviour : MonoBehaviour
    {
        private const int TexWidth = 480;
        private const int TexHeight = 680;
        private const float PanelWidth = 240f;
        private const float PanelHeight = 340f;

        /// <summary>PlayerSelf 层（本地玩家模型所在层），预览相机只渲染这一层。</summary>
        private int playerSelfLayer = 11;

        private Camera previewCamera;
        private RenderTexture target;
        private GameObject panel;
        private RawImage colorImage;

        private readonly List<RawImage> outlineImages = new List<RawImage>();
        private readonly List<Renderer> watchedRenderers = new List<Renderer>();
        private readonly List<Renderer> shadowToggled = new List<Renderer>();
        private readonly List<Renderer> layerToggled = new List<Renderer>();
        private readonly List<int> originalLayers = new List<int>();

        private Unit watchedUnit;
        private float nextScan;
        private int renderedFrames;
        private bool alphaChecked;
        private Vector3 smoothPivot;
        private float smoothSize = 1.1f;
        private bool smoothInit;

        private bool thirdPersonActive;
        private Camera thirdPersonCamera;
        private float nextThirdPersonRefresh;
        private readonly Dictionary<Renderer, ThirdPersonVisualState> thirdPersonVisuals =
            new Dictionary<Renderer, ThirdPersonVisualState>();

        private struct ThirdPersonVisualState
        {
            public int Layer;
            public ShadowCastingMode Shadows;
        }

        private void Awake()
        {
            BuildRenderTexture();
            BuildCamera();
            BuildUI();
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            ClearRenderers();
            if (target != null)
            {
                target.Release();
                Destroy(target);
            }
        }

        private void BuildRenderTexture()
        {
            target = new RenderTexture(TexWidth, TexHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "SelfViewTarget",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1
            };
            target.Create();
        }

        private void BuildCamera()
        {
            var go = new GameObject("SelfViewCamera");
            go.transform.SetParent(transform, false);
            go.hideFlags = HideFlags.DontSave;
            previewCamera = go.AddComponent<Camera>();
            previewCamera.enabled = false;
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = 1.1f;
            previewCamera.nearClipPlane = 0.05f;
            previewCamera.farClipPlane = 30f;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = false;
            previewCamera.useOcclusionCulling = false;
            previewCamera.targetTexture = target;

            int layer = LayerMask.NameToLayer("PlayerSelf");
            if (layer >= 0)
            {
                playerSelfLayer = layer;
            }
            previewCamera.cullingMask = 1 << playerSelfLayer;

            // 关掉 URP 的后期处理，保证渲染目标背景透明
            Type dataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (dataType != null)
            {
                Component data = go.GetComponent(dataType) ?? go.AddComponent(dataType);
                PropertyInfo post = dataType.GetProperty("renderPostProcessing", BindingFlags.Public | BindingFlags.Instance);
                if (post != null && post.PropertyType == typeof(bool))
                {
                    post.SetValue(data, false, null);
                }
            }
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("SelfViewCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            panel = new GameObject("SelfViewPanel", typeof(RectTransform));
            panel.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -24f);
            rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            const float outlineOffset = 2.5f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * outlineOffset;
                outlineImages.Add(CreateImage("Outline" + i, Color.black, offset));
            }
            colorImage = CreateImage("Preview", Color.white, Vector2.zero);
            panel.SetActive(false);
        }

        private RawImage CreateImage(string name, Color color, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(panel.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            rect.anchoredPosition = offset;

            var image = go.AddComponent<RawImage>();
            image.texture = target;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6))
            {
                ToggleThirdPerson();
            }
        }

        private void LateUpdate()
        {
            Unit unit = FindLocalPlayer();
            bool visible = unit != null;
            if (panel != null && panel.activeSelf != visible)
            {
                panel.SetActive(visible);
            }
            if (previewCamera != null)
            {
                previewCamera.enabled = visible;
            }
            if (!visible)
            {
                watchedUnit = null;
                return;
            }

            if (unit != watchedUnit || Time.unscaledTime >= nextScan)
            {
                watchedUnit = unit;
                nextScan = Time.unscaledTime + 0.1f;
                ScanRenderers(unit);
            }

            UpdateCamera(unit);
            if (!alphaChecked)
            {
                CheckAlpha();
            }
            UpdateThirdPerson(unit);
        }

        private void ToggleThirdPerson()
        {
            thirdPersonActive = !thirdPersonActive;
            if (thirdPersonActive)
            {
                EnsureThirdPersonCamera();
                Camera main = Camera.main;
                if (main != null)
                {
                    main.enabled = false;
                }
                if (thirdPersonCamera != null)
                {
                    thirdPersonCamera.enabled = true;
                }
                nextThirdPersonRefresh = 0f;
                Debug.Log("[看自己] 第三人称视角：开（F6 关闭）");
            }
            else
            {
                if (thirdPersonCamera != null)
                {
                    thirdPersonCamera.enabled = false;
                }
                Camera main = Camera.main;
                if (main != null)
                {
                    main.enabled = true;
                }
                RestoreThirdPersonVisuals();
                Debug.Log("[看自己] 第三人称视角：关");
            }
        }

        private void EnsureThirdPersonCamera()
        {
            if (thirdPersonCamera != null)
            {
                return;
            }
            var go = new GameObject("SelfViewThirdPersonCamera");
            go.transform.SetParent(transform, false);
            go.hideFlags = HideFlags.DontSave;
            Camera cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = ~0;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1000f;
            cam.fieldOfView = 60f;
            Camera main = Camera.main;
            if (main != null)
            {
                cam.clearFlags = main.clearFlags;
                cam.backgroundColor = main.backgroundColor;
                cam.depth = main.depth + 1f;
            }
            else
            {
                cam.depth = 10f;
            }
            thirdPersonCamera = cam;
        }

        private void UpdateThirdPerson(Unit unit)
        {
            if (!thirdPersonActive || thirdPersonCamera == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextThirdPersonRefresh)
            {
                nextThirdPersonRefresh = Time.unscaledTime + 0.1f;
                RefreshThirdPersonVisuals(unit);
            }

            Transform root = unit.model.transform;
            Vector3 forward = Vector3.zero;
            Camera main = Camera.main;
            if (main != null)
            {
                forward = main.transform.forward;
                forward.y = 0f;
            }
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = root.forward;
                forward.y = 0f;
            }
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 target = root.position + Vector3.up * 1.35f;
            Vector3 desired = target - forward * 4.2f + Vector3.up * 0.3f;
            Vector3 delta = desired - target;
            float distance = delta.magnitude;
            if (distance > 0.01f)
            {
                RaycastHit hit;
                if (Physics.Raycast(target, delta / distance, out hit, distance + 0.2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(root))
                {
                    float allowed = Mathf.Max(0.8f, hit.distance - 0.2f);
                    desired = target + delta / distance * allowed;
                }
            }
            thirdPersonCamera.transform.position = desired;
            thirdPersonCamera.transform.rotation =
                Quaternion.LookRotation(target - desired, Vector3.up);
        }

        /// <summary>第三人称开启时让本地玩家模型正常显示（PlayerSelf 层 + 不再只投阴影）。</summary>
        private void RefreshThirdPersonVisuals(Unit unit)
        {
            if (unit == null || unit.model == null)
            {
                return;
            }
            Renderer[] all = unit.model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in all)
            {
                if (renderer == null || renderer is ParticleSystemRenderer
                    || renderer is TrailRenderer || renderer is LineRenderer)
                {
                    continue;
                }
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer))
                {
                    continue;
                }
                if (!thirdPersonVisuals.ContainsKey(renderer))
                {
                    thirdPersonVisuals[renderer] = new ThirdPersonVisualState
                    {
                        Layer = renderer.gameObject.layer,
                        Shadows = renderer.shadowCastingMode,
                    };
                }
                if (renderer.gameObject.layer != playerSelfLayer)
                {
                    renderer.gameObject.layer = playerSelfLayer;
                }
                if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        private void RestoreThirdPersonVisuals()
        {
            foreach (KeyValuePair<Renderer, ThirdPersonVisualState> pair in thirdPersonVisuals)
            {
                Renderer renderer = pair.Key;
                if (renderer == null)
                {
                    continue;
                }
                renderer.gameObject.layer = pair.Value.Layer;
                renderer.shadowCastingMode = pair.Value.Shadows;
            }
            thirdPersonVisuals.Clear();
        }

        private static Unit FindLocalPlayer()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return null;
            }
            Unit unit = MonoSingletonT<UnitManager>.Instance.localPlayer;
            if (unit == null || !unit.isActived || unit.IsDead || unit.model == null)
            {
                return null;
            }
            return unit;
        }

        private void ScanRenderers(Unit unit)
        {
            ClearRenderers();
            Renderer[] all = unit.model.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in all)
            {
                if (renderer == null || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                {
                    continue;
                }
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer))
                {
                    continue;
                }
                watchedRenderers.Add(renderer);
            }
        }

        private void ClearRenderers()
        {
            watchedRenderers.Clear();
            shadowToggled.Clear();
            layerToggled.Clear();
            originalLayers.Clear();
        }

        /// <summary>
        /// 预览渲染期间：把玩家模型部件临时切到 PlayerSelf 层（相机只渲这一层），
        /// 并把本地玩家默认的 ShadowsOnly 临时恢复，渲染结束后还原。
        /// </summary>
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != previewCamera && camera != thirdPersonCamera)
            {
                return;
            }

            shadowToggled.Clear();
            layerToggled.Clear();
            originalLayers.Clear();

            foreach (Renderer renderer in watchedRenderers)
            {
                if (renderer == null)
                {
                    continue;
                }
                if (renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    shadowToggled.Add(renderer);
                }
                GameObject go = renderer.gameObject;
                if (go.layer != playerSelfLayer)
                {
                    originalLayers.Add(go.layer);
                    go.layer = playerSelfLayer;
                    layerToggled.Add(renderer);
                }
            }
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != previewCamera && camera != thirdPersonCamera)
            {
                return;
            }
            foreach (Renderer renderer in shadowToggled)
            {
                if (renderer != null)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            shadowToggled.Clear();

            for (int i = 0; i < layerToggled.Count; i++)
            {
                if (layerToggled[i] != null)
                {
                    layerToggled[i].gameObject.layer = originalLayers[i];
                }
            }
            layerToggled.Clear();
            originalLayers.Clear();
        }

        private void UpdateCamera(Unit unit)
        {
            Transform root = unit.model.transform;
            Vector3 forward = root.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Bounds bounds;
            if (!TryGetBounds(out bounds))
            {
                bounds = new Bounds(root.position + Vector3.up, new Vector3(0.7f, 1.8f, 0.7f));
            }

            const float aspect = (float)TexWidth / TexHeight;
            float halfHeight = Mathf.Max(bounds.extents.y, 0.45f) * 1.22f;
            float halfWidth = Mathf.Max(bounds.extents.x, bounds.extents.z) * 1.22f;
            float size = Mathf.Clamp(Mathf.Max(halfHeight, halfWidth / aspect), 0.8f, 1.8f);

            if (!smoothInit)
            {
                smoothPivot = bounds.center;
                smoothSize = size;
                smoothInit = true;
            }
            float dt = Time.unscaledDeltaTime;
            smoothPivot = Vector3.Lerp(smoothPivot, bounds.center, 1f - Mathf.Exp(-14f * dt));
            smoothSize = Mathf.Lerp(smoothSize, size, 1f - Mathf.Exp(-7f * dt));

            previewCamera.orthographicSize = smoothSize;
            previewCamera.transform.position = smoothPivot + forward * 6f;
            previewCamera.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
        }

        private bool TryGetBounds(out Bounds bounds)
        {
            bounds = default(Bounds);
            bool has = false;
            foreach (Renderer renderer in watchedRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Bounds b = renderer.bounds;
                if (b.size.sqrMagnitude < 1e-6f)
                {
                    continue;
                }
                if (!has)
                {
                    bounds = b;
                    has = true;
                }
                else
                {
                    bounds.Encapsulate(b);
                }
            }
            return has;
        }

        /// <summary>验证渲染目标背景是否透明；不透明时关闭描边，避免出现黑底。</summary>
        private void CheckAlpha()
        {
            renderedFrames++;
            if (renderedFrames < 4)
            {
                return;
            }
            alphaChecked = true;
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(2f, 2f, 1f, 1f), 0, 0);
                tex.Apply();
                float alpha = tex.GetPixel(0, 0).a;
                Destroy(tex);
                if (alpha > 0.5f)
                {
                    foreach (RawImage image in outlineImages)
                    {
                        image.enabled = false;
                    }
                    Debug.LogWarning("[看自己] 预览背景不透明，已关闭描边");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[看自己] 透明度检测失败：" + ex.Message);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }
    }
}
