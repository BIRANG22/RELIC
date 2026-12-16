using UnityEngine;
using UnityEngine.UI;

// Graphic이 그려지는 사각형을 RectTransform 크기와 상관없이 지정한 범위로 넓힙니다.
// 고르지 않은 카드 디졸브에서 Mask 이미지가 카드 밖으로 나간 하위 오브젝트까지 덮게 할 때 씁니다.
// 레이아웃과 레이캐스트 범위는 바뀌지 않고, 정점 위치만 바뀝니다.
[RequireComponent(typeof(Graphic))]
public class UIMeshPadding : BaseMeshEffect
{
    [SerializeField] private Rect area;
    [SerializeField] private bool useArea;

    // 자신과 하위 RectTransform 전체를 감싸는 범위 + padding으로 맞춥니다.
    public void FitToChildren(float padding)
    {
        RectTransform rect = transform as RectTransform;
        if (rect == null) return;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(transform);
        bounds.Encapsulate(rect.rect.min);
        bounds.Encapsulate(rect.rect.max);
        float pad = Mathf.Max(0f, padding);
        area = new Rect(bounds.min.x - pad, bounds.min.y - pad, bounds.size.x + pad * 2f, bounds.size.y + pad * 2f);
        useArea = true;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || !useArea || vh == null) return;
        RectTransform rect = transform as RectTransform;
        if (rect == null) return;
        Rect own = rect.rect;
        if (own.width <= 0f || own.height <= 0f) return;
        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref vertex, i);
            float nx = (vertex.position.x - own.xMin) / own.width;
            float ny = (vertex.position.y - own.yMin) / own.height;
            vertex.position = new Vector3(area.xMin + nx * area.width, area.yMin + ny * area.height, vertex.position.z);
            vh.SetUIVertex(vertex, i);
        }
    }
}
