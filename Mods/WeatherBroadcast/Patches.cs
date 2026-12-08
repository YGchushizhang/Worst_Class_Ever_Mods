using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Mirror;
using UnityEngine;

namespace WeatherBroadcast;

internal static class BroadcastRefs
{
    public static readonly FieldInfo MusicInstanceField = AccessTools.Field(typeof(PlaygroundBroadcastComponent), "musicInstance");

    public static readonly FieldInfo VersionField = AccessTools.Field(typeof(PlaygroundBroadcastComponent), "version");

    /// <summary>全局共享的随机数发生器（仅主线程使用），保证每首歌被选中概率相同。</summary>
    internal static class SharedRandom
    {
        internal static readonly System.Random Value = new System.Random();
    }
}

/// <summary>
/// 广播换歌的同步逻辑：房主（权威端）每次广播真正启动新曲目（广播开始 / 有人切歌 / 重置）时按概率替换，
/// 并把歌名广播给所有装了本 mod 的客户端；客户端只听房主的广播，不做本地判定。
/// 原曲逻辑与游戏联机同步完全不受影响。
/// </summary>
[HarmonyPatch(typeof(PlaygroundBroadcastComponent), "PlayCurrentMusic")]
internal static class PlayCurrentMusicPatch
{
    private static AudioEvents previousMusic;

    private static bool previousInstanceValid;

    private static readonly Dictionary<ulong, string> lastWeatherByPillar = new Dictionary<ulong, string>();

    private static void Prefix(PlaygroundBroadcastComponent __instance)
    {
        ModEntry.Host?.StopSource(__instance);
        previousMusic = __instance.CurrentMusic;
        object boxed = BroadcastRefs.MusicInstanceField.GetValue(__instance);
        previousInstanceValid = boxed is FMOD.Studio.EventInstance instance && instance.isValid();
    }

    private static void Postfix(PlaygroundBroadcastComponent __instance)
    {
        if (!NetRuntime.IsAuthority)
        {
            return;
        }
        AudioEvents current = __instance.CurrentMusic;
        // 只在学生切歌（非默认初始曲 RunBell）时才可能触发天气音乐；
        // 课前/广播自动开始/老师恢复默认曲都播原版初始音乐，不做替换。
        if (current == AudioEvents.None || current == AudioEvents.bgm_RunBell || (previousMusic == current && previousInstanceValid))
        {
            return;
        }
        object boxed = BroadcastRefs.MusicInstanceField.GetValue(__instance);
        if (!(boxed is FMOD.Studio.EventInstance instance) || !instance.isValid())
        {
            return;
        }
        if (__instance.owner == null || !MonoSingletonT<AudioManager>.IsSingletonActive())
        {
            return;
        }
        // 全部歌曲等概率：4 首原版点播曲 + N 首天气音乐；掷到天气音乐时从剩余歌曲里等概率选一首，
        // 但排除该广播柱上一首天气音乐，保证切歌不会连续随机到同一首。
        int weatherCount = ModEntry.Host?.SongCount ?? 0;
        if (weatherCount == 0)
        {
            return;
        }
        ulong pillarUID = __instance.owner.UID;
        int excludedWeather = -1;
        if (lastWeatherByPillar.TryGetValue(pillarUID, out string lastFile))
        {
            excludedWeather = ModEntry.Host.IndexOfSong(lastFile);
        }
        int originalSlots = 4;
        int roll = BroadcastRefs.SharedRandom.Value.Next(originalSlots + weatherCount - (excludedWeather >= 0 ? 1 : 0));
        if (roll < originalSlots)
        {
            // 掷到原版点播曲区间：保留游戏已选的点播曲
            lastWeatherByPillar.Remove(pillarUID);
            return;
        }
        int weatherIndex = roll - originalSlots;
        if (excludedWeather >= 0 && weatherIndex >= excludedWeather)
        {
            weatherIndex++;
        }
        string file = ModEntry.Host.GetSongByIndex(weatherIndex);
        if (file == null)
        {
            return;
        }
        if (!MonoSingletonT<AudioManager>.IsSingletonActive() || !ModEntry.Host.PlaySong(__instance, file))
        {
            return;
        }
        lastWeatherByPillar[pillarUID] = file;
        if (NetworkServer.active && MonoSingletonT<RoomManager>.IsSingletonActive())
        {
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost(new WeatherMusicSyncMessage
            {
                pillarUID = __instance.owner.UID,
                version = (uint)BroadcastRefs.VersionField.GetValue(__instance),
                fileName = file
            });
        }
    }
}

[HarmonyPatch(typeof(PlaygroundBroadcastComponent), "StopMusic")]
internal static class StopMusicPatch
{
    private static void Postfix(PlaygroundBroadcastComponent __instance)
    {
        ModEntry.Host?.StopSource(__instance);
    }
}

/// <summary>后加入的玩家查询广播状态时，若房主正在播天气音乐，把当前歌名补发给他。</summary>
[HarmonyPatch(typeof(UnitMessageHandler), "OnPlaygroundBroadcastQuery")]
internal static class BroadcastQueryPatch
{
    private static void Postfix(NetworkConnectionToClient connection, PlaygroundBroadcastQuery_C2S request)
    {
        if (connection == null || ModEntry.Host == null)
        {
            return;
        }
        PlaygroundBroadcastComponent pillar = MonoSingletonT<UnitManager>.IsSingletonActive()
            ? MonoSingletonT<UnitManager>.Instance.GetUnitByUID(request.pillarUID)?.GetComponent<PlaygroundBroadcastComponent>()
            : null;
        if (pillar == null || pillar.owner == null)
        {
            return;
        }
        string file = ModEntry.Host.GetCurrentFile(pillar);
        if (file == null)
        {
            return;
        }
        connection.Send(new WeatherMusicSyncMessage
        {
            pillarUID = request.pillarUID,
            version = (uint)BroadcastRefs.VersionField.GetValue(pillar),
            fileName = file
        });
    }
}
