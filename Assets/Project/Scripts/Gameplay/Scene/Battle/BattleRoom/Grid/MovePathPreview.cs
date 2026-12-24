using System.Collections.Generic;
using UnityEngine;

public class MovePathPreview : MonoBehaviour
{
    private readonly struct MovePathTileRotation
    {
        public MovePathTileRotation(float y, float z)
        {
            Y = y;
            Z = z;
        }

        public float Y { get; }
        public float Z { get; }
    }

    private readonly struct MovePathTileConnection
    {
        public MovePathTileConnection(
            MovePathTileDirection incoming,
            MovePathTileDirection outgoing,
            MovePathTileRotation rotation)
        {
            Incoming = incoming;
            Outgoing = outgoing;
            Rotation = rotation;
        }

        public MovePathTileDirection Incoming { get; }
        public MovePathTileDirection Outgoing { get; }
        public MovePathTileRotation Rotation { get; }
    }

    [SerializeField] private GridManager gridManager;
    [SerializeField] private Transform spawnRoot;
    [SerializeField] private MovePathTileView tilePrefab;
    [SerializeField] private Vector3 tileOffset = new(0f, 0.03f, 0f);
    [SerializeField] private float tileScale = 0.7f;
    [SerializeField] private string sortingLayerName = "Unit";
    [SerializeField] private int sortingOrderOffset = 6;
    [SerializeField] private float ySortMultiplier = 100f;

    private readonly List<MovePathTileView> spawnedTiles = new();
    private readonly List<MovePathTileView> pooledTiles = new();
    private int shownStartGridIndex = -1;
    private readonly List<Vector2Int> shownSteps = new();
    private bool shownUsesColorOverride;
    private Color shownColorOverride = Color.white;
    private bool reportedMissingTilePrefab;

    public bool CanRenderPath => tilePrefab != null;

    public void ShowPath(int startGridIndex, IReadOnlyList<Vector2Int> moveSteps)
    {
        ShowPathInternal(startGridIndex, moveSteps, false, Color.white);
    }

    public void ShowPath(int startGridIndex, IReadOnlyList<Vector2Int> moveSteps, Color colorOverride)
    {
        ShowPathInternal(startGridIndex, moveSteps, true, colorOverride);
    }

    public void ShowFullPath(int startGridIndex, IReadOnlyList<Vector2Int> moveSteps, Color colorOverride)
    {
        if (moveSteps == null || moveSteps.Count <= 0)
        {
            Clear();
            return;
        }

        // 일반 이동은 최종 칸에 고스트가 표시되기 때문에 마지막 Move Path 타일을 생략합니다.
        // 돌진/후퇴 스킬 호버는 별도 도착 고스트 없이 경로 자체가 범위 표시이므로
        // 마지막 이동 칸까지 화살표가 보이도록 마지막 스텝을 한 번 더 붙여 렌더링합니다.
        List<Vector2Int> fullPathSteps = new(moveSteps.Count + 1);
        for (int i = 0; i < moveSteps.Count; i++)
            fullPathSteps.Add(moveSteps[i]);

        fullPathSteps.Add(moveSteps[moveSteps.Count - 1]);
        ShowPathInternal(startGridIndex, fullPathSteps, true, colorOverride);
    }

