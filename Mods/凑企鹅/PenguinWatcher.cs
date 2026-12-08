using System.Collections.Generic;
using Mirror;
using MultiRoleKey;
using UnityEngine;

namespace PenguinStudent;

/// <summary>扫描场上所有学生单位，按核心分配的类型挂载/卸载企鹅模型。</summary>
public sealed class PenguinWatcher : MonoBehaviour
{
    private float nextCheck;

    private float nextPlayerScan;

    private readonly HashSet<ulong> knownPlayers = new HashSet<ulong>();

    private void OnEnable()
    {
        // 核心「多角色切换键」统一广播学生外观切换
        MsgCenter.Register<string>(Core.StudentAppearanceMessage, OnSwitchAppearance);
    }

    /// <summary>核心切换学生外观时，把本地玩家切到企鹅或恢复原版。</summary>
    private static void OnSwitchAppearance(string typeId)
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Unit localPlayer = MonoSingletonT<UnitManager>.Instance.localPlayer;
        if (localPlayer == null || !localPlayer.isActived || localPlayer.IsDead || !localPlayer.IsStudent)
        {
            return;
        }
        bool penguin = string.Equals(typeId, ModEntry.Kind, System.StringComparison.Ordinal);
        if (!penguin && Core.IsVanillaAppearance(typeId))
        {
            // 明确切到原版外观：清掉任何学生 mod 上报的类型
            Core.ClearDisplayKind(localPlayer.UID);
        }
        PenguinSync.Set(localPlayer.UID, penguin);
        SyncUnit(localPlayer);
        BroadcastAppearance(localPlayer, penguin);
        PenguinSync.Log("自己的形象已切换为：" + (penguin ? "凑企鹅" : "原版学生"));
    }

    /// <summary>把本地玩家的外观状态同步给其他玩家。</summary>
    private static void BroadcastAppearance(Unit localPlayer, bool penguin)
    {
        if (!MonoSingletonT<NetManager>.IsSingletonActive())
        {
            return;
        }
        SetNameResponse_S2C response = default;
        response.UID = PenguinSync.BroadcastUid;
        response.Name = PenguinSync.EncodeToggle(localPlayer.UID, penguin);
        RoomManager roomManager = MonoSingletonT<RoomManager>.Instance;
        if (MonoSingletonT<NetManager>.Instance.IsHost())
        {
            roomManager.BroadcastToAllExceptHost<SetNameResponse_S2C>(response, 0);
        }
        else if (NetworkClient.active)
        {
            SetNameRequest_C2S request = default;
            request.UID = localPlayer.UID;
            request.Name = response.Name;
            roomManager.SendToServer<SetNameRequest_C2S>(request, 0);
        }
    }

    /// <summary>房主定期把全员形象状态推给（新加入的）玩家。</summary>
    private void SyncPlayersIfHost()
    {
        if (!MonoSingletonT<NetManager>.IsSingletonActive() || !MonoSingletonT<NetManager>.Instance.IsHost())
        {
            knownPlayers.Clear();
            return;
        }
        Room currentRoom = MonoSingletonT<RoomManager>.Instance.CurrentRoom;
        if (currentRoom == null)
        {
            return;
        }
        Dictionary<ulong, Unit> players = currentRoom.GetPlayers();
        if (players == null)
        {
            return;
        }
        bool changed = false;
        foreach (KeyValuePair<ulong, Unit> pair in players)
        {
            Unit unit = pair.Value;
            if (unit != null && unit.isPlayer && unit.isActived && knownPlayers.Add(pair.Key))
            {
                changed = true;
            }
        }
        if (changed)
        {
            SetNameResponse_S2C response = default;
            response.UID = PenguinSync.BroadcastUid;
            response.Name = PenguinSync.EncodeAll(knownPlayers);
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost<SetNameResponse_S2C>(response, 0);
            PenguinSync.Log("已向新玩家同步 " + knownPlayers.Count + " 个玩家的形象");
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextPlayerScan)
        {
            nextPlayerScan = Time.unscaledTime + 1f;
            SyncPlayersIfHost();
        }
        if (Time.unscaledTime < nextCheck)
        {
            return;
        }
        nextCheck = Time.unscaledTime + 0.1f;
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Dictionary<ulong, Unit> unitsDict = MonoSingletonT<UnitManager>.Instance.unitsDict;
        if (unitsDict == null)
        {
            return;
        }
        foreach (KeyValuePair<ulong, Unit> pair in unitsDict)
        {
            SyncUnit(pair.Value);
        }
    }

    /// <summary>按核心给出的学生类型挂载或移除企鹅模型。</summary>
    private static void SyncUnit(Unit unit)
    {
        if (unit == null || unit.IsDead || !unit.isActived)
        {
            return;
        }
        cfg.Unit unitTable = unit.UnitTable;
        if (unitTable == null)
        {
            return;
        }
        ObjectModel model = unit.model;
        if (model == null)
        {
            return;
        }
        Transform role00 = model.transform.Find("role00");
        if (role00 == null)
        {
            return;
        }
        bool showPenguin = string.Equals(Core.GetStudentKind(unit), ModEntry.Kind);
        Transform existing = role00.Find("PenguinModel");
        if (!showPenguin)
        {
            if (existing != null)
            {
                PenguinVisual.Remove(role00);
            }
            return;
        }
        if (existing == null)
        {
            if (model.transform.Find("role00/Role00/Root") != null)
            {
                PenguinVisual.TryAttach(role00, unit);
            }
            return;
        }
        PenguinVisual visual = existing.GetComponent<PenguinVisual>();
        if (visual != null)
        {
            visual.SyncOwnerVisibility(unit.isLocalPlayer);
            visual.KeepHidden();
        }
    }
}
