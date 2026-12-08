using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace FatFishStudent
{
    /// <summary>
    /// 运行时加载 VRM(glTF/GLB) 模型：网格、骨架、材质与贴图。
    /// 只用于本地显示，不做 VRM 物理/表情。
    /// </summary>
    public sealed class GltfModel
    {
        public Transform Root;
        public Transform[] Nodes;
        public string[] NodeNames;
        public readonly List<SkinnedMeshRenderer> Renderers = new List<SkinnedMeshRenderer>();
        public readonly List<SkinnedMeshRenderer> HandRenderers = new List<SkinnedMeshRenderer>();
        public readonly List<Mesh> Meshes = new List<Mesh>();
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<Texture2D> Textures = new List<Texture2D>();
        public readonly Dictionary<string, int> HumanBones = new Dictionary<string, int>();
        public int HeadNode = -1;
        public int HipsNode = -1;

        public Transform Bone(string humanoidBone)
        {
            int index;
            if (humanoidBone != null && HumanBones.TryGetValue(humanoidBone, out index) && index >= 0 && index < Nodes.Length)
            {
                return Nodes[index];
            }
            return null;
        }

        public Transform FindNode(string name)
        {
            if (NodeNames == null)
            {
                return null;
            }
            for (int i = 0; i < NodeNames.Length; i++)
            {
                if (NodeNames[i] == name && Nodes[i] != null)
                {
                    return Nodes[i];
                }
            }
            return null;
        }

        public float RestHeight
        {
            get
            {
                if (HeadNode < 0 || HipsNode < 0)
                {
                    return 1f;
                }
                float h = (Nodes[HeadNode].position - Nodes[HipsNode].position).magnitude;
                return h > 0.01f ? h : 1f;
            }
        }
    }

    public static class GltfLoader
    {
        /// <summary>优先使用的着色器（由调用方传入原版学生材质使用的着色器，保证一定可用）。</summary>
        public static Shader ShaderOverride;

        public static GltfModel Load(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 20 || file[0] != (byte)'g' || file[1] != (byte)'l' || file[2] != (byte)'T' || file[3] != (byte)'F')
            {
                throw new InvalidDataException("不是有效的 GLB 文件：" + path);
            }

            int jsonLen = BitConverter.ToInt32(file, 12);
            string json = Encoding.UTF8.GetString(file, 20, jsonLen);
            JObject doc = JObject.Parse(json);

            byte[] bin = Array.Empty<byte>();
            int binHeader = 20 + jsonLen;
            if (binHeader + 8 <= file.Length)
            {
                int binLen = BitConverter.ToInt32(file, binHeader);
                if (binLen > 0 && binHeader + 8 + binLen <= file.Length)
                {
                    bin = new byte[binLen];
                    Array.Copy(file, binHeader + 8, bin, 0, binLen);
                }
            }

            return Build(doc, bin);
        }

        private static GltfModel Build(JObject doc, byte[] bin)
        {
            var model = new GltfModel();
            JArray nodes = doc["nodes"] as JArray ?? new JArray();
            int count = nodes.Count;

            var rootGo = new GameObject("FatFishModel");
            model.Root = rootGo.transform;
            model.Nodes = new Transform[count];
            model.NodeNames = new string[count];

            for (int i = 0; i < count; i++)
            {
                JObject node = (JObject)nodes[i];
                string name = node.Value<string>("name") ?? ("node" + i);
                var go = new GameObject("n" + i + "_" + name);
                Transform tr = go.transform;
                tr.SetParent(model.Root, false);
                ApplyNodeTransform(tr, node);
                model.Nodes[i] = tr;
                model.NodeNames[i] = name;
            }

            for (int i = 0; i < count; i++)
            {
                JArray children = nodes[i]["children"] as JArray;
                if (children == null)
                {
                    continue;
                }
                foreach (JToken c in children)
                {
                    int ci = (int)c;
                    model.Nodes[ci].SetParent(model.Nodes[i], false);
                }
            }

            // 材质
            var materialCache = new Dictionary<int, Material>();
            JArray materials = doc["materials"] as JArray;
            var textures = new Texture2D[0];
            JArray imageDefs = doc["images"] as JArray;
            JArray textureDefs = doc["textures"] as JArray;
            var imageCache = new Texture2D[imageDefs != null ? imageDefs.Count : 0];
            if (textureDefs != null)
            {
                textures = new Texture2D[textureDefs.Count];
                for (int i = 0; i < textureDefs.Count; i++)
                {
                    JObject textureDef = textureDefs[i] as JObject;
                    if (textureDef == null || textureDef["source"] == null)
                    {
                        continue;
                    }
                    int source = (int)textureDef["source"];
                    if (source < 0 || source >= imageCache.Length)
                    {
                        continue;
                    }
                    if (imageCache[source] == null)
                    {
                        imageCache[source] = LoadImage(doc, bin, imageDefs[source] as JObject);
                    }
                    textures[i] = imageCache[source];
                    if (textures[i] != null)
                    {
                        model.Textures.Add(textures[i]);
                    }
                }
            }
            else if (imageDefs != null)
            {
                textures = new Texture2D[imageDefs.Count];
                for (int i = 0; i < imageDefs.Count; i++)
                {
                    textures[i] = LoadImage(doc, bin, imageDefs[i] as JObject);
                    if (textures[i] != null)
                    {
                        model.Textures.Add(textures[i]);
                    }
                }
            }

            // 先读人形骨骼，构建手部网格时需要知道哪些关节属于手/手指
            ReadHumanoid(doc, model);
            HashSet<int> handBoneNodes = CollectHandBoneNodes(model);

            JArray skins = doc["skins"] as JArray;
            JArray meshes = doc["meshes"] as JArray;
            if (meshes == null)
            {
                return model;
            }

            for (int nodeIndex = 0; nodeIndex < count; nodeIndex++)
            {
                JObject node = (JObject)nodes[nodeIndex];
                if (node["mesh"] == null)
                {
                    continue;
                }

                int meshIndex = (int)node["mesh"];
                JObject meshDef = (JObject)meshes[meshIndex];
                bool skinned = node["skin"] != null;
                Transform[] joints = null;
                bool[] handJoints = null;
                if (skinned)
                {
                    int skinIndex = (int)node["skin"];
                    JArray jointArray = skins[skinIndex]["joints"] as JArray;
                    joints = new Transform[jointArray.Count];
                    handJoints = new bool[jointArray.Count];
                    for (int j = 0; j < jointArray.Count; j++)
                    {
                        int jointNode = (int)jointArray[j];
                        joints[j] = model.Nodes[jointNode];
                        handJoints[j] = handBoneNodes.Contains(jointNode);
                    }
                }

                JArray primitives = meshDef["primitives"] as JArray;
                if (primitives == null)
                {
                    continue;
                }

                for (int p = 0; p < primitives.Count; p++)
                {
                    JObject prim = (JObject)primitives[p];
                    Mesh mesh = BuildPrimitive(doc, bin, prim, model);
                    if (mesh == null)
                    {
                        continue;
                    }

                    Material material = null;
                    if (prim["material"] != null)
                    {
                        int mi = (int)prim["material"];
                        if (!materialCache.TryGetValue(mi, out material))
                        {
                            material = BuildMaterial(materials != null && mi < materials.Count ? (JObject)materials[mi] : null, textures);
                            materialCache[mi] = material;
                            if (material != null)
                            {
                                model.Materials.Add(material);
                            }
                        }
                    }
                    if (material == null)
                    {
                        material = BuildMaterial(null, textures);
                        if (material != null)
                        {
                            model.Materials.Add(material);
                        }
                    }

                    model.Meshes.Add(mesh);

                    if (skinned)
                    {
                        var go = new GameObject("n" + nodeIndex + "_skin" + p);
                        go.transform.SetParent(model.Root, false);
                        SkinnedMeshRenderer smr = go.AddComponent<SkinnedMeshRenderer>();
                        smr.sharedMesh = mesh;
                        smr.bones = joints;
                        smr.rootBone = joints.Length > 0 ? joints[0] : model.Root;
                        smr.sharedMaterial = material;
                        smr.updateWhenOffscreen = true;
                        smr.shadowCastingMode = ShadowCastingMode.On;
                        smr.receiveShadows = true;
                        Matrix4x4[] bindposes = BuildBindposes(joints);
                        mesh.bindposes = bindposes;
                        model.Renderers.Add(smr);

                        // 额外拆一份只含手部三角形的网格，供本地玩家第一人称看到自己的手
                        Mesh handMesh = BuildHandMesh(mesh, handJoints);
                        if (handMesh != null)
                        {
                            var handGo = new GameObject("FatFishHand" + p);
                            handGo.transform.SetParent(model.Root, false);
                            SkinnedMeshRenderer hand = handGo.AddComponent<SkinnedMeshRenderer>();
                            hand.sharedMesh = handMesh;
                            hand.bones = joints;
                            hand.rootBone = smr.rootBone;
                            hand.sharedMaterial = material;
                            hand.updateWhenOffscreen = true;
                            hand.shadowCastingMode = ShadowCastingMode.Off;
                            hand.receiveShadows = true;
                            handMesh.bindposes = bindposes;
                            model.HandRenderers.Add(hand);
                        }
                    }
                    else
                    {
                        var go = new GameObject("n" + nodeIndex + "_static" + p);
                        go.transform.SetParent(model.Nodes[nodeIndex], false);
                        MeshFilter filter = go.AddComponent<MeshFilter>();
                        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                        filter.sharedMesh = mesh;
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.On;
                        renderer.receiveShadows = true;
                    }
                }
            }

            return model;
        }

        /// <summary>收集 VRM 人形骨架中所有手部和手指关节的节点索引。</summary>
        private static HashSet<int> CollectHandBoneNodes(GltfModel model)
        {
            var nodes = new HashSet<int>();
            foreach (KeyValuePair<string, int> pair in model.HumanBones)
            {
                if (IsHandBoneName(pair.Key))
                {
                    nodes.Add(pair.Value);
                }
            }
            return nodes;
        }

        private static bool IsHandBoneName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            if (name == "leftHand" || name == "rightHand")
            {
                return true;
            }
            if (!name.StartsWith("left", StringComparison.Ordinal) && !name.StartsWith("right", StringComparison.Ordinal))
            {
                return false;
            }
            return name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle")
                || name.Contains("Ring") || name.Contains("Little");
        }

        /// <summary>
        /// 从完整蒙皮网格里抽出手部三角形，生成一份独立的网格。
        /// 顶点骨骼索引与绑定矩阵保持不变，动画时和原模型完全同步。
        /// </summary>
        private static Mesh BuildHandMesh(Mesh source, bool[] handJoints)
        {
            if (source == null || handJoints == null)
            {
                return null;
            }
            BoneWeight[] weights = source.boneWeights;
            if (weights == null || weights.Length == 0)
            {
                return null;
            }
            int[] triangles = source.triangles;
            if (triangles == null || triangles.Length < 3)
            {
                return null;
            }

            var handScore = new float[weights.Length];
            bool anyHand = false;
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight bw = weights[i];
                float score = 0f;
                if (IsHandJoint(handJoints, bw.boneIndex0)) score += bw.weight0;
                if (IsHandJoint(handJoints, bw.boneIndex1)) score += bw.weight1;
                if (IsHandJoint(handJoints, bw.boneIndex2)) score += bw.weight2;
                if (IsHandJoint(handJoints, bw.boneIndex3)) score += bw.weight3;
                handScore[i] = score;
                if (score > 0.01f)
                {
                    anyHand = true;
                }
            }
            if (!anyHand)
            {
                return null;
            }

            var kept = new List<int>();
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t];
                int b = triangles[t + 1];
                int c = triangles[t + 2];
                if ((handScore[a] + handScore[b] + handScore[c]) < 1.5f)
                {
                    continue;
                }
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
            }
            if (kept.Count == 0)
            {
                return null;
            }

            var remap = new Dictionary<int, int>();
            var sourceIndices = new List<int>();
            var newTriangles = new int[kept.Count];
            for (int i = 0; i < kept.Count; i++)
            {
                int old = kept[i];
                if (!remap.TryGetValue(old, out int index))
                {
                    index = sourceIndices.Count;
                    remap[old] = index;
                    sourceIndices.Add(old);
                }
                newTriangles[i] = index;
            }

            Vector3[] srcVertices = source.vertices;
            Vector3[] srcNormals = source.normals;
            Vector2[] srcUv = source.uv;

            var vertices = new Vector3[sourceIndices.Count];
            var normals = srcNormals != null && srcNormals.Length == weights.Length ? new Vector3[sourceIndices.Count] : null;
            var uvs = srcUv != null && srcUv.Length == weights.Length ? new Vector2[sourceIndices.Count] : null;
            var newWeights = new BoneWeight[sourceIndices.Count];
            for (int i = 0; i < sourceIndices.Count; i++)
            {
                int old = sourceIndices[i];
                vertices[i] = srcVertices[old];
                if (normals != null)
                {
                    normals[i] = srcNormals[old];
                }
                if (uvs != null)
                {
                    uvs[i] = srcUv[old];
                }
                newWeights[i] = weights[old];
            }

            var mesh = new Mesh();
            mesh.name = "FatFishHandMesh";
            if (vertices.Length > 65535)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            if (normals != null)
            {
                mesh.SetNormals(normals);
            }
            if (uvs != null)
            {
                mesh.SetUVs(0, uvs);
            }
            mesh.boneWeights = newWeights;
            mesh.SetTriangles(newTriangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static bool IsHandJoint(bool[] handJoints, int jointIndex)
        {
            return jointIndex >= 0 && jointIndex < handJoints.Length && handJoints[jointIndex];
        }

        private static Matrix4x4[] BuildBindposes(Transform[] joints)
        {
            var bindposes = new Matrix4x4[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                bindposes[i] = joints[i] != null ? joints[i].worldToLocalMatrix : Matrix4x4.identity;
            }
            return bindposes;
        }

        private static void ReadHumanoid(JObject doc, GltfModel model)
        {
            JObject extensions = doc["extensions"] as JObject;
            if (extensions == null)
            {
                return;
            }

            JObject vrm = extensions["VRMC_vrm"] as JObject;
            if (vrm != null)
            {
                JObject bones = vrm["humanoid"]?["humanBones"] as JObject;
                if (bones != null)
                {
                    foreach (JProperty prop in bones.Properties())
                    {
                        if (prop.Value is JObject bone && bone["node"] != null)
                        {
                            model.HumanBones[prop.Name] = (int)bone["node"];
                        }
                    }
                }
                model.HeadNode = ReadBoneNode(model, "head");
                model.HipsNode = ReadBoneNode(model, "hips");
                return;
            }

            JObject legacy = extensions["VRM"] as JObject;
            if (legacy != null)
            {
                JArray bones = legacy["humanoid"]?["humanBones"] as JArray;
                if (bones != null)
                {
                    foreach (JToken b in bones)
                    {
                        string name = b.Value<string>("bone");
                        if (!string.IsNullOrEmpty(name) && b["node"] != null)
                        {
                            model.HumanBones[name] = (int)b["node"];
                        }
                    }
                }
                model.HeadNode = ReadBoneNode(model, "head");
                model.HipsNode = ReadBoneNode(model, "hips");
            }
        }

        private static int ReadBoneNode(GltfModel model, string name)
        {
            int index;
            return model.HumanBones.TryGetValue(name, out index) ? index : -1;
        }

        private static void ApplyNodeTransform(Transform tr, JObject node)
        {
            if (node["matrix"] is JArray matrix && matrix.Count == 16)
            {
                var m = Matrix4x4.identity;
                for (int c = 0; c < 4; c++)
                {
                    m.SetColumn(c, new Vector4(
                        (float)matrix[c * 4 + 0],
                        (float)matrix[c * 4 + 1],
                        (float)matrix[c * 4 + 2],
                        (float)matrix[c * 4 + 3]));
                }
                Matrix4x4 flip = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
                m = flip * m * flip;
                Vector3 pos = m.GetColumn(3);
                Vector3 scale = m.lossyScale;
                Quaternion rot = m.rotation;
                tr.localPosition = pos;
                tr.localRotation = rot;
                tr.localScale = scale;
                return;
            }

            float tx = 0f, ty = 0f, tz = 0f;
            float rx = 0f, ry = 0f, rz = 0f, rw = 1f;
            float sx = 1f, sy = 1f, sz = 1f;

            if (node["translation"] is JArray t && t.Count == 3)
            {
                tx = (float)t[0];
                ty = (float)t[1];
                tz = (float)t[2];
            }
            if (node["rotation"] is JArray r && r.Count == 4)
            {
                rx = (float)r[0];
                ry = (float)r[1];
                rz = (float)r[2];
                rw = (float)r[3];
            }
            if (node["scale"] is JArray s && s.Count == 3)
            {
                sx = (float)s[0];
                sy = (float)s[1];
                sz = (float)s[2];
            }

            tr.localPosition = new Vector3(-tx, ty, tz);
            tr.localRotation = new Quaternion(rx, -ry, -rz, rw);
            tr.localScale = new Vector3(sx, sy, sz);
        }

        private static Texture2D LoadImage(JObject doc, byte[] bin, JObject image)
        {
            if (image == null || image["bufferView"] == null)
            {
                return null;
            }
            JObject view = (JObject)((JArray)doc["bufferViews"])[(int)image["bufferView"]];
            int offset = view["byteOffset"] != null ? (int)view["byteOffset"] : 0;
            int length = (int)view["byteLength"];
            if (offset < 0 || length <= 0 || offset + length > bin.Length)
            {
                return null;
            }

            var bytes = new byte[length];
            Array.Copy(bin, offset, bytes, 0, length);

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!tex.LoadImage(bytes, markNonReadable: true))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.name = image.Value<string>("name") ?? "image";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Material BuildMaterial(JObject def, Texture2D[] textures)
        {
            // 用 Lit 哑光着色：有正常明暗关系，模型不会像 Unlit 那样整片发白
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
                shader = ShaderOverride;
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Texture");
            }

            var material = new Material(shader);
            string name = def != null ? def.Value<string>("name") : null;
            material.name = string.IsNullOrEmpty(name) ? "FatFishMaterial" : name;

            Color baseColor = Color.white;
            Texture2D baseMap = null;
            string alphaMode = "OPAQUE";
            bool doubleSided = false;

            if (def != null)
            {
                JObject pbr = def["pbrMetallicRoughness"] as JObject;
                if (pbr != null)
                {
                    JArray factor = pbr["baseColorFactor"] as JArray;
                    if (factor != null && factor.Count >= 4)
                    {
                        baseColor = new Color((float)factor[0], (float)factor[1], (float)factor[2], (float)factor[3]);
                    }
                    JObject texRef = pbr["baseColorTexture"] as JObject;
                    if (texRef != null && doc_has(textures, (int)texRef["index"]))
                    {
                        baseMap = textures[(int)texRef["index"]];
                    }
                }
                alphaMode = def.Value<string>("alphaMode") ?? "OPAQUE";
                doubleSided = def.Value<bool>("doubleSided");
            }

            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", baseMap);
            }
            else if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", baseMap);
            }
            // 贴图本身很浅，稍微压一点基色，避免强光下整片泛白
            Color tinted = new Color(baseColor.r * 0.9f, baseColor.g * 0.9f, baseColor.b * 0.9f, baseColor.a);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", tinted);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", tinted);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.05f);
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
            // URP Lit 通过关键字关闭高光和反射，保持哑光卡通观感
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (material.HasProperty("_Cull"))
            {
                material.SetFloat("_Cull", doubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            }
            if (material.HasProperty("_Cutoff"))
            {
                material.SetFloat("_Cutoff", 0.5f);
            }
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }

            bool transparent = alphaMode == "BLEND";
            if (transparent && material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
                material.SetFloat("_AlphaClip", 0f);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (alphaMode == "MASK" && material.HasProperty("_AlphaClip"))
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_AlphaClip", 1f);
            }

            return material;
        }

        private static bool doc_has(Texture2D[] textures, int index)
        {
            return textures != null && index >= 0 && index < textures.Length && textures[index] != null;
        }

        private static Mesh BuildPrimitive(JObject doc, byte[] bin, JObject prim, GltfModel model)
        {
            JObject attributes = prim["attributes"] as JObject;
            if (attributes == null || attributes["POSITION"] == null)
            {
                return null;
            }

            float[] positions = ReadFloats(doc, bin, (int)attributes["POSITION"]);
            int count = positions.Length / 3;
            if (count == 0)
            {
                return null;
            }

            var vertices = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(-positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
            }

            var normals = new Vector3[count];
            bool hasNormals = attributes["NORMAL"] != null;
            if (hasNormals)
            {
                float[] n = ReadFloats(doc, bin, (int)attributes["NORMAL"]);
                for (int i = 0; i < count; i++)
                {
                    normals[i] = new Vector3(-n[i * 3], n[i * 3 + 1], n[i * 3 + 2]);
                }
            }

            var uvs = new Vector2[count];
            if (attributes["TEXCOORD_0"] != null)
            {
                float[] uv = ReadFloats(doc, bin, (int)attributes["TEXCOORD_0"]);
                for (int i = 0; i < count; i++)
                {
                    uvs[i] = new Vector2(uv[i * 2], 1f - uv[i * 2 + 1]);
                }
            }

            int[] triangles;
            if (prim["indices"] != null)
            {
                triangles = ReadIndices(doc, bin, (int)prim["indices"]);
            }
            else
            {
                triangles = new int[count];
                for (int i = 0; i < count; i++)
                {
                    triangles[i] = i;
                }
            }
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int tmp = triangles[i + 1];
                triangles[i + 1] = triangles[i + 2];
                triangles[i + 2] = tmp;
            }

            var mesh = new Mesh();
            mesh.name = "FatFishMesh";
            if (count > 65535)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            if (hasNormals)
            {
                mesh.SetNormals(normals);
            }
            mesh.SetUVs(0, uvs);

            BoneWeight[] weights = null;
            if (attributes["JOINTS_0"] != null && attributes["WEIGHTS_0"] != null)
            {
                int[] joints = ReadIndices(doc, bin, (int)attributes["JOINTS_0"]);
                float[] w = ReadFloats(doc, bin, (int)attributes["WEIGHTS_0"]);
                weights = new BoneWeight[count];
                for (int i = 0; i < count; i++)
                {
                    BoneWeight bw = default(BoneWeight);
                    bw.boneIndex0 = joints[i * 4];
                    bw.boneIndex1 = joints[i * 4 + 1];
                    bw.boneIndex2 = joints[i * 4 + 2];
                    bw.boneIndex3 = joints[i * 4 + 3];
                    bw.weight0 = w[i * 4];
                    bw.weight1 = w[i * 4 + 1];
                    bw.weight2 = w[i * 4 + 2];
                    bw.weight3 = w[i * 4 + 3];
                    float sum = bw.weight0 + bw.weight1 + bw.weight2 + bw.weight3;
                    if (sum <= 0.0001f)
                    {
                        bw.boneIndex0 = 0;
                        bw.weight0 = 1f;
                    }
                    else if (Mathf.Abs(sum - 1f) > 0.001f)
                    {
                        bw.weight0 /= sum;
                        bw.weight1 /= sum;
                        bw.weight2 /= sum;
                        bw.weight3 /= sum;
                    }
                    weights[i] = bw;
                }
                mesh.boneWeights = weights;
            }

            mesh.SetTriangles(triangles, 0);
            if (!hasNormals)
            {
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static JObject Accessor(JObject doc, int index)
        {
            return (JObject)((JArray)doc["accessors"])[index];
        }

        private static JObject View(JObject doc, int index)
        {
            return (JObject)((JArray)doc["bufferViews"])[index];
        }

        private static int ComponentSize(int componentType)
        {
            switch (componentType)
            {
                case 5120:
                case 5121:
                    return 1;
                case 5122:
                case 5123:
                    return 2;
                case 5125:
                case 5126:
                    return 4;
                default:
                    return 1;
            }
        }

        private static int ComponentCount(string type)
        {
            switch (type)
            {
                case "SCALAR":
                    return 1;
                case "VEC2":
                    return 2;
                case "VEC3":
                    return 3;
                case "VEC4":
                    return 4;
                case "MAT2":
                    return 4;
                case "MAT3":
                    return 9;
                case "MAT4":
                    return 16;
                default:
                    return 1;
            }
        }

        private static float ReadComponent(byte[] bin, int offset, int componentType, bool normalized)
        {
            switch (componentType)
            {
                case 5120:
                    {
                        sbyte v = (sbyte)bin[offset];
                        return normalized ? Mathf.Max(v / 127f, -1f) : v;
                    }
                case 5121:
                    {
                        byte v = bin[offset];
                        return normalized ? v / 255f : v;
                    }
                case 5122:
                    {
                        short v = BitConverter.ToInt16(bin, offset);
                        return normalized ? Mathf.Max(v / 32767f, -1f) : v;
                    }
                case 5123:
                    {
                        ushort v = BitConverter.ToUInt16(bin, offset);
                        return normalized ? v / 65535f : v;
                    }
                case 5125:
                    return BitConverter.ToUInt32(bin, offset);
                case 5126:
                    return BitConverter.ToSingle(bin, offset);
                default:
                    return 0f;
            }
        }

        private static int[] ReadIndices(JObject doc, byte[] bin, int accessorIndex)
        {
            JObject accessor = Accessor(doc, accessorIndex);
            int count = (int)accessor["count"];
            int componentType = (int)accessor["componentType"];
            int compCount = ComponentCount(accessor.Value<string>("type") ?? "SCALAR");
            int compSize = ComponentSize(componentType);
            int stride = compCount * compSize;

            int viewIndex = accessor["bufferView"] != null ? (int)accessor["bufferView"] : -1;
            if (viewIndex < 0)
            {
                return new int[count * compCount];
            }

            JObject view = View(doc, viewIndex);
            int baseOffset = (view["byteOffset"] != null ? (int)view["byteOffset"] : 0) + (accessor["byteOffset"] != null ? (int)accessor["byteOffset"] : 0);
            int viewStride = view["byteStride"] != null ? (int)view["byteStride"] : 0;
            if (viewStride > 0)
            {
                stride = viewStride;
            }
            bool normalized = accessor["normalized"] != null && (bool)accessor["normalized"];

            int total = count * compCount;
            var result = new int[total];
            for (int i = 0; i < total; i++)
            {
                int element = i / compCount;
                int comp = i % compCount;
                int offset = baseOffset + element * stride + comp * compSize;
                result[i] = (int)ReadComponent(bin, offset, componentType, normalized);
            }
            return result;
        }

        private static float[] ReadFloats(JObject doc, byte[] bin, int accessorIndex)
        {
            JObject accessor = Accessor(doc, accessorIndex);
            int count = (int)accessor["count"];
            int componentType = (int)accessor["componentType"];
            int compCount = ComponentCount(accessor.Value<string>("type") ?? "SCALAR");
            int compSize = ComponentSize(componentType);
            int stride = compCount * compSize;

            int viewIndex = accessor["bufferView"] != null ? (int)accessor["bufferView"] : -1;
            if (viewIndex < 0)
            {
                return new float[count * compCount];
            }

            JObject view = View(doc, viewIndex);
            int baseOffset = (view["byteOffset"] != null ? (int)view["byteOffset"] : 0) + (accessor["byteOffset"] != null ? (int)accessor["byteOffset"] : 0);
            int viewStride = view["byteStride"] != null ? (int)view["byteStride"] : 0;
            if (viewStride > 0)
            {
                stride = viewStride;
            }
            bool normalized = accessor["normalized"] != null && (bool)accessor["normalized"];

            int total = count * compCount;
            var result = new float[total];
            for (int i = 0; i < total; i++)
            {
                int element = i / compCount;
                int comp = i % compCount;
                int offset = baseOffset + element * stride + comp * compSize;
                result[i] = ReadComponent(bin, offset, componentType, normalized);
            }
            return result;
        }
    }
}
