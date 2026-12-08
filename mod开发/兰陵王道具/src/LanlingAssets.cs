using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LanlingStealth
{
    /// <summary>圆盘模型与材质，所有道具实例共享。</summary>
    public sealed class PlaqueAssets
    {
        public Mesh BoardMesh;
        public Mesh FaceMesh;
        public Material BoardMaterial;
        public Material FaceMaterial;
    }

    public static class LanlingAssets
    {
        private const float BoardRadius = 0.13f;
        private const float BoardHalfThickness = 0.01f;
        /// <summary>贴图面铺满整个圆盘，选中描边才会落在圆盘最外圈。</summary>
        private const float FaceRadius = BoardRadius;
        private const float FaceOffset = BoardHalfThickness + 0.0015f;
        /// <summary>圆盘平放，中心离模型原点半个厚度，刚好贴住放置面。</summary>
        private const float BoardCenterY = BoardHalfThickness + 0.002f;

        private static string s_directory;
        private static Texture2D s_itemTexture;
        private static Texture2D s_warningTexture;
        private static PlaqueAssets s_plaque;
        private static bool s_itemFailed;
        private static bool s_warningFailed;

        public static void Configure(string modDirectory)
        {
            if (s_directory == modDirectory)
            {
                return;
            }
            s_directory = modDirectory;
            s_itemTexture = null;
            s_warningTexture = null;
            s_plaque = null;
            s_itemFailed = false;
            s_warningFailed = false;
        }

        public static Texture2D WarningTexture
        {
            get
            {
                if (s_warningTexture == null && !s_warningFailed)
                {
                    s_warningTexture = LoadTexture("warning_icon.png", "LanlingWarningIcon");
                    s_warningFailed = s_warningTexture == null;
                }
                return s_warningTexture;
            }
        }

        public static PlaqueAssets Plaque
        {
            get
            {
                if (s_plaque == null)
                {
                    s_plaque = BuildPlaque();
                }
                return s_plaque;
            }
        }

        private static Texture2D LoadTexture(string fileName, string textureName)
        {
            if (string.IsNullOrEmpty(s_directory))
            {
                return null;
            }
            string path = Path.Combine(s_directory, fileName);
            if (!File.Exists(path))
            {
                Debug.LogError("[秘技隐匿] 找不到贴图：" + path);
                return null;
            }
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                if (!texture.LoadImage(File.ReadAllBytes(path), markNonReadable: true))
                {
                    Debug.LogError("[秘技隐匿] 贴图加载失败：" + path);
                    return null;
                }
                texture.name = textureName;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogError("[秘技隐匿] 贴图加载异常：" + ex);
                return null;
            }
        }

        private static PlaqueAssets BuildPlaque()
        {
            if (s_itemTexture == null && !s_itemFailed)
            {
                s_itemTexture = LoadTexture("item_icon.png", "LanlingItemIcon");
                s_itemFailed = s_itemTexture == null;
            }
            if (s_itemTexture == null)
            {
                return null;
            }

            Material board = BuildColorMaterial(new Color(0.07f, 0.09f, 0.14f, 1f), "LanlingPlaqueBoard");
            Material face = BuildFaceMaterial(s_itemTexture);

            return new PlaqueAssets
            {
                BoardMesh = BuildBoardMesh(),
                FaceMesh = BuildFaceMesh(),
                BoardMaterial = board,
                FaceMaterial = face,
            };
        }

        private static Shader FindUnlitShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            return shader;
        }

        private static Material BuildColorMaterial(Color color, string name)
        {
            Shader shader = FindUnlitShader();
            if (shader == null)
            {
                return null;
            }
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            return material;
        }

        private static Material BuildFaceMaterial(Texture2D texture)
        {
            Shader shader = FindUnlitShader();
            if (shader == null)
            {
                return null;
            }
            var material = new Material(shader) { name = "LanlingPlaqueFace" };
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", Color.white);
            }
            return material;
        }

        /// <summary>平放的圆盘本体：上下面 + 侧边，深色不透明。</summary>
        private static Mesh BuildBoardMesh()
        {
            const int segments = 40;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            int topCenter = vertices.Count;
            vertices.Add(new Vector3(0f, BoardHalfThickness, 0f));
            normals.Add(Vector3.up);
            int topRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * BoardRadius, BoardHalfThickness, Mathf.Sin(angle) * BoardRadius));
                normals.Add(Vector3.up);
            }
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(topCenter);
                triangles.Add(topRing + (i + 1) % segments);
                triangles.Add(topRing + i);
            }

            int bottomCenter = vertices.Count;
            vertices.Add(new Vector3(0f, -BoardHalfThickness, 0f));
            normals.Add(Vector3.down);
            int bottomRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * BoardRadius, -BoardHalfThickness, Mathf.Sin(angle) * BoardRadius));
                normals.Add(Vector3.down);
            }
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(bottomCenter);
                triangles.Add(bottomRing + i);
                triangles.Add(bottomRing + (i + 1) % segments);
            }

            int rimTop = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                var normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(new Vector3(normal.x * BoardRadius, BoardHalfThickness, normal.z * BoardRadius));
                normals.Add(normal);
            }
            int rimBottom = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                var normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(new Vector3(normal.x * BoardRadius, -BoardHalfThickness, normal.z * BoardRadius));
                normals.Add(normal);
            }
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int topA = rimTop + i;
                int topB = rimTop + next;
                int bottomA = rimBottom + i;
                int bottomB = rimBottom + next;
                triangles.Add(topA);
                triangles.Add(topB);
                triangles.Add(bottomB);
                triangles.Add(topA);
                triangles.Add(bottomB);
                triangles.Add(bottomA);
            }

            var mesh = new Mesh { name = "LanlingPlaqueBoardMesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>上下两面都贴图，底面水平镜像，保证从下方看图案也不是反的。</summary>
        private static Mesh BuildFaceMesh()
        {
            const int segments = 40;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            int topCenter = vertices.Count;
            vertices.Add(new Vector3(0f, FaceOffset, 0f));
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices.Add(new Vector3(cos * FaceRadius, FaceOffset, sin * FaceRadius));
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + 0.5f * cos, 0.5f + 0.5f * sin));
            }
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(topCenter);
                triangles.Add(topRing + (i + 1) % segments);
                triangles.Add(topRing + i);
            }

            int bottomCenter = vertices.Count;
            vertices.Add(new Vector3(0f, -FaceOffset, 0f));
            normals.Add(Vector3.down);
            uvs.Add(new Vector2(0.5f, 0.5f));
            int bottomRing = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                vertices.Add(new Vector3(cos * FaceRadius, -FaceOffset, sin * FaceRadius));
                normals.Add(Vector3.down);
                uvs.Add(new Vector2(0.5f - 0.5f * cos, 0.5f + 0.5f * sin));
            }
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(bottomCenter);
                triangles.Add(bottomRing + i);
                triangles.Add(bottomRing + (i + 1) % segments);
            }

            var mesh = new Mesh { name = "LanlingPlaqueFaceMesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static float GetBoardWorldOffsetY()
        {
            return BoardCenterY;
        }
    }
}
