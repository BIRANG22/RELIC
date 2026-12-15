using System.Linq;
using NUnit.Framework;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEngine;

public class TutorialRoomDatabaseTests
{
    [TestCase(1)]
    [TestCase(5)]
    [TestCase(10)]
    public void Route_FollowsAuthoredOrderAndEndsOnLastRoom(int count)
    {
        var rooms = ScriptableObject.CreateInstance<TutorialRoomDatabase>();
        try
        {
            var ids = Enumerable.Range(1, count).Reverse().Select(i => $"Map_{i:D3}").ToArray();
            var database = new MapDatabase();
            database.Initialize(ids.Select(id => new MapData
            {
                MapId = id,
                Type = "Tutorial",
                EventId = "Event_T_01"
            }));

            var serialized = new SerializedObject(rooms);
            var entries = serialized.FindProperty("rooms");
            entries.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
                entries.GetArrayElementAtIndex(i).stringValue = ids[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(rooms.Validate(database), Is.True);
            Assert.That(rooms.FirstMapId, Is.EqualTo(ids[0]));
            for (int i = 0; i < ids.Length - 1; i++)
            {
                Assert.That(rooms.TryGetNext(ids[i], out string next), Is.True);
                Assert.That(next, Is.EqualTo(ids[i + 1]));
                Assert.That(rooms.IsLast(ids[i]), Is.False);
            }

            Assert.That(rooms.IsLast(ids[^1]), Is.True);
            Assert.That(rooms.TryGetNext(ids[^1], out _), Is.False);
            Assert.That(rooms.IsLast("Missing"), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(rooms);
        }
    }

    [TestCase(TutorialRoomProgression.FollowGameSetting, true, true)]
    [TestCase(TutorialRoomProgression.FollowGameSetting, false, false)]
    [TestCase(TutorialRoomProgression.Enabled, true, true)]
    [TestCase(TutorialRoomProgression.Enabled, false, true)]
    [TestCase(TutorialRoomProgression.Disabled, true, false)]
    [TestCase(TutorialRoomProgression.Disabled, false, false)]
    public void ShouldStartRooms_UsesDatabaseSetting(
        TutorialRoomProgression progression, bool tutorialSetting, bool expected)
    {
        var rooms = ScriptableObject.CreateInstance<TutorialRoomDatabase>();
        try
        {
            var serialized = new SerializedObject(rooms);
            serialized.FindProperty("roomProgression").intValue = (int)progression;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(rooms.ShouldStartRooms(tutorialSetting), Is.EqualTo(expected));
        }
        finally
        {
            Object.DestroyImmediate(rooms);
        }
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void PresentationToggles_AreIndependentOfRoomProgression(bool showTutorial, bool showGuide)
    {
        var rooms = ScriptableObject.CreateInstance<TutorialRoomDatabase>();
        try
        {
            var serialized = new SerializedObject(rooms);
            serialized.FindProperty("roomProgression").intValue = (int)TutorialRoomProgression.Enabled;
            serialized.FindProperty("showTutorial").boolValue = showTutorial;
            serialized.FindProperty("showTutorialGuide").boolValue = showGuide;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(rooms.ShowTutorial, Is.EqualTo(showTutorial));
            Assert.That(rooms.ShowTutorialGuide, Is.EqualTo(showGuide));
            Assert.That(rooms.ShouldStartRooms(false), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(rooms);
        }
    }

    [Test]
    public void ShippedRoute_RetainsTheFiveExistingRooms()
    {
        var rooms = AssetDatabase.LoadAssetAtPath<TutorialRoomDatabase>(
            "Assets/Project/Data/MapTemplates/TutorialRoomDatabase.asset");

        Assert.That(rooms, Is.Not.Null);
        Assert.That(rooms.FirstMapId, Is.EqualTo("Map_001"));
        for (int i = 1; i < 5; i++)
        {
            Assert.That(rooms.TryGetNext($"Map_{i:D3}", out string next), Is.True);
            Assert.That(next, Is.EqualTo($"Map_{i + 1:D3}"));
        }
        Assert.That(rooms.IsLast("Map_005"), Is.True);
    }
}

