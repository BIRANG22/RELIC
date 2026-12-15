using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

public enum TutorialRoomProfile
{
    None,
    OpeningBattle,
    KayaEvent,
    MemoryBattle,
    HazeEvent,
    PartyBattle
}

public enum TutorialRoomProgression
{
    FollowGameSetting,
    Enabled,
    Disabled
}

[CreateAssetMenu(menuName = "Relic/Tutorial/Room Database", fileName = "TutorialRoomDatabase")]
public sealed class TutorialRoomDatabase : ScriptableObject
{
    [Tooltip("Controls tutorial rooms for a new game. Existing tutorial saves can still be continued.")]
    [SerializeField] private TutorialRoomProgression roomProgression = TutorialRoomProgression.FollowGameSetting;
    [SerializeField] private List<string> rooms = new();

    [Header("Tutorial Presentation")]
    [Tooltip("Show dialogue and interactive prompts from the Tutorial sheet.")]
    [SerializeField] private bool showTutorial = true;
    [Tooltip("Show the tutorial guide panels from the TutorialGuide sheet.")]
    [SerializeField] private bool showTutorialGuide = true;

    public bool ShowTutorial => showTutorial;
    public bool ShowTutorialGuide => showTutorialGuide;

    public bool ShouldStartRooms(bool tutorialSettingEnabled) => roomProgression switch
    {
        TutorialRoomProgression.Enabled => true,
        TutorialRoomProgression.Disabled => false,
        _ => tutorialSettingEnabled
    };

    public string FirstMapId => rooms.Count > 0 ? NormalizeMapId(rooms[0]) : string.Empty;

    public bool Contains(string mapId) => FindRoomIndex(mapId) >= 0;

    public bool IsLast(string mapId)
    {
        int index = FindRoomIndex(mapId);
        return index >= 0 && index == rooms.Count - 1;
    }

    public bool TryGetNext(string currentMapId, out string nextMapId)
    {
        int index = FindRoomIndex(currentMapId);
        nextMapId = index >= 0 && index + 1 < rooms.Count
            ? NormalizeMapId(rooms[index + 1])
            : string.Empty;

        return nextMapId.Length > 0;
    }

    public bool Validate(MapDatabase maps)
    {
        if (maps == null || rooms.Count == 0)
        {
            Debug.LogError("[TutorialRoomDatabase] Add at least one tutorial room.");
            return false;
        }

        var mapIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string room in rooms)
        {
            string mapId = NormalizeMapId(room);
            if (mapId.Length == 0 || !mapIds.Add(mapId) ||
                !maps.TryGet(mapId, out MapData map) || map == null ||
                !string.Equals(map.Type, "Tutorial", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError($"[TutorialRoomDatabase] Invalid or duplicate tutorial Map ID: {mapId}");
                return false;
            }

            bool battle = HasContent(map.BattleMapId);
            bool eventRoom = HasContent(map.EventId);
            if (battle == eventRoom)
            {
                Debug.LogError($"[TutorialRoomDatabase] Assign one BattleMap or Event to {mapId}.");
                return false;
            }
        }

        return true;
    }

    private int FindRoomIndex(string mapId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
            return -1;

        string id = mapId.Trim();
        for (int i = 0; i < rooms.Count; i++)
            if (string.Equals(NormalizeMapId(rooms[i]), id, StringComparison.OrdinalIgnoreCase))
                return i;

        return -1;
    }

    private static string NormalizeMapId(string mapId) => mapId?.Trim() ?? string.Empty;
    private static bool HasContent(string id) => !string.IsNullOrWhiteSpace(id) && id.Trim() != "0";
}
