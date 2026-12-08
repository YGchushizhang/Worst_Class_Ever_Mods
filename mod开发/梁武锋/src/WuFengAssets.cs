using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiangWufeng
{
    /// <summary>离线烘焙好的蒙皮网格 + 贴图，所有单位共享。</summary>
    public sealed class WuFengModel
    {
        public Mesh Body;
        public Mesh Hands;
        public Material Material;
        public string[] BoneNames;
        public Matrix4x4[] Bindposes;
    }

    /// <summary>Blender 中制作的挥拳动作：每帧蒙皮后的顶点位置（绕开骨骼轴向差异）。</summary>
    public sealed class WuFengPunchData
    {
        public int Fps;
        public string[] BoneNames;
        public Quaternion[] RestWorld;
        public Quaternion[][] Frames;
        public Vector3[][] Vertices;

        public float Duration
        {
            get { return Vertices != null && Vertices.Length > 0 ? Vertices.Length / (float)Fps : 0f; }
        }
    }

    public static class WuFengAssets
    {
        private static string s_directory;
        private static WuFengModel s_model;
        private static WuFengPunchData s_punch;
        private static WuFengPunchData s_exercise;
        private static bool s_exerciseLoaded;
        private static WuFengPunchData s_walk;
        private static bool s_walkLoaded;
        private static bool s_failed;

        public static void Configure(string modDirectory)
        {
            if (s_directory == modDirectory)
            {
                return;
            }
            s_directory = modDirectory;
            s_model = null;
            s_punch = null;
            s_exercise = null;
            s_exerciseLoaded = false;
            s_walk = null;
            s_walkLoaded = false;
            s_failed = false;
        }

        /// <summary>Blender 中制作的挥拳动作。</summary>
        public static WuFengPunchData Punch
        {
            get { return s_punch; }
        }

        /// <summary>Blender 中制作的俯卧撑动作（首次使用时加载，避免进入游戏时卡顿）。</summary>
        public static WuFengPunchData Exercise
        {
            get
            {
                if (s_exercise == null && !s_exerciseLoaded && !string.IsNullOrEmpty(s_directory))
                {
                    try
                    {
                        string path = Path.Combine(s_directory, "exercise_verts.bin");
                        if (File.Exists(path))
                        {
                            s_exerciseLoaded = true;
                            var data = new WuFengPunchData { Fps = 24 };
                            LoadPunchVerts(path, data);
                            s_exercise = data;
                            Debug.Log("[梁武锋] 俯卧撑动画已加载：" + data.Vertices.Length + " 帧");
                        }
                    }
                    catch (Exception ex)
                    {
                        s_exerciseLoaded = true;
                        Debug.LogError("[梁武锋] 俯卧撑动画加载失败：" + ex);
                    }
                }
                return s_exercise;
            }
        }

        public static string ModDirectory
        {
            get { return s_directory; }
        }

        /// <summary>Blender 中制作的走路循环（46 帧以内，首次使用时加载）。</summary>
        public static WuFengPunchData Walk
        {
            get
            {
                if (s_walk == null && !s_walkLoaded && !string.IsNullOrEmpty(s_directory))
                {
                    try
                    {
                        string path = Path.Combine(s_directory, "walk_verts.bin");
                        if (File.Exists(path))
                        {
                            s_walkLoaded = true;
                            var data = new WuFengPunchData { Fps = 24 };
                            LoadPunchVerts(path, data);
                            s_walk = data;
                            Debug.Log("[梁武锋] 走路动画已加载：" + data.Vertices.Length + " 帧");
                        }
                    }
                    catch (Exception ex)
                    {
                        s_walkLoaded = true;
                        Debug.LogError("[梁武锋] 走路动画加载失败：" + ex);
                    }
                }
                return s_walk;
            }
        }

        public static WuFengModel Acquire()
        {
            // 场景切换会回收网格/材质，假 null 时重新加载，否则人物会变透明
            if ((s_model == null || s_model.Body == null || s_model.Hands == null
                    || s_model.Material == null) && !s_failed)
            {
                s_model = null;
                Load();
            }
            return s_model;
        }

        private static void Load()
        {
            try
            {
                string meshPath = Path.Combine(s_directory, "model.mesh");
                string texPath = Path.Combine(s_directory, "model.jpg");
                if (!File.Exists(meshPath) || !File.Exists(texPath))
                {
                    s_failed = true;
                    Debug.LogError("[梁武锋] 找不到模型资源：" + meshPath);
                    return;
                }

                byte[] raw = File.ReadAllBytes(meshPath);
                int offset = 0;
                string magic = System.Text.Encoding.ASCII.GetString(raw, 0, 4);
                if (magic != "LWF1")
                {
                    throw new InvalidDataException("模型数据格式不正确");
                }
                offset = 4;
                int vertexCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int triangleCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int handTriangleCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int boneCount = BitConverter.ToInt32(raw, offset); offset += 4;

                string[] boneNames = new string[boneCount];
                Matrix4x4[] bindposes = new Matrix4x4[boneCount];
                for (int i = 0; i < boneCount; i++)
                {
                    int nameLength = BitConverter.ToInt32(raw, offset); offset += 4;
                    boneNames[i] = System.Text.Encoding.UTF8.GetString(raw, offset, nameLength);
                    offset += nameLength;
                    var m = new Matrix4x4();
                    m.m00 = BitConverter.ToSingle(raw, offset + 0);
                    m.m01 = BitConverter.ToSingle(raw, offset + 4);
                    m.m02 = BitConverter.ToSingle(raw, offset + 8);
                    m.m03 = BitConverter.ToSingle(raw, offset + 12);
                    m.m10 = BitConverter.ToSingle(raw, offset + 16);
                    m.m11 = BitConverter.ToSingle(raw, offset + 20);
                    m.m12 = BitConverter.ToSingle(raw, offset + 24);
                    m.m13 = BitConverter.ToSingle(raw, offset + 28);
                    m.m20 = BitConverter.ToSingle(raw, offset + 32);
                    m.m21 = BitConverter.ToSingle(raw, offset + 36);
                    m.m22 = BitConverter.ToSingle(raw, offset + 40);
                    m.m23 = BitConverter.ToSingle(raw, offset + 44);
                    m.m30 = BitConverter.ToSingle(raw, offset + 48);
                    m.m31 = BitConverter.ToSingle(raw, offset + 52);
                    m.m32 = BitConverter.ToSingle(raw, offset + 56);
                    m.m33 = BitConverter.ToSingle(raw, offset + 60);
                    bindposes[i] = m;
                    offset += 64;
                }

                var vertices = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    vertices[i] = new Vector3(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4),
                        BitConverter.ToSingle(raw, offset + 8));
                    offset += 12;
                }
                var normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    normals[i] = new Vector3(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4),
                        BitConverter.ToSingle(raw, offset + 8));
                    offset += 12;
                }
                var uvs = new Vector2[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    uvs[i] = new Vector2(
                        BitConverter.ToSingle(raw, offset),
                        BitConverter.ToSingle(raw, offset + 4));
                    offset += 8;
                }
                var boneIndices = new int[vertexCount * 4];
                Buffer.BlockCopy(raw, offset, boneIndices, 0, vertexCount * 16);
                offset += vertexCount * 16;
                var boneWeightsRaw = new float[vertexCount * 4];
                Buffer.BlockCopy(raw, offset, boneWeightsRaw, 0, vertexCount * 16);
                offset += vertexCount * 16;

                var weights = new BoneWeight[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    BoneWeight bw = default;
                    bw.boneIndex0 = boneIndices[i * 4];
                    bw.boneIndex1 = boneIndices[i * 4 + 1];
                    bw.boneIndex2 = boneIndices[i * 4 + 2];
                    bw.boneIndex3 = boneIndices[i * 4 + 3];
                    bw.weight0 = boneWeightsRaw[i * 4];
                    bw.weight1 = boneWeightsRaw[i * 4 + 1];
                    bw.weight2 = boneWeightsRaw[i * 4 + 2];
                    bw.weight3 = boneWeightsRaw[i * 4 + 3];
                    weights[i] = bw;
                }

                var triangles = new int[triangleCount * 3];
                Buffer.BlockCopy(raw, offset, triangles, 0, triangleCount * 12);
                offset += triangleCount * 12;
                var handTriangles = new int[handTriangleCount * 3];
                if (handTriangleCount > 0)
                {
                    Buffer.BlockCopy(raw, offset, handTriangles, 0, handTriangleCount * 12);
                }

                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false, false);
                if (!texture.LoadImage(File.ReadAllBytes(texPath), markNonReadable: true))
                {
                    throw new InvalidDataException("贴图加载失败");
                }
                texture.name = "LiangWufengTexture";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;

                Material material = BuildMaterial(texture);

                Mesh body = BuildMesh("LiangWufengBodyMesh", vertices, normals, uvs, weights, bindposes, triangles);
                Mesh hands = BuildMesh("LiangWufengHandMesh", vertices, normals, uvs, weights, bindposes, handTriangles);

                s_model = new WuFengModel
                {
                    Body = body,
                    Hands = hands,
                    Material = material,
                    BoneNames = boneNames,
                    Bindposes = bindposes,
                };
                Debug.Log("[梁武锋] 模型已加载：顶点 " + vertexCount + "，骨骼 " + boneCount);

                string punchPath = Path.Combine(s_directory, "punch.pose");
                if (File.Exists(punchPath))
                {
                    s_punch = LoadPunch(punchPath);
                }
                string vertsPath = Path.Combine(s_directory, "punch_verts.bin");
                if (s_punch != null && File.Exists(vertsPath))
                {
                    LoadPunchVerts(vertsPath, s_punch);
                    Debug.Log("[梁武锋] 挥拳动画已加载：" + s_punch.Vertices.Length + " 帧，顶点 "
                        + s_punch.Vertices[0].Length + "，时长 " + s_punch.Duration.ToString("F2") + " 秒");
                }
                else
                {
                    Debug.LogWarning("[梁武锋] 找不到挥拳顶点动画：" + vertsPath);
                }
            }
            catch (Exception ex)
            {
                s_failed = true;
                Debug.LogError("[梁武锋] 模型加载失败：" + ex);
            }
        }

        /// <summary>解析 punch_verts.bin：顶点数 / 帧数 / 每帧全部顶点位置。</summary>
        private static void LoadPunchVerts(string path, WuFengPunchData data)
        {
            byte[] raw = File.ReadAllBytes(path);
            int vertexCount = BitConverter.ToInt32(raw, 0);
            int frameCount = BitConverter.ToInt32(raw, 4);
            var frames = new Vector3[frameCount][];
            int frameBytes = vertexCount * 12;
            var buffer = new float[vertexCount * 3];
            int offset = 8;
            for (int f = 0; f < frameCount; f++)
            {
                Buffer.BlockCopy(raw, offset, buffer, 0, frameBytes);
                offset += frameBytes;
                var row = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    row[i] = new Vector3(buffer[i * 3], buffer[i * 3 + 1], buffer[i * 3 + 2]);
                }
                frames[f] = row;
            }
            data.Vertices = frames;
        }

        /// <summary>解析 punch.pose：fps / 帧数 / 骨骼数 / 骨骼名 / 静止局部旋转 / 每帧局部旋转。</summary>
        private static WuFengPunchData LoadPunch(string path)
        {
            string[] lines = File.ReadAllLines(path);
            int index = 0;
            int fps = int.Parse(lines[index++].Trim(), CultureInfo.InvariantCulture);
            int frameCount = int.Parse(lines[index++].Trim(), CultureInfo.InvariantCulture);
            int boneCount = int.Parse(lines[index++].Trim(), CultureInfo.InvariantCulture);
            var bones = new string[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                bones[i] = lines[index++].Trim();
            }

            var rest = new Quaternion[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                string[] parts = lines[index++].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                rest[i] = new Quaternion(
                    float.Parse(parts[0], CultureInfo.InvariantCulture),
                    float.Parse(parts[1], CultureInfo.InvariantCulture),
                    float.Parse(parts[2], CultureInfo.InvariantCulture),
                    float.Parse(parts[3], CultureInfo.InvariantCulture));
            }

            var frames = new Quaternion[frameCount][];
            for (int f = 0; f < frameCount; f++)
            {
                string[] parts = lines[index++].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var row = new Quaternion[boneCount];
                for (int i = 0; i < boneCount; i++)
                {
                    row[i] = new Quaternion(
                        float.Parse(parts[i * 4], CultureInfo.InvariantCulture),
                        float.Parse(parts[i * 4 + 1], CultureInfo.InvariantCulture),
                        float.Parse(parts[i * 4 + 2], CultureInfo.InvariantCulture),
                        float.Parse(parts[i * 4 + 3], CultureInfo.InvariantCulture));
                }
                frames[f] = row;
            }

            return new WuFengPunchData
            {
                Fps = fps,
                BoneNames = bones,
                RestWorld = rest,
                Frames = frames,
            };
        }

        private static Mesh BuildMesh(string name, Vector3[] vertices, Vector3[] normals, Vector2[] uvs,
            BoneWeight[] weights, Matrix4x4[] bindposes, int[] triangles)
        {
            var mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes;
            if (triangles != null && triangles.Length > 0)
            {
                mesh.triangles = triangles;
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material BuildMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }

            var material = new Material(shader);
            material.name = "LiangWufengMaterial";
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.1f);
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0f);
            }
            if (material.HasProperty("_SpecularHighlights"))
            {
                material.SetFloat("_SpecularHighlights", 0f);
            }
            if (material.HasProperty("_EnvironmentReflections"))
            {
                material.SetFloat("_EnvironmentReflections", 0f);
            }
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }
            return material;
        }
    }
}
