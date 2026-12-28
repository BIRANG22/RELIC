using System;
using System.Collections.Generic;
using Relic.Gameplay.Battle;

namespace Relic.Gameplay.Data
{
    [System.Serializable]
    public class MapRuntimeData
    {
        public string SelectedChapterId;

        public string CurrentStage;
        public string CurrentMapId;
        public int CurrentNodeIndex = -1;

        public string CurrentSceneName;

        public List<string> ClearedMapIds = new();
        public List<string> VisitedMapIds = new();

        public bool IsBossUnlocked;
        public bool IsRunInitialized;
        public bool IsManualMapTemplate;
        public string ManualMapTemplateKey;
        public string MapGenerationKey;
#if UNITY_EDITOR
        [NonSerialized] public ManualBattleMapTemplate SeedSource;
#endif
        public bool HasMapSeed;
        public int MapSeedId;
        public EventNodeRandomState EventRandom;
        public RoomRandomState RoomRandom;

        public RoomRandomState GetRoomRandom()
        {
            if (!HasMapSeed)
                return null;

            // The start room can open before a node has been selected.
            if (RoomRandom == null || RoomRandom.NodeIndex != CurrentNodeIndex ||
                RoomRandom.Shop == null || RoomRandom.Shop.State == 0)
                RoomRandom = new RoomRandomState(MapSeedId, CurrentNodeIndex);
            return RoomRandom;
        }

        public EventNodeRandomState GetEventRandom()
        {
            if (!HasMapSeed || CurrentNodeIndex < 0)
                return null;

            if (EventRandom == null || EventRandom.NodeIndex != CurrentNodeIndex ||
                EventRandom.Rewards == null || EventRandom.Rewards.State == 0 ||
                EventRandom.Dice == null || EventRandom.Coin == null || EventRandom.Chance == null)
                EventRandom = new EventNodeRandomState(MapSeedId, CurrentNodeIndex);
            return EventRandom;
        }

        public void InitializeMapSeed(int? fixedSeed)
        {
            if (HasMapSeed)
                return;

            MapSeedId = fixedSeed ?? Guid.NewGuid().GetHashCode();
            HasMapSeed = true;
        }

        public List<GeneratedMapNodeData> GeneratedNodes = new();
        public ExpeditionRouteState ExpeditionRoute;
    }

    [Serializable]
    public sealed class RoomRandomState
    {
        public int NodeIndex;
        public BattleRandomState Shop = new();
        public BattleRandomState Meditation = new();
        public BattleRandomState FillSlots = new();
        public BattleRandomState StartRelics = new();
        public BattleRandomState StartSkills = new();
        public BattleRandomState StartCards = new();
        public BattleRandomState ShopCards = new();

        public RoomRandomState() { }

