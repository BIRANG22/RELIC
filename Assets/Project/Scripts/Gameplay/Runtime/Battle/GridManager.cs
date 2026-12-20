using System;
using System.Collections.Generic;
using UnityEngine;

public enum BattleExecutionRangeType
{
    AttackOrDebuff,
    Buff,
    Move
}

public class GridManager : MonoBehaviour
{
    [Header("Grid Size")]
    [SerializeField] private int width = 7;
    [SerializeField] private int height = 5;

    [Header("Cells")]
    [SerializeField] private GridCell[] cells;

    [Header("Battle Execution Range Colors")]
    [SerializeField] private Color executionAttackDebuffColor = Color.red;
    [SerializeField] private Color executionBuffColor = Color.blue;
    // Move actions do not alter the grid tint.

    [SerializeField] private BattleBoardPresentation boardPresentation;
    public BattleBoardPresentation BoardPresentation => boardPresentation;
    public float GetSortingCoordinate(Vector3 world) => UsesPlaneBoard
        ? boardPresentation.GetSortingCoordinate(world) : world.y;
    public float GetSortingCoordinateByIndex(int index) => GetSortingCoordinate(GetWorldPositionByIndex(index));
    public bool UsesPlaneBoard => boardPresentation != null && boardPresentation.UsePlaneBoard;
    private GridCell[] activeCells;

    private GridCell[,] cellMap;
    private bool isGridVisible = true;
    private readonly List<GridCell> executionRangeCells = new();

    public event Action<GridCell> OnCellClicked;
    public event Action<GridCell> OnCellPointerDown;
    public event Action<GridCell> OnCellPointerUp;
    public event Action<GridCell> OnCellHovered;
    public event Action<GridCell> OnCellHoverExited;

    public int Width => width;
    public int Height => height;
    public bool IsGridVisible => isGridVisible;

    private void Awake()
    {
        InitializeCells();
    }

    private void InitializeCells()
    {
        if (cellMap != null) return;
        // Plane cells under this manager must not be disabled as legacy cells.
        if (UsesPlaneBoard && boardPresentation.BoardRoot == transform)
            cells = Array.Empty<GridCell>();
        else if (cells == null || cells.Length == 0)
            cells = GetComponentsInChildren<GridCell>(true);

        activeCells = boardPresentation != null
            ? boardPresentation.Initialize(cells, width, height) : cells;
        cellMap = new GridCell[width, height];

        for (int i = 0; i < activeCells.Length; i++)
        {
            GridCell cell = activeCells[i];

            if (cell == null)
                continue;

            int x = i / height;
            int y = i % height;

            if (!IsValidCoord(x, y))
                continue;

            cell.Initialize(this, x, y, i);
            cellMap[x, y] = cell;
        }

        ApplyGridVisibilityToCells();
    }

    public void SetGridVisible(bool visible)
    {
        isGridVisible = visible;
        ApplyGridVisibilityToCells();
    }

    public void ShowExecutionRange(IReadOnlyCollection<int> gridIndices, BattleExecutionRangeType rangeType)
    {
        if (rangeType == BattleExecutionRangeType.Move)
        {
            ClearExecutionRange();
            return;
        }

        Color tint = rangeType == BattleExecutionRangeType.Buff
            ? executionBuffColor
            : executionAttackDebuffColor;
        ShowExecutionRange(gridIndices, tint);
    }

