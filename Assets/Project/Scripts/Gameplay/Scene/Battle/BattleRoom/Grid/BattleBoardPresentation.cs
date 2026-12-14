using UnityEngine;

/// <summary>Presentation coordinates only. Grid indices/occupancy remain owned by battle state.</summary>
[DisallowMultipleComponent]
public sealed class BattleBoardPresentation : MonoBehaviour
{
    [Tooltip("Change before entering Play mode. Disable to restore the preserved legacy presentation.")]
    [SerializeField] private bool usePlaneBoard = true;
    [SerializeField] private Transform boardRoot;
    [SerializeField] private GameObject eventRoom;
    [SerializeField] private GridQuadWarpController legacyWarp;
    [System.Serializable]
    public struct LegacyCellState { public bool active; }
    [SerializeField] private LegacyCellState[] legacyCellActiveStates;
    [SerializeField] private GridCell[] planeCells;
    [SerializeField] private Vector2 cellSize = new Vector2(1.8f, 0.9f);
    [SerializeField, Min(0f)] private float gridSurfaceOffset = 0.025f;
    [SerializeField, Range(15f, 75f)] private float cameraPitch = 45f;
    private bool initialized;
    private bool planeMode;

    public bool UsePlaneBoard => initialized ? planeMode : usePlaneBoard && boardRoot != null;
    public bool IsBattleActive => UsePlaneBoard && gameObject.activeInHierarchy;
    public bool IsEventActive => UsePlaneBoard && eventRoom != null && eventRoom.activeInHierarchy;
    public bool IsPresentationActive => IsBattleActive || IsEventActive;

    // Preserve authored screen-height spacing while placing feet on the XZ floor.
    public Vector3 EventGroundPoint(Vector3 legacyWorld) => boardRoot.TransformPoint(
        new Vector3(legacyWorld.x, 0f, legacyWorld.y / Mathf.Sin(cameraPitch * Mathf.Deg2Rad)));

    public Quaternion ViewRotation => Quaternion.Euler(cameraPitch, 0f, 0f);
    public Transform BoardRoot => boardRoot;
    public Vector3 Normal => boardRoot != null ? boardRoot.up : Vector3.up;
    public Quaternion SurfaceRotation => boardRoot.rotation * Quaternion.Euler(90f, 0f, 0f);

    public GridCell[] Initialize(GridCell[] legacyCells, int width, int height)
    {
        if (!initialized)
        {
            planeMode = usePlaneBoard && boardRoot != null && planeCells != null &&
                planeCells.Length == width * height;
            if (planeMode)
                foreach (GridCell cell in planeCells)
                    if (cell == null) planeMode = false;
            initialized = true;
            if (usePlaneBoard && !planeMode)
                Debug.LogError("[BattleBoardPresentation] Missing plane board references. Using legacy board.", this);
        }
        if (boardRoot != null)
        {
            boardRoot.gameObject.SetActive(planeMode);
        }
        // Original cells are serialized inactive; rollback must explicitly restore their saved flags.
        for (int i = 0; i < legacyCells.Length; i++)
            if (legacyCells[i] != null)
                legacyCells[i].gameObject.SetActive(!planeMode &&
                    (legacyCellActiveStates == null || i >= legacyCellActiveStates.Length || legacyCellActiveStates[i].active));
        if (legacyWarp != null)
        {
            legacyWarp.enabled = !planeMode;
            if (!planeMode) legacyWarp.ApplyWarp();
        }
        if (!planeMode) return legacyCells;
        for (int index = 0; index < planeCells.Length; index++)
        {
            Transform cell = planeCells[index].transform;
            cell.SetPositionAndRotation(GetWorldPosition(index, width, height) + Normal * gridSurfaceOffset,
                boardRoot.rotation);
            cell.localScale = new Vector3(cellSize.x / 10f, 1f, cellSize.y / 10f);
        }
        return planeCells;
    }

    public static Vector3 GetLocalPosition(int index, int width, int height, Vector2 size)
    {
        return new Vector3((index / height - (width - 1) * 0.5f) * size.x, 0f,
            ((height - 1) * 0.5f - index % height) * size.y);
    }

    public Vector3 GetWorldPosition(int index, int width, int height) =>
        boardRoot.TransformPoint(GetLocalPosition(index, width, height, cellSize));

    public Vector3 ToViewPoint(Vector3 world) => Quaternion.Inverse(ViewRotation) * world;
    public Vector3 FromViewPoint(Vector3 point) => ViewRotation * point;
    public float GetSortingCoordinate(Vector3 world)
    {
        Vector3 onBoard = boardRoot.position + Vector3.ProjectOnPlane(world - boardRoot.position, Normal);
        return ToViewPoint(onBoard).y;
    }

    // Legacy surface art is authored in XY, with its depth offset on Z.
    public Vector3 SurfaceOffset(Vector3 offset) => boardRoot.TransformVector(new Vector3(offset.x, -offset.z, offset.y));

    public void ConfigureUnit(GameObject unit)
    {
        if (!UsePlaneBoard || unit == null) return;
        foreach (YSortSprite sorter in unit.GetComponentsInChildren<YSortSprite>(true))
            sorter.SetBoardPresentation(this, unit.transform);
    }

    private void OnValidate()
    {
        cellSize.x = Mathf.Max(0.01f, cellSize.x);
        cellSize.y = Mathf.Max(0.01f, cellSize.y);
    }
}
