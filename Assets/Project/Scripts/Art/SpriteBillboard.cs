using UnityEngine;

/// <summary>
/// Keeps a sprite facing the target camera.
/// Attach this component to the sprite object.
/// </summary>
public class SpriteBillboard : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    [Header("Billboard Settings")]
    [SerializeField] private bool lockYAxis = false;

    private Quaternion facingOffset = Quaternion.identity;
    private BattleBoardPresentation floorBoard;
    private readonly System.Collections.Generic.List<(Transform target, Quaternion roll)> floorSprites = new();

    // Event props and upright grid objects have the same visual plane as unit sprites.
    public void ConfigureBoardVisual(BattleBoardPresentation board, Quaternion offset)
    {
        facingOffset = offset;
        floorBoard = board;
        floorSprites.Clear();
        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sprite.transform == transform) continue;
            if (sprite.name.StartsWith("shadow", System.StringComparison.OrdinalIgnoreCase) ||
                sprite.name.Equals("magic_circle", System.StringComparison.OrdinalIgnoreCase))
                floorSprites.Add((sprite.transform, Quaternion.AngleAxis(sprite.transform.localEulerAngles.z, Vector3.forward)));
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;

        if (lockYAxis)
        {
            Vector3 direction = targetCamera.transform.position - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(-direction);
        }
        else
        {
            transform.rotation = targetCamera.transform.rotation * facingOffset;
        }

        if (floorBoard == null || floorSprites.Count == 0) return;
        Quaternion floorRotation = floorBoard.SurfaceRotation;
        foreach (var sprite in floorSprites)
            if (sprite.target != null)
                sprite.target.rotation = floorRotation * sprite.roll;
    }
}