    private void ShowPathInternal(
        int startGridIndex,
        IReadOnlyList<Vector2Int> moveSteps,
        bool useColorOverride,
        Color colorOverride)
    {
        if (gridManager == null ||
            startGridIndex < 0 ||
            moveSteps == null ||
            moveSteps.Count <= 0 ||
            IsSelfFlipPath(moveSteps))
        {
            Clear();
            return;
        }

        if (tilePrefab == null)
        {
            ReportMissingTilePrefab();
            Clear();
            return;
        }

        EnsureSpawnRoot();

        if (IsSamePath(startGridIndex, moveSteps, useColorOverride, colorOverride))
            return;

        Clear();

        shownStartGridIndex = startGridIndex;
        shownSteps.AddRange(moveSteps);
        shownUsesColorOverride = useColorOverride;
        shownColorOverride = colorOverride;

        Vector2Int currentCoord = gridManager.IndexToCoord(startGridIndex);

        // Include the half-segment from the projected caster center to the first edge.
        for (int i = -1; i < moveSteps.Count - 1; i++)
        {
            bool atOrigin = i < 0;
            Vector2Int currentStep = moveSteps[atOrigin ? 0 : i];

            if (!IsCardinalStep(currentStep))
                continue;

            if (!atOrigin)
                currentCoord += currentStep;

            if (!gridManager.IsValidCoord(currentCoord))
                continue;

            int gridIndex = gridManager.CoordToIndex(currentCoord);
            GridCell gridCell = gridManager.GetCellByIndex(gridIndex);
            Vector3 worldPosition = gridManager.GetWorldPositionByIndex(gridIndex);
            MovePathTileKind kind = atOrigin
                ? (moveSteps.Count == 1 ? MovePathTileKind.StartEnd : MovePathTileKind.Start)
                : GetTileKind(i, moveSteps);
            MovePathTileConnection connection = atOrigin
                ? GetStartConnection(kind, currentCoord, currentStep)
                : GetTileConnection(kind, currentCoord, i, moveSteps);
            float scale = Mathf.Max(0f, tileScale);

            MovePathTileView tile = GetOrCreateTile();
            tile.name = $"Move Path Tile {gridIndex}";
            tile.gameObject.SetActive(true);
            tile.transform.position = worldPosition + (gridManager.UsesPlaneBoard
                ? gridManager.BoardPresentation.SurfaceOffset(tileOffset) + gridManager.BoardPresentation.Normal * 0.04f
                : tileOffset);
            tile.transform.localScale = Vector3.one * scale;
            tile.Apply(
                kind,
                connection.Incoming,
                connection.Outgoing,
                connection.Rotation.Y,
                connection.Rotation.Z,
                gridCell,
                scale);
            tile.ApplySorting(
                sortingLayerName,
                BattleWorldVfxSortUtility.CalculateSortingOrder(
                    gridManager.GetSortingCoordinate(worldPosition),
                    ySortMultiplier,
                    sortingOrderOffset));

            ApplyColorOverride(tile, useColorOverride, colorOverride);
            spawnedTiles.Add(tile);
        }
    }

    public void Clear()
    {
        for (int i = spawnedTiles.Count - 1; i >= 0; i--)
        {
            MovePathTileView tile = spawnedTiles[i];
            if (tile == null)
                continue;

            ClearColorOverride(tile);
            tile.gameObject.SetActive(false);
            pooledTiles.Add(tile);
        }

        spawnedTiles.Clear();
        shownStartGridIndex = -1;
        shownSteps.Clear();
        shownUsesColorOverride = false;
        shownColorOverride = Color.white;
    }

    private MovePathTileView GetOrCreateTile()
    {
        while (pooledTiles.Count > 0)
        {
            int lastIndex = pooledTiles.Count - 1;
            MovePathTileView pooled = pooledTiles[lastIndex];
            pooledTiles.RemoveAt(lastIndex);

            if (pooled == null)
                continue;

            if (pooled.transform.parent != spawnRoot)
                pooled.transform.SetParent(spawnRoot, false);

            return pooled;
        }

        return Instantiate(tilePrefab, spawnRoot);
    }

    public void ConfigureForTest(
        GridManager targetGridManager,
        MovePathTileView targetTilePrefab,
        Transform targetSpawnRoot)
    {
        gridManager = targetGridManager;
        tilePrefab = targetTilePrefab;
        spawnRoot = targetSpawnRoot;
    }

    public void BindGridManager(GridManager targetGridManager)
    {
        gridManager = targetGridManager;
    }

    private GameObject ownedSpawnRoot;

    private void OnDestroy()
    {
        if (ownedSpawnRoot == null) return;
        if (Application.isPlaying) Destroy(ownedSpawnRoot);
        else DestroyImmediate(ownedSpawnRoot);
    }

    private void EnsureSpawnRoot()
    {
        if (spawnRoot != null)
            return;

        GameObject rootObject = new("Move Path Preview Root");
        Transform parent = gridManager != null && gridManager.UsesPlaneBoard
            ? gridManager.BoardPresentation.BoardRoot
            : transform;
        rootObject.transform.SetParent(parent, false);
        if (parent != transform)
            ownedSpawnRoot = rootObject;
        spawnRoot = rootObject.transform;
    }

    private void ReportMissingTilePrefab()
    {
        if (reportedMissingTilePrefab)
            return;

        reportedMissingTilePrefab = true;
        Debug.LogWarning(
            "[MovePathPreview] tilePrefab is not assigned. Assign MovePathTile.prefab in the inspector.",
            this);
    }

