using System;
using UnityEngine;

/// <summary>Authored floor planes replace only the configured legacy floor renderers.</summary>
public sealed class BattlePlaneBackground : MonoBehaviour
{
    [Serializable]
    public sealed class Floor
    {
        public Renderer legacyRenderer;
        public Transform plane;
        public Vector2 size = new Vector2(28f, 16f);
        public Vector3 offset;
        public bool legacyEnabled = true;
    }
    [SerializeField] private Floor[] floors;
    [SerializeField] private bool hasAuthoredLegacyPose;
    [SerializeField] private Vector3 legacyLocalPosition;
    [SerializeField] private Quaternion legacyLocalRotation = Quaternion.identity;
    private BattleBoardPresentation board;
    private Vector3 legacyPosition;
    private Quaternion legacyRotation;
    private bool configured;
    private bool applied;
    private bool planeActive;

    public void Configure(BattleBoardPresentation presentation)
    {
        if (!configured)
        {
            if (hasAuthoredLegacyPose)
            {
                legacyPosition = transform.parent != null
                    ? transform.parent.TransformPoint(legacyLocalPosition) : legacyLocalPosition;
                legacyRotation = transform.parent != null
                    ? transform.parent.rotation * legacyLocalRotation : legacyLocalRotation;
            }
            else
            {
                legacyPosition = transform.position;
                legacyRotation = transform.rotation;
                foreach (Floor floor in floors)
                    if (floor.legacyRenderer != null) floor.legacyEnabled = floor.legacyRenderer.enabled;
            }
            configured = true;
        }
        board = presentation;
        Apply();
    }

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (!configured) return;
        bool usePlane = board != null && board.IsPresentationActive;
        if (!applied || usePlane != planeActive)
        {
            transform.SetPositionAndRotation(usePlane ? board.FromViewPoint(legacyPosition) : legacyPosition,
                usePlane ? board.ViewRotation * legacyRotation : legacyRotation);
            applied = true;
            planeActive = usePlane;
        }
        foreach (Floor floor in floors)
        {
            if (floor.legacyRenderer != null)
                floor.legacyRenderer.enabled = !usePlane && floor.legacyEnabled;
            if (floor.plane == null) continue;
            floor.plane.gameObject.SetActive(usePlane && floor.legacyEnabled &&
                floor.legacyRenderer != null && floor.legacyRenderer.gameObject.activeInHierarchy);
            if (!usePlane) continue;
            floor.plane.SetPositionAndRotation(board.BoardRoot.TransformPoint(floor.offset), board.BoardRoot.rotation);
            Vector3 parentScale = floor.plane.parent.lossyScale;
            floor.plane.localScale = new Vector3(floor.size.x / (10f * Mathf.Abs(parentScale.x)),
                1f, floor.size.y / (10f * Mathf.Abs(parentScale.z)));
        }
    }
}
