using System;
using System.IO;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using WorstClassEver.ModAPI;

namespace WeatherBroadcast;

public sealed class ModConfig
{
    /// <summary>天气音乐音量（0~1），相对原广播音效。</summary>
    public float volume = 0.8f;

    /// <summary>音乐文件夹：留空或 "." 表示 mod 文件夹自身；相对路径基于 Mods 根目录；也支持绝对路径。</summary>
    public string musicFolder = "";

    public static ModConfig Load(string configDirectory)
    {
        try
        {
            string path = Path.Combine(configDirectory, "config.json");
            if (File.Exists(path))
            {
                ModConfig config = JsonConvert.DeserializeObject<ModConfig>(File.ReadAllText(path));
                if (config != null)
                {
                    return config;
                }
            }
            ModConfig defaultConfig = new ModConfig();
            Directory.CreateDirectory(configDirectory);
            File.WriteAllText(path, JsonConvert.SerializeObject(defaultConfig, Formatting.Indented));
            return defaultConfig;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[WeatherBroadcast] 读取配置失败，使用默认值：" + exception.Message);
            return new ModConfig();
        }
    }
}

public sealed class ModEntry : IMod
{
    public static ModConfig Config { get; private set; } = new ModConfig();

    public static string ModsRoot { get; private set; }

    public static string ModDirectory { get; private set; }

    public static WeatherHost Host { get; private set; }

    public void OnLoad(ModContext context)
    {
        Config = ModConfig.Load(context.ConfigDirectory);
        ModDirectory = Path.GetFullPath(context.ModDirectory);
        ModsRoot = Path.GetDirectoryName(ModDirectory);
        WeatherMusicSyncMessage.Register();
        GameObject gameObject = new GameObject("WeatherBroadcastHost");
        UnityEngine.Object.DontDestroyOnLoad(gameObject);
        Host = gameObject.AddComponent<WeatherHost>();
        new Harmony("worstclassever.weatherbroadcast").PatchAll(typeof(ModEntry).Assembly);
        context.Log("天气广播已加载，音乐文件夹：" + GetMusicFolder() + $"，音量 {Config.volume:0.00}（原曲与天气音乐等概率，联机时由房主统一决定歌曲）");
    }

    public static string GetMusicFolder()
    {
        string name = Config.musicFolder;
        if (string.IsNullOrWhiteSpace(name) || name == ".")
        {
            return ModDirectory;
        }
        return Path.IsPathRooted(name) ? name : Path.Combine(ModsRoot, name);
    }
}
