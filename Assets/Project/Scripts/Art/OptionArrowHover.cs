using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class OptionArrowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("Scale")]
    [SerializeField] private RectTransform scaleTarget;
    [SerializeField] private Vector3 hoverScale = new Vector3(1.15f, 1.15f, 1f);
    [SerializeField, Min(0f)] private float transitionDuration = 0.12f;

    [Header("Hover Sound (Optional)")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string hoverSfxId;

    private const float PressHoldDuration = 0.12f;
    private static readonly Vector3 PressScale = new(1.1f, 1.1f, 1f);

    private Vector3 originalScale;
    private Vector3 startScale;
    private Vector3 targetScale;
    private float elapsed;
    private float pressTimeRemaining;
    private bool animating;
    private bool hovered;

    private void OnEnable()
    {
        if (scaleTarget == null) scaleTarget = transform as RectTransform;
        if (scaleTarget == null) return;
        originalScale = scaleTarget.localScale;
        hovered = animating = false;
        pressTimeRemaining = 0f;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (hovered || scaleTarget == null) return;
        hovered = true;
        if (!string.IsNullOrWhiteSpace(hoverSfxId))
            AudioManager.Instance?.PlaySfx(hoverSfxId);
        if (pressTimeRemaining <= 0f) BeginScale(RestScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        if (pressTimeRemaining <= 0f) BeginScale(RestScale);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || scaleTarget == null || eventData.button != PointerEventData.InputButton.Left ||
            (TryGetComponent(out Button button) && !button.IsInteractable()))
            return;

        scaleTarget.localScale = Vector3.Scale(RestScale, PressScale);
        pressTimeRemaining = PressHoldDuration;
        animating = false;
    }

    private Vector3 RestScale => hovered ? Vector3.Scale(originalScale, hoverScale) : originalScale;

    private void BeginScale(Vector3 destination)
    {
        if (scaleTarget == null) return;
        startScale = scaleTarget.localScale;
        targetScale = destination;
        elapsed = 0f;
        animating = transitionDuration > 0f;
        if (!animating) scaleTarget.localScale = destination;
    }

    private void Update()
    {
        if (scaleTarget == null) return;
        if (pressTimeRemaining > 0f)
        {
            pressTimeRemaining -= Time.unscaledDeltaTime;
            if (pressTimeRemaining > 0f) return;
            BeginScale(RestScale);
        }
        if (!animating) return;

        elapsed += Time.unscaledDeltaTime;
        float t = transitionDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / transitionDuration);
        scaleTarget.localScale = Vector3.LerpUnclamped(startScale, targetScale, t * t * (3f - 2f * t));
        if (t >= 1f) animating = false;
    }

    private void OnDisable()
    {
        if (scaleTarget != null) scaleTarget.localScale = originalScale;
        hovered = animating = false;
        pressTimeRemaining = 0f;
    }
}
