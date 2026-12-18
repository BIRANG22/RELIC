using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 버튼마다 따로 켜지던 화살표(arrow_L) 대신, 공용 화살표 하나가 선택된 버튼 옆으로 미끄러지듯 이동합니다.
// 기존 HoverClickObjectToggle이 켜고 끄는 각 버튼의 arrow_L은 "어느 버튼이 선택됐는지" 신호로만 읽고, 그 이미지는 숨깁니다.
// 버튼 그룹(예: Title의 ButtonGroup)에 붙여 사용합니다. 실행 중에만 동작합니다.
[DisallowMultipleComponent]
public class SharedSelectionArrow : MonoBehaviour
{
    [Tooltip("각 버튼 안의 화살표 오브젝트 이름입니다.")]
    [SerializeField] private string arrowName = "arrow_L";
    [Tooltip("다른 버튼으로 옮겨 갈 때 걸리는 시간(초)입니다. 0이면 바로 이동합니다.")]
    [SerializeField, Min(0f)] private float moveDuration = 0.12f;
    [Tooltip("나타나거나 사라질 때의 페이드 시간(초)입니다. 0이면 바로 켜지고 꺼집니다.")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.08f;

    [Header("Selected Button Slide")]
    [Tooltip("선택(호버)된 버튼의 내용(Text, 화살표 등)을 이만큼 옮깁니다. 버튼 자체 위치는 레이아웃이 잡으므로 건드리지 않습니다.")]
    [SerializeField] private Vector2 hoverSlideOffset = new Vector2(-20f, 0f);
    [Tooltip("선택된 버튼 내용이 옮겨지거나 돌아오는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float slideDuration = 0.2f;

    private readonly List<RectTransform> markers = new List<RectTransform>();
    private readonly List<bool> markerWasActive = new List<bool>();
    // 버튼별 내용(직속 자식)과 원래 위치, 현재 옮겨진 양입니다.
    private readonly List<RectTransform[]> buttonContents = new List<RectTransform[]>();
    private readonly List<Vector2[]> buttonContentBases = new List<Vector2[]>();
    private readonly List<Vector2> buttonSlides = new List<Vector2>();
    private RectTransform sharedArrow;
    private CanvasGroup sharedGroup;
    private RectTransform current;
    private Vector3 velocity;
    private float alpha;

    private void Awake()
    {
        CollectMarkers();
        CreateSharedArrow();
        HideMarkerGraphics();
    }

    private void OnDisable()
    {
        current = null;
        alpha = 0f;
        velocity = Vector3.zero;
        if (sharedGroup != null) sharedGroup.alpha = 0f;
        for (int i = 0; i < buttonSlides.Count; i++) { buttonSlides[i] = Vector2.zero; ApplySlide(i); }
    }

    private void CollectMarkers()
    {
        markers.Clear();
        markerWasActive.Clear();
        buttonContents.Clear();
        buttonContentBases.Clear();
        buttonSlides.Clear();
        foreach (Transform button in transform)
        {
            RectTransform marker = button.Find(arrowName) as RectTransform;
            if (marker == null) continue;
            markers.Add(marker);
            markerWasActive.Add(false);
            var contents = new List<RectTransform>();
            foreach (Transform child in button) if (child is RectTransform rect) contents.Add(rect);
            var bases = new Vector2[contents.Count];
            for (int i = 0; i < contents.Count; i++) bases[i] = contents[i].anchoredPosition;
            buttonContents.Add(contents.ToArray());
            buttonContentBases.Add(bases);
            buttonSlides.Add(Vector2.zero);
        }
    }

    // 첫 버튼의 화살표를 본떠 공용 화살표를 만듭니다. 레이아웃에는 끼지 않습니다.
    private void CreateSharedArrow()
    {
        if (markers.Count == 0) return;
        RectTransform template = markers[0];
        GameObject clone = Instantiate(template.gameObject, transform, false);
        clone.name = "SharedArrow";
        clone.SetActive(true);
        sharedArrow = (RectTransform)clone.transform;
        sharedArrow.SetAsLastSibling();

        LayoutElement layout = clone.GetComponent<LayoutElement>();
        if (layout == null) layout = clone.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;

        foreach (Graphic graphic in clone.GetComponentsInChildren<Graphic>(true))
        {
            graphic.enabled = true;
            graphic.raycastTarget = false;
        }

        sharedGroup = clone.GetComponent<CanvasGroup>();
        if (sharedGroup == null) sharedGroup = clone.AddComponent<CanvasGroup>();
        sharedGroup.alpha = 0f;
        sharedGroup.interactable = false;
        sharedGroup.blocksRaycasts = false;
    }

    // 버튼별 화살표는 켜고 꺼지는 신호로만 쓰고, 화면에는 보이지 않게 합니다.
    private void HideMarkerGraphics()
    {
        foreach (RectTransform marker in markers)
            foreach (Graphic graphic in marker.GetComponentsInChildren<Graphic>(true))
                graphic.enabled = false;
    }

    private RectTransform ResolveTarget()
    {
        RectTransform newlyActive = null;
        bool currentStillActive = false;
        for (int i = 0; i < markers.Count; i++)
        {
            RectTransform marker = markers[i];
            bool active = marker != null && marker.gameObject.activeInHierarchy;
            if (active && !markerWasActive[i]) newlyActive = marker;
            if (active && marker == current) currentStillActive = true;
            markerWasActive[i] = active;
        }
        if (newlyActive != null) return newlyActive;
        if (currentStillActive) return current;
        for (int i = 0; i < markers.Count; i++)
            if (markerWasActive[i]) return markers[i];
        return null;
    }

    // 선택된 버튼의 내용만 hoverSlideOffset만큼 부드럽게 옮기고, 나머지는 제자리로 돌려놓습니다.
    private void UpdateButtonSlides(RectTransform target, float dt)
    {
        float t = slideDuration <= 0f ? 1f : 1f - Mathf.Exp(-8f * dt / slideDuration);
        for (int i = 0; i < markers.Count; i++)
        {
            Vector2 goal = markers[i] == target ? hoverSlideOffset : Vector2.zero;
            Vector2 slide = Vector2.Lerp(buttonSlides[i], goal, t);
            if ((slide - goal).sqrMagnitude < 0.0001f) slide = goal;
            if (slide == buttonSlides[i]) continue;
            buttonSlides[i] = slide;
            ApplySlide(i);
        }
    }

    private void ApplySlide(int index)
    {
        RectTransform[] contents = buttonContents[index];
        Vector2[] bases = buttonContentBases[index];
        for (int c = 0; c < contents.Length; c++)
            if (contents[c] != null) contents[c].anchoredPosition = bases[c] + buttonSlides[index];
    }

    private void LateUpdate()
    {
        if (sharedArrow == null) return;
        float dt = Time.unscaledDeltaTime;
        RectTransform target = ResolveTarget();
        UpdateButtonSlides(target, dt);

        if (target != null)
        {
            // 보이지 않던 상태에서 나타날 때는 그 버튼 옆에 바로 놓습니다.
            if (current == null || alpha <= 0.001f)
            {
                sharedArrow.position = target.position;
                velocity = Vector3.zero;
            }
            current = target;
        }

        if (current != null)
        {
            if (moveDuration <= 0f)
                sharedArrow.position = current.position;
            else
                sharedArrow.position = Vector3.SmoothDamp(sharedArrow.position, current.position, ref velocity,
                    moveDuration * 0.35f, Mathf.Infinity, dt);
            sharedArrow.rotation = current.rotation;
            Vector3 parentScale = transform.lossyScale;
            Vector3 targetScale = current.lossyScale;
            sharedArrow.localScale = new Vector3(
                parentScale.x != 0f ? targetScale.x / parentScale.x : 1f,
                parentScale.y != 0f ? targetScale.y / parentScale.y : 1f,
                1f);
        }

        float goal = target != null ? 1f : 0f;
        alpha = fadeDuration <= 0f ? goal : Mathf.MoveTowards(alpha, goal, dt / fadeDuration);
        sharedGroup.alpha = alpha;
        if (alpha <= 0f && target == null) current = null;
    }
}
