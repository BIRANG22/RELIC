using System.Collections.Generic;
using UnityEngine;

public class MoveGhostPreview : MonoBehaviour
{
    [SerializeField] private GridManager gridManager;
    [SerializeField] private SpriteRenderer ghostPrefab;
    [Tooltip("고스트가 바라볼 카메라입니다. 비워두면 Main Camera를 사용합니다.")]
    [SerializeField] private Camera viewCamera;

    private readonly Dictionary<string, SpriteRenderer> ghostsByCharacterId = new();

    private void LateUpdate()
    {
        Camera camera = viewCamera != null ? viewCamera : Camera.main;
        if (camera == null)
            return;

        foreach (SpriteRenderer ghost in ghostsByCharacterId.Values)
            if (ghost != null)
                ghost.transform.rotation = camera.transform.rotation;
    }

    public void Show(string characterId, Sprite sprite, int gridIndex, BattleDirection direction)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return;

        if (gridManager == null || ghostPrefab == null || sprite == null)
            return;

        Vector3 position = gridManager.GetWorldPositionByIndex(gridIndex);

        if (!ghostsByCharacterId.TryGetValue(characterId, out SpriteRenderer ghost) ||
            ghost == null)
        {
            ghost = Instantiate(ghostPrefab, position, Quaternion.identity);
            ghostsByCharacterId[characterId] = ghost;
        }

        gridManager.BoardPresentation?.ConfigureUnit(ghost.gameObject);
        ghost.transform.position = position;
        ghost.sprite = sprite;
        if (gridManager.UsesPlaneBoard)
            ghost.sortingOrder = Mathf.RoundToInt(-gridManager.GetSortingCoordinate(position) * 100f) + 1;
        ApplyDirection(ghost, direction);

        Color color = ghost.color;
        color.a = 0.4f;
        ghost.color = color;
        Camera camera = viewCamera != null ? viewCamera : Camera.main;
        if (camera != null)
            ghost.transform.rotation = camera.transform.rotation;
    }

    public void ClearExcept(ICollection<string> characterIdsToKeep)
    {
        if (characterIdsToKeep == null)
        {
            ClearAll();
            return;
        }

        List<string> removeTargets = new();

        foreach (var pair in ghostsByCharacterId)
        {
            if (!characterIdsToKeep.Contains(pair.Key))
                removeTargets.Add(pair.Key);
        }

        for (int i = 0; i < removeTargets.Count; i++)
            Clear(removeTargets[i]);
    }

    public void Clear(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return;

        if (!ghostsByCharacterId.TryGetValue(characterId, out SpriteRenderer ghost))
            return;

        DestroyGhost(ghost);

        ghostsByCharacterId.Remove(characterId);
    }

    public void ClearAll()
    {
        foreach (var pair in ghostsByCharacterId)
        {
            DestroyGhost(pair.Value);
        }

        ghostsByCharacterId.Clear();
    }

    private static void ApplyDirection(SpriteRenderer ghost, BattleDirection direction)
    {
        if (ghost == null)
            return;

        BattleUnitFacing facing = ghost.GetComponentInParent<BattleUnitFacing>();

        if (facing == null)
            facing = ghost.GetComponentInChildren<BattleUnitFacing>();

        if (facing != null)
        {
            facing.FaceRight(direction == BattleDirection.Right);
            return;
        }

        ghost.flipX = direction == BattleDirection.Left;
    }

    private static void DestroyGhost(SpriteRenderer ghost)
    {
        if (ghost == null)
            return;

        if (Application.isPlaying)
            Destroy(ghost.gameObject);
        else
            DestroyImmediate(ghost.gameObject);
    }
}
