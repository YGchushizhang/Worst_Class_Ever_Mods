using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NailongTeacher;

/// <summary>加载 nailong.vrm 模板并按需克隆实例。</summary>
public static class VrmAssets
{
    private static string s_path;

    private static GltfModel s_template;

    private static bool s_failed;

    private static string s_error;

    private static List<NailongClip> s_clips;

    private static bool s_clipsLoaded;

    /// <summary>vrm 内嵌的动画片段（立正/走路），整个进程只解析一次。</summary>
    public static List<NailongClip> Clips
    {
        get
        {
            if (!s_clipsLoaded && !string.IsNullOrEmpty(s_path))
            {
                s_clipsLoaded = true;
                try
                {
                    s_clips = NailongClip.LoadClips(s_path);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[奶龙] 动画解析失败：" + ex);
                    s_clips = new List<NailongClip>();
                }
                List<string> names = s_clips.ConvertAll(c => c.Name + "(" + c.Duration.ToString("F2") + "s)");
                Debug.Log("[奶龙] 动画片段：" + s_clips.Count + " 个 -> " + string.Join(", ", names));
            }
            return s_clips;
        }
    }

    public static string LastError => s_error;

    public static void Configure(string path)
    {
        if (s_path != path)
        {
            s_path = path;
            s_template = null;
            s_failed = false;
            s_error = null;
        }
    }

    public static GltfModel Acquire()
    {
        if (s_template == null && !s_failed)
        {
            LoadTemplate();
        }
        return s_template == null ? null : Clone(s_template);
    }

    private static void LoadTemplate()
    {
        s_error = null;
        if (string.IsNullOrEmpty(s_path) || !File.Exists(s_path))
        {
            s_failed = true;
            s_error = "找不到 VRM 文件：" + s_path;
            Debug.LogError("[奶龙] " + s_error);
            return;
        }
        try
        {
            s_template = GltfLoader.Load(s_path);
            s_template.Root.gameObject.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(s_template.Root.gameObject);
            Debug.Log("[奶龙] 模型加载成功：" + s_path + "，humanoid 骨骼 " + s_template.HumanBones.Count + " 根");
        }
        catch (Exception ex)
        {
            s_failed = true;
            s_error = ex.GetBaseException().Message;
            Debug.LogError("[奶龙] VRM 加载失败：" + ex);
        }
    }

    private static GltfModel Clone(GltfModel template)
    {
        GameObject clone = UnityEngine.Object.Instantiate(template.Root.gameObject);
        clone.name = "NailongModel";
        clone.SetActive(true);
        Dictionary<string, Transform> byName = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (Transform child in clone.GetComponentsInChildren<Transform>(true))
        {
            byName[child.name] = child;
        }
        GltfModel model = new GltfModel
        {
            Root = clone.transform,
            NodeNames = template.NodeNames,
            HeadNode = template.HeadNode,
            HipsNode = template.HipsNode
        };
        model.Nodes = new Transform[template.Nodes.Length];
        for (int i = 0; i < template.Nodes.Length; i++)
        {
            if (template.Nodes[i] != null && byName.TryGetValue(template.Nodes[i].name, out Transform found))
            {
                model.Nodes[i] = found;
            }
        }
        foreach (KeyValuePair<string, int> pair in template.HumanBones)
        {
            model.HumanBones[pair.Key] = pair.Value;
        }
        return model;
    }
}
