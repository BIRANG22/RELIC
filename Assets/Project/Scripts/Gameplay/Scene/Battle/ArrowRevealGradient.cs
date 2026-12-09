using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class ArrowRevealGradient : BaseMeshEffect
{
    private const int SegmentCount = 12;
    private const float FeatherWidth = 0.45f;
    private float reveal = 1f;

    public void SetReveal(float progress)
    {
        if (reveal == progress)
            return;

        reveal = progress;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || reveal >= 1f || mesh.currentVertCount != 4)
            return;

        UIVertex bottomLeft = default;
        UIVertex topLeft = default;
        UIVertex topRight = default;
        UIVertex bottomRight = default;
        mesh.PopulateUIVertex(ref bottomLeft, 0);
        mesh.PopulateUIVertex(ref topLeft, 1);
        mesh.PopulateUIVertex(ref topRight, 2);
        mesh.PopulateUIVertex(ref bottomRight, 3);

        mesh.Clear();
        float front = reveal * (1f + FeatherWidth);
        for (int i = 0; i <= SegmentCount; i++)
        {
            float x = (float)i / SegmentCount;
            float opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((front - x) / FeatherWidth));
            mesh.AddVert(Interpolate(bottomLeft, bottomRight, x, opacity));
            mesh.AddVert(Interpolate(topLeft, topRight, x, opacity));

            if (i == 0)
                continue;

            int previous = (i - 1) * 2;
            mesh.AddTriangle(previous, previous + 1, previous + 3);
            mesh.AddTriangle(previous + 3, previous + 2, previous);
        }
    }

    private static UIVertex Interpolate(UIVertex left, UIVertex right, float x, float opacity)
    {
        left.position = Vector3.LerpUnclamped(left.position, right.position, x);
        left.uv0 = Vector4.LerpUnclamped(left.uv0, right.uv0, x);
        Color32 color = Color32.Lerp(left.color, right.color, x);
        color.a = (byte)Mathf.RoundToInt(color.a * opacity);
        left.color = color;
        return left;
    }
}
