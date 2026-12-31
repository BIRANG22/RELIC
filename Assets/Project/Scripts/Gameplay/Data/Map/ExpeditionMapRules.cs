using System;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    [Serializable]
    public sealed class ExpeditionRouteState
    {
        public int FirstBossLayer;
        public int LastVisibleLayer;
        public int LastPlayableLayer;
        public string RecoveryItemId;
        public bool FirstRecovery;
    }

    [Serializable]
    public sealed class ExpeditionMapRules
    {
        private const int SlotsPerLayer = 4;

        [Serializable]
        private sealed class BossChoice
        {
            public string MapId;
            [Min(1)] public int Weight = 50;
            public GameObject Background;
        }

        [Serializable]
        private sealed class LayerBackgrounds
        {
            public int FirstLayer;
            public int LastLayer;
            public GameObject[] Choices = Array.Empty<GameObject>();
        }

        [Serializable]
        private sealed class AuthoredRoom
        {
            [UnityEngine.RangeAttribute(1, SlotsPerLayer)] public int Slot = 1;
            public string MapId;
            public GameObject Background;
        }

        [Serializable]
        private sealed class AuthoredLayer
        {
            public int Layer;
            public List<AuthoredRoom> Rooms = new();
        }

        [Serializable]
        private sealed class StageDefinition
        {
            public string StageId;
            public int StartLayer;
            public int BossLayer;
            [Tooltip("Enable once the area, all middle layers and the boss are configured.")]
            public bool Available;
            public string AreaMapId;
            public GameObject AreaBackground;
            [Tooltip("Generate empty middle layers. Layers with rooms use their configured maps and slots.")]
            public bool GenerateMiddleLayers;
            public string ShopMapId;
            public string RestMapId;
            public GameObject RestBackground;
            public List<AuthoredLayer> MiddleLayers = new();
            public List<BossChoice> Bosses = new();
            public List<LayerBackgrounds> LayerBackgrounds = new();
        }

        [SerializeField] private bool enabled;
        [SerializeField] private List<StageDefinition> stages = new();

        [Header("First Expedition")]
        [SerializeField] private string recoveryItemId = "Item_101";
        [SerializeField] private BossChoice firstRecoveryBoss = new();

        [Header("Demo Limits")]
        [SerializeField] private int demoLastVisibleLayer = 8;
        [SerializeField] private int demoLastPlayableLayer = 8;

        public bool Enabled => enabled;
        public string RecoveryItemId => recoveryItemId;

        public bool TryBuild(
            IReadOnlyList<MapData> pool,
            bool demo,
            bool recoveryCompleted,
            bool removeRest,
            bool removeShop,
            out List<GeneratedMapNodeData> nodes,
            out ExpeditionRouteState route)
        {
            nodes = new List<GeneratedMapNodeData>();
            route = null;
            if (pool == null || stages.Count == 0 || string.IsNullOrWhiteSpace(recoveryItemId))
                return false;

            var roomsByLayer = new List<List<GeneratedMapNodeData>>();
            var authoredLayers = new HashSet<int>();
            int lastReadyLayer = -1;
            for (int i = 0; i < stages.Count; i++)
            {
                StageDefinition stage = stages[i];
                if (stage == null || stage.StartLayer != roomsByLayer.Count ||
                    stage.StartLayer >= stage.BossLayer || string.IsNullOrWhiteSpace(stage.StageId))
                    return false;

                BossChoice boss = i == 0 && !recoveryCompleted ? firstRecoveryBoss : null;
                if (lastReadyLayer == stage.StartLayer - 1 && stage.Available &&
                    TryBuildStage(stage, pool, boss, removeRest, removeShop,
                        out var stageLayers, out var stageAuthoredLayers))
                {
                    roomsByLayer.AddRange(stageLayers);
                    authoredLayers.UnionWith(stageAuthoredLayers);
                    lastReadyLayer = stage.BossLayer;
                }
                else
                {
                    if (i == 0)
                        return false;

                    if (stage.Available)
                        Debug.LogWarning($"[ExpeditionMapRules] {stage.StageId} is reserved until its rooms and boss are configured.");

                    AddReservedLayers(roomsByLayer, stage);
                }
            }

            if (!TryConnectLayers(roomsByLayer, authoredLayers, nodes))
            {
                // Leave any incompatible later stage reserved while keeping the first stage playable.
                int firstBossLayer = stages[0].BossLayer;
                if (lastReadyLayer <= firstBossLayer)
                    return false;

                Debug.LogWarning("[ExpeditionMapRules] A later stage has incompatible slot connections. Only the first stage is playable.");
                roomsByLayer.RemoveRange(firstBossLayer + 1, roomsByLayer.Count - firstBossLayer - 1);
                for (int i = 1; i < stages.Count; i++)
                    AddReservedLayers(roomsByLayer, stages[i]);
                lastReadyLayer = firstBossLayer;
                if (!TryConnectLayers(roomsByLayer, authoredLayers, nodes))
                    return false;
            }

            int progressLimit = recoveryCompleted ? lastReadyLayer : stages[0].BossLayer;
            int playableLayer = demo ? Mathf.Clamp(demoLastPlayableLayer, 0, progressLimit) : progressLimit;
            int visibleLayer = demo ? Mathf.Clamp(demoLastVisibleLayer, playableLayer, progressLimit) : progressLimit;
            route = new ExpeditionRouteState
            {
                FirstBossLayer = stages[0].BossLayer,
                LastVisibleLayer = visibleLayer,
                LastPlayableLayer = playableLayer,
                RecoveryItemId = recoveryItemId,
                FirstRecovery = !recoveryCompleted
            };
            return true;
        }

        private static bool TryBuildStage(
            StageDefinition stage, IReadOnlyList<MapData> pool, BossChoice recoveryBoss,
            bool removeRest, bool removeShop,
            out List<List<GeneratedMapNodeData>> layers, out HashSet<int> authoredLayers)
        {
            layers = new List<List<GeneratedMapNodeData>>();
            authoredLayers = new HashSet<int>();
            MapData area = FindMap(pool, stage.StageId, stage.AreaMapId);
            BossChoice boss = recoveryBoss ?? PickBoss(stage.Bosses);
            MapData bossMap = FindMap(pool, stage.StageId, boss?.MapId);
            if (area == null || string.IsNullOrWhiteSpace(area.EventId) || area.EventId == "0" ||
                bossMap?.Type != "Boss" || string.IsNullOrWhiteSpace(bossMap.BattleMapId) || bossMap.BattleMapId == "0")
                return false;

            layers.Add(new List<GeneratedMapNodeData>
            {
                CreateNode(stage, stage.StartLayer, "Start", area, stage.AreaBackground ?? PickBackground(stage, stage.StartLayer))
            });

            var fixedRoomsByLayer = new Dictionary<int, List<GeneratedMapNodeData>>();
            foreach (AuthoredLayer definition in stage.MiddleLayers)
            {
                if (definition == null || definition.Rooms == null || definition.Rooms.Count == 0)
                    continue;

                int layer = definition.Layer;
                if (layer <= stage.StartLayer || layer >= stage.BossLayer ||
                    fixedRoomsByLayer.ContainsKey(layer) ||
                    !TryBuildAuthoredLayer(stage, definition, pool, out var rooms))
                    return false;

                fixedRoomsByLayer.Add(layer, rooms);
                authoredLayers.Add(layer);
            }

            if (authoredLayers.Count == stage.BossLayer - stage.StartLayer - 1)
            {
                for (int layer = stage.StartLayer + 1; layer < stage.BossLayer; layer++)
                    layers.Add(fixedRoomsByLayer[layer]);
            }
            else if (!stage.GenerateMiddleLayers ||
                     !TryBuildGeneratedMiddleLayers(stage, pool, removeRest, removeShop, fixedRoomsByLayer, layers))
            {
                return false;
            }

            layers.Add(new List<GeneratedMapNodeData>
            {
                CreateNode(stage, stage.BossLayer, "Boss", bossMap, boss.Background ?? PickBackground(stage, stage.BossLayer))
            });
            return true;
        }

        private static bool TryBuildAuthoredLayer(
            StageDefinition stage, AuthoredLayer definition, IReadOnlyList<MapData> pool,
            out List<GeneratedMapNodeData> rooms)
        {
            rooms = new List<GeneratedMapNodeData>();
            if (definition == null || definition.Rooms.Count == 0 || definition.Rooms.Count > 3)
                return false;

            var slots = new HashSet<int>();
            foreach (AuthoredRoom room in definition.Rooms)
            {
                if (room == null || room.Slot < 1 || room.Slot > SlotsPerLayer || !slots.Add(room.Slot))
                    return false;

                MapData map = FindMap(pool, stage.StageId, room.MapId);
                if (map == null || (map.Type != "Common" && map.Type != "Elite" &&
                    map.Type != "Special" && map.Type != "Shop" && map.Type != "Rest"))
                    return false;

                GameObject background = room.Background ??
                    (map.Type == "Rest" ? stage.RestBackground : PickBackground(stage, definition.Layer));
                GeneratedMapNodeData node = CreateNode(stage, definition.Layer, map.Type, map, background);
                node.NodeIndex = 1 + (definition.Layer - 1) * SlotsPerLayer + room.Slot - 1;
                rooms.Add(node);
            }

            rooms.Sort((a, b) => a.NodeIndex.CompareTo(b.NodeIndex));
            return true;
        }

        private static bool TryBuildGeneratedMiddleLayers(
            StageDefinition stage, IReadOnlyList<MapData> pool, bool removeRest, bool removeShop,
            Dictionary<int, List<GeneratedMapNodeData>> fixedRoomsByLayer,
            List<List<GeneratedMapNodeData>> layers)
        {
            const int bossOffset = 8;
            if (stage.BossLayer - stage.StartLayer != bossOffset)
                return false;

            bool fixedShop = false;
            bool fixedRest = false;
            foreach (List<GeneratedMapNodeData> fixedRooms in fixedRoomsByLayer.Values)
            {
                fixedShop |= fixedRooms.Exists(room => room.Type == "Shop");
                fixedRest |= fixedRooms.Exists(room => room.Type == "Rest");
            }

            int shopOffset = BattleRandom.Range(4, 6);
            if (fixedRoomsByLayer.ContainsKey(stage.StartLayer + shopOffset))
                shopOffset = 9 - shopOffset;

            bool addShop = !removeShop && !fixedShop &&
                           !fixedRoomsByLayer.ContainsKey(stage.StartLayer + shopOffset);
            bool addRest = !removeRest && !fixedRest &&
                           !fixedRoomsByLayer.ContainsKey(stage.StartLayer + 7);
            MapData shop = addShop ? FindMap(pool, stage.StageId, stage.ShopMapId) : null;
            MapData rest = addRest ? FindMap(pool, stage.StageId, stage.RestMapId) : null;
            if ((addShop && shop?.Type != "Shop") || (addRest && rest?.Type != "Rest"))
                return false;

            var sizes = new int[bossOffset];
            for (int offset = 1; offset < bossOffset; offset++)
                sizes[offset] = BattleRandom.Range(2, 4);

            int restCount = BattleRandom.Range(1, 3);
            int elite5 = BattleRandom.Range(0, Math.Min(2, sizes[5] - 1) + 1);
            int elite6 = elite5 == 2 ? 0 : BattleRandom.Range(0, Math.Min(2, sizes[6] - 1) + 1);
            int elite7Limit = Math.Min(elite5 == 2 ? 1 : 2, sizes[7] - restCount);
            int elite7 = BattleRandom.Range(0, elite7Limit + 1);
            if (elite5 + elite6 + elite7 == 0)
                elite5 = 1;

            bool fixed5 = fixedRoomsByLayer.TryGetValue(stage.StartLayer + 5, out var rooms5);
            bool fixed6 = fixedRoomsByLayer.TryGetValue(stage.StartLayer + 6, out var rooms6);
            bool fixed7 = fixedRoomsByLayer.TryGetValue(stage.StartLayer + 7, out var rooms7);
            if (fixed5 || fixed6 || fixed7)
            {
                if (fixed5)
                    elite5 = rooms5.FindAll(room => room.Type == "Elite").Count;
                if (fixed6)
                    elite6 = rooms6.FindAll(room => room.Type == "Elite").Count;
                if (fixed7)
                    elite7 = rooms7.FindAll(room => room.Type == "Elite").Count;

                if (!fixed6 && elite5 >= 2)
                    elite6 = 0;
                if (!fixed5 && elite6 >= 2)
                    elite5 = Math.Min(elite5, 1);
                if (!fixed7 && elite5 >= 2)
                    elite7 = Math.Min(elite7, 1);
                if (elite5 + elite6 + elite7 == 0)
                {
                    if (!fixed5) elite5 = 1;
                    else if (!fixed6) elite6 = 1;
                    else if (!fixed7 && sizes[7] > (addRest ? restCount : 0)) elite7 = 1;
                }
            }

            bool nextExtraIsBattle = BattleRandom.Range(0, 2) == 0;
            for (int offset = 1; offset < bossOffset; offset++)
            {
                int layer = stage.StartLayer + offset;
                if (fixedRoomsByLayer.TryGetValue(layer, out var fixedRooms))
                {
                    layers.Add(fixedRooms);
                    continue;
                }

                var rooms = new List<GeneratedMapNodeData>();
                if (offset == shopOffset && addShop)
                    rooms.Add(CreateNode(stage, layer, "Shop", shop, PickBackground(stage, layer)));
                if (offset == 7 && addRest)
                    for (int i = 0; i < restCount; i++)
                        rooms.Add(CreateNode(stage, layer, "Rest", rest, stage.RestBackground));

                int eliteCount = offset == 5 ? elite5 : offset == 6 ? elite6 : offset == 7 ? elite7 : 0;
                for (int i = 0; i < eliteCount; i++)
                    rooms.Add(CreateNode(stage, layer, "Elite", null, PickBackground(stage, layer)));

                int ordinaryCount = sizes[offset] - rooms.Count;
                int battleCount = ordinaryCount / 2;
                if (ordinaryCount % 2 != 0)
                {
                    if (nextExtraIsBattle)
                        battleCount++;
                    nextExtraIsBattle = !nextExtraIsBattle;
                }

                for (int i = 0; i < ordinaryCount; i++)
                {
                    GeneratedMapNodeData room = CreateNode(stage, layer,
                        i < battleCount ? "Common" : "Special", null, PickBackground(stage, layer));
                    if (room.Type == "Common")
                        room.CommonBattleGroup = offset <= 2 ? "Weak" : "Normal";
                    rooms.Add(room);
                }
                layers.Add(rooms);
            }

            return true;
        }

        private static void AddReservedLayers(List<List<GeneratedMapNodeData>> roomsByLayer, StageDefinition stage)
        {
            for (int layer = stage.StartLayer; layer <= stage.BossLayer; layer++)
            {
                string type = layer == stage.StartLayer ? "Start" : layer == stage.BossLayer ? "Boss" : string.Empty;
                roomsByLayer.Add(new List<GeneratedMapNodeData>
                {
                    CreateNode(stage, layer, type, null, null)
                });
            }
        }

        public GameObject ResolveBackground(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (firstRecoveryBoss?.Background != null && firstRecoveryBoss.Background.name == id)
                return firstRecoveryBoss.Background;
            foreach (StageDefinition stage in stages)
            {
                if (stage == null)
                    continue;
                if (stage.AreaBackground != null && stage.AreaBackground.name == id)
                    return stage.AreaBackground;
                if (stage.RestBackground != null && stage.RestBackground.name == id)
                    return stage.RestBackground;
                foreach (BossChoice choice in stage.Bosses)
                    if (choice?.Background != null && choice.Background.name == id)
                        return choice.Background;
                foreach (LayerBackgrounds layer in stage.LayerBackgrounds)
                    if (layer != null)
                        foreach (GameObject choice in layer.Choices)
                            if (choice != null && choice.name == id)
                                return choice;
                foreach (AuthoredLayer layer in stage.MiddleLayers)
                    if (layer != null)
                        foreach (AuthoredRoom room in layer.Rooms)
                            if (room?.Background != null && room.Background.name == id)
                                return room.Background;
            }

            return null;
        }

        private static BossChoice PickBoss(List<BossChoice> choices)
        {
            int totalWeight = 0;
            foreach (BossChoice choice in choices)
                if (choice != null && !string.IsNullOrWhiteSpace(choice.MapId))
                    totalWeight += Math.Max(0, choice.Weight);

            if (totalWeight <= 0)
                return null;

            int roll = BattleRandom.Range(0, totalWeight);
            foreach (BossChoice choice in choices)
            {
                if (choice == null || string.IsNullOrWhiteSpace(choice.MapId))
                    continue;
                roll -= Math.Max(0, choice.Weight);
                if (roll < 0)
                    return choice;
            }
            return null;
        }

        private static GameObject PickBackground(StageDefinition stage, int layer)
        {
            foreach (LayerBackgrounds range in stage.LayerBackgrounds)
                if (range != null && layer >= range.FirstLayer && layer <= range.LastLayer &&
                    range.Choices.Length > 0)
                    return range.Choices[BattleRandom.Range(0, range.Choices.Length)];
            return null;
        }

        private static MapData FindMap(IReadOnlyList<MapData> pool, string stageId, string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            foreach (MapData map in pool)
                if (map != null && string.Equals(map.MapId, id, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(map.Stage, stageId, StringComparison.OrdinalIgnoreCase))
                    return map;
            return null;
        }

        private static GeneratedMapNodeData CreateNode(
            StageDefinition stage, int layer, string type, MapData map, GameObject background) =>
            new()
            {
                LayerIndex = layer,
                StageId = stage.StageId,
                Type = type,
                MapId = map?.MapId,
                EventId = map?.EventId,
                IsMapIdOverride = map != null,
                BackgroundId = background != null ? background.name : string.Empty
            };


        private sealed class LayerLayout
        {
            public readonly GeneratedMapNodeData[] Nodes;
            public readonly int[] Slots;

            public LayerLayout(GeneratedMapNodeData[] nodes, int[] slots)
            {
                Nodes = nodes;
                Slots = slots;
            }
        }

        private static bool TryConnectLayers(
            List<List<GeneratedMapNodeData>> roomsByLayer, HashSet<int> authoredLayers,
            List<GeneratedMapNodeData> nodes)
        {
            var layouts = new List<LayerLayout>[roomsByLayer.Count];
            for (int layer = 0; layer < layouts.Length; layer++)
            {
                List<GeneratedMapNodeData> rooms = roomsByLayer[layer];
                if (rooms.Count == 1)
                {
                    layouts[layer] = new List<LayerLayout>
                    {
                        new LayerLayout(new[] { rooms[0] }, new[] { 0 })
                    };
                    continue;
                }

                if (authoredLayers.Contains(layer))
                {
                    var slots = new int[rooms.Count];
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = (rooms[i].NodeIndex - 1) % SlotsPerLayer;
                    layouts[layer] = new List<LayerLayout> { new LayerLayout(rooms.ToArray(), slots) };
                    continue;
                }

                layouts[layer] = new List<LayerLayout>();
                CollectLayouts(rooms, 0, 0, 0, new GeneratedMapNodeData[rooms.Count],
                    new int[rooms.Count], layouts[layer]);
                for (int i = layouts[layer].Count - 1; i > 0; i--)
                {
                    int swap = BattleRandom.Range(0, i + 1);
                    (layouts[layer][i], layouts[layer][swap]) = (layouts[layer][swap], layouts[layer][i]);
                }
            }

            var chosen = new LayerLayout[layouts.Length];
            var edges = new List<(int from, int to)>[layouts.Length - 1];
            var failed = new HashSet<(int layer, int layout, int safeMask, int repeatMask)>();
            chosen[0] = layouts[0][0];

            if (!FindConnectedLayouts(layouts, 0, 0, 1, 0, chosen, edges, failed))
                return false;

            for (int layer = 0; layer < chosen.Length; layer++)
            {
                LayerLayout layout = chosen[layer];
                int rowCount = layout.Nodes.Length == 1 ? 1 : SlotsPerLayer;
                for (int row = 0; row < layout.Nodes.Length; row++)
                {
                    GeneratedMapNodeData node = layout.Nodes[row];
                    int slot = layout.Slots[row];
                    node.NodeIndex = layer == 0 ? 0 : 1 + (layer - 1) * SlotsPerLayer + slot;
                    node.Position = BattleMapLayoutUtility.CalculatePosition(layer, slot, rowCount);
                    nodes.Add(node);
                }
            }

            for (int layer = 0; layer < edges.Length; layer++)
                foreach (var (from, to) in edges[layer])
                    chosen[layer].Nodes[from].NextNodeIndices.Add(chosen[layer + 1].Nodes[to].NodeIndex);

            return true;
        }

        private static void CollectLayouts(
            List<GeneratedMapNodeData> rooms, int slot, int usedRooms, int count,
            GeneratedMapNodeData[] selected, int[] slots, List<LayerLayout> layouts)
        {
            if (count == rooms.Count)
            {
                layouts.Add(new LayerLayout((GeneratedMapNodeData[])selected.Clone(), (int[])slots.Clone()));
                return;
            }

            if (SlotsPerLayer - slot < rooms.Count - count)
                return;

            for (int i = 0; i < rooms.Count; i++)
            {
                int bit = 1 << i;
                if ((usedRooms & bit) != 0)
                    continue;

                selected[count] = rooms[i];
                slots[count] = slot;
                CollectLayouts(rooms, slot + 1, usedRooms | bit, count + 1, selected, slots, layouts);
            }

            CollectLayouts(rooms, slot + 1, usedRooms, count, selected, slots, layouts);
        }

        // One bit per node: at least one incoming path already has two rooms of this type.
        private static bool RepeatsLimitedType(GeneratedMapNodeData from, GeneratedMapNodeData to) =>
            from.Type == to.Type && (to.Type == "Special" || to.Type == "Common");

        private static bool FindConnectedLayouts(
            List<LayerLayout>[] layouts, int layer, int layoutIndex, int safeMask, int repeatMask,
            LayerLayout[] chosen, List<(int from, int to)>[] edges,
            HashSet<(int layer, int layout, int safeMask, int repeatMask)> failed)
        {
            if (layer == layouts.Length - 1)
                return true;

            var state = (layer, layoutIndex, safeMask, repeatMask);
            if (failed.Contains(state))
                return false;

            LayerLayout from = layouts[layer][layoutIndex];
            for (int i = 0; i < layouts[layer + 1].Count; i++)
            {
                LayerLayout to = layouts[layer + 1][i];
                foreach (var (nextSafeMask, nextRepeatMask, links) in GetConnections(from, to, safeMask, repeatMask))
                {
                    chosen[layer + 1] = to;
                    edges[layer] = links;
                    if (FindConnectedLayouts(layouts, layer + 1, i, nextSafeMask, nextRepeatMask, chosen, edges, failed))
                        return true;
                }
            }

            failed.Add(state);
            return false;
        }

        private static IEnumerable<(int safeMask, int repeatMask, List<(int from, int to)> links)> GetConnections(
            LayerLayout from, LayerLayout to, int safeMask, int repeatMask)
        {
            var candidates = new List<(int from, int to)>();
            bool hasFixedCenter = from.Nodes.Length == 1 || to.Nodes.Length == 1;
            for (int a = 0; a < from.Nodes.Length; a++)
                for (int b = 0; b < to.Nodes.Length; b++)
                    if ((hasFixedCenter || Math.Abs(from.Slots[a] - to.Slots[b]) <= 1) &&
                        !(from.Nodes[a].Type == "Elite" && to.Nodes[b].Type == "Elite") &&
                        ((repeatMask & (1 << a)) == 0 || !RepeatsLimitedType(from.Nodes[a], to.Nodes[b])))
                        candidates.Add((a, b));

            int requiredFrom = (1 << from.Nodes.Length) - 1;
            int requiredTo = (1 << to.Nodes.Length) - 1;
            var emitted = new HashSet<(int safeMask, int repeatMask)>();
            for (int mask = (1 << candidates.Count) - 1; mask > 0; mask--)
            {
                int coveredFrom = 0, coveredTo = 0, nextSafe = 0, nextRepeatMask = 0;
                var links = new List<(int from, int to)>();
                bool crossed = false;
                for (int edge = 0; edge < candidates.Count; edge++)
                {
                    if ((mask & (1 << edge)) == 0)
                        continue;

                    var link = candidates[edge];
                    foreach (var old in links)
                        if (old.from < link.from && old.to > link.to)
                        {
                            crossed = true;
                            break;
                        }

                    if (crossed)
                        break;

                    coveredFrom |= 1 << link.from;
                    coveredTo |= 1 << link.to;
                    if ((safeMask & (1 << link.from)) != 0 && to.Nodes[link.to].Type != "Elite")
                        nextSafe |= 1 << link.to;
                    if (RepeatsLimitedType(from.Nodes[link.from], to.Nodes[link.to]))
                        nextRepeatMask |= 1 << link.to;
                    links.Add(link);
                }

                if (!crossed && coveredFrom == requiredFrom && coveredTo == requiredTo &&
                    nextSafe != 0 && emitted.Add((nextSafe, nextRepeatMask)))
                    yield return (nextSafe, nextRepeatMask, links);
            }
        }
    }
}
