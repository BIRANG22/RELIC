using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HoverClickObjectToggle : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerClickHandler
{
    [Header("Targets")]
    [Tooltip("호버 또는 클릭 선택 상태일 때 활성화할 오브젝트들입니다. Inspector에서 원하는 만큼 추가할 수 있습니다.")]
    [SerializeField] private GameObject[] targetObjects;
    [Tooltip("호버 또는 클릭 선택 상태일 때 비활성화할 오브젝트들입니다. Target Objects와 반대로 동작하며, 상태가 끝나면 다시 활성화됩니다.")]
    [SerializeField] private GameObject[] hideObjects;

    [Header("Click")]
    [Tooltip("Show the targets only for a short pulse on click, including gamepad shortcuts.")]
    [SerializeField] private bool pressOnly;
    [SerializeField, Min(0.01f)] private float mousePressDuration = 0.16f;

    [Tooltip("체크하면 클릭 후에도 활성화 상태를 유지합니다. 기본값은 유지하지 않음입니다.")]
    [SerializeField] private bool keepActiveOnClick = false;

    [Tooltip("클릭 유지 기능을 사용할 때, 같은 버튼을 다시 클릭하면 선택 상태를 해제합니다.")]
    [SerializeField] private bool toggleOnClick = true;

    [Tooltip("활성화될 때 항상 선택 상태를 초기화합니다.")]
    [SerializeField] private bool resetSelectionOnEnable = true;

    [Header("Animated Feedback")]
    [SerializeField] private bool useAnimatedFeedback;
    [SerializeField] private Selectable feedbackSource;
    [SerializeField] private Graphic feedbackLabel;
    [SerializeField] private Graphic hoverBackground;
    [Tooltip("마우스를 올렸을 때 Hover Background에 적용할 색입니다. 투명도는 원래 이미지의 알파를 유지합니다.")]
    [SerializeField, ColorUsage(false)] private Color hoverBackgroundColor = new Color32(0x10, 0x12, 0x1A, 0xFF);
    private Color restingBackground;
    [SerializeField] private Color disabledLabelColor = new Color(0.5f, 0.5f, 0.5f);
    [SerializeField] private bool allowHoverOverMenu;
    [SerializeField] private bool animatePointerClick = true;
    [SerializeField, Min(0f)] private float hoverFadeDuration = 0.1f;
    [SerializeField, Min(0.01f)] private float pressDuration = 0.24f;
    [SerializeField, Min(1f)] private float pressScale = 1.05f;

    private Vector3 baseScale;
    private CanvasRenderer[] targetRenderers;
    private float pressUntil;
    private float hoverOpacity;
    private bool isHovered;
    private bool modalHighlight;
    private bool isSelected;
    private Coroutine pressPulse;

    private void Awake()
    {
        if (hoverBackground != null)
            restingBackground = hoverBackground.color;
        if (useAnimatedFeedback)
        {
            baseScale = transform.localScale;
            targetRenderers = new CanvasRenderer[targetObjects?.Length ?? 0];
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetObjects[i] != null && targetObjects[i].TryGetComponent(out Graphic graphic))
                {
                    graphic.raycastTarget = false;
                    targetRenderers[i] = graphic.canvasRenderer;
                }
            }
        }

        RefreshTargetState();
    }

    private void OnEnable()
    {
        isHovered = false;

        if (resetSelectionOnEnable)
            isSelected = false;

        if (useAnimatedFeedback)
            SetHoverOpacity(0f);
        else
            RefreshTargetState();
    }

    private void OnDisable()
    {
        isHovered = false;
        isSelected = false;
        if (pressPulse != null)
        {
            StopCoroutine(pressPulse);
            pressPulse = null;
        }
        if (useAnimatedFeedback)
        {
            pressUntil = 0f;
            transform.localScale = baseScale;
            SetHoverOpacity(0f);
        }
        else
        {
            SetTargetsActive(false);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!useAnimatedFeedback || !GamepadNavigationRouter.Dispatching)
        {
            isHovered = true;
            RefreshTargetState();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!useAnimatedFeedback || !GamepadNavigationRouter.Dispatching)
        {
            isHovered = false;
            RefreshTargetState();
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        if (useAnimatedFeedback)
        {
            if (animatePointerClick && !GamepadNavigationRouter.Dispatching)
                PulsePress(pressDuration);
            return;
        }

        if (pressOnly)
        {
            PulsePress(mousePressDuration);
            return;
        }

        if (!keepActiveOnClick)
        {
            isSelected = false;
            RefreshTargetState();
            return;
        }

        if (toggleOnClick)
            isSelected = !isSelected;
        else
            isSelected = true;

        RefreshTargetState();
    }

    public void SetSelected(bool selected)
    {
        isSelected = keepActiveOnClick && selected;
        RefreshTargetState();
    }

    public void ClearSelected()
    {
        isSelected = false;
        RefreshTargetState();
    }

    internal void KeepModalHighlight()
    {
        modalHighlight = true;
        RefreshTargetState();
    }

    internal void RestoreModalHover(bool hovered)
    {
        modalHighlight = false;
        isHovered = hovered;
        RefreshTargetState();
    }

    internal float PulsePress() => PulsePress(mousePressDuration);

    internal float PulsePress(float duration)
    {
        if (!isActiveAndEnabled || (feedbackSource != null && !feedbackSource.IsInteractable()))
            return 0f;

        if (useAnimatedFeedback)
        {
            duration = Mathf.Max(0.01f, pressDuration);
            pressUntil = Time.unscaledTime + duration;
            return duration;
        }

        if (pressPulse != null)
            StopCoroutine(pressPulse);
        pressPulse = StartCoroutine(ShowPress(duration));
        return duration;
    }

    private IEnumerator ShowPress(float duration)
    {
        SetTargetsActive(true);
        yield return new WaitForSecondsRealtime(duration);
        pressPulse = null;
        RefreshTargetState();
    }

    private void RefreshTargetState()
    {
        if (useAnimatedFeedback)
            return;

        bool active = pressPulse != null || (!pressOnly && (isHovered || modalHighlight || (keepActiveOnClick && isSelected)));
        SetTargetsActive(active);
    }

    private void Update()
    {
        if (!useAnimatedFeedback)
            return;

        float now = Time.unscaledTime;
        bool pressing = now < pressUntil;
        if (pressUntil > 0f)
        {
            float progress = 1f - (pressUntil - now) / Mathf.Max(0.01f, pressDuration);
            float pulse = pressing ? 0.5f - 0.5f * Mathf.Cos(progress * 2f * Mathf.PI) : 0f;
            float scale = Mathf.Lerp(1f, pressScale, pulse);
            transform.localScale = Vector3.Scale(baseScale, new Vector3(scale, scale, 1f));
            if (!pressing)
                pressUntil = 0f;
        }

        bool interactable = feedbackSource == null || feedbackSource.IsInteractable();
        bool mouseHover = isHovered && interactable &&
            (!GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.UsingGamepadPointer) &&
            (allowHoverOverMenu || !UIPanelButton.IsMenuPanelOpen) &&
            (UIManager.Instance == null || !UIManager.Instance.IsConfirmDialogOpen);
        float target = mouseHover || pressing ? 1f : 0f;
        float next = hoverFadeDuration <= 0f ? target : Mathf.MoveTowards(hoverOpacity, target,
            Time.unscaledDeltaTime / hoverFadeDuration);
        if (next != hoverOpacity)
            SetHoverOpacity(next);

        if (feedbackLabel != null && feedbackSource != null)
        {
            ColorBlock colors = feedbackSource.colors;
            Color resting = interactable ? colors.normalColor : disabledLabelColor;
            Color tint = Color.Lerp(resting, colors.highlightedColor, Mathf.SmoothStep(0f, 1f, next));
            if (feedbackLabel.color != tint)
                feedbackLabel.color = tint;
        }
    }

    private void SetHoverOpacity(float opacity)
    {
        hoverOpacity = opacity;
        if (hoverBackground != null)
            hoverBackground.color = BackgroundTint(restingBackground, hoverBackgroundColor, hoverBackground.color.a, opacity);
        if (targetObjects == null && hideObjects == null)
            return;

        bool visible = opacity > 0f;
        if (visible)
            SetTargetsActive(true);

        float alpha = Mathf.SmoothStep(0f, 1f, opacity);
        foreach (CanvasRenderer renderer in targetRenderers)
            if (renderer != null)
                renderer.SetAlpha(alpha);

        if (!visible)
            SetTargetsActive(false);
    }

    internal static Color BackgroundTint(Color resting, Color hover, float alpha, float opacity)
    {
        Color tint = Color.Lerp(resting, hover, opacity);
        tint.a = alpha;
        return tint;
    }

    private void SetTargetsActive(bool active)
    {
        if (targetObjects != null)
        {
            for (int i = 0; i < targetObjects.Length; i++)
            {
                GameObject target = targetObjects[i];

                if (target != null)
                    target.SetActive(active);
            }
        }

        // 숨길 오브젝트는 Target Objects와 반대로 켜고 끕니다.
        if (hideObjects != null)
        {
            for (int i = 0; i < hideObjects.Length; i++)
            {
                GameObject hideTarget = hideObjects[i];

                if (hideTarget != null && hideTarget.activeSelf == active)
                    hideTarget.SetActive(!active);
            }
        }
    }
}
