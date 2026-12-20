using System.Collections.Generic;
using UnityEngine;

public class RangePreview : MonoBehaviour
{
    [SerializeField] private GridManager gridManager;

    private readonly List<GridCell> directionCells = new();
    private readonly List<GridCell> rangeCells = new();
    private Color currentDirectionPreviewColor = Color.white;
    private Material currentDirectionPreviewMaterial;
    private bool hasCustomDirectionPreviewColor;

    [Header("Spread Animation")]
    [Tooltip("이동 범위 칸이 캐릭터 칸에서부터 퍼져 나오듯 차례로 나타나게 합니다.")]
    [SerializeField] private bool useSpreadAnimation = true;
    [Tooltip("시작 칸에서 한 칸 멀어질 때마다 늦게 나타나는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float spreadStepDelay = 0.04f;
    [Tooltip("한 칸이 0에서 원래 크기까지 커지는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float spreadCellDuration = 0.18f;

    private int spreadOriginIndex = -1;
    private PlayerSkillReservationController rangeColorSource;
    private readonly HashSet<GridCell> spreadPreviousCells = new();

    // 다음 ShowDirectionCells 한 번에만 적용될 퍼짐 시작 칸을 정합니다.
    public void SetSpreadOrigin(int gridIndex)
    {
        spreadOriginIndex = gridIndex;
    }

    public void ShowDirectionCells(List<int> gridIndices)
    {
        ClearAll();
        hasCustomDirectionPreviewColor = false;
        currentDirectionPreviewMaterial = null;

        if (gridManager == null || gridIndices == null)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = gridManager.GetCellByIndex(index);

            if (cell == null)
                continue;

            cell.SetPreview();
            directionCells.Add(cell);
        }
    }

    public void ShowDirectionCells(List<int> gridIndices, Color highlightColor)
    {
        ClearAll();
        currentDirectionPreviewColor = highlightColor;
        currentDirectionPreviewMaterial = null;
        hasCustomDirectionPreviewColor = true;

        if (gridManager == null || gridIndices == null)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = gridManager.GetCellByIndex(index);

            if (cell == null)
                continue;

            cell.SetPreview(highlightColor);
            directionCells.Add(cell);
        }
    }

    public void ShowDirectionCells(
        List<int> gridIndices,
        Color highlightColor,
        Material materialOverride)
    {
        int originIndex = BeginSpread(directionCells);

        ClearAll();
        currentDirectionPreviewColor = highlightColor;
        currentDirectionPreviewMaterial = materialOverride;
        hasCustomDirectionPreviewColor = true;

        if (gridManager == null || gridIndices == null)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = gridManager.GetCellByIndex(index);

            if (cell == null)
                continue;

            cell.SetPreview(highlightColor, materialOverride);
            directionCells.Add(cell);

            if (originIndex >= 0)
                PlaySpread(cell, originIndex);
        }
    }

    private PlayerSkillReservationController GetRangeColorSource()
    {
        if (rangeColorSource == null)
            rangeColorSource = GetComponent<PlayerSkillReservationController>();

        return rangeColorSource;
    }

    // 예약된 퍼짐 시작 칸을 꺼내고(한 번만 사용), 직전에 보이던 칸을 기억해 다시 재생하지 않게 합니다.
    private int BeginSpread(List<GridCell> previouslyVisible)
    {
        int originIndex = spreadOriginIndex;
        spreadOriginIndex = -1;
        spreadPreviousCells.Clear();

        foreach (GridCell previous in previouslyVisible)
        {
            if (previous != null)
                spreadPreviousCells.Add(previous);
        }

        return originIndex;
    }

    // 시작 칸과의 거리만큼 늦게 칸이 커지며 나타나게 합니다. 이미 보이던 칸은 다시 재생하지 않습니다.
    private void PlaySpread(GridCell cell, int originIndex)
    {
        if (!useSpreadAnimation || cell == null || gridManager == null)
            return;

        if (spreadPreviousCells.Contains(cell))
            return;

        GameObject highlight = cell.HighlightObject;

        if (highlight == null)
            return;

        Vector2Int origin = gridManager.IndexToCoord(originIndex);
        float distance = Vector2.Distance(new Vector2(cell.X, cell.Y), origin);

        GridCellSpreadAppear appear = highlight.GetComponent<GridCellSpreadAppear>();

        if (appear == null)
            appear = highlight.AddComponent<GridCellSpreadAppear>();

        appear.Play(distance * spreadStepDelay, spreadCellDuration);
    }

    public void ShowRangeCells(List<int> gridIndices)
    {
        // 색이 지정되지 않은 범위는 PlayerSkillReservationController의 Range Preview Color를 씁니다.
        PlayerSkillReservationController colorSource = GetRangeColorSource();

        if (colorSource != null)
        {
            ShowRangeCells(gridIndices, colorSource.RangePreviewColor);
            return;
        }

        int originIndex = BeginSpread(rangeCells);
        ClearRangeOnly();

        if (gridManager == null || gridIndices == null)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = gridManager.GetCellByIndex(index);

            if (cell == null)
                continue;

            cell.SetRangePreview();
            rangeCells.Add(cell);

            if (originIndex >= 0)
                PlaySpread(cell, originIndex);
        }
    }

    public void ShowRangeCells(List<int> gridIndices, Color highlightColor)
    {
        int originIndex = BeginSpread(rangeCells);
        ClearRangeOnly();

        if (gridManager == null || gridIndices == null)
            return;

        foreach (int index in gridIndices)
        {
            GridCell cell = gridManager.GetCellByIndex(index);

            if (cell == null)
                continue;

            cell.SetRangePreview(highlightColor);
            rangeCells.Add(cell);

            if (originIndex >= 0)
                PlaySpread(cell, originIndex);
        }
    }

    private Coroutine reservationFlash;
    internal bool ShowingReservation => reservationFlash != null;

    internal void ShowReservationCells(List<int> cells, Color color, float seconds)
    {
        if (!isActiveAndEnabled || cells == null || cells.Count == 0) return;
        // Show even the farthest cells immediately during the short confirmation.
        SetSpreadOrigin(-1);
        ShowRangeCells(cells, color);
        reservationFlash = StartCoroutine(EndReservationFlash(seconds));
    }

    private System.Collections.IEnumerator EndReservationFlash(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        reservationFlash = null;
        ClearRangeOnly();
    }

    private void CancelReservationFlash()
    {
        if (reservationFlash == null) return;
        StopCoroutine(reservationFlash);
        reservationFlash = null;
    }

    private void OnDisable()
    {
        if (ShowingReservation) ClearRangeOnly();
    }

    public void ClearRangeOnly()
    {
        CancelReservationFlash();
        foreach (GridCell cell in rangeCells)
        {
            if (cell != null)
                cell.SetNormal();
        }

        rangeCells.Clear();

        foreach (GridCell cell in directionCells)
        {
            if (cell == null)
                continue;

            if (hasCustomDirectionPreviewColor)
                cell.SetPreview(currentDirectionPreviewColor, currentDirectionPreviewMaterial);
            else
                cell.SetPreview();
        }
    }

    public void ClearAll()
    {
        CancelReservationFlash();
        foreach (GridCell cell in directionCells)
        {
            if (cell != null)
                cell.SetNormal();
        }

        foreach (GridCell cell in rangeCells)
        {
            if (cell != null)
                cell.SetNormal();
        }

        directionCells.Clear();
        rangeCells.Clear();
        currentDirectionPreviewMaterial = null;
        hasCustomDirectionPreviewColor = false;
    }

    public void Clear()
    {
        ClearAll();
    }
}