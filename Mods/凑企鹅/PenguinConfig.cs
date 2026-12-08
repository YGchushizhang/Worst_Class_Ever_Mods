using UnityEngine;

namespace PenguinStudent;

/// <summary>mod 参数固定为常量，所有客户端完全一致，不再读取本地配置。</summary>
public static class PenguinConfig
{
    /// <summary>企鹅模型整体缩放（固定值）。</summary>
    public const float Scale = 1.5f;

    /// <summary>NPC 学生变企鹅的比例（固定值），与缩放同理固定以保证各端一致。</summary>
    public const float NpcChance = 0.2f;

    public static void Load(string directory)
    {
        Debug.Log($"[凑企鹅] 配置固定：NPC 比例 {NpcChance:P0}，缩放 {Scale:0.00}");
    }

    /// <summary>确定性哈希：同一 UID 在所有机器上结果一致，联机时 NPC 形象天然同步。</summary>
    public static bool IsPenguinUid(ulong uid)
    {
        int num = (int)(uid ^ (uid >> 32));
        int num2 = (int)((num ^ (num >>> 16)) * 2654435761L);
        int num3 = (num2 ^ (num2 >>> 15)) * -1028477379;
        return (uint)(num3 ^ (num3 >>> 16)) % 100u < (uint)(NpcChance * 100f);
    }
}
