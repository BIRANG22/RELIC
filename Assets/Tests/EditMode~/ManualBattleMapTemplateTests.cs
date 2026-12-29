using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Relic.Gameplay.Data;
using Relic.Gameplay.Battle;
using UnityEditor;
using UnityEngine;

public sealed class ManualBattleMapTemplateTests
{
    [TestCase(0)]
    [TestCase(int.MinValue)]
    public void RandomMapSeed_CanBeReplayedWithoutChangingCombatState(int hostSeed)
    {
        var runtime = new MapRuntimeData();
        runtime.InitializeMapSeed(null);
        var replay = new MapRuntimeData();
        replay.InitializeMapSeed(runtime.MapSeedId);
        var host = new MapRuntimeData();
        host.InitializeMapSeed(hostSeed);
        host.InitializeMapSeed(99);
        Assert.That(host.MapSeedId, Is.EqualTo(hostSeed));

        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            BattleRandom.ClearSeed();
            int[] first;
            using (new BattleRandom.MapScope(runtime.MapSeedId))
                first = Enumerable.Range(0, 16).Select(_ => BattleRandom.Range(0, 10000)).ToArray();
            Assert.That(BattleRandom.IsSeeded, Is.False);
            BattleRandom.SetSeed(708);
            using (new BattleRandom.MapScope(replay.MapSeedId))
                CollectionAssert.AreEqual(first, Enumerable.Range(0, 16).Select(_ => BattleRandom.Range(0, 10000)).ToArray());
            Assert.That(BattleRandom.Capture().Seed, Is.EqualTo(708));
        }
        finally { BattleRandom.Restore(original); }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void EarlyEventRate_OnlyRestrictsRandomEarlyRooms(bool expedition)
    {
        var db = new EventDatabase();
        db.Initialize(new[]
        {
            new EventData { EventId = "Event_04", EarlyLayerRate = "0" },
            new EventData { EventId = "Event_08", EarlyLayerRate = "" }
        });
        var runtime = new MapRuntimeData { CurrentStage = "Stage1" };
        if (expedition) runtime.ExpeditionRoute = new ExpeditionRouteState();
        runtime.InitializeMapSeed(15);
        var node = new GeneratedMapNodeData { Type = "Special", LayerIndex = 3 };
        var pool = new[]
        {
            new MapData { MapId = "Map_204", EventId = "Event_04", Stage = "Stage1", Type = "Special", SpawnWeight = 1 },
            new MapData { MapId = "Map_208", EventId = "Event_08", Stage = "Stage1", Type = "Special" }
        };
        MapData Draw() => MapRoomSelectionResolver.ResolveForVisit(node, runtime, pool, db);
        Assert.That(Draw(), Is.SameAs(pool[1]));
        node.LayerIndex = 4;
        Assert.That(Draw(), Is.SameAs(pool[0]));
        node.LayerIndex = 1;
        node.MapId = pool[0].MapId;
        node.IsMapIdOverride = true;
        Assert.That(Draw(), Is.SameAs(pool[0]));
    }

    [TestCase("Common")]
    [TestCase("Special")]
    public void SeededVisit_IsIndependentOfCombatDraws(string type)
    {
        var runtime = new MapRuntimeData { CurrentStage = "Stage1" };
        runtime.InitializeMapSeed(-123);
        var node = new GeneratedMapNodeData { NodeIndex = 4, LayerIndex = 1, Type = type };
        var pool = Enumerable.Range(1, 6).Select(i => new MapData
        {
            MapId = $"Map_{i}", Stage = "Stage1", Type = type, BattleGroup = "Weak",
            EventId = $"Event_0{i}", SpawnWeight = 1
        }).ToList();

        var original = BattleRandom.IsSeeded ? BattleRandom.Capture() : null;
        try
        {
            BattleRandom.SetSeed(77);
            var first = MapRoomSelectionResolver.ResolveForVisit(node, runtime, pool);
            Assert.That(first, Is.Not.Null);
            for (int i = 0; i < 12; i++)
            {
                BattleRandom.Value();
                var before = BattleRandom.Capture();
                Assert.That(MapRoomSelectionResolver.ResolveForVisit(node, runtime, pool), Is.SameAs(first));
                var after = BattleRandom.Capture();
                Assert.That(after.State, Is.EqualTo(before.State));
                Assert.That(after.DrawCount, Is.EqualTo(before.DrawCount));
                Assert.That(after.Seed, Is.EqualTo(before.Seed));
            }
        }
        finally { BattleRandom.Restore(original); }
    }

