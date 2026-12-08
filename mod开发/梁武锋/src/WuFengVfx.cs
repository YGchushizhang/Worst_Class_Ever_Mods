using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace LiangWufeng
{
    /// <summary>火焰球烘焙动画的一帧：顶点、法线、三角面都来自 Blender 的评估结果。</summary>
    public sealed class WuFengFireFrame
    {
        public Vector3[] Verts;
        public Vector3[] Normals;
        public int[] Tris;
    }

    /// <summary>杀鲸霸拳的离线资源：鲸鱼网格、能量罩网格、各类特效贴图。</summary>
    public static class WuFengVfxAssets
    {
        public static Mesh Shark;
        public static Mesh Fish;
        public static Mesh Shield;
        public static Texture2D SharkTex;
        public static Texture2D HexTex;
        public static Texture2D NoiseTex;
        public static Texture2D CausticsTex;
        public static Texture2D TextTex;
        public static Texture2D FlameTex;
        public static Texture2D FlameTex2;
        public static Texture2D FlameTex3;
        public static Shader FireShader;
        /// <summary>blend 里火焰球的逐帧形变（WFF1）。</summary>
        public static readonly List<WuFengFireFrame> FireFrames = new List<WuFengFireFrame>();
        /// <summary>以人物网格为底座烘焙的身体火焰形变（WFF1，Blender 骨骼空间）。</summary>
        public static readonly List<WuFengFireFrame> BodyFireFrames = new List<WuFengFireFrame>();
        /// <summary>蓄力姿势下左右拳头的局部位置（骨骼空间）。</summary>
        public static Vector3 RightHandLocal;
        public static Vector3 LeftHandLocal;
        public static bool HandsLoaded;
        /// <summary>身体各部位的火球锚点（已按身体火焰的放大比例缩放）。</summary>
        public static readonly List<Vector3> BodyFireAnchors = new List<Vector3>();

        private static bool s_fireShaderTried;
        private static bool s_flameVariantsTried;
        private static bool s_fireFramesTried;
        private static bool s_bodyFireFramesTried;
        private static bool s_handsTried;
        private static bool s_anchorsTried;
        private static bool s_loaded;
        private static string s_dir;

        public static void Configure(string dir)
        {
            if (s_dir != dir)
            {
                s_dir = dir;
                s_loaded = false;
                Shark = null;
                Fish = null;
                Shield = null;
                SharkTex = null;
                HexTex = null;
                NoiseTex = null;
                CausticsTex = null;
                TextTex = null;
                FlameTex = null;
                FlameTex2 = null;
                FlameTex3 = null;
                FireShader = null;
                s_fireShaderTried = false;
                s_flameVariantsTried = false;
                FireFrames.Clear();
                s_fireFramesTried = false;
                BodyFireFrames.Clear();
                s_bodyFireFramesTried = false;
                RightHandLocal = Vector3.zero;
                LeftHandLocal = Vector3.zero;
                HandsLoaded = false;
                s_handsTried = false;
                BodyFireAnchors.Clear();
                s_anchorsTried = false;
            }
        }

        public static void Ensure()
        {
            if (string.IsNullOrEmpty(s_dir))
            {
                return;
            }
            // 场景切换可能回收资源，发现失效就重新加载
            if (s_loaded && Shark != null && Fish != null && Shield != null
                && SharkTex != null && HexTex != null && NoiseTex != null
                && CausticsTex != null && TextTex != null && FlameTex != null)
            {
                return;
            }
            s_loaded = true;
            Shark = LoadMesh(Path.Combine(s_dir, "shark.mesh"));
            Fish = LoadMesh(Path.Combine(s_dir, "fish.mesh"));
            Shield = LoadMesh(Path.Combine(s_dir, "shield.mesh"));
            SharkTex = LoadTex(Path.Combine(s_dir, "shark_tex.png"));
            HexTex = LoadTex(Path.Combine(s_dir, "fx_hex.png"));
            NoiseTex = LoadTex(Path.Combine(s_dir, "fx_noise.png"));
            CausticsTex = LoadTex(Path.Combine(s_dir, "fx_caustics.png"));
            TextTex = LoadTex(Path.Combine(s_dir, "fx_text.png"));
            FlameTex = LoadTex(Path.Combine(s_dir, "fx_flame.png"));
            // 火焰贴图要在身体表面上下滚动，必须能平铺
            if (FlameTex != null)
            {
                FlameTex.wrapMode = TextureWrapMode.Repeat;
            }
            LoadFireShader();
            LoadFlameVariants();
            LoadFireFrames();
            LoadBodyFireFrames();
            LoadFireHands();
            LoadFireAnchors();
            Debug.Log("[梁武锋] 杀鲸霸拳特效资源加载完成");
        }

        private static Mesh LoadMesh(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[梁武锋] 缺少网格：" + path);
                    return null;
                }
                byte[] raw = File.ReadAllBytes(path);
                if (System.Text.Encoding.ASCII.GetString(raw, 0, 4) != "WFX1")
                {
                    return null;
                }
                int offset = 4;
                int vertCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int triCount = BitConverter.ToInt32(raw, offset); offset += 4;
                var vertices = new Vector3[vertCount];
                for (int i = 0; i < vertCount; i++)
                {
                    vertices[i] = new Vector3(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4),
                        BitConverter.ToSingle(raw, offset + 8));
                    offset += 12;
                }
                var normals = new Vector3[vertCount];
                for (int i = 0; i < vertCount; i++)
                {
                    normals[i] = new Vector3(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4),
                        BitConverter.ToSingle(raw, offset + 8));
                    offset += 12;
                }
                var uvs = new Vector2[vertCount];
                for (int i = 0; i < vertCount; i++)
                {
                    uvs[i] = new Vector2(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4));
                    offset += 8;
                }
                var triangles = new int[triCount * 3];
                Buffer.BlockCopy(raw, offset, triangles, 0, triCount * 12);

                var mesh = new Mesh();
                mesh.name = Path.GetFileNameWithoutExtension(path);
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uvs;
                mesh.triangles = triangles;
                mesh.RecalculateBounds();
                return mesh;
            }
            catch (Exception ex)
            {
                Debug.LogError("[梁武锋] 网格加载失败：" + path + " " + ex);
                return null;
            }
        }

        public static Texture2D LoadTex(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path), markNonReadable: true))
                {
                    return null;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                return tex;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 贴图加载失败：" + path + " " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// 加载自定义火焰 Shader。游戏内置 shader 无法做逐像素视角法线采样，
        /// 所以用 Unity 编辑器把 shader 打成 AssetBundle 一起发布。
        /// </summary>
        private static void LoadFireShader()
        {
            if (s_fireShaderTried)
            {
                return;
            }
            s_fireShaderTried = true;
            try
            {
                string path = Path.Combine(s_dir, "wufeng_fire");
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[梁武锋] 缺少火焰 Shader 资源包：" + path);
                    return;
                }
                AssetBundle bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    Debug.LogWarning("[梁武锋] 火焰 Shader 资源包加载失败");
                    return;
                }
                Shader[] shaders = bundle.LoadAllAssets<Shader>();
                if (shaders != null && shaders.Length > 0)
                {
                    FireShader = shaders[0];
                    Debug.Log("[梁武锋] 火焰 Shader 已加载：" + FireShader.name);
                }
                bundle.Unload(false);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 火焰 Shader 加载失败：" + ex.Message);
            }
        }

        /// <summary>加载额外的火焰 Alpha 变体，分给不同身体部位使用。</summary>
        private static void LoadFlameVariants()
        {
            if (s_flameVariantsTried)
            {
                return;
            }
            s_flameVariantsTried = true;
            FlameTex2 = LoadTex(Path.Combine(s_dir, "fx_flame2.png"));
            FlameTex3 = LoadTex(Path.Combine(s_dir, "fx_flame3.png"));
            if (FlameTex2 != null)
            {
                FlameTex2.wrapMode = TextureWrapMode.Repeat;
            }
            if (FlameTex3 != null)
            {
                FlameTex3.wrapMode = TextureWrapMode.Repeat;
            }
        }

        /// <summary>
        /// 加载 blend 烘焙出来的火焰球逐帧形变（WFF1）。
        /// 每一帧的顶点、法线、三角面都直接来自 Blender 的 Displace + Remesh + Subsurf 结果。
        /// </summary>
        private static void LoadFireFrames()
        {
            if (s_fireFramesTried)
            {
                return;
            }
            s_fireFramesTried = true;
            List<WuFengFireFrame> frames = ParseFireFrames(Path.Combine(s_dir, "fire_orb.bin"), "火焰球");
            if (frames != null)
            {
                FireFrames.AddRange(frames);
                Debug.Log("[梁武锋] 火焰球动画已加载：" + frames.Count + " 帧");
            }
        }

        /// <summary>加载以人物网格为底座烘焙的身体火焰动画（同一 WFF1 格式）。</summary>
        private static void LoadBodyFireFrames()
        {
            if (s_bodyFireFramesTried)
            {
                return;
            }
            s_bodyFireFramesTried = true;
            List<WuFengFireFrame> frames = ParseFireFrames(Path.Combine(s_dir, "fire_body.bin"), "身体火焰");
            if (frames != null)
            {
                BodyFireFrames.AddRange(frames);
                Debug.Log("[梁武锋] 身体火焰动画已加载：" + frames.Count + " 帧");
            }
        }

        /// <summary>加载蓄力姿势下左右拳头相对骨骼根的位置。</summary>
        private static void LoadFireHands()
        {
            if (s_handsTried)
            {
                return;
            }
            s_handsTried = true;
            try
            {
                string path = Path.Combine(s_dir, "fire_hands.bin");
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[梁武锋] 缺少手部火焰位置：" + path);
                    return;
                }
                byte[] raw = File.ReadAllBytes(path);
                if (System.Text.Encoding.ASCII.GetString(raw, 0, 4) != "WFH1")
                {
                    Debug.LogWarning("[梁武锋] 手部火焰位置格式不正确");
                    return;
                }
                RightHandLocal = new Vector3(
                    BitConverter.ToSingle(raw, 4), BitConverter.ToSingle(raw, 8), BitConverter.ToSingle(raw, 12));
                LeftHandLocal = new Vector3(
                    BitConverter.ToSingle(raw, 16), BitConverter.ToSingle(raw, 20), BitConverter.ToSingle(raw, 24));
                HandsLoaded = true;
                Debug.Log("[梁武锋] 手部火焰位置已加载");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 手部火焰位置加载失败：" + ex.Message);
            }
        }

        /// <summary>加载身体各部位的火球锚点。</summary>
        private static void LoadFireAnchors()
        {
            if (s_anchorsTried)
            {
                return;
            }
            s_anchorsTried = true;
            try
            {
                string path = Path.Combine(s_dir, "fire_anchors.bin");
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[梁武锋] 缺少身体火球锚点：" + path);
                    return;
                }
                byte[] raw = File.ReadAllBytes(path);
                if (System.Text.Encoding.ASCII.GetString(raw, 0, 4) != "WFA1")
                {
                    Debug.LogWarning("[梁武锋] 身体火球锚点格式不正确");
                    return;
                }
                int count = BitConverter.ToInt32(raw, 4);
                int offset = 8;
                for (int i = 0; i < count; i++)
                {
                    BodyFireAnchors.Add(new Vector3(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4),
                        BitConverter.ToSingle(raw, offset + 8)));
                    offset += 12;
                }
                Debug.Log("[梁武锋] 身体火球锚点已加载：" + count + " 个");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋] 身体火球锚点加载失败：" + ex.Message);
            }
        }

        private static List<WuFengFireFrame> ParseFireFrames(string path, string label)
        {
            try
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[梁武锋] 缺少" + label + "动画：" + path);
                    return null;
                }
                byte[] raw = File.ReadAllBytes(path);
                if (System.Text.Encoding.ASCII.GetString(raw, 0, 4) != "WFF1")
                {
                    Debug.LogWarning("[梁武锋]" + label + "动画格式不正确");
                    return null;
                }
                int offset = 4;
                int frameCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int fps = BitConverter.ToInt32(raw, offset); offset += 4;
                var frames = new List<WuFengFireFrame>(frameCount);
                for (int f = 0; f < frameCount; f++)
                {
                    int vertCount = BitConverter.ToInt32(raw, offset); offset += 4;
                    int indexCount = BitConverter.ToInt32(raw, offset); offset += 4;
                    var verts = new Vector3[vertCount];
                    for (int i = 0; i < vertCount; i++)
                    {
                        verts[i] = new Vector3(
                            BitConverter.ToSingle(raw, offset),
                            BitConverter.ToSingle(raw, offset + 4),
                            BitConverter.ToSingle(raw, offset + 8));
                        offset += 12;
                    }
                    var normals = new Vector3[vertCount];
                    for (int i = 0; i < vertCount; i++)
                    {
                        normals[i] = new Vector3(
                            BitConverter.ToSingle(raw, offset),
                            BitConverter.ToSingle(raw, offset + 4),
                            BitConverter.ToSingle(raw, offset + 8));
                        offset += 12;
                    }
                    var tris = new int[indexCount];
                    Buffer.BlockCopy(raw, offset, tris, 0, indexCount * 4);
                    offset += indexCount * 4;
                    frames.Add(new WuFengFireFrame { Verts = verts, Normals = normals, Tris = tris });
                }
                return frames;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[梁武锋]" + label + "动画加载失败：" + ex.Message);
                return null;
            }
        }
    }

    /// <summary>程序化特效材质：无光照、透明混合，优先使用 URP Unlit。</summary>
    public static class WuFengVfxMat
    {
        /// <summary>同时设置 _Color 与 _BaseColor 的透明度（兼容精灵与 URP 着色器）。</summary>
        public static void SetAlpha(Material mat, float alpha)
        {
            if (mat == null)
            {
                return;
            }
            if (mat.HasProperty("_Color"))
            {
                Color c = mat.GetColor("_Color");
                c.a = alpha;
                mat.SetColor("_Color", c);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = alpha;
                mat.SetColor("_BaseColor", c);
            }
        }

        public static void SetColor(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
        }

        public static Material Create(Texture2D tex, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Transparent");
            }
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseMap") && tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_MainTex") && tex != null)
            {
                mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            // URP Unlit 需要显式切成透明混合
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (mat.HasProperty("_Blend"))
                {
                    mat.SetFloat("_Blend", 0f);
                }
                if (mat.HasProperty("_SrcBlend"))
                {
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                }
                if (mat.HasProperty("_DstBlend"))
                {
                    mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                }
                if (mat.HasProperty("_ZWrite"))
                {
                    mat.SetFloat("_ZWrite", 0f);
                }
            }
            // 双面渲染：避免坐标镜像导致绕序反向时看不见
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 0f);
            }
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        /// <summary>叠加发光材质：SrcAlpha / One，看起来像能量虚影。</summary>
        public static Material CreateAdditive(Texture2D tex, Color color)
        {
            Material mat = Create(tex, color);
            if (mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", 2f);
            }
            if (mat.HasProperty("_SrcBlend"))
            {
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            }
            if (mat.HasProperty("_DstBlend"))
            {
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            }
            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 0f);
            }
            return mat;
        }

        /// <summary>
        /// 火球材质：优先使用资源包里的自定义 Shader（逐像素按视角法线采样火焰贴图，
        /// 与 Blender 的材质逻辑一致），没有资源包时退回普通加色 Unlit。
        /// </summary>
        public static Material CreateFireOrb(Texture2D tex, Color color)
        {
            Texture2D texture = tex != null ? tex : WuFengVfxAssets.FlameTex;
            Shader shader = WuFengVfxAssets.FireShader;
            if (shader == null)
            {
                return CreateAdditive(texture, color);
            }
            var mat = new Material(shader);
            mat.name = "WuFengFireOrbMaterial";
            if (mat.HasProperty("_MainTex") && texture != null)
            {
                mat.SetTexture("_MainTex", texture);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_Intensity"))
            {
                mat.SetFloat("_Intensity", 1.6f);
            }
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }
    }

    /// <summary>蓄力特效：一缕缕真气从四周螺旋汇聚到脚底，满蓄爆出冲击波，全身真气翻涌。</summary>
    public sealed class WuFengChargeEffect : MonoBehaviour
    {
        private const int StrandCount = 14;
        private const int AuraRingCount = 4;
        private const float StrandHeight = 1.15f;
        private const float ShockDuration = 0.45f;

        private static Mesh s_strip;
        private static Mesh s_ring;

        private GameObject root;
        private readonly List<Transform> strands = new List<Transform>();
        private readonly List<Material> strandMats = new List<Material>();
        private readonly List<float> strandAngle = new List<float>();
        private readonly List<float> strandRadius = new List<float>();
        private readonly List<float> strandPhase = new List<float>();
        private readonly List<float> strandTurns = new List<float>();

        private Transform footGlow;
        private Material footMat;

        private readonly List<Transform> auraRings = new List<Transform>();
        private readonly List<Material> auraMats = new List<Material>();
        private readonly List<float> auraPhase = new List<float>();

        private Transform shock;
        private Material shockMat;
        private float shockAge = -1f;
        private bool wasFull;
        private bool hiding;

        private float level;

        /// <summary>竖直细长条，pivot 在底边。</summary>
        private static Mesh StripMesh
        {
            get
            {
                if (s_strip == null)
                {
                    s_strip = new Mesh();
                    s_strip.name = "WuFengStrand";
                    s_strip.vertices = new[]
                    {
                        new Vector3(-0.5f, 0f, 0f),
                        new Vector3(0.5f, 0f, 0f),
                        new Vector3(0.5f, 1f, 0f),
                        new Vector3(-0.5f, 1f, 0f),
                    };
                    s_strip.uv = new[]
                    {
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, 1f), new Vector2(0f, 1f),
                    };
                    s_strip.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                    s_strip.RecalculateBounds();
                }
                return s_strip;
            }
        }

        /// <summary>水平圆环（外径 1、内径 0.86）。</summary>
        internal static Mesh RingMesh
        {
            get
            {
                if (s_ring == null)
                {
                    const int seg = 64;
                    var verts = new Vector3[seg * 2];
                    var uvs = new Vector2[seg * 2];
                    var tris = new int[seg * 6];
                    for (int i = 0; i < seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg;
                        float c = Mathf.Cos(a);
                        float s = Mathf.Sin(a);
                        verts[i * 2] = new Vector3(c * 0.86f, 0f, s * 0.86f);
                        verts[i * 2 + 1] = new Vector3(c, 0f, s);
                        uvs[i * 2] = new Vector2(i / (float)seg, 0f);
                        uvs[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
                        int n = (i + 1) % seg;
                        tris[i * 6] = i * 2;
                        tris[i * 6 + 1] = i * 2 + 1;
                        tris[i * 6 + 2] = n * 2 + 1;
                        tris[i * 6 + 3] = i * 2;
                        tris[i * 6 + 4] = n * 2 + 1;
                        tris[i * 6 + 5] = n * 2;
                    }
                    s_ring = new Mesh();
                    s_ring.name = "WuFengRing";
                    s_ring.vertices = verts;
                    s_ring.uv = uvs;
                    s_ring.triangles = tris;
                    s_ring.RecalculateBounds();
                }
                return s_ring;
            }
        }

        /// <summary>独立创建特效对象，不挂在角色下面，避免角色被缩放/隐藏时特效也跟着消失。</summary>
        public static WuFengChargeEffect Create()
        {
            var go = new GameObject("WuFengChargeFx");
            var fx = go.AddComponent<WuFengChargeEffect>();
            fx.Build();
            return fx;
        }

        private void Build()
        {
            if (root != null)
            {
                return;
            }
            WuFengVfxAssets.Ensure();
            // 单独的子节点承载特效，避免显隐时把整个角色隐藏
            root = new GameObject("WuFengChargeRoot");
            root.transform.SetParent(transform, false);

            // 一缕缕真气：从外围螺旋下落汇聚到脚底
            for (int i = 0; i < StrandCount; i++)
            {
                Material mat = WuFengVfxMat.CreateAdditive(WuFengVfxAssets.NoiseTex,
                    new Color(0.45f, 0.82f, 1f, 0f));
                GameObject go = new GameObject("WuFengStrand");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = StripMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                strands.Add(go.transform);
                strandMats.Add(mat);
                strandAngle.Add(i * 360f / StrandCount + UnityEngine.Random.Range(-12f, 12f));
                strandRadius.Add(UnityEngine.Random.Range(1.5f, 2.7f));
                strandPhase.Add(UnityEngine.Random.Range(0f, 1f));
                strandTurns.Add(UnityEngine.Random.Range(0.18f, 0.36f));
            }

            // 脚底汇聚光斑
            footMat = WuFengVfxMat.CreateAdditive(WuFengVfxAssets.HexTex,
                new Color(0.4f, 0.85f, 1f, 0f));
            footGlow = MakeRing("WuFengFootGlow", footMat);

            // 全身真气环：从脚底缓缓升起
            for (int i = 0; i < AuraRingCount; i++)
            {
                Material mat = WuFengVfxMat.CreateAdditive(WuFengVfxAssets.CausticsTex,
                    new Color(0.5f, 0.88f, 1f, 0f));
                auraRings.Add(MakeRing("WuFengAuraRing", mat));
                auraMats.Add(mat);
                auraPhase.Add(i / (float)AuraRingCount);
            }

            // 满蓄冲击波
            shockMat = WuFengVfxMat.CreateAdditive(WuFengVfxAssets.HexTex,
                new Color(0.6f, 0.92f, 1f, 0f));
            shock = MakeRing("WuFengShockwave", shockMat);
            shock.localPosition = new Vector3(0f, 0.15f, 0f);
            shock.gameObject.SetActive(false);

            root.SetActive(false);
        }

        private Transform MakeRing(string name, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = RingMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>清掉旧引用后重新搭建特效。</summary>
        private void Rebuild()
        {
            strands.Clear();
            strandMats.Clear();
            strandAngle.Clear();
            strandRadius.Clear();
            strandPhase.Clear();
            strandTurns.Clear();
            auraRings.Clear();
            auraMats.Clear();
            auraPhase.Clear();
            footGlow = null;
            footMat = null;
            shock = null;
            shockMat = null;
            shockAge = -1f;
            wasFull = false;
            hiding = false;
            Build();
        }

        public void Show(float level01, Vector3 worldPos)
        {
            if (root == null)
            {
                // 跨局时子对象可能被场景回收，重建一次
                Rebuild();
            }
            if (root == null)
            {
                return;
            }
            hiding = false;
            level = Mathf.Clamp01(level01);
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }
            root.transform.position = worldPos;

            float t = Time.time;
            Camera cam = WuFengVfx.GetCamera();

            // 真气丝：半径收缩、高度下落，螺旋汇聚到脚下
            for (int i = 0; i < strands.Count; i++)
            {
                // 蓄力中慢，蓄满时明显加快
                float speed = Mathf.Lerp(0.45f, 1.7f, level * level);
                float raw = Mathf.Repeat(t * speed + strandPhase[i], 1f);
                // 先慢后快：慢慢汇聚，最后一头吸进脚底
                float p = raw * raw;
                float radius = Mathf.Lerp(strandRadius[i], 0.16f, p);
                float y = Mathf.Lerp(StrandHeight, 0.03f, p);
                float a = (strandAngle[i] + p * strandTurns[i] * 360f) * Mathf.Deg2Rad;
                Transform tr = strands[i];
                if (!tr.gameObject.activeSelf)
                {
                    tr.gameObject.SetActive(true);
                }
                tr.localPosition = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                tr.localScale = new Vector3(0.05f + 0.06f * level, StrandHeight * 0.55f, 1f);
                if (cam != null)
                {
                    tr.rotation = Quaternion.LookRotation(
                        tr.position - cam.transform.position, Vector3.up);
                }
                float alpha = Mathf.Sin(raw * Mathf.PI) * (0.1f + 0.55f * level);
                WuFengVfxMat.SetColor(strandMats[i],
                    new Color(0.45f, 0.82f, 1f, Mathf.Clamp01(alpha)));
            }

            // 脚底光斑随蓄力扩大
            if (footGlow != null)
            {
                if (!footGlow.gameObject.activeSelf)
                {
                    footGlow.gameObject.SetActive(true);
                }
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7f);
                float size = (0.35f + 0.75f * level) * (1f + 0.06f * pulse);
                footGlow.localScale = new Vector3(size, 1f, size);
                footGlow.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
                WuFengVfxMat.SetColor(footMat,
                    new Color(0.4f, 0.85f, 1f, 0.15f + 0.45f * level));
            }

            // 全身真气：细环从脚底升到头顶
            for (int i = 0; i < auraRings.Count; i++)
            {
                float p = Mathf.Repeat(t * (0.42f + 0.35f * level) + auraPhase[i], 1f);
                float y = Mathf.Lerp(0.25f, 1.75f, p);
                float r = 0.5f + 0.12f * Mathf.Sin(p * Mathf.PI);
                Transform tr = auraRings[i];
                if (!tr.gameObject.activeSelf)
                {
                    tr.gameObject.SetActive(true);
                }
                tr.localPosition = new Vector3(0f, y, 0f);
                tr.localScale = new Vector3(r, 1f, r);
                float alpha = Mathf.Sin(p * Mathf.PI) * (0.05f + 0.28f * level);
                WuFengVfxMat.SetColor(auraMats[i],
                    new Color(0.5f, 0.88f, 1f, Mathf.Clamp01(alpha)));
            }

            // 蓄满的瞬间爆出冲击波
            bool full = level >= 0.999f;
            if (full && !wasFull && shockAge < 0f)
            {
                shockAge = 0f;
                WuFengScreenBurst.Play();
            }
            wasFull = full;
        }

        public void Hide()
        {
            if (root == null || !root.activeSelf)
            {
                return;
            }
            hiding = true;
            for (int i = 0; i < strands.Count; i++)
            {
                strands[i].gameObject.SetActive(false);
            }
            if (footGlow != null)
            {
                footGlow.gameObject.SetActive(false);
            }
            for (int i = 0; i < auraRings.Count; i++)
            {
                auraRings[i].gameObject.SetActive(false);
            }
            // 冲击波正在扩散时留在原地播完
            if (shockAge < 0f)
            {
                root.SetActive(false);
                hiding = false;
                wasFull = false;
            }
        }

        private void Update()
        {
            if (root == null || !root.activeSelf)
            {
                return;
            }
            UpdateShock();
            if (hiding && shockAge < 0f)
            {
                root.SetActive(false);
                hiding = false;
                wasFull = false;
            }
        }

        private void UpdateShock()
        {
            if (shock == null || shockAge < 0f)
            {
                return;
            }
            shockAge += Time.deltaTime;
            float k = shockAge / ShockDuration;
            if (k >= 1f)
            {
                shockAge = -1f;
                shock.gameObject.SetActive(false);
                return;
            }
            shock.gameObject.SetActive(true);
            float size = Mathf.Lerp(0.3f, 4.5f, k);
            shock.localScale = new Vector3(size, 1f, size);
            WuFengVfxMat.SetColor(shockMat,
                new Color(0.65f, 0.93f, 1f, Mathf.Pow(1f - k, 1.5f)));
        }
    }

    /// <summary>满蓄的屏幕冲击波：相机前一圈向四周炸开。</summary>
    public sealed class WuFengScreenBurst : MonoBehaviour
    {
        private const float Life = 0.45f;

        private Material material;
        private float age;

        public static void Play()
        {
            Camera cam = WuFengVfx.GetCamera();
            if (cam == null)
            {
                return;
            }
            var go = new GameObject("WuFengScreenBurst");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            // 圆环默认水平，转成面向相机
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = WuFengChargeEffect.RingMesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = WuFengVfxMat.CreateAdditive(WuFengVfxAssets.CausticsTex,
                new Color(0.65f, 0.93f, 1f, 0.9f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var burst = go.AddComponent<WuFengScreenBurst>();
            burst.material = mat;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = age / Life;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            float size = Mathf.Lerp(0.05f, 0.55f, k);
            transform.localScale = new Vector3(size, 1f, size);
            WuFengVfxMat.SetColor(material,
                new Color(0.65f, 0.93f, 1f, Mathf.Pow(1f - k, 1.2f)));
        }
    }

    /// <summary>杀鲸霸拳的鲸鱼虚影：朝瞄准方向飞行，命中后减速消散。</summary>
    public sealed class WuFengSharkProjectile : MonoBehaviour
    {
        private const float Speed = 24f;
        private const float Life = 0.9f;
        private const float HitRadius = 1.08f;
        private const float VanishTime = 0.5f;
        private const float VanishHitWindow = 0.3f;

        private ulong attackerUid;
        private Vector3 direction;
        private float age;
        private float baseScale;
        private Material material;
        private Material haloMaterial;
        private readonly HashSet<ulong> hitOnce = new HashSet<ulong>();
        private Unit attacker;
        private bool vanishing;
        private float vanishAge;

        private bool visualOnly;
        private static bool s_meshWarned;

        public static void Spawn(Vector3 position, Vector3 direction, Unit attacker, float scale, bool visualOnly)
        {
            WuFengVfxAssets.Ensure();
            // 优先用大肥鱼模型，缺失时回退到原鲸鱼
            Mesh mesh = WuFengVfxAssets.Fish != null ? WuFengVfxAssets.Fish : WuFengVfxAssets.Shark;
            if (mesh == null)
            {
                if (!s_meshWarned)
                {
                    s_meshWarned = true;
                    Debug.LogWarning("[梁武锋] 鲸鱼网格未加载，杀鲸霸拳只有文字特效");
                }
                return;
            }
            Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            var go = new GameObject("WuFengSharkPhantom");
            go.transform.position = position;
            // 模型头顶（局部 +Y）对齐飞行方向
            go.transform.rotation = Orient(dir);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // 虚影不贴原贴图，纯色叠加发光，避免 UV 不匹配出现杂色
            var mat = WuFengVfxMat.CreateAdditive(null,
                new Color(0.60f, 0.88f, 1f, 0.75f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // 外圈光晕：稍大一圈的同款网格，叠加出能量感
            var halo = new GameObject("WuFengSharkHalo");
            halo.transform.SetParent(go.transform, false);
            halo.transform.localScale = Vector3.one * 1.12f;
            halo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var hr = halo.AddComponent<MeshRenderer>();
            var hmat = WuFengVfxMat.CreateAdditive(null,
                new Color(0.35f, 0.65f, 1f, 0.38f));
            hr.sharedMaterial = hmat;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;

            var p = go.AddComponent<WuFengSharkProjectile>();
            p.attacker = attacker;
            p.attackerUid = attacker != null ? attacker.UID : 0uL;
            p.direction = dir;
            p.baseScale = scale;
            p.material = mat;
            p.haloMaterial = hmat;
            p.visualOnly = visualOnly;
            go.transform.localScale = Vector3.one * scale * 0.6f;
        }

        /// <summary>让模型头顶（局部 +Y）指向飞行方向，正面（局部 -X）朝地且垂直于飞行方向。</summary>
        private static Quaternion Orient(Vector3 dir)
        {
            Vector3 face = Vector3.ProjectOnPlane(Vector3.down, dir);
            if (face.sqrMagnitude < 0.0001f)
            {
                face = Vector3.ProjectOnPlane(Vector3.forward, dir);
            }
            face.Normalize();
            Vector3 xAxis = -face;
            Vector3 zAxis = Vector3.Cross(xAxis, dir).normalized;
            return Quaternion.LookRotation(zAxis, dir);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            float speedMul = 1f;
            if (vanishing)
            {
                vanishAge += dt;
                float k = Mathf.Clamp01(vanishAge / VanishTime);
                speedMul = (1f - k) * (1f - k);
            }
            transform.position += direction * (Speed * speedMul * dt);
            transform.rotation = Orient(direction);

            float grow = Mathf.Clamp01(age / 0.1f);
            float scaleMul = Mathf.Lerp(0.6f, 1f, grow);
            if (vanishing)
            {
                // 消散时轻微膨胀
                scaleMul *= Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(vanishAge / VanishTime));
            }
            transform.localScale = Vector3.one * baseScale * scaleMul;

            float fade = Mathf.Clamp01(age / 0.1f);
            if (vanishing)
            {
                fade *= Mathf.Clamp01(1f - vanishAge / VanishTime);
            }
            else if (age > Life - 0.3f)
            {
                fade *= Mathf.Clamp01((Life - age) / 0.3f);
            }
            WuFengVfxMat.SetAlpha(material, 0.85f * fade);
            WuFengVfxMat.SetAlpha(haloMaterial, 0.45f * fade);

            // 命中前 0.3 秒仍然保留判定，让鲸鱼能一路扫过目标
            if (!visualOnly && (!vanishing || vanishAge < VanishHitWindow))
            {
                if (HitTargets())
                {
                    BeginVanish();
                }
            }
            if (vanishing ? vanishAge >= VanishTime : age >= Life)
            {
                Destroy(gameObject);
            }
        }

        private void BeginVanish()
        {
            if (vanishing)
            {
                return;
            }
            vanishing = true;
            vanishAge = 0f;
        }

        private bool HitTargets()
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return false;
            }
            Dictionary<ulong, Unit> units = MonoSingletonT<UnitManager>.Instance.unitsDict;
            if (units == null)
            {
                return false;
            }
            bool any = false;
            foreach (KeyValuePair<ulong, Unit> pair in units)
            {
                Unit target = pair.Value;
                if (target == null || !target.isActived || hitOnce.Contains(target.UID))
                {
                    continue;
                }
                if (target == attacker)
                {
                    continue;
                }
                if (target.ID == WuFengDrone.UnitId)
                {
                    DroneComponent drone = WuFengDrone.GetDrone(target);
                    if (drone == null || !drone.IsFlying)
                    {
                        continue;
                    }
                    if ((drone.DisplayPosition - transform.position).sqrMagnitude > HitRadius * HitRadius)
                    {
                        continue;
                    }
                    WuFengDrone.TryHit(target, attacker, true);
                    hitOnce.Add(target.UID);
                    any = true;
                    continue;
                }
                if (!target.IsStudent || target.IsDead)
                {
                    continue;
                }
                Vector3 delta = target.Position + Vector3.up * 0.9f - transform.position;
                if (delta.sqrMagnitude > HitRadius * HitRadius)
                {
                    continue;
                }
                hitOnce.Add(target.UID);
                target.GetComponent<StudentStunComponent>()?.GetStun(EStunType.Sword, 0f);
                any = true;
            }
            return any;
        }
    }

    /// <summary>杀鲸霸拳的文字特效：在人物背后立起一张巨大的水墨字牌（面向相机）。</summary>
    public sealed class WuFengTextBanner : MonoBehaviour
    {
        private const float Life = 1.6f;
        private const float InTime = 0.18f;
        private const float HoldEnd = 1.05f;

        private static Mesh s_quad;

        private Material material;
        private float age;
        private float baseScale = 3.4f;
        private float tilt;

        private static Mesh QuadMesh
        {
            get
            {
                if (s_quad == null)
                {
                    s_quad = new Mesh();
                    s_quad.name = "WuFengBannerQuad";
                    s_quad.vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f),
                        new Vector3(0.5f, -0.5f, 0f),
                        new Vector3(0.5f, 0.5f, 0f),
                        new Vector3(-0.5f, 0.5f, 0f),
                    };
                    s_quad.uv = new[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(1f, 1f),
                        new Vector2(0f, 1f),
                    };
                    s_quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                    s_quad.RecalculateBounds();
                }
                return s_quad;
            }
        }

        /// <summary>在人物背后显示大字。fallbackForward 用于相机缺失时判断“背后”。</summary>
        public static void Show(Unit unit, Vector3 fallbackForward)
        {
            WuFengVfxAssets.Ensure();
            if (unit == null || WuFengVfxAssets.TextTex == null)
            {
                return;
            }
            Camera cam = WuFengVfx.GetCamera();
            Vector3 basePos = unit.transform.position + Vector3.up * 1.55f;
            Vector3 behind;
            if (cam != null)
            {
                behind = basePos - cam.transform.position;
                behind.y = 0f;
            }
            else
            {
                behind = -fallbackForward;
                behind.y = 0f;
            }
            if (behind.sqrMagnitude < 0.0001f)
            {
                behind = -fallbackForward;
                behind.y = 0f;
            }
            behind.Normalize();

            var go = new GameObject("WuFengTextBanner");
            go.transform.position = basePos + behind * 0.95f;
            go.transform.rotation = cam != null ? cam.transform.rotation : Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = WuFengVfxMat.Create(WuFengVfxAssets.TextTex, Color.white);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var banner = go.AddComponent<WuFengTextBanner>();
            banner.material = mat;
            banner.tilt = UnityEngine.Random.Range(-5f, 5f);
            go.transform.localScale = Vector3.one * banner.baseScale * 0.55f;
        }

        private void Update()
        {
            age += Time.deltaTime;
            Camera cam = WuFengVfx.GetCamera();
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, tilt);
            }
            float scale;
            float alpha;
            if (age < InTime)
            {
                float k = age / InTime;
                scale = Mathf.Lerp(0.55f, 1.06f, k);
                alpha = k;
            }
            else if (age < HoldEnd)
            {
                float k = (age - InTime) / 0.25f;
                scale = Mathf.Lerp(1.06f, 1f, Mathf.Clamp01(k));
                alpha = 1f;
            }
            else
            {
                float k = Mathf.Clamp01((age - HoldEnd) / (Life - HoldEnd));
                scale = Mathf.Lerp(1f, 1.1f, k);
                alpha = 1f - k;
            }
            transform.localScale = Vector3.one * baseScale * scale;
            if (material != null)
            {
                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }
            if (age >= Life)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>远端玩家放出杀鲸霸拳时，在本机补一份鲸鱼虚影。</summary>
    public sealed class WuFengVfxRunner : MonoBehaviour
    {
        private void OnEnable()
        {
            WuFengSync.SharkFired += OnSharkFired;
        }

        private void OnDisable()
        {
            WuFengSync.SharkFired -= OnSharkFired;
        }

        private void OnSharkFired(ulong uid, Vector3 dir)
        {
            if (!MonoSingletonT<UnitManager>.IsSingletonActive())
            {
                return;
            }
            Unit unit = MonoSingletonT<UnitManager>.Instance.GetUnitByUID(uid);
            if (unit == null || unit.isLocalPlayer)
            {
                return;
            }
            Vector3 flat = dir;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
            {
                flat = unit.transform.forward;
                flat.y = 0f;
            }
            flat.Normalize();
            Vector3 origin = unit.Position + Vector3.up * 1.2f - flat * 0.2f;
            WuFengSharkProjectile.Spawn(origin, dir, unit, 24f, true);
            WuFengTextBanner.Show(unit, dir);
        }
    }

    /// <summary>每帧刷新本地蓄力特效的辅助入口。</summary>
    public static class WuFengVfx
    {
        public static Camera GetCamera()
        {
            if (MonoSingletonT<SceneManager>.IsSingletonActive())
            {
                SceneManager manager = MonoSingletonT<SceneManager>.Instance;
                if (manager.MainCamera != null)
                {
                    return manager.MainCamera;
                }
                if (manager.CameraCtr != null && manager.CameraCtr.MainCamera != null)
                {
                    return manager.CameraCtr.MainCamera;
                }
            }
            return Camera.main;
        }

        /// <summary>把鼠标位置换算成三维朝向（含俯仰角）。</summary>
        public static Vector3 GetMouseDirection(Unit unit)
        {
            Vector3 fallback = unit != null ? unit.transform.forward : Vector3.forward;
            fallback.y = 0f;
            if (fallback.sqrMagnitude < 0.0001f)
            {
                fallback = Vector3.forward;
            }
            fallback.Normalize();
            Camera cam = GetCamera();
            if (cam == null || unit == null)
            {
                return fallback;
            }
            // 以胸口为起点计算朝向，鼠标射线命中点决定上下左右
            Vector3 origin = unit.Position + Vector3.up * 1.2f;
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            Vector3 point;
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, ConstantDefine.MouseAimMask,
                    QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
            }
            else
            {
                point = ray.origin + ray.direction * 60f;
            }
            Vector3 dir = point - origin;
            if (dir.sqrMagnitude < 0.09f)
            {
                return fallback;
            }
            return dir.normalized;
        }
    }
}
