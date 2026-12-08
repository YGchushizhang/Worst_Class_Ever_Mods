using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PenguinStudent;

/// <summary>判定某个单位当前是否呈现为凑企鹅形象。</summary>
public static class PenguinAppearance
{
    public static bool IsPenguin(Unit unit)
    {
        if (unit == null || !unit.IsStudent)
        {
            return false;
        }
        cfg.Unit table = unit.UnitTable;
        if (table == null)
        {
            return false;
        }
        // 201 = 玩家学生（只有主动切换才是企鹅）；202 = NPC 学生（按确定性哈希）
        if (table.SubType == 201)
        {
            return PenguinSync.Resolve(unit.UID);
        }
        if (table.SubType == 202)
        {
            return PenguinConfig.IsPenguinUid(unit.UID);
        }
        return false;
    }
}

/// <summary>
/// 凑企鹅音效播放器：所有音效走同一个 AudioSource，任意音效播放期间丢弃新触发，保证不重叠。
/// 各个触发点都在每台客户端本地执行，因此所有玩家听到的内容与时机一致。
/// </summary>
public sealed class PenguinAudio : MonoBehaviour
{
    private const string Hit1 = "受击.wav";
    private const string Hit2 = "受击2.wav";
    private const string Hit3 = "hey.wav";
    private const string PillarSound = "咕咕嘎嘎.wav";
    private const string StudentWinSound = "爱音糖笑.wav";
    private const string TeacherWinSound = "凑企鹅糖哭.wav";
    private const string ExpressionSound = "营销号小曲.wav";

    private static readonly string[] AllSounds =
    {
        Hit1, Hit2, Hit3, PillarSound, StudentWinSound, TeacherWinSound, ExpressionSound
    };

    private static string sDirectory;
    private static PenguinAudio sInstance;

    private readonly Dictionary<string, AudioClip> mClips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
    private AudioSource mSource;

    public static void SetDirectory(string directory)
    {
        sDirectory = directory;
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
            Debug.LogWarning("[凑企鹅] 音效目录不存在：" + sDirectory);
            yield break;
        }
        int loaded = 0;
        for (int i = 0; i < AllSounds.Length; i++)
        {
            string path = Path.Combine(sDirectory, AllSounds[i]);
            if (!File.Exists(path))
            {
                Debug.LogWarning("[凑企鹅] 缺少音效文件：" + path);
                continue;
            }
            yield return LoadClip(path);
            if (mClips.ContainsKey(AllSounds[i]))
            {
                loaded++;
            }
        }
        Debug.Log("[凑企鹅] 音效加载完成：" + loaded + "/" + AllSounds.Length);
    }

    private IEnumerator LoadClip(string path)
    {
        string url = new Uri(path).AbsoluteUri;
        using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV);
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning("[凑企鹅] 音效加载失败：" + path + "，" + request.error);
            yield break;
        }
        AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
        if (clip != null)
        {
            mClips[Path.GetFileName(path)] = clip;
        }
    }

    private void Play(string name)
    {
        if (mSource == null || mSource.isPlaying)
        {
            return;
        }
        if (!mClips.TryGetValue(name, out AudioClip clip) || clip == null)
        {
            return;
        }
        mSource.clip = clip;
        mSource.Play();
    }

    private void PlayRandomHit()
    {
        if (mSource != null && mSource.isPlaying)
        {
            return;
        }
        string[] pool = { Hit1, Hit2, Hit3 };
        Play(pool[UnityEngine.Random.Range(0, pool.Length)]);
    }

    private static bool AnyPenguinPlayerStudent()
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return false;
        }
        List<Unit> players = MonoSingletonT<UnitManager>.Instance.playerList;
        if (players == null)
        {
            return false;
        }
        for (int i = 0; i < players.Count; i++)
        {
            Unit player = players[i];
            if (player != null && player.isPlayer && player.IsStudent && PenguinAppearance.IsPenguin(player))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>凑企鹅被攻击（眩晕）时，随机播放三种受击音效之一。</summary>
    public static void HandleHit(Unit unit)
    {
        if (sInstance == null || !PenguinAppearance.IsPenguin(unit))
        {
            return;
        }
        sInstance.PlayRandomHit();
    }

    /// <summary>凑企鹅被绑上罚站柱子时播放。</summary>
    public static void HandlePillar(Unit unit)
    {
        if (sInstance == null || !PenguinAppearance.IsPenguin(unit))
        {
            return;
        }
        sInstance.Play(PillarSound);
    }

    /// <summary>凑企鹅通过表情轮盘做表情时播放。</summary>
    public static void HandleExpression(Unit unit)
    {
        if (sInstance == null || !PenguinAppearance.IsPenguin(unit))
        {
            return;
        }
        sInstance.Play(ExpressionSound);
    }

    /// <summary>课堂结束时，学生玩家中存在凑企鹅形象才播放对应胜负音效。</summary>
    public static void HandleClassEnd(bool teacherWin)
    {
        if (sInstance == null || !AnyPenguinPlayerStudent())
        {
            return;
        }
        sInstance.Play(teacherWin ? TeacherWinSound : StudentWinSound);
    }
}
