using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace WeatherBroadcast;

public sealed class WeatherHost : MonoBehaviour
{
    private sealed class PlayingEntry
    {
        public AudioSource Source;

        public string File;
    }

    public static WeatherHost Instance { get; private set; }

    private readonly List<string> fileNames = new List<string>();

    private readonly Dictionary<string, AudioClip> clipByName = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<PlaygroundBroadcastComponent, PlayingEntry> playing = new Dictionary<PlaygroundBroadcastComponent, PlayingEntry>();

    private static readonly string[] extensions = { "*.mp3", "*.ogg", "*.wav" };

    /// <summary>天气音乐的最大响度（dB）。超过则按此上限衰减，避免盖过游戏原声。</summary>
    private const float MaxVolumeDb = -10f;

    /// <summary>游戏每局会重建 NetworkClient，Handler 注册随旧实例丢失；需要在每次客户端激活时重新注册，否则收到房主的天气音乐消息会被 Mirror 判为未知消息而踢出。</summary>
    private bool handlerRegistered;

    private void Awake()
    {
        Instance = this;
        StartCoroutine(LoadClips());
    }

    private void Update()
    {
        bool clientActive = Mirror.NetworkClient.active;
        if (clientActive && !handlerRegistered)
        {
            WeatherMusicSyncMessage.Register();
            handlerRegistered = true;
            Debug.Log("[WeatherBroadcast] 本局网络客户端已激活，重新注册天气音乐消息 Handler");
        }
        else if (!clientActive && handlerRegistered)
        {
            handlerRegistered = false;
        }

        List<PlaygroundBroadcastComponent> dead = null;
        foreach (KeyValuePair<PlaygroundBroadcastComponent, PlayingEntry> pair in playing)
        {
            if (pair.Value == null || pair.Value.Source == null || pair.Key == null)
            {
                (dead ?? (dead = new List<PlaygroundBroadcastComponent>())).Add(pair.Key);
            }
        }
        if (dead != null)
        {
            foreach (PlaygroundBroadcastComponent key in dead)
            {
                playing.Remove(key);
            }
        }
    }

    private IEnumerator LoadClips()
    {
        string folder = ModEntry.GetMusicFolder();
        if (!Directory.Exists(folder))
        {
            Debug.LogWarning("[WeatherBroadcast] 音乐文件夹不存在：" + folder);
            yield break;
        }
        List<string> files = new List<string>();
        foreach (string pattern in extensions)
        {
            files.AddRange(Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly));
        }
        if (files.Count == 0)
        {
            Debug.LogWarning("[WeatherBroadcast] 音乐文件夹里没有音频文件：" + folder);
            yield break;
        }
        foreach (string file in files)
        {
            yield return LoadClip(file);
        }
        fileNames.Sort(StringComparer.Ordinal);
        Debug.Log($"[WeatherBroadcast] 已加载 {clipByName.Count}/{files.Count} 首天气音乐：{string.Join(", ", fileNames)}");
    }

    private IEnumerator LoadClip(string path)
    {
        string url = new Uri(path).AbsoluteUri;
        AudioType type = path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? AudioType.OGGVORBIS
            : path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? AudioType.WAV
            : AudioType.MPEG;
        using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(url, type);
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning("[WeatherBroadcast] 加载失败：" + path + "，" + request.error);
            yield break;
        }
        AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
        if (clip != null)
        {
            string name = Path.GetFileName(path);
            clipByName[name] = clip;
            fileNames.Add(name);
        }
    }

    /// <summary>已加载的天气音乐数量（等概率池）。</summary>
    public int SongCount => fileNames.Count;

    public string GetSongByIndex(int index)
    {
        return index >= 0 && index < fileNames.Count ? fileNames[index] : null;
    }

    /// <summary>歌名在等概率池中的下标，不存在时返回 -1。</summary>
    public int IndexOfSong(string file)
    {
        return fileNames.IndexOf(file);
    }

    /// <summary>播放指定歌名的天气音乐（房主替换与客户端同步共用），并停掉本机正在播的原曲 FMOD 实例。</summary>
    public bool PlaySong(PlaygroundBroadcastComponent pillar, string file)
    {
        if (pillar == null || pillar.owner == null || !clipByName.TryGetValue(file, out AudioClip clip))
        {
            return false;
        }
        if (pillar.CurrentMusic != AudioEvents.None && MonoSingletonT<AudioManager>.IsSingletonActive())
        {
            MonoSingletonT<AudioManager>.Instance.StopAudio(pillar.CurrentMusic, pillar.owner.UID);
        }
        PlayClip(pillar, file, clip);
        return true;
    }

    /// <summary>客户端：收到房主广播后调用（内部会等本机收到对应切歌状态再替换）。</summary>
    internal void OnServerMusicSync(WeatherMusicSyncMessage message)
    {
        StartCoroutine(SyncCo(message));
    }

    private IEnumerator SyncCo(WeatherMusicSyncMessage message)
    {
        float deadline = Time.unscaledTime + 5f;
        PlaygroundBroadcastComponent pillar = null;
        while (Time.unscaledTime < deadline)
        {
            Unit unit = MonoSingletonT<UnitManager>.IsSingletonActive()
                ? MonoSingletonT<UnitManager>.Instance.GetUnitByUID(message.pillarUID)
                : null;
            pillar = unit?.GetComponent<PlaygroundBroadcastComponent>();
            if (pillar != null && pillar.owner != null && (uint)BroadcastRefs.VersionField.GetValue(pillar) >= message.version)
            {
                break;
            }
            yield return null;
        }
        if (pillar == null || pillar.owner == null)
        {
            yield break;
        }
        if (PlaySong(pillar, message.fileName))
        {
            Debug.Log("[WeatherBroadcast] 同步播放：" + message.fileName);
        }
        else
        {
            Debug.LogWarning("[WeatherBroadcast] 本机没有这首歌，继续播放原曲：" + message.fileName);
        }
    }

    /// <summary>房主当前是否在广播柱上播天气音乐，正在播则返回歌名（供后加入的玩家查询）。</summary>
    public string GetCurrentFile(PlaygroundBroadcastComponent pillar)
    {
        if (pillar == null || !playing.TryGetValue(pillar, out PlayingEntry entry) || entry == null || entry.Source == null)
        {
            return null;
        }
        return entry.File;
    }

    private void PlayClip(PlaygroundBroadcastComponent pillar, string file, AudioClip clip)
    {
        StopSource(pillar);
        GameObject gameObject = new GameObject("WeatherBroadcast_Audio");
        gameObject.transform.position = pillar.owner.Position;
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        // 统一响度上限：无论配置多少，天气音乐最大不超过 -8 dB，保证能听清又不吵闹
        float maxLinear = Mathf.Pow(10f, MaxVolumeDb / 20f);
        source.volume = Mathf.Min(Mathf.Clamp01(ModEntry.Config.volume), maxLinear);
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 10f;
        source.maxDistance = 80f;
        source.loop = true;
        source.Play();
        playing[pillar] = new PlayingEntry { Source = source, File = file };
    }

    public void StopSource(PlaygroundBroadcastComponent pillar)
    {
        if (pillar == null)
        {
            return;
        }
        if (playing.TryGetValue(pillar, out PlayingEntry entry) && entry != null && entry.Source != null)
        {
            entry.Source.Stop();
            Destroy(entry.Source.gameObject);
        }
        playing.Remove(pillar);
    }
}
