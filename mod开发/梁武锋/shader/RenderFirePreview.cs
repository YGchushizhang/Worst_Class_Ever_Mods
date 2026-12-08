using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>用打包进 AssetBundle 的同一个 Shader 离屏渲染预览图，验证材质效果。</summary>
public static class RenderFirePreview
{
    public static void Render()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/WuFengFire/WuFengFirePreview.shader");
        Texture2D flame = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/WuFengFire/flame.png");
        if (shader == null || flame == null)
        {
            Debug.LogError("[WuFeng] preview assets missing");
            EditorApplication.Exit(1);
            return;
        }
        flame.wrapMode = TextureWrapMode.Repeat;
        Debug.Log("[WuFeng] shader=" + shader.name + " passes=" + shader.passCount + " tex=" + flame.width + "x" + flame.height);

        var camGo = new GameObject("PreviewCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.3f, 0.3f, 0.32f, 1f);
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 20f;
        camGo.transform.position = new Vector3(0f, 0f, -3.2f);
        camGo.transform.LookAt(Vector3.zero);

        var go = new GameObject("FireOrb");
        go.AddComponent<MeshFilter>().sharedMesh = BuildSphere();
        var mr = go.AddComponent<MeshRenderer>();

        // 1) 正式材质（与原版 ×2+1 一致）
        var mat = new Material(shader);
        mat.SetTexture("_MainTex", flame);
        mat.SetColor("_Color", new Color(0.35f, 0.95f, 0.85f, 1f));
        mat.SetFloat("_Intensity", 1.6f);
        mat.SetFloat("_UvScale", 2f);
        mat.SetFloat("_UvOffset", 1f);
        mr.sharedMaterial = mat;
        Shoot(cam, "D:/G/fire_preview.png");

        // 2) 单张火焰覆盖可见面（Alpha 混合，和 blend 的发光+黑块一致）
        mat.SetFloat("_UvScale", 0.5f);
        mat.SetFloat("_UvOffset", 0.5f);
        Shoot(cam, "D:/G/fire_single.png");

        // 3) 折中：2×2 平铺
        mat.SetFloat("_UvScale", 1f);
        mat.SetFloat("_UvOffset", 0.5f);
        Shoot(cam, "D:/G/fire_mid.png");

        // 4) 内置 Unlit/Texture + 网格 UV：验证贴图和网格
        var unlit = new Material(Shader.Find("Unlit/Texture"));
        unlit.SetTexture("_MainTex", flame);
        mr.sharedMaterial = unlit;
        Shoot(cam, "D:/G/fire_uv.png");

        // 5) 直接用 blend 烘焙出来的帧渲染，确认形变动画
        string binPath = "D:/G/fire_orb.bin";
        if (System.IO.File.Exists(binPath))
        {
            var bakedMat = new Material(shader);
            bakedMat.SetTexture("_MainTex", flame);
            bakedMat.SetColor("_Color", new Color(0.35f, 0.95f, 0.85f, 1f));
            bakedMat.SetFloat("_Intensity", 1.6f);
            bakedMat.SetFloat("_UvScale", 0.5f);
            bakedMat.SetFloat("_UvOffset", 0.5f);
            mr.sharedMaterial = bakedMat;
            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = LoadBakedFrame(binPath, 0);
            Shoot(cam, "D:/G/fire_frame0.png");
            filter.sharedMesh = LoadBakedFrame(binPath, 20);
            Shoot(cam, "D:/G/fire_frame20.png");
        }

        // 6) 人物底座的身体火焰
        string bodyPath = "D:/G/fire_body.bin";
        if (System.IO.File.Exists(bodyPath))
        {
            go.SetActive(false);
            var bodyGo = new GameObject("BodyFire");
            bodyGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var bodyFilter = bodyGo.AddComponent<MeshFilter>();
            var bodyRenderer = bodyGo.AddComponent<MeshRenderer>();
            var bodyMat = new Material(shader);
            bodyMat.SetTexture("_MainTex", flame);
            bodyMat.SetColor("_Color", new Color(0.35f, 0.95f, 0.85f, 1f));
            bodyMat.SetFloat("_Intensity", 1.6f);
            bodyMat.SetFloat("_UvScale", 0.5f);
            bodyMat.SetFloat("_UvOffset", 0.5f);
            bodyRenderer.sharedMaterial = bodyMat;
            bodyFilter.sharedMesh = LoadBakedFrame(bodyPath, 0);
            camGo.transform.position = new Vector3(0f, 0.9f, -3.4f);
            camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));
            Shoot(cam, "D:/G/fire_body0.png");
            bodyFilter.sharedMesh = LoadBakedFrame(bodyPath, 20);
            Shoot(cam, "D:/G/fire_body20.png");

