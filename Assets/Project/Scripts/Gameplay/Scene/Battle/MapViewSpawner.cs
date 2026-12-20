using System;
using System.Collections.Generic;
using UnityEngine;
using Relic.Gameplay.Data;

public class MapViewSpawner : MonoBehaviour
{
    [SerializeField] private MapNodeView nodePrefab;
    [SerializeField] private MapLineView linePrefab;

    [SerializeField] private RectTransform nodeRoot;
    [SerializeField] private RectTransform lineRoot;

    [Header("Map Vision Limit Fog")]
    [Tooltip("시야제한 효과가 활성화되었을 때 표시할 MapPanel/Fog입니다. 비워두면 계층에서 자동으로 찾습니다.")]
    [SerializeField] private GameObject visionLimitFog;

    [Header("Node Layout")]
    [SerializeField, Min(0f)] private float nodeGapX = 200f;
    [SerializeField, Min(0f)] private float nodeGapY = 80f;

    [Header("Map Layout")]
    [SerializeField] private RectTransform mapRect;
    [SerializeField, Min(0f)] private float mapWidth = 2730f;

    private readonly Dictionary<int, MapNodeView> spawnedNodes = new();

    private readonly List<MapNodeView> nodePool = new();
    private readonly List<MapLineView> linePool = new();
    private readonly Dictionary<int, GeneratedMapNodeData> nodesByIndex = new();
    private readonly List<(Vector2 From, Vector2 To)> linePositions = new();
    private MapCategoryHighlightController categoryHighlightController;
    private int usedNodes, usedLines;
    private bool hasSpawned;

    internal System.Collections.IEnumerator WarmUp(MapRuntimeData runtime)
    {
        yield return null;
        if (hasSpawned || runtime?.GeneratedNodes == null || !nodePrefab || !linePrefab || !nodeRoot || !lineRoot)
            yield break;

        int nodeCount = 0, lineCount = 0;
        foreach (var node in runtime.GeneratedNodes)
        {
            if (!IsNodeVisible(runtime, node)) continue;
            nodeCount++;
            lineCount += node.NextNodeIndices?.Count ?? 0;
        }

        while (!hasSpawned && !gameObject.activeInHierarchy &&
               (nodePool.Count < nodeCount || linePool.Count < lineCount))
        {
            for (int i = 0; i < 3; i++)
            {
                if (nodePool.Count < nodeCount)
                    AddView(nodePool, nodePrefab, nodeRoot).gameObject.SetActive(false);
                else if (linePool.Count < lineCount)
                    AddView(linePool, linePrefab, lineRoot).gameObject.SetActive(false);
                else break;
            }
            yield return null;
        }
    }

    private static T AddView<T>(List<T> pool, T prefab, Transform parent) where T : Component
    {
        T view = Instantiate(prefab, parent);
        pool.Add(view);
        return view;
    }

    private static T Acquire<T>(List<T> pool, T prefab, Transform parent, int index) where T : Component
    {
        T view = index < pool.Count ? pool[index] : AddView(pool, prefab, parent);
        if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
        return view;
    }

    private static void HideUnused<T>(List<T> pool, int used) where T : Component
    {
        for (int i = used; i < pool.Count && pool[i].gameObject.activeSelf; i++)
            pool[i].gameObject.SetActive(false);
    }

    private bool hasCapturedMapBasePosition;
    private Vector2 mapBaseAnchoredPosition;

    private List<GeneratedMapNodeData> lastNodes;
    private Action<GeneratedMapNodeData> lastOnNodeClicked;
    private Action<GeneratedMapNodeData, Sprite> lastOnNodeHovered;
    private Action lastOnNodeHoverExited;

    private void ApplyMapVisionFog()
    {
        if (visionLimitFog == null)
            visionLimitFog = FindFogInMapPanel();

        if (visionLimitFog != null)
            visionLimitFog.SetActive(BattleErosionEffectService.ShouldLimitMapVision);
    }