    private bool IsSamePath(
        int startGridIndex,
        IReadOnlyList<Vector2Int> moveSteps,
        bool useColorOverride,
        Color colorOverride)
    {
        if (shownStartGridIndex != startGridIndex || shownSteps.Count != moveSteps.Count)
            return false;

        if (shownUsesColorOverride != useColorOverride)
            return false;

        if (useColorOverride && shownColorOverride != colorOverride)
            return false;

        for (int i = 0; i < moveSteps.Count; i++)
        {
            if (shownSteps[i] != moveSteps[i])
                return false;
        }

        return true;
    }

    private static void ApplyColorOverride(
        MovePathTileView tile,
        bool useColorOverride,
        Color colorOverride)
    {
        if (tile == null)
            return;

        MeshRenderer renderer = tile.GetComponent<MeshRenderer>();
        if (renderer == null)
            return;

        if (!useColorOverride)
        {
            renderer.SetPropertyBlock(null);
            return;
        }

        MaterialPropertyBlock block = new();
        renderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", colorOverride);
        block.SetColor("_Color", colorOverride);
        renderer.SetPropertyBlock(block);
    }

    private static void ClearColorOverride(MovePathTileView tile)
    {
        if (tile == null)
            return;

        MeshRenderer renderer = tile.GetComponent<MeshRenderer>();
        if (renderer != null)
            renderer.SetPropertyBlock(null);
    }

    private static bool IsSelfFlipPath(IReadOnlyList<Vector2Int> moveSteps)
    {
        return moveSteps.Count == 1 && moveSteps[0] == Vector2Int.zero;
    }

    private static bool IsCardinalStep(Vector2Int step)
    {
        return Mathf.Abs(step.x) + Mathf.Abs(step.y) == 1;
    }

    private static MovePathTileKind GetTileKind(int stepIndex, IReadOnlyList<Vector2Int> moveSteps)
    {
        Vector2Int currentStep = moveSteps[stepIndex];
        Vector2Int nextStep = moveSteps[stepIndex + 1];

        if (stepIndex >= moveSteps.Count - 2)
        {
            return currentStep == nextStep
                ? MovePathTileKind.End
                : MovePathTileKind.CornerEnd;
        }

        return currentStep == nextStep
            ? MovePathTileKind.Straight
            : MovePathTileKind.Corner;
    }

    private MovePathTileConnection GetStartConnection(
        MovePathTileKind kind, Vector2Int origin, Vector2Int step)
    {
        if (!TryGetVisualDirection(origin, origin + step, out MovePathTileDirection direction))
            TryGetLogicalDirection(step, out direction);

        return new MovePathTileConnection(direction, direction, GetRotation(kind, direction, direction, step));
    }

    private MovePathTileConnection GetTileConnection(
        MovePathTileKind kind,
        Vector2Int currentCoord,
        int stepIndex,
        IReadOnlyList<Vector2Int> moveSteps)
    {
        Vector2Int currentStep = moveSteps[stepIndex];
        Vector2Int nextStep = moveSteps[stepIndex + 1];
        Vector2Int previousCoord = currentCoord - currentStep;
        Vector2Int nextCoord = currentCoord + nextStep;

        if (!TryGetVisualDirection(previousCoord, currentCoord, out MovePathTileDirection incoming) &&
            !TryGetLogicalDirection(currentStep, out incoming))
        {
            incoming = MovePathTileDirection.Right;
        }

        MovePathTileDirection outgoing;

        if (kind == MovePathTileKind.Corner || kind == MovePathTileKind.CornerEnd)
        {
            if (!TryGetVisualDirection(currentCoord, nextCoord, out outgoing) &&
                !TryGetLogicalDirection(nextStep, out outgoing))
            {
                outgoing = incoming;
            }
        }
        else
        {
            outgoing = incoming;
        }

        return new MovePathTileConnection(
            incoming,
            outgoing,
            GetRotation(kind, incoming, outgoing, currentStep));
    }

    private static MovePathTileRotation GetRotation(
        MovePathTileKind kind,
        MovePathTileDirection incoming,
        MovePathTileDirection outgoing,
        Vector2Int currentStep)
    {
        if (kind == MovePathTileKind.CornerEnd)
            return CornerEndToRotation(incoming, outgoing);

        if (kind == MovePathTileKind.Corner)
            return new MovePathTileRotation(0f, CornerToRotation(incoming, outgoing));

        return new MovePathTileRotation(0f, DirectionToRotation(currentStep));
    }

    private static float DirectionToRotation(Vector2Int direction)
    {
        if (direction == Vector2Int.up)
            return 270f;

        if (direction == Vector2Int.left)
            return 180f;

        if (direction == Vector2Int.down)
            return 90f;

        return 0f;
    }