        public RoomRandomState(int mapSeed, int nodeIndex)
        {
            NodeIndex = nodeIndex;
            Shop.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x53484F50u));
            Meditation.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x4D454449u));
            FillSlots.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x46494C4Cu));
            StartRelics.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x5352454Cu));
            StartSkills.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x53534B4Cu));
            StartCards.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x53435244u));
            ShopCards.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x53484344u));
        }
    }

    public static class BattleNodeRandom
    {
        internal static int Seed(int mapSeed, int nodeIndex, uint stream)
        {
            uint key = unchecked((uint)mapSeed + (uint)nodeIndex * 0x9E3779B9u);
            return Mix(key ^ stream);
        }

        // Mix nearby node IDs before the first xorshift draw.
        private static int Mix(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x7FEB352Du;
                value = (value ^ (value >> 15)) * 0x846CA68Bu;
                return (int)(value ^ (value >> 16));
            }
        }

        // Only on a new entry. Continue restores the checkpoint's full random state.
        public static void BeginCombat(MapRuntimeData map)
        {
            if (map?.HasMapSeed == true && map.CurrentNodeIndex >= 0)
                BattleRandom.SetSeed(Seed(map.MapSeedId, map.CurrentNodeIndex, 0x46494748u));
        }

        public static BattleRandom.MapScope Rewards(MapRuntimeData map) =>
            map?.HasMapSeed == true && map.CurrentNodeIndex >= 0
                ? new BattleRandom.MapScope(Seed(map.MapSeedId, map.CurrentNodeIndex, 0x4C4F4F54u))
                : default;
    }

    // The route only advances. Chained choices on the same node share these saved streams.
    [Serializable]
    public sealed class EventNodeRandomState
    {
        public int NodeIndex;
        public BattleRandomState Rewards = new();
        public BattleRandomState Dice = new();
        public BattleRandomState Coin = new();
        public BattleRandomState Chance = new();

        // Serializers populate the stored stream states without reseeding them.
        public EventNodeRandomState() { }

        public EventNodeRandomState(int mapSeed, int nodeIndex)
        {
            NodeIndex = nodeIndex;
            Rewards.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x52455744u));
            Dice.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x44494345u));
            Coin.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x434F494Eu));
            Chance.Reset(BattleNodeRandom.Seed(mapSeed, nodeIndex, 0x52415445u));
        }

        public static int RewardIndex(MapRuntimeData map, int count) =>
            map?.GetEventRandom()?.Rewards.Range(0, count) ?? BattleRandom.Range(0, count);

        public static int Die(MapRuntimeData map) =>
            map?.GetEventRandom()?.Dice.Range(1, 7) ?? BattleRandom.Range(1, 7);

        public static bool Heads(MapRuntimeData map) =>
            (map?.GetEventRandom()?.Coin.Range(0, 2) ?? BattleRandom.Range(0, 2)) == 0;

        public static float ChanceValue(MapRuntimeData map) =>
            map?.GetEventRandom()?.Chance.Value() ?? BattleRandom.Value();
    }

    public static class BattleMapRuntimeGenerationPolicy
    {
        public static bool ShouldRegenerate(MapRuntimeData runtime, string generationKey)
        {
            if (runtime == null)
                return false;

            bool hasGeneratedNodes = runtime.GeneratedNodes != null && runtime.GeneratedNodes.Count > 0;

            if (!runtime.IsRunInitialized || !hasGeneratedNodes)
                return true;

            // 이미 생성된 탐사 지도는 저장 시점의 노드 구성을 유지합니다.
            // 템플릿이나 생성 버전이 변경되어도 저장된 지도를 재추첨하지 않습니다.
            // 새 탐사는 IsRunInitialized=false인 새 MapRuntimeData에서 생성합니다.
            return false;
        }

        public static void ResetProgressForRegeneratedMap(MapRuntimeData runtime)
        {
            if (runtime == null)
                return;

            runtime.ClearedMapIds ??= new();
            runtime.VisitedMapIds ??= new();

            int currentNodeIndex = runtime.CurrentNodeIndex;
            string currentNodeKey = currentNodeIndex.ToString();
            bool wasCurrentNodeCleared = ContainsNodeKey(runtime.ClearedMapIds, currentNodeKey);
            bool wasCurrentNodeVisited = ContainsNodeKey(runtime.VisitedMapIds, currentNodeKey);

            runtime.ClearedMapIds.Clear();
            runtime.VisitedMapIds.Clear();

            GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(runtime);
            if (currentNode != null)
            {
                runtime.CurrentMapId = currentNode.MapId ?? string.Empty;

                if (wasCurrentNodeVisited || wasCurrentNodeCleared)
                    runtime.VisitedMapIds.Add(currentNodeKey);

                if (wasCurrentNodeCleared)
                    runtime.ClearedMapIds.Add(currentNodeKey);
            }
            else
            {
                runtime.CurrentMapId = string.Empty;
                runtime.CurrentNodeIndex = -1;
            }

            runtime.IsBossUnlocked = false;
        }

        private static bool ContainsNodeKey(List<string> nodeKeys, string nodeKey)
        {
            if (nodeKeys == null || string.IsNullOrWhiteSpace(nodeKey))
                return false;

            for (int i = 0; i < nodeKeys.Count; i++)
            {
                if (string.Equals(nodeKeys[i], nodeKey, System.StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }

    public static class MapRuntimeProgressUtility
    {
        public static bool HasUnclearedCurrentNode(MapRuntimeData runtime)
        {
            if (runtime == null || runtime.CurrentNodeIndex < 0)
                return false;

            if (IsCurrentNodeCleared(runtime))
                return false;

            return FindCurrentNode(runtime) != null;
        }

        public static bool IsCurrentNodeCleared(MapRuntimeData runtime)
        {
            if (runtime == null || runtime.CurrentNodeIndex < 0 || runtime.ClearedMapIds == null)
                return false;

            string nodeKey = runtime.CurrentNodeIndex.ToString();
            return ContainsNodeKey(runtime, nodeKey);
        }

        public static bool MarkCurrentNodeCleared(MapRuntimeData runtime)
        {
            if (runtime == null || runtime.CurrentNodeIndex < 0)
                return false;

            runtime.ClearedMapIds ??= new();

            string nodeKey = runtime.CurrentNodeIndex.ToString();
            if (ContainsNodeKey(runtime, nodeKey))
                return false;

            runtime.ClearedMapIds.Add(nodeKey);
            return true;
        }

        public static GeneratedMapNodeData FindCurrentNode(MapRuntimeData runtime)
        {
            if (runtime == null || runtime.GeneratedNodes == null)
                return null;

            for (int i = 0; i < runtime.GeneratedNodes.Count; i++)
            {
                GeneratedMapNodeData node = runtime.GeneratedNodes[i];

                if (node != null && node.NodeIndex == runtime.CurrentNodeIndex)
                    return node;
            }

            return null;
        }

        public static GeneratedMapNodeData FindStartNode(MapRuntimeData runtime)
        {
            if (runtime?.GeneratedNodes == null)
                return null;

            // 시작 지점은 방 Type이 아니라 지도 구조의 Layer 0으로 결정한다.
            // 따라서 Layer 0에 Special 이벤트를 배치해도 새 탐사 시작 시 바로 해당 노드를 연다.
            for (int i = 0; i < runtime.GeneratedNodes.Count; i++)
            {
                GeneratedMapNodeData node = runtime.GeneratedNodes[i];
                if (node != null && node.LayerIndex == 0)
                    return node;
            }

            // 기존/레거시 데이터 호환용 fallback.
            for (int i = 0; i < runtime.GeneratedNodes.Count; i++)
            {
                GeneratedMapNodeData node = runtime.GeneratedNodes[i];
                if (node != null && string.Equals(node.Type, "Start", StringComparison.Ordinal))
                    return node;
            }

            return null;
        }

        public static List<GeneratedMapNodeData> CollectSelectableNextNodes(
            MapRuntimeData runtime,
            int maxCount = 3)
        {
            List<GeneratedMapNodeData> result = new();

            if (runtime == null || maxCount <= 0 || !IsCurrentNodeCleared(runtime))
                return result;

            GeneratedMapNodeData currentNode = FindCurrentNode(runtime);
            if (currentNode?.NextNodeIndices == null || runtime.GeneratedNodes == null)
                return result;

            for (int i = 0; i < currentNode.NextNodeIndices.Count && result.Count < maxCount; i++)
            {
                int nextNodeIndex = currentNode.NextNodeIndices[i];

                for (int j = 0; j < runtime.GeneratedNodes.Count; j++)
                {
                    GeneratedMapNodeData candidate = runtime.GeneratedNodes[j];
                    if (candidate == null || candidate.NodeIndex != nextNodeIndex || !IsExpeditionNodePlayable(runtime, candidate))
                        continue;

                    result.Add(candidate);
                    break;
                }
            }

            return result;
        }

        public static bool IsExpeditionNodePlayable(MapRuntimeData runtime, GeneratedMapNodeData node) =>
            node != null && (runtime?.ExpeditionRoute == null ||
                node.LayerIndex <= runtime.ExpeditionRoute.LastPlayableLayer);

        public static bool IsExpeditionEnd(MapRuntimeData runtime)
        {
            return runtime?.ExpeditionRoute != null &&
                FindCurrentNode(runtime)?.LayerIndex == runtime.ExpeditionRoute.LastPlayableLayer;
        }

        public static bool IsPendingExpeditionRecovery(MapRuntimeData runtime)
        {
            return runtime?.ExpeditionRoute?.FirstRecovery == true &&
                FindCurrentNode(runtime)?.LayerIndex == runtime.ExpeditionRoute.FirstBossLayer;
        }

        public static bool IsNodeClickableFromCurrentProgress(
            MapRuntimeData runtime,
            GeneratedMapNodeData node)
        {
            if (runtime == null || !IsExpeditionNodePlayable(runtime, node))
                return false;

            if (runtime.CurrentNodeIndex < 0)
                return string.Equals(node.Type, "Start", StringComparison.Ordinal);

            GeneratedMapNodeData currentNode = FindCurrentNode(runtime);
            if (currentNode == null)
                return false;

            if (!IsCurrentNodeCleared(runtime))
                return node.NodeIndex == runtime.CurrentNodeIndex;

            if (currentNode.NextNodeIndices == null)
                return false;

            return currentNode.NextNodeIndices.Contains(node.NodeIndex);
        }

        private static bool ContainsNodeKey(MapRuntimeData runtime, string nodeKey)
        {
            if (runtime?.ClearedMapIds == null || string.IsNullOrWhiteSpace(nodeKey))
                return false;

            for (int i = 0; i < runtime.ClearedMapIds.Count; i++)
            {
                if (string.Equals(runtime.ClearedMapIds[i], nodeKey, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}