    [TestCase(0)]
    [TestCase(int.MinValue)]
    public void HostMapSeed_SurvivesCommandAndSaveAndOverridesLocalTemplate(int seed)
    {
        var command = new LobbyBattleStartCommand("request", 42, 1, "session", 123, "Chapter1", "Stage1", seed);
        string json = LobbyBattleStartSerialization.SerializeCommand(command);
        Assert.That(LobbyBattleStartSerialization.TryDeserializeCommand(json, out var received), Is.True);
        var store = new MapRuntimeStore();
        Assert.That(LobbyBattleEntryService.ApplyBattleStartMapRuntime(store, received), Is.True);
        var restored = JsonUtility.FromJson<MapRuntimeData>(JsonUtility.ToJson(store.Get()));
        restored.InitializeMapSeed(55);
        Assert.That(restored.MapSeedId, Is.EqualTo(seed));
        Assert.That(received.BattleSeed, Is.EqualTo(123));
    }

    [Test]
    public void FixedSeed_OnlyAppliesWhenEnabled()
    {
        var template = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();
        try
        {
            var settings = new SerializedObject(template);
            settings.FindProperty("fixedSeedId").intValue = 123456;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(template.FixedSeedId, Is.Null);
            settings.FindProperty("useFixedSeedId").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var runtime = new MapRuntimeData();
            runtime.InitializeMapSeed(template.FixedSeedId);
            Assert.That(runtime.MapSeedId, Is.EqualTo(123456));
        }
        finally { Object.DestroyImmediate(template); }
    }

    private const string DemoTemplatePath =
        "Assets/Project/Data/MapTemplates/Test Manual Battle Map Template Demo.asset";

    [Test]
    public void ResolveTemplate_WhenDemoBattle_SelectsDemoTemplate()
    {
        ManualBattleMapTemplate regularTemplate = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();
        ManualBattleMapTemplate demoTemplate = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();

        try
        {
            ManualBattleMapTemplate selected = BattleMapTemplateSelection.Resolve(
                new BattleRuntimeData { IsDemoBattle = true },
                regularTemplate,
                demoTemplate);

            Assert.That(selected, Is.SameAs(demoTemplate));
        }
        finally
        {
            Object.DestroyImmediate(regularTemplate);
            Object.DestroyImmediate(demoTemplate);
        }
    }

    [Test]
    public void ResolveTemplate_WhenRegularBattle_SelectsRegularTemplate()
    {
        ManualBattleMapTemplate regularTemplate = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();
        ManualBattleMapTemplate demoTemplate = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();

        try
        {
            ManualBattleMapTemplate selected = BattleMapTemplateSelection.Resolve(
                new BattleRuntimeData(),
                regularTemplate,
                demoTemplate);

            Assert.That(selected, Is.SameAs(regularTemplate));
        }
        finally
        {
            Object.DestroyImmediate(regularTemplate);
            Object.DestroyImmediate(demoTemplate);
        }
    }

    [Test]
    public void Nodes_DefaultTemplate_UsesLayer9AsBoss()
    {
        ManualBattleMapTemplate template = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();

        try
        {
            var nodes = template.Nodes;

            Assert.That(nodes.Max(node => node.LayerIndex), Is.EqualTo(9));
            Assert.That(nodes.Single(node => node.Type == "Boss").NodeIndex, Is.EqualTo(33));
        }
        finally
        {
            Object.DestroyImmediate(template);
        }
    }

