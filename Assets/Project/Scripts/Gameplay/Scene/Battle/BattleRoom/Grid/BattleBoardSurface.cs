using UnityEngine;

/// <summary>Opt-in orientation for floor decals; standing eggs/obstacles keep their authored pose.</summary>
public sealed class BattleBoardSurface : MonoBehaviour
{
    [SerializeField] private bool alignToBoard = true;
    [SerializeField] private Collider2D legacyCollider;
    [SerializeField] private Collider planeCollider;
    public bool AlignToBoard => alignToBoard;

    public static void ConfigureGridView(GameObject view, BattleBoardPresentation board)
    {
        if (board == null || !board.UsePlaneBoard) return;
        if (view.TryGetComponent<BattleBoardSurface>(out var surface) && surface.AlignToBoard)
            surface.Configure(board);
        else if (view.TryGetComponent<SpriteBillboard>(out var facing) && facing.enabled)
            facing.ConfigureBoardVisual(board, view.transform.localRotation);
    }

    // Only local-space floor layers need correction. Leave view-facing smoke and sparks alone.
    private void AlignFloorParticles()
    {
        foreach (var renderer in GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (renderer.alignment != ParticleSystemRenderSpace.Local || renderer.transform == transform)
                continue;

            Vector3 normal = Vector3.forward;
            if (renderer.renderMode == ParticleSystemRenderMode.Mesh)
            {
                Mesh mesh = renderer.mesh;
                if (mesh == null) continue;
                Vector3 extents = mesh.bounds.extents;
                if (extents.y < extents.x && extents.y < extents.z)
                    normal = Vector3.up;
                else if (extents.x < extents.y && extents.x < extents.z)
                    normal = Vector3.right;
                float width = Mathf.Max(extents.x, extents.y, extents.z);
                if (width <= 0f || Vector3.Dot(extents, normal) > width * 0.35f) continue;
            }
            else if (renderer.renderMode != ParticleSystemRenderMode.Billboard)
                continue;

            Transform layer = renderer.transform;
            Vector3 current = layer.rotation * normal;
            Vector3 desired = transform.forward;
            if (Vector3.Dot(current, desired) < 0f) desired = -desired;
            layer.rotation = Quaternion.FromToRotation(current, desired) * layer.rotation;
        }
    }

    public void Configure(BattleBoardPresentation board)
    {
        if (board == null || !board.UsePlaneBoard || !alignToBoard) return;
        // A billboard on the same root would undo the floor rotation in LateUpdate.
        if (TryGetComponent<SpriteBillboard>(out var facing))
            facing.enabled = false;
        transform.rotation = board.SurfaceRotation * transform.localRotation;
        AlignFloorParticles();
        if (legacyCollider != null) legacyCollider.enabled = false;
        if (planeCollider != null) planeCollider.enabled = true;
    }
}
