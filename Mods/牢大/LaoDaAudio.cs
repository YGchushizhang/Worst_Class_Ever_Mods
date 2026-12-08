using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace LaoDa;

/// <summary>牢大音效类型（会随网络消息同步给所有玩家）。</summary>
internal enum LaoDaSoundKind : byte
{
    Laugh = 0,
    Dash = 1,
    Stunned = 2
}

/// <summary>牢大水音效：获得能力、冲刺、能力期间被老师打晕的台词。</summary>
internal sealed class LaoDaAudio : MonoBehaviour
{
    private const string LaughFile = "牢大笑.wav";

    private const string DashFile = "man！.wav";

    private const string StunnedFile = "what can i say.wav";

    private static readonly string[] AllSounds = { LaughFile, DashFile, StunnedFile };

    private static string sDirectory;

    private static LaoDaAudio sInstance;

    private readonly Dictionary<string, AudioClip> mClips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);

    private AudioSource mSource;

    public static void SetDirectory(string directory)
    {
        sDirectory = directory;
    }

    /// <summary>本机触发音效：当前没有音效在播才播放并返回 true；已在播放则丢弃并返回 false，保证同一时间只有一个。</summary>
    public static bool TryPlayLocal(LaoDaSoundKind kind)
    {
        if (sInstance == null)
        {
            return false;
        }
        string file = ResolveFile(kind);
        return file != null && sInstance.TryPlay(file);
    }

    /// <summary>收到网络同步的音效：强制播放（必要时打断当前音效），保证所有玩家听到相同的内容与顺序。</summary>
    public static void PlayFromNetwork(LaoDaSoundKind kind)
    {
        if (sInstance == null)
        {
            return;
        }
        string file = ResolveFile(kind);
        if (file != null)
        {
            sInstance.PlayForced(file);
        }
    }

    private static string ResolveFile(LaoDaSoundKind kind)
    {
        switch (kind)
        {
            case LaoDaSoundKind.Laugh:
                return LaughFile;
            case LaoDaSoundKind.Dash:
                return DashFile;
            case LaoDaSoundKind.Stunned:
                return StunnedFile;
            default:
                return null;
        }
    }

    private void Awake()
    {
        sInstance = this;
        mSource = gameObject.AddComponent<AudioSource>();
        mSource.playOnAwake = false;
        mSource.loop = false;
        mSource.spatialBlend = 0f;
        mSource.volume = 1f;
        StartCoroutine(LoadAll());
    }

    private IEnumerator LoadAll()
    {
        if (string.IsNullOrEmpty(sDirectory) || !Directory.Exists(sDirectory))
        {
            ModEntry.Log("音效目录不存在：" + sDirectory);
            yield break;
        }
        int loaded = 0;
        for (int i = 0; i < AllSounds.Length; i++)
        {
            string path = Path.Combine(sDirectory, AllSounds[i]);
            if (!File.Exists(path))
            {
                ModEntry.Log("缺少音效文件：" + path);
                continue;
            }
            yield return LoadClip(path, AllSounds[i]);
            if (mClips.ContainsKey(AllSounds[i]))
            {
                loaded++;
            }
        }
        ModEntry.Log($"音效加载完成：{loaded}/{AllSounds.Length}");
    }

    /// <summary>这两个音频实际是 MP3 编码（只是扩展名叫 .wav），先按 MPEG 解码，失败再按 WAV 兜底。</summary>
    private IEnumerator LoadClip(string path, string name)
    {
        AudioClip clip = null;
        yield return LoadFrom(path, AudioType.MPEG, result => clip = result);
        if (clip == null)
        {
            yield return LoadFrom(path, AudioType.WAV, result => clip = result);
        }
        if (clip != null)
        {
            mClips[name] = clip;
        }
    }

    private IEnumerator LoadFrom(string path, AudioType audioType, Action<AudioClip> onLoaded)
    {
        string url = new Uri(path).AbsoluteUri;
        using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(url, audioType);
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            yield break;
        }
        onLoaded(DownloadHandlerAudioClip.GetContent(request));
    }

    /// <summary>本地触发用：同一时间只播放一个牢大音效，已有音效在播时丢弃。</summary>
    private bool TryPlay(string name)
    {
        if (mSource == null || mSource.isPlaying)
        {
            return false;
        }
        if (!mClips.TryGetValue(name, out AudioClip clip) || clip == null)
        {
            return false;
        }
        mSource.clip = clip;
        mSource.Play();
        return true;
    }

    /// <summary>网络同步用：直接播放，保证各端听到的是同一串音效事件。</summary>
    private void PlayForced(string name)
    {
        if (mSource == null)
        {
            return;
        }
        if (!mClips.TryGetValue(name, out AudioClip clip) || clip == null)
        {
            return;
        }
        mSource.Stop();
        mSource.clip = clip;
        mSource.Play();
    }
}
