using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClaudeMod
{
    /// <summary>离线烘焙好的 Claude 模型：一份多子网格 + 每张贴图一个材质。</summary>
    public sealed class ClaudeModel
    {
        public Mesh Mesh;
        public Material[] Materials;
        public string[] BoneNames;
    }

    public static class ClaudeAssets
    {
        private static string s_directory;
        private static ClaudeModel s_model;
        private static bool s_failed;

        public static void Configure(string modDirectory)
        {
            if (s_directory == modDirectory)
            {
                return;
            }
            s_directory = modDirectory;
            s_model = null;
            s_failed = false;
        }

        public static ClaudeModel Acquire()
        {
            // 场景切换会回收网格/材质，假 null 时重新加载
            if ((s_model == null || s_model.Mesh == null || s_model.Materials == null
                    || s_model.Materials.Length == 0) && !s_failed)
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
                string meshPath = Path.Combine(s_directory, "claude.mesh");
                if (!File.Exists(meshPath))
                {
                    s_failed = true;
                    Debug.LogError("[Claude] 找不到模型资源：" + meshPath);
                    return;
                }

                byte[] raw = File.ReadAllBytes(meshPath);
                int offset = 0;
                if (System.Text.Encoding.ASCII.GetString(raw, 0, 4) != "CLD1")
                {
                    throw new InvalidDataException("模型数据格式不正确");
                }
                offset = 4;
                int vertexCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int triangleCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int boneCount = BitConverter.ToInt32(raw, offset); offset += 4;
                int subMeshCount = BitConverter.ToInt32(raw, offset); offset += 4;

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

                var mesh = new Mesh();
                mesh.name = "ClaudeBodyMesh";
                mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uvs;
                mesh.boneWeights = weights;
                mesh.bindposes = bindposes;
                mesh.subMeshCount = subMeshCount;

                var materials = new Material[subMeshCount];
                var materialCache = new Dictionary<int, Material>();
                int totalTris = 0;
                for (int s = 0; s < subMeshCount; s++)
                {
                    int triCount = BitConverter.ToInt32(raw, offset); offset += 4;
                    int texIndex = BitConverter.ToInt32(raw, offset); offset += 4;
                    var triangles = new int[triCount * 3];
                    Buffer.BlockCopy(raw, offset, triangles, 0, triCount * 12);
                    offset += triCount * 12;
                    mesh.SetTriangles(triangles, s);
                    totalTris += triCount;

                    Material material;
                    if (!materialCache.TryGetValue(texIndex, out material))
                    {
                        material = BuildMaterial(LoadTexture(texIndex), texIndex);
                        materialCache[texIndex] = material;
                    }
                    materials[s] = material;
                }
                mesh.RecalculateBounds();

                s_model = new ClaudeModel
                {
                    Mesh = mesh,
                    Materials = materials,
                    BoneNames = boneNames,
                };
                Debug.Log("[Claude] 模型已加载：顶点 " + vertexCount + "，三角形 " + totalTris
                    + "，子网格 " + subMeshCount + "，骨骼 " + boneCount);
            }
            catch (Exception ex)
            {
                s_failed = true;
                Debug.LogError("[Claude] 模型加载失败：" + ex);
            }
        }

        private static Texture2D LoadTexture(int index)
        {
            string path = Path.Combine(s_directory, "claude_tex" + index + ".png");
            if (!File.Exists(path))
            {
                Debug.LogWarning("[Claude] 缺少贴图：" + path);
                return null;
            }
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!texture.LoadImage(File.ReadAllBytes(path), markNonReadable: true))
            {
                Debug.LogWarning("[Claude] 贴图加载失败：" + path);
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            texture.name = "ClaudeTexture" + index;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            return texture;
        }

        private static Material BuildMaterial(Texture2D texture, int index)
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
            material.name = "ClaudeMaterial" + index;
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            else if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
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
            // 裙摆、发片都是双面可见的单层网格
            if (material.HasProperty("_Cull"))
            {
                material.SetFloat("_Cull", (float)CullMode.Off);
            }
            return material;
        }
    }
}
