using System;
using System.Collections.Generic;
using UnityEngine;

namespace NailongTeacher;

/// <summary>扫描场上老师单位，按需挂载/卸载奶龙模型，并把切换键的变身广播给房间。</summary>
public sealed class NailongWatcher : MonoBehaviour
{
    private float nextCheck;

    private float nextPlayerScan;

    private readonly HashSet<ulong> knownPlayers = new HashSet<ulong>();

    private static void TryToggleAppearance()
    {
        if (!MonoSingletonT<UnitManager>.IsSingletonActive())
        {
            return;
        }
        Unit localPlayer = MonoSingletonT<UnitManager>.Instance.localPlayer;
        if (localPlayer == null || !IsTeacher(localPlayer))
        {
            return;
        }
        if (!ModEntry.CanToggleAppearance())
        {
            NailongSync.Log("上课倒计时已结束，形象已锁定");
            return;
        }
        ulong uid = ((LogicObject)localPlayer).UID;
        bool flag = !NailongSync.Resolve(uid);
        NailongSync.Set(uid, flag);
        NailongSync.Log("自己的形象已切换为：" + (flag ? "奶龙" : "原版老师"));
        if (MonoSingletonT<NetManager>.IsSingletonActive())
        {
            SetNameResponse_S2C response = default(SetNameResponse_S2C);
            response.UID = NailongSync.BroadcastUid;
            response.Name = NailongSync.EncodeToggle(uid, flag);
            RoomManager roomManager = MonoSingletonT<RoomManager>.Instance;
            if (MonoSingletonT<NetManager>.Instance.IsHost())
            {
                roomManager.BroadcastToAllExceptHost<SetNameResponse_S2C>(response, 0);
            }
            else if (Mirror.NetworkClient.active)
            {
                SetNameRequest_C2S request = default(SetNameRequest_C2S);
                request.UID = uid;
                request.Name = response.Name;
                roomManager.SendToServer<SetNameRequest_C2S>(request, 0);
            }
        }
    }

    private static bool IsTeacher(Unit unit)
    {
        try
        {
            cfg.Unit unitTable = unit.UnitTable;
            return unitTable != null && unitTable.SubType == 101;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>仅男老师：模型路径必须是 Model_Teacher.prefab（女老师/其他老师形象 prefab 不同）。</summary>
    private static bool IsMaleTeacher(cfg.Unit unitTable)
    {
        string path = unitTable.ModelPath;
        return !string.IsNullOrEmpty(path) && path.Contains("Model_Teacher") && !path.Contains("Female") && !path.Contains("Girl") && !path.Contains("Woman");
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
            if (unit != null && ((LogicObject)unit).isPlayer && ((LogicObject)unit).isActived && knownPlayers.Add(pair.Key))
            {
                changed = true;
            }
        }
        if (changed)
        {
            SetNameResponse_S2C response = default(SetNameResponse_S2C);
            response.UID = NailongSync.BroadcastUid;
            response.Name = NailongSync.EncodeAll(knownPlayers);
            MonoSingletonT<RoomManager>.Instance.BroadcastToAllExceptHost<SetNameResponse_S2C>(response, 0);
            NailongSync.Log("已向新玩家同步 " + knownPlayers.Count + " 个玩家的形象");
        }
    }

    private void Update()
    {
        if (!NailongKeyConfig.TickCapture() && !NailongKeyConfig.Capturing && Input.GetKeyDown(NailongKeyConfig.ToggleKey))
        {
            TryToggleAppearance();
        }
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
            Unit unit = pair.Value;
            if (unit == null || unit.IsDead || !((LogicObject)unit).isActived)
            {
                continue;
            }
            cfg.Unit unitTable;
            try
            {
                unitTable = unit.UnitTable;
            }
            catch
            {
                continue;
            }
            if (unitTable == null || unitTable.SubType != 101 || !IsMaleTeacher(unitTable))
            {
                continue;
            }
            ObjectModel model = ((LogicObject)unit).model;
            if (model == null)
            {
                continue;
            }
            bool showNailong = NailongSync.Resolve(((LogicObject)unit).UID);
            Transform existing = NailongVisual.FindDeep(model.transform, "NailongModel");
            if (!showNailong)
            {
                if (existing != null)
                {
                    NailongVisual.Remove(model.transform);
                }
                continue;
            }
            if (existing == null)
            {
                if (NailongVisual.TryAttach(model.transform, ((LogicObject)unit).isLocalPlayer) == null && ((LogicObject)unit).isLocalPlayer)
                {
                    NailongSync.Log("奶龙挂载失败（未找到老师骨架 Root/gupen）");
                }
                continue;
            }
            NailongVisual visual = existing.GetComponent<NailongVisual>();
            if (visual != null)
            {
                visual.SyncOwnerVisibility(((LogicObject)unit).isLocalPlayer);
                visual.KeepHidden();
            }
        }
    }
}
