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
    [Tooltip("View Camera를 찾지 못할 때만 사용하는 예비값입니다.")]
    [SerializeField, Range(15f, 75f)] private float cameraPitch = 45f;
    [Tooltip("비워두면 씬에 설정한 Main Camera 회전(플레이 시작 시점)의 X값이 Camera Pitch가 됩니다. 연결하면 이 카메라의 회전 X값을 사용합니다.")]
    [SerializeField] private Camera viewCamera;
    private bool hasCachedPitch;
    private float cachedPitch;
    private bool initialized;
    private bool planeMode;

    public bool UsePlaneBoard => initialized ? planeMode : usePlaneBoard && boardRoot != null;
    public bool IsBattleActive => UsePlaneBoard && gameObject.activeInHierarchy;
    public bool IsEventActive => UsePlaneBoard && eventRoom != null && eventRoom.activeInHierarchy;
    public bool IsPresentationActive => IsBattleActive || IsEventActive;

    // Preserve authored screen-height spacing while placing feet on the XZ floor.
    public Vector3 EventGroundPoint(Vector3 legacyWorld) => boardRoot.TransformPoint(
        new Vector3(legacyWorld.x, 0f, legacyWorld.y / Mathf.Sin(CameraPitch * Mathf.Deg2Rad)));

    // 보드 pitch는 View Camera(없으면 Main Camera) 회전의 X값을 따릅니다.
    // 플레이 중에는 처음 읽은 값을 고정해 카메라 흔들림으로 정렬이 떨리지 않게 합니다.
    public float CameraPitch
    {
        get
        {
            if (Application.isPlaying && hasCachedPitch)
                return cachedPitch;

            Camera source = viewCamera != null ? viewCamera : Camera.main;
            float pitch;
            // 카메라는 평소 Battle Rotation으로 바뀌므로, View Camera가 비어 있으면
            // 씬에 설정한 Main Camera 회전(BattleCameraController가 기억한 값)을 pitch로 사용합니다.
            if (viewCamera == null && BattleCameraController.Instance != null &&
                BattleCameraController.Instance.TryGetSceneCameraPitch(out float scenePitch))
            {
                pitch = Mathf.Clamp(scenePitch, 15f, 75f);
            }
            else
            {
                pitch = ReadCameraPitch(source, cameraPitch);
            }

            if (Application.isPlaying && source != null)
            {
                cachedPitch = pitch;
                hasCachedPitch = true;
            }
            return pitch;
        }
    }

    public static float ReadCameraPitch(Camera source, float fallback)
    {
        if (source == null)
            return fallback;

        float x = source.transform.eulerAngles.x;
        if (x > 180f)
            x -= 360f;
        return Mathf.Clamp(x, 15f, 75f);
    }

    public Quaternion ViewRotation => Quaternion.Euler(CameraPitch, 0f, 0f);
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