    private GameObject FindFogInMapPanel()
    {
        // MapViewSpawner가 Map, ViewPort 또는 MapArea 아래에 있어도 MapPanel/Fog를 찾습니다.
        Transform current = nodeRoot != null ? nodeRoot : transform;
        while (current != null)
        {
            if (current.GetComponent<BattleMapPanel>() != null)
            {
                Transform fog = current.Find("Fog");
                return fog != null ? fog.gameObject : null;
            }
            current = current.parent;
        }
        return null;
    }

    public void Spawn(
        List<GeneratedMapNodeData> nodes,
        Action<GeneratedMapNodeData> onNodeClicked)
    {
        Spawn(nodes, onNodeClicked, null, null);
    }

    public void Spawn(List<GeneratedMapNodeData> nodes,
        Action<GeneratedMapNodeData> onNodeClicked,
        Action<GeneratedMapNodeData, Sprite> onNodeHovered,
        Action onNodeHoverExited)
    {
        hasSpawned = true;
        nodesByIndex.Clear();
        if (nodes != null)
            foreach (var node in nodes)
                if (node != null) nodesByIndex[node.NodeIndex] = node;
        lastNodes = nodes;
        lastOnNodeClicked = onNodeClicked;
        lastOnNodeHovered = onNodeHovered;
        lastOnNodeHoverExited = onNodeHoverExited;

        ApplyMapVisionFog();
        MapRuntimeData runtime = DataManager.Instance?.MapRuntimeStore?.Get();
        ApplyMapWidth(runtime);
        ApplyMapProgressOffset(nodes, runtime);

        // 방 클리어 후 맵으로 돌아왔을 때 이전 카테고리 버튼 색상이 남지 않도록 초기화합니다.
        if (categoryHighlightController == null)
            categoryHighlightController = FindFirstObjectByType<MapCategoryHighlightController>();

        if (categoryHighlightController != null)
            categoryHighlightController.ResetHighlightForMapRefresh();

        spawnedNodes.Clear();
        usedNodes = usedLines = 0;
        if (nodes == null || nodes.Count == 0 || !nodePrefab || !linePrefab || !nodeRoot || !lineRoot)
        {
            HideUnused(nodePool, 0);
            HideUnused(linePool, 0);
        }
        if (nodes == null || nodes.Count == 0)
            return;

        if (nodePrefab == null || linePrefab == null)
        {
            Debug.LogWarning("[MapViewSpawner] NodePrefab 또는 LinePrefab이 연결되지 않았습니다.");
            return;
        }

        if (nodeRoot == null || lineRoot == null)
        {
            Debug.LogWarning("[MapViewSpawner] NodeRoot 또는 LineRoot가 연결되지 않았습니다.");
            return;
        }

        EnsureLineRootBehindNodeRoot();

        MapNodeIconDatabase iconDatabase = DataManager.Instance.MapNodeIconDatabase;

        for (int i = 0; i < nodes.Count; i++)
        {
            GeneratedMapNodeData data = nodes[i];
            if (!IsNodeVisible(runtime, data))
                continue;

            MapNodeView node = Acquire(nodePool, nodePrefab, nodeRoot, usedNodes++);

            RectTransform rect = node.GetComponent<RectTransform>();

            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = GetDisplayPosition(data.Position);
                rect.localScale = Vector3.one;
                rect.localRotation = Quaternion.identity;
            }

            node.Setup(data, iconDatabase, null, false);
            // 시야제한은 개별 아이콘을 끄지 않고 MapArea/Fog로 표현합니다.
            node.SetTypeIconHidden(false);
            node.SetProgressVisual(
                IsCurrentlyAvailable(runtime, data),
                IsVisitedOrCleared(runtime, data));

            spawnedNodes[data.NodeIndex] = node;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            GeneratedMapNodeData from = nodes[i];
            if (!IsNodeVisible(runtime, from))
                continue;

            for (int j = 0; j < from.NextNodeIndices.Count; j++)
            {
                int toIndex = from.NextNodeIndices[j];

                GeneratedMapNodeData to = GetNodeData(toIndex);

                if (to == null ||
                    (!IsNodeVisible(runtime, to) && !IsExpeditionBoundaryLink(runtime, from, to)))
                    continue;

                CreateLine(
                    GetDisplayPosition(from.Position),
                    GetDisplayPosition(to.Position),
                    IsCurrentOutgoingLineAvailable(runtime, from, to),
                    IsTraversedLine(runtime, from, to));
            }
        }
        HideUnused(nodePool, usedNodes);
        HideUnused(linePool, usedLines);
    }


    private static bool IsNodeVisible(MapRuntimeData runtime, GeneratedMapNodeData node) =>
        node != null && (runtime?.ExpeditionRoute == null || node.LayerIndex <= runtime.ExpeditionRoute.LastVisibleLayer);

    private static bool IsExpeditionBoundaryLink(
        MapRuntimeData runtime, GeneratedMapNodeData from, GeneratedMapNodeData to)
    {
        ExpeditionRouteState expedition = runtime?.ExpeditionRoute;
        return expedition != null && from.LayerIndex == expedition.FirstBossLayer &&
               to.LayerIndex == expedition.FirstBossLayer + 1;
    }

    private void ApplyMapWidth(MapRuntimeData runtime)
    {
        if (mapRect == null)
            return;

        ExpeditionRouteState route = runtime?.ExpeditionRoute;
        float width = route != null
            ? Mathf.Max(mapWidth, (route.LastVisibleLayer + 0.5f) * nodeGapX)
            : mapWidth;
        mapRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    private void ApplyMapProgressOffset(List<GeneratedMapNodeData> nodes, MapRuntimeData runtime)
    {
        if (mapRect == null || nodes == null || nodes.Count == 0)
            return;

        if (!hasCapturedMapBasePosition)
        {
            mapBaseAnchoredPosition = mapRect.anchoredPosition;
            hasCapturedMapBasePosition = true;
        }

        float targetX = mapBaseAnchoredPosition.x;

        GeneratedMapNodeData currentNode = GetNodeData(runtime != null ? runtime.CurrentNodeIndex : -1);
        if (currentNode != null && IsCleared(runtime, currentNode))
        {
            float sourceGapX = Mathf.Max(0.0001f, BattleMapLayoutUtility.LayerGap);
            float clearedLayer = Mathf.Max(0f, currentNode.Position.x / sourceGapX);
            float shiftLayer = Mathf.Max(0f, clearedLayer - 1f);
            targetX -= shiftLayer * nodeGapX;
        }

        Vector2 position = mapRect.anchoredPosition;
        position.x = targetX;
        mapRect.anchoredPosition = position;
    }


    private void EnsureLineRootBehindNodeRoot()
    {
        if (lineRoot == null || nodeRoot == null)
            return;

        // 같은 부모 아래에 있다면 LineRoot가 NodeRoot보다 먼저 그려지도록 배치합니다.
        // Unity UI는 같은 Canvas 안에서 뒤쪽 sibling이 위에 그려지므로,
        // 라인이 항상 노드 이미지 뒤에 가려지게 됩니다.
        if (lineRoot.parent == nodeRoot.parent && lineRoot.GetSiblingIndex() > nodeRoot.GetSiblingIndex())
            lineRoot.SetSiblingIndex(nodeRoot.GetSiblingIndex());
    }

    private Vector2 GetDisplayPosition(Vector2 sourcePosition)
    {
        float sourceGapX = Mathf.Max(0.0001f, BattleMapLayoutUtility.LayerGap);
        float sourceGapY = Mathf.Max(0.0001f, BattleMapLayoutUtility.RowGap);

        return new Vector2(
            sourcePosition.x / sourceGapX * nodeGapX,
            sourcePosition.y / sourceGapY * nodeGapY
        );
    }

    private GeneratedMapNodeData GetNodeData(int index) =>
        nodesByIndex.TryGetValue(index, out var node) ? node : null;

    private static bool IsCurrentlyAvailable(MapRuntimeData runtime, GeneratedMapNodeData node)
    {
        if (runtime == null || node == null)
            return false;

        return MapRuntimeProgressUtility.IsNodeClickableFromCurrentProgress(runtime, node);
    }


    private static bool IsCurrentOutgoingLineAvailable(
        MapRuntimeData runtime,
        GeneratedMapNodeData from,
        GeneratedMapNodeData to)
    {
        if (runtime == null || from == null || to == null)
            return false;

        return from.NodeIndex == runtime.CurrentNodeIndex &&
               IsCurrentlyAvailable(runtime, to);
    }

    private static bool IsCleared(MapRuntimeData runtime, GeneratedMapNodeData node)
    {
        if (runtime == null || node == null)
            return false;

        string nodeKey = node.NodeIndex.ToString();
        return runtime.ClearedMapIds != null && runtime.ClearedMapIds.Contains(nodeKey);
    }

    private static bool IsVisitedOrCleared(MapRuntimeData runtime, GeneratedMapNodeData node)
    {
        if (runtime == null || node == null)
            return false;

        string nodeKey = node.NodeIndex.ToString();

        bool visited = runtime.VisitedMapIds != null && runtime.VisitedMapIds.Contains(nodeKey);
        bool cleared = runtime.ClearedMapIds != null && runtime.ClearedMapIds.Contains(nodeKey);
        return visited || cleared;
    }

    private static bool IsTraversedLine(
        MapRuntimeData runtime,
        GeneratedMapNodeData from,
        GeneratedMapNodeData to)
    {
        return IsVisitedOrCleared(runtime, from) && IsVisitedOrCleared(runtime, to);
    }

    private void CreateLine(Vector2 from, Vector2 to, bool available, bool traversed)
    {
        int index = usedLines++;
        MapLineView line = Acquire(linePool, linePrefab, lineRoot, index);
        // Progress changes more often than the route geometry.
        if (index == linePositions.Count)
        {
            line.Setup(from, to);
            linePositions.Add((from, to));
        }
        else if (linePositions[index].From != from || linePositions[index].To != to)
        {
            line.Setup(from, to);
            linePositions[index] = (from, to);
        }
        line.SetProgressVisual(available, traversed);
    }

    public void HighlightCategory(string nodeType)
    {
        if (lastNodes == null)
            return;

        foreach (KeyValuePair<int, MapNodeView> pair in spawnedNodes)
        {
            MapNodeView nodeView = pair.Value;

            if (nodeView == null)
                continue;

            GeneratedMapNodeData data = GetNodeData(pair.Key);
            string displayType = MapNodeView.GetDisplayType(data);
            bool isMatch = data != null &&
                           string.Equals(displayType, nodeType, StringComparison.OrdinalIgnoreCase);

            nodeView.SetCategoryHighlighted(isMatch);
        }
    }

    /// <summary>
    /// 다음 방 선택지에 마우스를 올리면 해당 지도 노드만 카테고리 숨쉬기 효과를 적용합니다.
    /// </summary>
    public void SetNextChoiceNodeHighlighted(int nodeIndex, bool highlighted)
    {
        if (spawnedNodes.TryGetValue(nodeIndex, out MapNodeView nodeView) && nodeView != null)
            nodeView.SetCategoryHighlighted(highlighted);
    }

    public void ClearCategoryHighlight()
    {
        foreach (MapNodeView nodeView in spawnedNodes.Values)
        {
            if (nodeView != null)
                nodeView.SetCategoryHighlighted(false);
        }
    }

    /// <summary>
    /// NextNodeSelectionRoot에서 선택한 노드의 지도 X 표시 애니메이션을 재생합니다.
    /// 반환값이 false이면 해당 노드 뷰를 찾지 못한 경우입니다.
    /// </summary>
    public bool PlayNodeCheckAnimation(int nodeIndex, Action onCompleted)
    {
        if (!spawnedNodes.TryGetValue(nodeIndex, out MapNodeView nodeView) || nodeView == null)
            return false;

        ClearCategoryHighlight();
        nodeView.PlayCheckAnimation(onCompleted);
        return true;
    }

    public void Refresh()
    {
        Spawn(lastNodes, lastOnNodeClicked, lastOnNodeHovered, lastOnNodeHoverExited);
    }
}
