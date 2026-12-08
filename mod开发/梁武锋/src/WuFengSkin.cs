﻿﻿﻿﻿﻿﻿﻿using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiangWufeng
{
    /// <summary>把离线蒙皮网格挂到原版男老师骨架上，并隐藏原版外观。</summary>
    public sealed class WuFengSkin : MonoBehaviour
    {
        public Unit Owner { get; private set; }
        public Transform SkeletonRoot { get; private set; }
        public Transform UpperArmL { get; private set; }
        public Transform UpperArmR { get; private set; }
        public Transform ForearmL { get; private set; }
        public Transform ForearmR { get; private set; }
        public Transform Chest { get; private set; }
        public Transform Hips { get; private set; }
        public Transform ThighL { get; private set; }
        public Transform ThighR { get; private set; }
        public Transform ShinL { get; private set; }
        public Transform ShinR { get; private set; }
        public Transform FootL { get; private set; }
        public Transform FootR { get; private set; }
        /// <summary>右手（手掌骨），蓄力特效用。</summary>
        public Transform HandR { get; private set; }

        private readonly List<Renderer> vanillaRenderers = new List<Renderer>();
        private readonly List<SkinnedMeshRenderer> ownRenderers = new List<SkinnedMeshRenderer>();
        private SkinnedMeshRenderer bodyRenderer;
        private SkinnedMeshRenderer handRenderer;
        private Mesh punchBodyMesh;
        private Mesh punchHandsMesh;
        private GameObject punchBodyGo;
        private GameObject punchHandsGo;
        private MeshRenderer punchBodyRenderer;
        private MeshRenderer punchHandsRenderer;
        private bool punchAnimActive;
        private GameObject bodyFireGo;
        private Mesh bodyFireMesh;
        private Material bodyFireMat;
        private bool bodyFireVisible;
        private float bodyFireLevel;
        private Vector3[] bodyFireBuf;
        private Vector3[] bodyFireNormBuf;
        private bool bodyFireTrisSet;
        private Mesh handFireMesh;
        private Material[] orbFireMats;
        private Material headFireMat;
        private readonly List<GameObject> fireOrbs = new List<GameObject>();
        private Vector3[] handFireBuf;
        private Vector3[] handFireNormBuf;
        private bool handFireTrisSet;
        private bool bodyWasEnabled;
        private bool handsWasEnabled;
        private Matrix4x4[] bindposes;
        private Transform[] bindBones;
        private Transform bindRenderer;
        private int vanillaLayer;
        private int handLayer = -1;
        private ulong ownerUid;
        private bool? ownerIsLocal;

        public static WuFengSkin Attach(Unit unit, ObjectModel model)
        {
            if (unit == null || model == null)
            {
                return null;
            }
            WuFengSkin existing = model.gameObject.GetComponent<WuFengSkin>();
            if (existing != null && existing.IsValid())
            {
                return existing;
            }
            WuFengModel assets = WuFengAssets.Acquire();
            if (assets == null)
            {
                return null;
            }

            Transform hips = ModelUtil.FindDeep(model.transform, "gupen");
            if (hips == null)
            {
                hips = ModelUtil.FindDeep(model.transform, "Gupen");
            }
            if (hips == null)
            {
                return null;
            }
            Transform skeletonRoot = hips;
            while (skeletonRoot.parent != null && skeletonRoot.parent != model.transform && skeletonRoot.name != "Root")
            {
                skeletonRoot = skeletonRoot.parent;
            }

            // 复用已经失效的皮肤，重建自定义模型
            WuFengSkin skin = existing != null ? existing : model.gameObject.AddComponent<WuFengSkin>();
            skin.Initialize(unit, model, skeletonRoot, assets);
            return skin;
        }

        /// <summary>自定义模型是否仍然有效（跨局资源回收、骨骼重建后都会失效）。</summary>
        public bool IsValid()
        {
            if (bodyRenderer == null || bodyRenderer.sharedMesh == null
                || bodyRenderer.sharedMaterial == null || SkeletonRoot == null)
            {
                return false;
            }
            Transform[] bones = bodyRenderer.bones;
            return bones != null && bones.Length > 0 && bones[0] != null;
        }

        private void Initialize(Unit unit, ObjectModel model, Transform skeletonRoot, WuFengModel assets)
        {
            // 复用皮肤时清掉上一套缓存，避免跨局残留
            vanillaRenderers.Clear();
            ownRenderers.Clear();
            if (punchBodyGo != null)
            {
                UnityEngine.Object.Destroy(punchBodyGo);
            }
            if (punchHandsGo != null)
            {
                UnityEngine.Object.Destroy(punchHandsGo);
            }
            bodyRenderer = null;
            handRenderer = null;
            punchBodyMesh = null;
            punchHandsMesh = null;
            punchBodyGo = null;
            punchHandsGo = null;
            punchBodyRenderer = null;
            punchHandsRenderer = null;
            punchAnimActive = false;
            if (bodyFireGo != null)
            {
                UnityEngine.Object.Destroy(bodyFireGo);
            }
            bodyFireGo = null;
            bodyFireMesh = null;
            bodyFireMat = null;
            bodyFireVisible = false;
            bodyFireLevel = 0f;
            bodyFireBuf = null;
            bodyFireNormBuf = null;
            bodyFireTrisSet = false;
            fireOrbs.Clear();
            handFireMesh = null;
            orbFireMats = null;
            headFireMat = null;
            handFireBuf = null;
            handFireNormBuf = null;
            handFireTrisSet = false;
            bodyWasEnabled = false;
            handsWasEnabled = false;
            bindposes = null;
            bindBones = null;
            bindRenderer = null;
            vanillaLayer = 0;
            handLayer = -1;
            ownerIsLocal = null;

            Owner = unit;
            ownerUid = unit.UID;
            SkeletonRoot = skeletonRoot;

            Transform[] bones = new Transform[assets.BoneNames.Length];
            for (int i = 0; i < assets.BoneNames.Length; i++)
            {
                Transform bone = ModelUtil.FindDeep(model.transform, assets.BoneNames[i]);
                bones[i] = bone != null ? bone : skeletonRoot;
            }
            UpperArmL = ModelUtil.FindDeep(model.transform, "upper_arm.L");
            UpperArmR = ModelUtil.FindDeep(model.transform, "upper_arm.R");
            ForearmL = ModelUtil.FindDeep(model.transform, "forearm.L");
            ForearmR = ModelUtil.FindDeep(model.transform, "forearm.R");
            Chest = ModelUtil.FindDeep(model.transform, "spine2");
            if (Chest == null)
            {
                Chest = ModelUtil.FindDeep(model.transform, "spine1");
            }
            Hips = ModelUtil.FindDeep(model.transform, "gupen");
            ThighL = ModelUtil.FindDeep(model.transform, "thigh.L");
            ThighR = ModelUtil.FindDeep(model.transform, "thigh.R");
            ShinL = ModelUtil.FindDeep(model.transform, "shin.L");
            ShinR = ModelUtil.FindDeep(model.transform, "shin.R");
            FootL = ModelUtil.FindDeep(model.transform, "foot.L");
            FootR = ModelUtil.FindDeep(model.transform, "foot.R");
            HandR = ModelUtil.FindDeep(model.transform, "shouzhang2.R");
            if (HandR == null)
            {
                HandR = ForearmR;
            }

            // 记录原版网格的绑定姿势，用于把 Blender 动画换算到游戏骨骼局部空间
            CaptureBindData(model);

            // 隐藏原版外观：包括 MeshRenderer（如 Model 节点的头部模型），只保留名字标签
            foreach (Renderer renderer in model.transform.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }
                // 注意：不能用来判断“是否属于自己”，否则会把所有原版子节点一起跳过
                if (renderer.gameObject.name.StartsWith("LiangWufeng", StringComparison.Ordinal))
                {
                    continue;
                }
                if (renderer.gameObject.name == "NameLable" || renderer.gameObject.name == "NameLabel")
                {
                    continue;
                }
                // 只隐藏模型网格，保留粒子/描边等特效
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
                if (handLayer < 0 && n == "hand")
                {
                    handLayer = renderer.gameObject.layer;
                }
                renderer.enabled = false;
                renderer.forceRenderingOff = true;
            }

            // 清理上次残留的自定义模型，避免重复挂载叠在一起
            for (int i = skeletonRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = skeletonRoot.GetChild(i);
                if (child.name == "LiangWufengBody" || child.name == "LiangWufengHands")
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            bodyRenderer = CreateRenderer("LiangWufengBody", assets.Body, bones, skeletonRoot, assets.Material);
            handRenderer = CreateRenderer("LiangWufengHands", assets.Hands, bones, skeletonRoot, assets.Material);
            if (bodyRenderer != null)
            {
                bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
                bodyRenderer.receiveShadows = true;
                ownRenderers.Add(bodyRenderer);
            }
            if (handRenderer != null)
            {
                handRenderer.shadowCastingMode = ShadowCastingMode.Off;
                handRenderer.receiveShadows = true;
                handRenderer.enabled = false;
                ownRenderers.Add(handRenderer);
            }
            if (handLayer < 0)
            {
                handLayer = handRenderer != null ? handRenderer.gameObject.layer : 0;
            }

            SyncOwner(unit);
            WriteDiagnostics(unit, model);
        }

        private static bool s_diagWritten;

        /// <summary>记录原版网格的 bindpose，用于计算骨骼真正的静止局部旋转。</summary>
        private void CaptureBindData(ObjectModel model)
        {
            SkinnedMeshRenderer best = null;
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null || smr.bones == null || smr.bones.Length == 0)
                {
                    continue;
                }
                Matrix4x4[] bp = smr.sharedMesh.bindposes;
                if (bp == null || bp.Length != smr.bones.Length)
                {
                    continue;
                }
                if (best == null || smr.bones.Length > best.bones.Length)
                {
                    best = smr;
                }
            }
            if (best != null)
            {
                bindposes = best.sharedMesh.bindposes;
                bindBones = best.bones;
                bindRenderer = best.transform;
                Debug.Log("[梁武锋] 已读取原版 bindpose：骨骼 " + bindBones.Length + " 根");
            }
            else
            {
                Debug.LogWarning("[梁武锋] 未找到原版蒙皮网格 bindpose");
            }
        }

        /// <summary>取骨骼在游戏世界空间中的静止旋转（由 bindpose 反推）。</summary>
        public bool TryGetRestWorldRotation(string boneName, out Quaternion rest)
        {
            rest = Quaternion.identity;
            if (bindposes == null || bindBones == null || bindBones.Length != bindposes.Length)
            {
                return false;
            }
            int index = -1;
            for (int i = 0; i < bindBones.Length; i++)
            {
                if (bindBones[i] != null && bindBones[i].name == boneName)
                {
                    index = i;
                    break;
                }
            }
            if (index < 0)
            {
                return false;
            }
            Quaternion local = bindposes[index].inverse.rotation;
            rest = bindRenderer != null ? bindRenderer.rotation * local : local;
            return true;
        }

        /// <summary>临时诊断：输出游戏骨骼的静止局部旋转，用于校准 Blender 动画。</summary>
        private void WriteDiagnostics(Unit unit, ObjectModel model)
        {
            if (s_diagWritten || !unit.isLocalPlayer)
            {
                return;
            }
            s_diagWritten = true;
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("[梁武锋] 游戏骨骼局部旋转");
                string[] names =
                {
                    "gupen", "spine1", "spine2", "neck", "head",
                    "shoulder.R", "upper_arm.R", "forearm.R",
                    "shoulder.L", "upper_arm.L", "forearm.L",
                    "thigh.R", "shin.R", "thigh.L", "shin.L"
                };
                for (int i = 0; i < names.Length; i++)
                {
                    Transform bone = ModelUtil.FindDeep(model.transform, names[i]);
                    if (bone == null)
                    {
                        sb.AppendLine(names[i] + " MISSING");
                        continue;
                    }
                    Quaternion q = bone.localRotation;
                    Vector3 p = bone.localPosition;
                    sb.AppendLine(names[i]
                        + " path=" + GetPath(bone)
                        + " quat=" + q.x.ToString("F5") + "," + q.y.ToString("F5") + ","
                        + q.z.ToString("F5") + "," + q.w.ToString("F5")
                        + " pos=" + p.x.ToString("F5") + "," + p.y.ToString("F5") + "," + p.z.ToString("F5")
                        + " world=" + bone.position.x.ToString("F3") + "," + bone.position.y.ToString("F3") + "," + bone.position.z.ToString("F3"));
                }
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(WuFengAssets.ModDirectory, "diag.log"), sb.ToString());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 诊断日志写入失败：" + ex.Message);
            }
        }

        private static string GetPath(Transform bone)
        {
            var sb = new System.Text.StringBuilder(bone.name);
            Transform t = bone.parent;
            while (t != null)
            {
                sb.Insert(0, t.name + "/");
                t = t.parent;
            }
            return sb.ToString();
        }

        private SkinnedMeshRenderer CreateRenderer(string name, Mesh mesh, Transform[] bones, Transform rootBone, Material material)
        {
            if (mesh == null || mesh.vertexCount == 0)
            {
                return null;
            }
            var go = new GameObject(name);
            go.transform.SetParent(SkeletonRoot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            SkinnedMeshRenderer renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = bones;
            renderer.rootBone = rootBone;
            renderer.sharedMaterial = material;
            renderer.updateWhenOffscreen = true;
            return renderer;
        }

        /// <summary>模型池复用后主人可能变化，重新应用可见性。</summary>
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
                if (handRenderer != null)
                {
                    handRenderer.gameObject.layer = handLayer;
                    handRenderer.enabled = true;
                }
            }
            else
            {
                // 远程玩家必须用对其他人可见的 Player 层，不能沿用本地玩家的 PlayerSelf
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
                if (handRenderer != null)
                {
                    handRenderer.enabled = false;
                }
            }
        }

        /// <summary>切换到逐帧顶点动画（Blender 烘焙的挥拳动作），绕开骨骼轴向差异。</summary>
        public void BeginPunchAnim(WuFengModel assets)
        {
            if (assets == null || assets.Body == null || assets.Body.vertexCount == 0)
            {
                return;
            }
            EnsurePunchRenderers(assets);
            if (punchBodyGo == null)
            {
                return;
            }

            bool isLocal = Owner != null && Owner.isLocalPlayer;
            if (!punchAnimActive)
            {
                int selfLayer = LayerMask.NameToLayer("PlayerSelf");
                int playerLayer = LayerMask.NameToLayer("Player");
                punchBodyGo.layer = isLocal && selfLayer >= 0 ? selfLayer
                    : (playerLayer >= 0 ? playerLayer : punchBodyGo.layer);
                punchBodyRenderer.shadowCastingMode = isLocal ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                if (punchHandsGo != null)
                {
                    punchHandsGo.layer = isLocal && handLayer >= 0 ? handLayer : punchHandsGo.layer;
                    punchHandsGo.SetActive(isLocal);
                }
                bodyWasEnabled = bodyRenderer != null && bodyRenderer.enabled;
                handsWasEnabled = handRenderer != null && handRenderer.enabled;
            }
            punchBodyGo.SetActive(true);

            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = false;
            }
            if (handRenderer != null)
            {
                handRenderer.enabled = false;
            }
            punchAnimActive = true;
        }

        public void SetPunchVertices(Vector3[] vertices)
        {
            if (!punchAnimActive || vertices == null)
            {
                return;
            }
            if (punchBodyMesh != null)
            {
                punchBodyMesh.vertices = vertices;
                // 固定包围盒，避免逐帧改顶点后包围盒变化导致被视锥剔除（表现为模型闪烁）
                punchBodyMesh.bounds = PunchMeshBounds;
            }
            if (punchHandsMesh != null)
            {
                punchHandsMesh.vertices = vertices;
                punchHandsMesh.bounds = PunchMeshBounds;
            }
        }

        /// <summary>顶点动画网格的固定包围盒（模型空间，Z 向上约 1.8 米高）。</summary>
        private static readonly Bounds PunchMeshBounds =
            new Bounds(new Vector3(0f, 0f, 0.9f), new Vector3(4f, 4f, 4f));

        /// <summary>
        /// 游戏在动画状态切换、换装时会重新启用原版部件或隐藏模型子节点，
        /// 每帧压回去，避免其他人看到梁武锋模型闪烁。
        /// </summary>
        private void LateUpdate()
        {
            if (vanillaRenderers.Count > 0)
            {
                KeepHidden();
            }
            if (!punchAnimActive)
            {
                return;
            }
            if (punchBodyGo != null && !punchBodyGo.activeSelf)
            {
                punchBodyGo.SetActive(true);
            }
            if (bodyRenderer != null && bodyRenderer.enabled)
            {
                bodyRenderer.enabled = false;
            }
            if (handRenderer != null && handRenderer.enabled)
            {
                handRenderer.enabled = false;
            }
            UpdateBodyFire();
        }

        /// <summary>
        /// 蓄力时套在人物身上的火焰：播放 blend 烘焙的形变，并在帧之间插值，
        /// 避免逐帧硬切换导致的闪烁。
        /// </summary>
        private void UpdateBodyFire()
        {
            if (!bodyFireVisible || bodyFireMesh == null)
            {
                return;
            }
            List<WuFengFireFrame> frames = WuFengVfxAssets.BodyFireFrames;
            if (frames == null || frames.Count == 0)
            {
                return;
            }
            ApplySmoothFrame(bodyFireMesh, frames, ref bodyFireBuf, ref bodyFireNormBuf,
                ref bodyFireTrisSet, PunchMeshBounds);
            if (handFireMesh != null && WuFengVfxAssets.FireFrames.Count > 0)
            {
                ApplySmoothFrame(handFireMesh, WuFengVfxAssets.FireFrames,
                    ref handFireBuf, ref handFireNormBuf, ref handFireTrisSet,
                    new Bounds(Vector3.zero, Vector3.one * 4f));
            }
        }

        /// <summary>固定拓扑的烘焙帧之间做线性插值，平滑播放。</summary>
        private static void ApplySmoothFrame(Mesh mesh, List<WuFengFireFrame> frames,
            ref Vector3[] verts, ref Vector3[] normals, ref bool trisSet, Bounds bounds)
        {
            int count = frames.Count;
            float pos = Mathf.Repeat(Time.time * 0.8f, 1f) * count;
            int f0 = Mathf.Clamp((int)pos, 0, count - 1);
            int f1 = (f0 + 1) % count;
            float k = pos - f0;
            WuFengFireFrame a = frames[f0];
            WuFengFireFrame b = frames[f1];
            int vertexCount = a.Verts.Length;
            if (verts == null || verts.Length != vertexCount)
            {
                verts = new Vector3[vertexCount];
                normals = new Vector3[vertexCount];
                trisSet = false;
            }
            if (b.Verts.Length == vertexCount)
            {
                for (int i = 0; i < vertexCount; i++)
                {
                    verts[i] = Vector3.LerpUnclamped(a.Verts[i], b.Verts[i], k);
                    normals[i] = Vector3.LerpUnclamped(a.Normals[i], b.Normals[i], k);
                }
            }
            else
            {
                for (int i = 0; i < vertexCount; i++)
                {
                    verts[i] = a.Verts[i];
                    normals[i] = a.Normals[i];
                }
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            if (!trisSet)
            {
                mesh.triangles = a.Tris;
                trisSet = true;
            }
            mesh.bounds = bounds;
        }

        private void EnsureBodyFire()
        {
            if (bodyFireGo != null || punchBodyGo == null)
            {
                return;
            }
            List<WuFengFireFrame> frames = WuFengVfxAssets.BodyFireFrames;
            if (frames == null || frames.Count == 0)
            {
                return;
            }
            bodyFireMat = WuFengVfxMat.CreateFireOrb(WuFengVfxAssets.FlameTex,
                new Color(0.35f, 0.95f, 0.85f, 0f));
            if (bodyFireMat == null)
            {
                return;
            }
            bodyFireMesh = new Mesh();
            bodyFireMesh.name = "LiangWufengFireBodyMesh";
            bodyFireMesh.indexFormat = IndexFormat.UInt32;
            bodyFireMesh.bounds = PunchMeshBounds;
            bodyFireGo = new GameObject("LiangWufengFireBody");
            bodyFireGo.transform.SetParent(punchBodyGo.transform, false);
            bodyFireGo.layer = punchBodyGo.layer;
            bodyFireGo.AddComponent<MeshFilter>().sharedMesh = bodyFireMesh;
            MeshRenderer mr = bodyFireGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = bodyFireMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            bodyFireGo.SetActive(false);

            // 左右拳头各放一坨火球
            if (WuFengVfxAssets.HandsLoaded && WuFengVfxAssets.FireFrames.Count > 0)
            {
                CreateOrbMaterials();
                handFireMesh = new Mesh();
                handFireMesh.name = "LiangWufengHandFireMesh";
                handFireMesh.indexFormat = IndexFormat.UInt32;
                handFireMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
                Vector3[] spots = { WuFengVfxAssets.RightHandLocal, WuFengVfxAssets.LeftHandLocal };
                for (int i = 0; i < spots.Length; i++)
                {
                    var go = new GameObject(i == 0 ? "LiangWufengHandFireR" : "LiangWufengHandFireL");
                    go.transform.SetParent(punchBodyGo.transform, false);
                    go.transform.localPosition = spots[i];
                    go.transform.localScale = Vector3.one * 0.18f;
                    go.layer = punchBodyGo.layer;
                    go.AddComponent<MeshFilter>().sharedMesh = handFireMesh;
                    MeshRenderer hmr = go.AddComponent<MeshRenderer>();
                    hmr.sharedMaterial = orbFireMats[i % orbFireMats.Length];
                    hmr.shadowCastingMode = ShadowCastingMode.Off;
                    hmr.receiveShadows = false;
                    go.SetActive(false);
                    fireOrbs.Add(go);
                }
            }

            // 身体各部位各放一坨火球，统一用同一份火焰动画渲染；不同部位用不同的 Alpha 变体
            if (handFireMesh != null && WuFengVfxAssets.BodyFireAnchors.Count > 0)
            {
                float[] sizes = { 0.16f, 0.20f, 0.13f, 0.13f, 0.15f, 0.15f, 0.13f, 0.13f };
                List<Vector3> anchors = WuFengVfxAssets.BodyFireAnchors;
                for (int i = 0; i < anchors.Count; i++)
                {
                    var go = new GameObject("LiangWufengBodyFireOrb" + i);
                    go.transform.SetParent(punchBodyGo.transform, false);
                    go.transform.localPosition = anchors[i];
                    float size = i < sizes.Length ? sizes[i] : 0.14f;
                    // 每个部位的火球自己向上拉高（Z 为人物向上方向）
                    float stretch = i == 0 ? 1.2f : 1.35f;
                    go.transform.localScale = new Vector3(size, size, size * stretch);
                    go.layer = punchBodyGo.layer;
                    go.AddComponent<MeshFilter>().sharedMesh = handFireMesh;
                    MeshRenderer bmr = go.AddComponent<MeshRenderer>();
                    bmr.sharedMaterial = i == 0 ? headFireMat : orbFireMats[i % orbFireMats.Length];
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                    bmr.receiveShadows = false;
                    go.SetActive(false);
                    fireOrbs.Add(go);
                }
            }
        }

        /// <summary>火球材质：三种 Alpha 变体 + 单独的头部材质。</summary>
        private void CreateOrbMaterials()
        {
            if (orbFireMats != null && headFireMat != null)
            {
                return;
            }
            Texture2D alt2 = WuFengVfxAssets.FlameTex2 != null ? WuFengVfxAssets.FlameTex2 : WuFengVfxAssets.FlameTex;
            Texture2D alt3 = WuFengVfxAssets.FlameTex3 != null ? WuFengVfxAssets.FlameTex3 : WuFengVfxAssets.FlameTex;
            Texture2D[] texs = { WuFengVfxAssets.FlameTex, alt2, alt3 };
            orbFireMats = new Material[texs.Length];
            Color color = new Color(0.35f, 0.95f, 0.85f, 0f);
            for (int i = 0; i < texs.Length; i++)
            {
                orbFireMats[i] = WuFengVfxMat.CreateFireOrb(texs[i], color);
            }
            headFireMat = WuFengVfxMat.CreateFireOrb(alt2, color);
        }

        /// <summary>按蓄力程度显示身上的火焰。</summary>
        public void ShowBodyFire(float level01)
        {
            bodyFireLevel = Mathf.Clamp01(level01);
            if (bodyFireLevel <= 0.001f)
            {
                HideBodyFire();
                return;
            }
            EnsureBodyFire();
            if (bodyFireGo == null)
            {
                return;
            }
            bodyFireVisible = true;
            if (!bodyFireGo.activeSelf)
            {
                bodyFireGo.SetActive(true);
            }
            if (punchBodyGo != null && bodyFireGo.layer != punchBodyGo.layer)
            {
                bodyFireGo.layer = punchBodyGo.layer;
            }
            float alpha = Mathf.Clamp01(0.25f + 0.75f * bodyFireLevel);
            Color fireColor = new Color(0.35f, 0.95f, 0.85f, alpha);
            WuFengVfxMat.SetColor(bodyFireMat, fireColor);
            if (orbFireMats != null)
            {
                for (int m = 0; m < orbFireMats.Length; m++)
                {
                    WuFengVfxMat.SetColor(orbFireMats[m], fireColor);
                }
            }
            // 自己视角下头部火焰更透明，避免挡住视线
            bool localView = Owner != null && Owner.isLocalPlayer;
            if (headFireMat != null)
            {
                WuFengVfxMat.SetColor(headFireMat,
                    new Color(0.35f, 0.95f, 0.85f, alpha * (localView ? 0.35f : 1f)));
            }
            for (int i = 0; i < fireOrbs.Count; i++)
            {
                GameObject go = fireOrbs[i];
                if (go == null)
                {
                    continue;
                }
                if (!go.activeSelf)
                {
                    go.SetActive(true);
                }
                if (punchBodyGo != null && go.layer != punchBodyGo.layer)
                {
                    go.layer = punchBodyGo.layer;
                }
            }
            UpdateBodyFire();
        }

        public void HideBodyFire()
        {
            bodyFireVisible = false;
            if (bodyFireGo != null && bodyFireGo.activeSelf)
            {
                bodyFireGo.SetActive(false);
            }
            for (int i = 0; i < fireOrbs.Count; i++)
            {
                if (fireOrbs[i] != null && fireOrbs[i].activeSelf)
                {
                    fireOrbs[i].SetActive(false);
                }
            }
        }

        /// <summary>恢复骨骼蒙皮渲染。</summary>
        public void EndPunchAnim()
        {
            HideBodyFire();
            if (!punchAnimActive)
            {
                return;
            }
            if (punchBodyGo != null)
            {
                punchBodyGo.SetActive(false);
            }
            if (punchHandsGo != null)
            {
                punchHandsGo.SetActive(false);
            }
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = bodyWasEnabled;
            }
            if (handRenderer != null)
            {
                handRenderer.enabled = handsWasEnabled;
            }
            punchAnimActive = false;
        }

        private void EnsurePunchRenderers(WuFengModel assets)
        {
            if (punchBodyGo != null)
            {
                return;
            }
            punchBodyMesh = ClonePunchMesh(assets.Body, "LiangWufengPunchBodyMesh");
            if (punchBodyMesh == null)
            {
                return;
            }
            punchHandsMesh = assets.Hands != null && assets.Hands.vertexCount > 0
                ? ClonePunchMesh(assets.Hands, "LiangWufengPunchHandsMesh")
                : null;

            Transform rootBone = ModelUtil.FindDeep(transform, "Root");
            Transform parent = rootBone != null ? rootBone.parent : transform;
            punchBodyGo = CreatePunchGo("LiangWufengPunchBody", punchBodyMesh, assets.Material,
                parent, rootBone, out punchBodyRenderer);
            if (punchHandsMesh != null)
            {
                punchHandsGo = CreatePunchGo("LiangWufengPunchHands", punchHandsMesh, assets.Material,
                    parent, rootBone, out punchHandsRenderer);
                if (punchHandsRenderer != null)
                {
                    punchHandsRenderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            EnsureBodyFire();
        }

        private static GameObject CreatePunchGo(string name, Mesh mesh, Material material, Transform parent,
            Transform rootBone, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (rootBone != null)
            {
                go.transform.localPosition = rootBone.localPosition;
                go.transform.localRotation = rootBone.localRotation;
            }
            // 顶点动画数据是 Blender 米单位，需要让渲染器的世界缩放为 1
            go.transform.localScale = Vector3.one;
            if (parent != null)
            {
                Vector3 parentScale = parent.lossyScale;
                go.transform.localScale = new Vector3(
                    Mathf.Abs(parentScale.x) > 1e-6f ? 1f / parentScale.x : 1f,
                    Mathf.Abs(parentScale.y) > 1e-6f ? 1f / parentScale.y : 1f,
                    Mathf.Abs(parentScale.z) > 1e-6f ? 1f / parentScale.z : 1f);
            }
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            go.SetActive(false);
            return go;
        }

        private static Mesh ClonePunchMesh(Mesh source, string name)
        {
            if (source == null || source.vertexCount == 0)
            {
                return null;
            }
            var mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = source.vertices;
            mesh.uv = source.uv;
            Vector3[] normals = source.normals;
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i].x = -normals[i].x;
            }
            mesh.normals = normals;
            int[] triangles = source.triangles;
            // 顶点动画数据做了 X 镜像，这里反转三角形绕序保持正面朝外
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int swap = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = swap;
            }
            mesh.triangles = triangles;
            return mesh;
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

            // 结算/第三人称相机看不到 PlayerSelf 层时，把自定义模型切回常规层，避免整个人完全消失
            if (bodyRenderer != null && Owner != null && Owner.isLocalPlayer)
            {
                int selfLayer = LayerMask.NameToLayer("PlayerSelf");
                Camera cam = WuFengVfx.GetCamera();
                if (selfLayer >= 0 && cam != null && (cam.cullingMask & (1 << selfLayer)) == 0)
                {
                    int playerLayer = LayerMask.NameToLayer("Player");
                    bodyRenderer.gameObject.layer = playerLayer >= 0
                        ? playerLayer
                        : (vanillaLayer != 0 ? vanillaLayer : 0);
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
                    if (handRenderer != null)
                    {
                        handRenderer.gameObject.layer = bodyRenderer.gameObject.layer;
                        handRenderer.enabled = true;
                    }
                }
                else
                {
                    bodyRenderer.gameObject.layer = selfLayer >= 0 ? selfLayer : vanillaLayer;
                    bodyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                if (!punchAnimActive)
                {
                    bodyRenderer.enabled = true;
                }
            }
        }

        public bool BelongsTo(Unit unit)
        {
            return unit != null && ownerUid == unit.UID;
        }

        /// <summary>恢复原版外观并销毁自定义模型。组件保留，下次 Attach 时复用重建。</summary>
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
            // 清空列表：组件仍留在模型上，不清空的话 LateUpdate 会把刚恢复的原版部件重新隐藏
            // （表现为第二局开始后原版老师模型消失）
            vanillaRenderers.Clear();
            ownRenderers.Clear();
            vanillaLayer = 0;
            handLayer = -1;
            if (bodyRenderer != null)
            {
                UnityEngine.Object.Destroy(bodyRenderer.gameObject);
            }
            if (handRenderer != null)
            {
                UnityEngine.Object.Destroy(handRenderer.gameObject);
            }
            if (punchBodyGo != null)
            {
                UnityEngine.Object.Destroy(punchBodyGo);
            }
            if (punchHandsGo != null)
            {
                UnityEngine.Object.Destroy(punchHandsGo);
            }
            if (bodyFireGo != null)
            {
                UnityEngine.Object.Destroy(bodyFireGo);
            }
            bodyFireGo = null;
            bodyFireMesh = null;
            bodyFireMat = null;
            bodyFireVisible = false;
            bodyFireLevel = 0f;
            bodyFireBuf = null;
            bodyFireNormBuf = null;
            bodyFireTrisSet = false;
            fireOrbs.Clear();
            handFireMesh = null;
            orbFireMats = null;
            headFireMat = null;
            handFireBuf = null;
            handFireNormBuf = null;
            handFireTrisSet = false;
            bodyRenderer = null;
            handRenderer = null;
            punchBodyGo = null;
            punchHandsGo = null;
            punchAnimActive = false;
        }
    }
}


