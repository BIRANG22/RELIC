using UnityEngine;
using UnityEngine.UI;

// 부모의 UIPerspectiveTiltGroup 기준으로 이 Graphic의 정점을 Y축 회전 + 원근 투영합니다.
// 회전축은 그룹 오브젝트의 피벗입니다. 기울기가 0이면 아무것도 바꾸지 않습니다.
[RequireComponent(typeof(Graphic))]
public class UIPerspectiveTilt : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh == null) return;
        UIPerspectiveTiltGroup group = GetComponentInParent<UIPerspectiveTiltGroup>();
        if (group == null || !group.isActiveAndEnabled || Mathf.Abs(group.AngleY) < 0.001f) return;

        float radians = group.AngleY * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        float distance = group.FocalDistance;
        Matrix4x4 toGroup = group.transform.worldToLocalMatrix * transform.localToWorldMatrix;
        Matrix4x4 fromGroup = toGroup.inverse;

        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref vertex, i);
            Vector3 p = toGroup.MultiplyPoint3x4(vertex.position);
            float x = p.x * cos + p.z * sin;
            float z = -p.x * sin + p.z * cos;
            float scale = distance / Mathf.Max(1f, distance + z);
            vertex.position = fromGroup.MultiplyPoint3x4(new Vector3(x * scale, p.y * scale, p.z));
            vh.SetUIVertex(vertex, i);
        }
    }
}
