using UnityEngine;

/// <summary>Opt-in orientation for floor decals; standing eggs/obstacles keep their authored pose.</summary>
public sealed class BattleBoardSurface : MonoBehaviour
{
    [SerializeField] private bool alignToBoard = true;
    [SerializeField] private Collider2D legacyCollider;
    [SerializeField] private Collider planeCollider;
    public bool AlignToBoard => alignToBoard;

    public void Configure(BattleBoardPresentation board)
    {
        if (board == null || !board.UsePlaneBoard || !alignToBoard) return;
        transform.rotation = board.SurfaceRotation * transform.rotation;
        if (legacyCollider != null) legacyCollider.enabled = false;
        if (planeCollider != null) planeCollider.enabled = true;
    }
}
