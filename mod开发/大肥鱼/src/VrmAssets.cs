using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FatFishStudent
{
    /// <summary>
    /// VRM 资源缓存：第一次解析后保存隐藏模板，后续按单位克隆（共享网格/材质/贴图）。
    /// </summary>
    public static class VrmAssets
    {
        private static string s_path;
        private static GltfModel s_template;
        private static bool s_failed;
        private static string s_error;

        public static string LastError => s_error;

        public static void Configure(string path)
        {
            if (s_path == path)
            {
                return;
            }
            s_path = path;
            s_template = null;
            s_failed = false;
            s_error = null;
        }

        public static GltfModel Acquire()
        {
            if (s_template == null && !s_failed)
            {
                LoadTemplate();
            }
            if (s_template == null)
            {
                return null;
            }
            return Clone(s_template);
        }

        private static void LoadTemplate()
        {
            s_error = null;
            if (string.IsNullOrEmpty(s_path) || !File.Exists(s_path))
            {
                s_failed = true;
                s_error = "找不到 VRM 文件：" + s_path;
                Debug.LogError("[大肥鱼] " + s_error);
                return;
            }
            try
            {
                s_template = GltfLoader.Load(s_path);
                s_template.Root.gameObject.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(s_template.Root.gameObject);
            }
            catch (Exception ex)
            {
                s_failed = true;
                s_error = ex.GetBaseException().Message;
                Debug.LogError("[大肥鱼] VRM 加载失败：" + ex);
            }
        }

        private static GltfModel Clone(GltfModel template)
        {
            GameObject clone = UnityEngine.Object.Instantiate(template.Root.gameObject);
            clone.name = "FatFishModel";
            clone.SetActive(true);

            var byName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
            {
                byName[t.name] = t;
            }

            var model = new GltfModel();
            model.Root = clone.transform;
            model.NodeNames = template.NodeNames;
            model.Nodes = new Transform[template.Nodes.Length];
            for (int i = 0; i < template.Nodes.Length; i++)
            {
                Transform t;
                if (template.Nodes[i] != null && byName.TryGetValue(template.Nodes[i].name, out t))
                {
                    model.Nodes[i] = t;
                }
            }
            foreach (KeyValuePair<string, int> pair in template.HumanBones)
            {
                model.HumanBones[pair.Key] = pair.Value;
            }
            model.HeadNode = template.HeadNode;
            model.HipsNode = template.HipsNode;
            return model;
        }
    }
}