    [Test]
    public void Nodes_WhenBossLayerIs5_EndsAtLayer5WithReservedBossNodeIndex()
    {
        ManualBattleMapTemplate template = ScriptableObject.CreateInstance<ManualBattleMapTemplate>();

        try
        {
            template.BossLayerIndex = 5;

            var nodes = template.Nodes;

            Assert.That(nodes.Max(node => node.LayerIndex), Is.EqualTo(5));
            Assert.That(nodes.Any(node => node.LayerIndex > 5), Is.False);
            Assert.That(nodes.Single(node => node.Type == "Boss").NodeIndex, Is.EqualTo(17));
        }
        finally
        {
            Object.DestroyImmediate(template);
        }
    }

    [Test]
    public void DemoTemplate_UsesExistingSixLayerAuthoredPath()
    {
        ManualBattleMapTemplate template =
            UnityEditor.AssetDatabase.LoadAssetAtPath<ManualBattleMapTemplate>(DemoTemplatePath);

        Assert.That(template, Is.Not.Null);
        Assert.That(template.GenerationPolicy, Is.EqualTo(ManualBattleMapGenerationPolicy.AuthoredLayout));
        Assert.That(template.BossLayerIndex, Is.EqualTo(5));

        var nodes = template.Nodes.OrderBy(node => node.LayerIndex).ToList();

        Assert.That(nodes.Select(node => node.LayerIndex),
            Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
        Assert.That(nodes.Select(node => node.Type),
            Is.EqualTo(new[] { "Common", "Special", "Common", "Shop", "Rest", "Boss" }));
        Assert.That(nodes[0].MapIdOverride, Is.EqualTo("Map_101"),
            "The authored demo must keep its existing fixed opening battle map.");
        Assert.That(nodes.Select(node => node.NodeIndex),
            Is.EqualTo(new[] { 0, 1, 5, 9, 13, 17 }));

        for (int index = 0; index < nodes.Count - 1; index++)
        {
            Assert.That(nodes[index].NextNodeIndices,
                Is.EqualTo(new[] { nodes[index + 1].NodeIndex }),
                $"Layer {nodes[index].LayerIndex} must connect only to the next node.");
        }

        Assert.That(nodes[^1].NextNodeIndices, Is.Empty);

        Assert.That(nodes[0].CustomPosition, Is.EqualTo(Vector2.zero));

        foreach (var node in nodes.Where(node => node.LayerIndex > 0 && node.LayerIndex < 5))
        {
            Assert.That(node.UseCustomPosition, Is.True,
                $"Layer {node.LayerIndex} must use its centered demo position.");
            Assert.That(node.CustomPosition,
                Is.EqualTo(new Vector2(node.LayerIndex * BattleMapLayoutUtility.LayerGap, 0f)));
        }
    }

    [Test]
    public void TryBuildNodes_DemoAuthoredLayout_BuildsExistingSixLayerPath()
    {
        ManualBattleMapTemplate template =
            UnityEditor.AssetDatabase.LoadAssetAtPath<ManualBattleMapTemplate>(DemoTemplatePath);
        var mapPool = new List<MapData>
        {
            new() { MapId = "Map_101", Type = "Common", Stage = "Stage1", SpawnWeight = 1 },
            new() { MapId = "Map_Common", Type = "Common", Stage = "Stage1", SpawnWeight = 1 },
            new() { MapId = "Map_205", Type = "Special", EventId = "Event_05", Stage = "Stage1", SpawnWeight = 1 },
            new() { MapId = "Map_202", Type = "Shop", Stage = "Stage1", SpawnWeight = 1 },
            new() { MapId = "Map_Rest", Type = "Rest", Stage = "Stage1", SpawnWeight = 1 },
            new() { MapId = "Map_Boss", Type = "Boss", Stage = "Stage1", SpawnWeight = 1 }
        };

        bool success = template.TryBuildNodes(
            mapPool,
            "Chapter1",
            "Stage1",
            out List<GeneratedMapNodeData> nodes);

        Assert.That(success, Is.True);
        Assert.That(nodes.Select(node => node.LayerIndex), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
        Assert.That(nodes.Select(node => node.Type),
            Is.EqualTo(new[] { "Common", "Special", "Common", "Shop", "Rest", "Boss" }));
        Assert.That(nodes[^1].NextNodeIndices, Is.Empty);
    }
}