            // 手部位置标记
            string handsPath = "D:/G/fire_hands.bin";
            if (System.IO.File.Exists(handsPath))
            {
                byte[] handRaw = File.ReadAllBytes(handsPath);
                var right = new Vector3(
                    System.BitConverter.ToSingle(handRaw, 4),
                    System.BitConverter.ToSingle(handRaw, 8),
                    System.BitConverter.ToSingle(handRaw, 12));
                var left = new Vector3(
                    System.BitConverter.ToSingle(handRaw, 16),
                    System.BitConverter.ToSingle(handRaw, 20),
                    System.BitConverter.ToSingle(handRaw, 24));
                var markerR = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                markerR.transform.SetParent(bodyGo.transform, false);
                markerR.transform.localPosition = right;
                markerR.transform.localScale = Vector3.one * 0.08f;
                var markerL = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                markerL.transform.SetParent(bodyGo.transform, false);
                markerL.transform.localPosition = left;
                markerL.transform.localScale = Vector3.one * 0.08f;
                Shoot(cam, "D:/G/fire_hands_check.png");
            }

            // 身体部位火球锚点标记
            string anchorsPath = "D:/G/fire_anchors.bin";
            if (System.IO.File.Exists(anchorsPath))
            {
                byte[] raw = File.ReadAllBytes(anchorsPath);
                int count = System.BitConverter.ToInt32(raw, 4);
                int offset = 8;
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector3(
                        System.BitConverter.ToSingle(raw, offset),
                        System.BitConverter.ToSingle(raw, offset + 4),
                        System.BitConverter.ToSingle(raw, offset + 8));
                    offset += 12;
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    marker.transform.SetParent(bodyGo.transform, false);
                    marker.transform.localPosition = p;
                    marker.transform.localScale = Vector3.one * 0.07f;
                }
                Shoot(cam, "D:/G/fire_anchors_check.png");
            }
        }

        Debug.Log("[WuFeng] preview written");
    }

    private static Mesh LoadBakedFrame(string path, int wanted)
    {
        byte[] raw = File.ReadAllBytes(path);
        int offset = 4;
        int frameCount = System.BitConverter.ToInt32(raw, offset); offset += 4;
        int fps = System.BitConverter.ToInt32(raw, offset); offset += 4;
        Mesh result = null;
        for (int f = 0; f < frameCount; f++)
        {
            int vertCount = System.BitConverter.ToInt32(raw, offset); offset += 4;
            int indexCount = System.BitConverter.ToInt32(raw, offset); offset += 4;
            var verts = new Vector3[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                verts[i] = new Vector3(
                    System.BitConverter.ToSingle(raw, offset),
                    System.BitConverter.ToSingle(raw, offset + 4),
                    System.BitConverter.ToSingle(raw, offset + 8));
                offset += 12;
            }
            var normals = new Vector3[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                normals[i] = new Vector3(
                    System.BitConverter.ToSingle(raw, offset),
                    System.BitConverter.ToSingle(raw, offset + 4),
                    System.BitConverter.ToSingle(raw, offset + 8));
                offset += 12;
            }
            var tris = new int[indexCount];
            System.Buffer.BlockCopy(raw, offset, tris, 0, indexCount * 4);
            offset += indexCount * 4;
            if (f == wanted)
            {
                result = new Mesh();
                result.vertices = verts;
                result.normals = normals;
                result.triangles = tris;
                result.RecalculateBounds();
            }
        }
        Debug.Log("[WuFeng] baked frame " + wanted + " verts=" + (result != null ? result.vertexCount : 0) + " fps=" + fps);
        return result;
    }

    private static void Shoot(Camera cam, string path)
    {
        var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var shot = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        shot.ReadPixels(new Rect(0f, 0f, 512f, 512f), 0, 0);
        shot.Apply();
        File.WriteAllBytes(path, shot.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
    }

    private static Mesh BuildSphere()
    {
        const int seg = 20;
        const int rings = 12;
        int count = (seg + 1) * (rings + 1);
        var verts = new Vector3[count];
        var normals = new Vector3[count];
        var uvs = new Vector2[count];
        int vi = 0;
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings;
            float theta = v * Mathf.PI;
            float sinT = Mathf.Sin(theta);
            float cosT = Mathf.Cos(theta);
            for (int s = 0; s <= seg; s++)
            {
                float u = s / (float)seg;
                float phi = u * Mathf.PI * 2f;
                var n = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));
                // 模拟 blend 里球体的置换：大块噪声起伏
                float lump = Mathf.Sin(n.x * 2.2f + 1.3f) * Mathf.Sin(n.y * 2.4f + 2.1f) * Mathf.Sin(n.z * 2.6f + 0.7f);
                float lump2 = Mathf.Sin(n.x * 4.7f + 3.1f) * Mathf.Sin(n.y * 5.3f + 0.9f) * Mathf.Sin(n.z * 4.1f + 2.7f);
                float scale = 1f + 0.28f * lump + 0.1f * lump2;
                verts[vi] = n * scale;
                normals[vi] = n;
                uvs[vi] = new Vector2(u, 1f - v);
                vi++;
            }
        }
        var tris = new int[seg * rings * 6];
        int ti = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < seg; s++)
            {
                int i0 = r * (seg + 1) + s;
                int i1 = i0 + 1;
                int i2 = i0 + (seg + 1);
                int i3 = i2 + 1;
                tris[ti++] = i0;
                tris[ti++] = i2;
                tris[ti++] = i1;
                tris[ti++] = i1;
                tris[ti++] = i2;
                tris[ti++] = i3;
            }
        }
        var mesh = new Mesh();
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
