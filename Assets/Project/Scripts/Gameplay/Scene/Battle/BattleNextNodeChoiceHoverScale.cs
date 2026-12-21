using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BattleNextNodeChoiceHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField, Min(0.01f)] private float hoverScaleDuration = 0.18f;
    [SerializeField] private Image arrowImage;
    [SerializeField, Min(0.01f)] private float arrowFadeInDuration = 0.18f;
    [SerializeField, Min(0.01f)] private float arrowFadeOutDuration = 0.14f;

    private Vector3 normalScale = Vector3.one;
    private Vector3 hoverScaleMultiplier = Vector3.one;
    private bool pointerInside;
    private bool isSelected;
    private float scaleProgress;
    private Button choiceButton;
    private float arrowProgress;
    private float arrowReveal;
    private ArrowRevealGradient arrowGradient;
    private Color arrowColor;

    public void Configure(Vector3 baseScale, Vector3 hoverMultiplier)
    {
        normalScale = baseScale;
        hoverScaleMultiplier = hoverMultiplier;
        ApplyScale();
    }

    public void SetBaseScale(Vector3 baseScale)
    {
        normalScale = baseScale;
        ApplyScale();
    }

    public void SetHoverScaleMultiplier(Vector3 hoverMultiplier)
    {
        hoverScaleMultiplier = hoverMultiplier;
        ApplyScale();
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = !GamepadNavigationRouter.UsingGamepad;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
    }

    private void Awake()
    {
        normalScale = transform.localScale;
        choiceButton = GetComponent<Button>();
        if (arrowImage == null)
            arrowImage = transform.Find("arrow")?.GetComponent<Image>();

        if (arrowImage == null)
            return;

        arrowColor = arrowImage.color;
        arrowImage.type = Image.Type.Simple;
        arrowGradient = arrowImage.GetComponent<ArrowRevealGradient>();
        SetArrowProgress(0f, false);
    }

    private void LateUpdate()
    {
        bool highlighted = ShouldHighlight();
        float deltaTime = Time.unscaledDeltaTime;
        float nextScaleProgress = Mathf.MoveTowards(scaleProgress, highlighted ? 1f : 0f,
            deltaTime / Mathf.Max(0.01f, hoverScaleDuration));
        if (nextScaleProgress != scaleProgress)
        {
            scaleProgress = nextScaleProgress;
            ApplyScale();
        }

        if (arrowImage == null)
            return;

        bool showArrow = !isSelected &&
            (highlighted && !UIPanelButton.IsMenuPanelOpen && (choiceButton == null || choiceButton.IsInteractable()));
        float duration = showArrow ? arrowFadeInDuration : arrowFadeOutDuration;
        float progress = Mathf.MoveTowards(arrowProgress, showArrow ? 1f : 0f,
            deltaTime / Mathf.Max(0.01f, duration));
        if (progress != arrowProgress)
            SetArrowProgress(progress, showArrow);
    }

    private void OnEnable()
    {
        pointerInside = false;
    }

    private void OnDisable()
    {
        pointerInside = false;
        isSelected = false;
        scaleProgress = 0f;
        transform.localScale = normalScale;
        SetArrowProgress(0f, false);
    }

    private bool ShouldHighlight()
    {
        return isSelected || (GamepadNavigationRouter.UsingGamepad
            ? GamepadNavigationRouter.IsGamepadFocused(transform)
            : pointerInside);
    }

    private void ApplyScale()
    {
        Vector3 highlightedScale = Vector3.Scale(normalScale, hoverScaleMultiplier);
        transform.localScale = Vector3.LerpUnclamped(normalScale, highlightedScale,
            Mathf.SmoothStep(0f, 1f, scaleProgress));
    }

    private void SetArrowProgress(float progress, bool revealing)
    {
        arrowProgress = progress;
        if (arrowImage == null)
            return;

        float eased = Mathf.SmoothStep(0f, 1f, progress);
        if (progress == 0f)
            arrowReveal = 0f;
        else if (revealing)
            arrowReveal = Mathf.Max(arrowReveal, eased);

        if (arrowGradient != null)
            arrowGradient.SetReveal(arrowReveal);
        Color color = arrowColor;
        color.a *= eased;
        arrowImage.color = color;

        bool visible = progress > 0f;
        if (arrowImage.gameObject.activeSelf != visible)
            arrowImage.gameObject.SetActive(visible);
    }
}