    public void ShowExecutionRange(IReadOnlyCollection<int> gridIndices, Color color)
    {
        ClearExecutionRange();

        if (gridIndices == null || gridIndices.Count <= 0)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = GetCellByIndex(index);

            if (cell == null)
                continue;

            if (executionRangeCells.Contains(cell))
                continue;

            cell.SetExecutionRangeTint(color);
            executionRangeCells.Add(cell);
        }
    }

    public void ClearExecutionRange()
    {
        for (int i = 0; i < executionRangeCells.Count; i++)
        {
            GridCell cell = executionRangeCells[i];

            if (cell != null)
                cell.ClearExecutionRangeTint();
        }

        executionRangeCells.Clear();
    }

    private void ApplyGridVisibilityToCells()
    {
        if (activeCells == null)
            return;

        for (int i = 0; i < activeCells.Length; i++)
        {
            GridCell cell = activeCells[i];

            if (cell == null)
                continue;

            Renderer[] renderers = cell.GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                if (renderers[rendererIndex] != null)
                    renderers[rendererIndex].enabled = isGridVisible;
            }

            Collider[] colliders = cell.GetComponentsInChildren<Collider>(true);
            for (int colliderIndex = 0; colliderIndex < colliders.Length; colliderIndex++)
            {
                if (colliders[colliderIndex] != null)
                    colliders[colliderIndex].enabled = isGridVisible;
            }

            Collider2D[] colliders2D = cell.GetComponentsInChildren<Collider2D>(true);
            for (int colliderIndex = 0; colliderIndex < colliders2D.Length; colliderIndex++)
            {
                if (colliders2D[colliderIndex] != null)
                    colliders2D[colliderIndex].enabled = isGridVisible;
            }
        }
    }

    public void NotifyCellClicked(GridCell cell)
    {
        OnCellClicked?.Invoke(cell);
    }

    public void NotifyCellPointerDown(GridCell cell)
    {
        OnCellPointerDown?.Invoke(cell);
    }

    public void NotifyCellPointerUp(GridCell cell)
    {
        OnCellPointerUp?.Invoke(cell);
    }

    public void NotifyCellHovered(GridCell cell)
    {
        OnCellHovered?.Invoke(cell);
    }

    public void NotifyCellHoverExited(GridCell cell)
    {
        OnCellHoverExited?.Invoke(cell);
    }

    public GridCell GetCellAtScreenPosition(Vector2 screenPosition)
    {
        Camera camera = Camera.main;
        if (camera == null || cellMap == null)
            return null;

        Ray ray = camera.ScreenPointToRay(screenPosition);
        float closestDistance = camera.farClipPlane;
        GridCell closestCell = null;

        foreach (GridCell cell in cellMap)
        {
            if (cell == null || !cell.gameObject.activeInHierarchy)
                continue;

            foreach (Collider collider in cell.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || !collider.Raycast(ray, out RaycastHit hit, closestDistance))
                    continue;

                closestDistance = hit.distance;
                closestCell = cell;
            }

            foreach (Collider2D collider in cell.GetComponentsInChildren<Collider2D>())
            {
                if (!collider.enabled)
                    continue;

                Plane plane = new Plane(collider.transform.forward, collider.transform.position);
                if (!plane.Raycast(ray, out float distance) || distance > closestDistance ||
                    !collider.OverlapPoint(ray.GetPoint(distance)))
                    continue;

                closestDistance = distance;
                closestCell = cell;
            }
        }

        return closestCell;
    }

    public GridCell GetCell(int x, int y)
    {
        if (!IsValidCoord(x, y))
            return null;

        if (cellMap == null) InitializeCells();
        return cellMap[x, y];
    }

    public GridCell GetCell(Vector2Int coord)
    {
        return GetCell(coord.x, coord.y);
    }

    public GridCell GetCellByIndex(int index)
    {
        Vector2Int coord = IndexToCoord(index);
        return GetCell(coord);
    }

    public bool IsValidCoord(int x, int y)
    {
        return x >= 0 && x < width &&
               y >= 0 && y < height;
    }

    public bool IsValidCoord(Vector2Int coord)
    {
        return IsValidCoord(coord.x, coord.y);
    }

    public int CoordToIndex(Vector2Int coord)
    {
        return coord.x * height + coord.y;
    }

    public Vector2Int IndexToCoord(int index)
    {
        int x = index / height;
        int y = index % height;

        return new Vector2Int(x, y);
    }

    public Vector3 GetWorldPositionByIndex(int index)
    {
        GridCell cell = GetCellByIndex(index);

        if (cell == null)
            return Vector3.zero;

        return UsesPlaneBoard
            ? boardPresentation.GetWorldPosition(index, width, height)
            : cell.transform.position;
    }

    public List<GridCell> GetNeighbors(GridCell cell)
    {
        List<GridCell> neighbors = new();

        if (cell == null)
            return neighbors;

        int x = cell.X;
        int y = cell.Y;

        TryAddCell(x + 1, y, neighbors);
        TryAddCell(x - 1, y, neighbors);
        TryAddCell(x, y + 1, neighbors);
        TryAddCell(x, y - 1, neighbors);

        TryAddCell(x + 1, y + 1, neighbors);
        TryAddCell(x + 1, y - 1, neighbors);
        TryAddCell(x - 1, y + 1, neighbors);
        TryAddCell(x - 1, y - 1, neighbors);

        return neighbors;
    }

    private void TryAddCell(int x, int y, List<GridCell> list)
    {
        GridCell cell = GetCell(x, y);

        if (cell != null)
            list.Add(cell);
    }
}
