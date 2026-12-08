using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace StudentParkour;

/// <summary>跑跳配置：改完 config.json 重启游戏即可生效。</summary>
public sealed class ParkourConfig
{
    // ---- 奔跑（仅学生） ----

    /// <summary>允许学生奔跑。老师奔跑速度不受本 mod 影响。</summary>
    public bool runEnabled = true;

    /// <summary>学生奔跑速度倍率（相对走路速度）。</summary>
    public float runSpeedMultiplier = 1.45f;

    /// <summary>奔跑时是否播放冲刺动画。</summary>
    public bool runAnimation = true;

    // ---- 跳跃（学生 + 老师） ----

    /// <summary>允许跳跃（学生和老师都受此开关控制）。老师的跳跃高度不加速，只做跳跃。</summary>
    public bool jumpEnabled = true;

    /// <summary>学生跳跃高度（米）。</summary>
    public float jumpHeight = 1.2f;

    /// <summary>老师跳跃高度（米）。老师没有速度加成，但可以单独调跳跃高度。</summary>
    public float teacherJumpHeight = 1.2f;

    /// <summary>两次跳跃之间的最小间隔（秒），防止连按刷高。</summary>
    public float jumpCooldown = 0.25f;

    /// <summary>允许在匍匐状态下直接跳起来（仅学生有效）。</summary>
    public bool jumpFromCrawl = true;

    /// <summary>跳跃时是否保留水平速度（跳远）。</summary>
    public bool keepMomentum = true;

    public static ParkourConfig Current { get; private set; } = new ParkourConfig();

    private static string configPath;

    public static void Load(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            configPath = Path.Combine(directory, "config.json");
            if (File.Exists(configPath))
            {
                ParkourConfig loaded = JsonConvert.DeserializeObject<ParkourConfig>(File.ReadAllText(configPath));
                if (loaded != null)
                {
                    Current = loaded;
                    // 重新写回，把新增字段补进旧配置文件
                    Save();
                    return;
                }
            }
            Save();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[跑跳] 读取配置失败，使用默认值：" + exception.Message);
        }
    }

    public static void Save()
    {
        if (string.IsNullOrEmpty(configPath))
        {
            return;
        }
        try
        {
            Current.runSpeedMultiplier = Mathf.Clamp(Current.runSpeedMultiplier, 1f, 5f);
            Current.jumpHeight = Mathf.Clamp(Current.jumpHeight, 0.3f, 5f);
            Current.teacherJumpHeight = Mathf.Clamp(Current.teacherJumpHeight, 0.3f, 5f);
            Current.jumpCooldown = Mathf.Clamp(Current.jumpCooldown, 0f, 2f);
            File.WriteAllText(configPath, JsonConvert.SerializeObject(Current, Formatting.Indented));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[跑跳] 保存配置失败：" + exception.Message);
        }
    }

    /// <summary>该单位该用哪个跳跃高度。</summary>
    public float JumpHeightFor(Unit unit)
    {
        return unit != null && unit.IsTeacher ? teacherJumpHeight : jumpHeight;
    }
}
