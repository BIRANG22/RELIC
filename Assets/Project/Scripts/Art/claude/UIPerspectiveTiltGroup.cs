using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 이 오브젝트 아래 Image들을 Y축으로 원근 있게 기울여 보이게 합니다. (Screen Space - Overlay에서도 보임)
// 실제 Transform 회전은 하지 않고, 각 Graphic에 붙는 UIPerspectiveTilt가 정점 위치만 바꿉니다.
[DisallowMultipleComponent]
public class UIPerspectiveTiltGroup : MonoBehaviour
{
    [Tooltip("Y축 기울기(도)입니다.")]
    [SerializeField] private float angleY;
    [Tooltip("원근 거리입니다. 작을수록 원근감이 강해집니다.")]
    [SerializeField, Min(1f)] private float focalDistance = 400f;

    private readonly List<Graphic> graphics = new List<Graphic>();

    public float AngleY
    {
        get { return angleY; }
        set { if (Mathf.Abs(angleY - value) < 0.0001f) return; angleY = value; Refresh(); }
    }

    public float FocalDistance
    {
        get { return focalDistance; }
        set { value = Mathf.Max(1f, value); if (Mathf.Abs(focalDistance - value) < 0.0001f) return; focalDistance = value; Refresh(); }
    }

    // 하위 Graphic에 기울기 효과를 붙이고 다시 그리게 합니다. (파티클을 그리는 UIParticle은 제외)
    public void Refresh()
    {
        GetComponentsInChildren(true, graphics);
        foreach (Graphic graphic in graphics)
        {
            if (graphic == null || graphic.GetType().Name == "UIParticle") continue;
            if (graphic.GetComponent<UIPerspectiveTilt>() == null) graphic.gameObject.AddComponent<UIPerspectiveTilt>();
            graphic.SetVerticesDirty();
        }
    }

    private void OnEnable() { Refresh(); }

    private void OnDisable()
    {
        GetComponentsInChildren(true, graphics);
        foreach (Graphic graphic in graphics)
            if (graphic != null) graphic.SetVerticesDirty();
    }

    private void OnValidate() { if (isActiveAndEnabled) Refresh(); }
}