    private bool TryGetVisualDirection(
        Vector2Int fromCoord,
        Vector2Int toCoord,
        out MovePathTileDirection direction)
    {
        direction = MovePathTileDirection.Right;

        if (gridManager == null ||
            !gridManager.IsValidCoord(fromCoord) ||
            !gridManager.IsValidCoord(toCoord))
        {
            return false;
        }

        Vector3 from = gridManager.GetWorldPositionByIndex(gridManager.CoordToIndex(fromCoord));
        Vector3 to = gridManager.GetWorldPositionByIndex(gridManager.CoordToIndex(toCoord));
        Vector3 delta = to - from;
        if (gridManager.UsesPlaneBoard)
        {
            Vector3 local = gridManager.BoardPresentation.BoardRoot.InverseTransformVector(delta);
            delta = new Vector3(local.x, local.z, 0f);
        }

        if (Mathf.Approximately(delta.x, 0f) &&
            Mathf.Approximately(delta.y, 0f))
        {
            return false;
        }

        if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
        {
            direction = delta.x >= 0f
                ? MovePathTileDirection.Right
                : MovePathTileDirection.Left;
            return true;
        }

        direction = delta.y >= 0f
            ? MovePathTileDirection.Up
            : MovePathTileDirection.Down;
        return true;
    }

    private static bool TryGetLogicalDirection(
        Vector2Int step,
        out MovePathTileDirection direction)
    {
        if (step == Vector2Int.right)
        {
            direction = MovePathTileDirection.Right;
            return true;
        }

        if (step == Vector2Int.left)
        {
            direction = MovePathTileDirection.Left;
            return true;
        }

        if (step == Vector2Int.up)
        {
            direction = MovePathTileDirection.Up;
            return true;
        }

        if (step == Vector2Int.down)
        {
            direction = MovePathTileDirection.Down;
            return true;
        }

        direction = MovePathTileDirection.Right;
        return false;
    }

    private static float CornerToRotation(MovePathTileDirection incoming, MovePathTileDirection outgoing)
    {
        if (incoming == MovePathTileDirection.Right && outgoing == MovePathTileDirection.Down)
            return 0f;

        if (incoming == MovePathTileDirection.Up && outgoing == MovePathTileDirection.Left)
            return 0f;

        if (incoming == MovePathTileDirection.Up && outgoing == MovePathTileDirection.Right)
            return 90f;

        if (incoming == MovePathTileDirection.Left && outgoing == MovePathTileDirection.Down)
            return 90f;

        if (incoming == MovePathTileDirection.Down && outgoing == MovePathTileDirection.Right)
            return 180f;

        if (incoming == MovePathTileDirection.Left && outgoing == MovePathTileDirection.Up)
            return 180f;

        if (incoming == MovePathTileDirection.Right && outgoing == MovePathTileDirection.Up)
            return 270f;

        if (incoming == MovePathTileDirection.Down && outgoing == MovePathTileDirection.Left)
            return 270f;

        return 0f;
    }

    private static MovePathTileRotation CornerEndToRotation(
        MovePathTileDirection incoming,
        MovePathTileDirection outgoing)
    {
        if (incoming == MovePathTileDirection.Right && outgoing == MovePathTileDirection.Down)
            return new MovePathTileRotation(0f, 0f);

        if (incoming == MovePathTileDirection.Up && outgoing == MovePathTileDirection.Right)
            return new MovePathTileRotation(0f, 90f);

        if (incoming == MovePathTileDirection.Left && outgoing == MovePathTileDirection.Up)
            return new MovePathTileRotation(0f, 180f);

        if (incoming == MovePathTileDirection.Down && outgoing == MovePathTileDirection.Left)
            return new MovePathTileRotation(0f, 270f);

        if (incoming == MovePathTileDirection.Left && outgoing == MovePathTileDirection.Down)
            return new MovePathTileRotation(180f, 0f);

        if (incoming == MovePathTileDirection.Up && outgoing == MovePathTileDirection.Left)
            return new MovePathTileRotation(180f, 90f);

        if (incoming == MovePathTileDirection.Right && outgoing == MovePathTileDirection.Up)
            return new MovePathTileRotation(180f, 180f);

        if (incoming == MovePathTileDirection.Down && outgoing == MovePathTileDirection.Right)
            return new MovePathTileRotation(180f, 270f);

        return new MovePathTileRotation(0f, 0f);
    }
}
