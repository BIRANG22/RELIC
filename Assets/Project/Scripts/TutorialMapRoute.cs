using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

public static class TutorialMapRoute
{
    private static TutorialRoomDatabase Database => DataManager.Instance?.TutorialRoomDatabase;

    public static string FirstMapId => Database?.FirstMapId ?? string.Empty;
    public static bool ShowTutorial => Database?.ShowTutorial ?? true;
    public static bool ShowTutorialGuide => Database?.ShowTutorialGuide ?? true;

    public static IReadOnlyList<TutorialData> GetTutorialSteps(string mapId) =>
        ShowTutorial ? DataManager.Instance?.TutorialDatabase?.GetForMap(mapId) : null;

    public static string GetMapId(TutorialRoomProfile profile)
    {
        string tutorialId = profile switch
        {
            TutorialRoomProfile.OpeningBattle => "Tutorial_01",
            TutorialRoomProfile.KayaEvent => "Tutorial_02",
            TutorialRoomProfile.MemoryBattle => "Tutorial_03",
            TutorialRoomProfile.HazeEvent => "Tutorial_04",
            TutorialRoomProfile.PartyBattle => "Tutorial_05",
            _ => string.Empty
        };

        return DataManager.Instance?.TutorialDatabase?.GetMapId(tutorialId) ?? string.Empty;
    }

    public static TutorialRoomProfile GetProfile(string mapId) =>
        DataManager.Instance?.TutorialDatabase?.GetTutorialId(mapId) switch
        {
            "Tutorial_01" => TutorialRoomProfile.OpeningBattle,
            "Tutorial_02" => TutorialRoomProfile.KayaEvent,
            "Tutorial_03" => TutorialRoomProfile.MemoryBattle,
            "Tutorial_04" => TutorialRoomProfile.HazeEvent,
            "Tutorial_05" => TutorialRoomProfile.PartyBattle,
            _ => TutorialRoomProfile.None
        };

    public static bool Validate(MapDatabase maps)
    {
        if (Database != null)
            return Database.Validate(maps);

        Debug.LogError("[TutorialMapRoute] Tutorial room database is missing from DataManager.");
        return false;
    }

    public static bool IsTutorialMap(string mapId) => Database?.Contains(mapId) == true;

    public static bool IsLastRoom(string mapId) => Database?.IsLast(mapId) == true;

    public static bool TryGetNext(string currentMapId, out string nextMapId)
    {
        nextMapId = string.Empty;
        return Database != null && Database.TryGetNext(currentMapId, out nextMapId);
    }
}
