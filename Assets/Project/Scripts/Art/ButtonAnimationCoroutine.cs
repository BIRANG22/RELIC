using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ??? ???? ???? ???? ? ??/?? ?????? ?????.
/// </summary>
public class ButtonAnimationCoroutine :
    MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerClickHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("?? ?? ??")]
    [Tooltip("? ????? ????? ?? ?? ?? ??? ???? ????.")]
    [SerializeField] private GameObject startImageObject;

    [Header("Hover - Button Content")]
    [Tooltip("??/?? ???? ????? ??? ?? ?????.")]
    [SerializeField] private RectTransform buttonContent;

    [Tooltip("??/?? ???? ?? ????? ??? ????.")]
    [SerializeField] private Vector3 hoverButtonMoveOffset = Vector3.zero;

    [Tooltip("??/?? ???? ??? ?????.")]
    [SerializeField] private Vector3 hoverButtonScale = Vector3.one;

    [Tooltip("?? ??/??? ?? ??? ???? ?????.")]
    [SerializeField] private float hoverDuration = 0.2f;

    [Header("Hover - Z Rotation")]
    [Tooltip("??? ?? ? ??? ???? Z ?? ??? ?????.")]
    [SerializeField] private bool useHoverZRotation = false;

    [Tooltip("??? ?? ? Z??? ???? ??? ?? UI ???????.")]
    [SerializeField] private RectTransform hoverRotationTarget;

    [Tooltip("??? ?? ? ?? Z ???? ?? ?????.")]
    [SerializeField] private float hoverZRotationAngle = 5f;

    [Tooltip("?? ?? ? ?? ???? ???? ?????.")]
    [SerializeField] private float hoverRotationDuration = 0.2f;

    [Header("Click State")]
    [Tooltip("Scale only on mouse hover, including when the button is unavailable.")]
    [SerializeField] private bool hoverScaleOnly;

    [Tooltip("?? ??? ?? ???? ?? ??? ?????.")]
    [SerializeField] private bool toggleClickState = true;

    [Tooltip("???? ?? ??? ??? ?? ??? ???? ?????.")]
    [SerializeField] private bool keepClickedStateWhenPointerExit = true;

    [Tooltip("??? ??? ????? ???? ?????.")]
    [SerializeField] private bool usePersistentClickedState = false;

    [Tooltip("?? ??? ???? ? ?? ?? ??? ?????.")]
    [SerializeField] private bool clearClickedStateWhenAnotherButtonHovered = true;

    [Tooltip("???? ?? ? Unity Button? ??? ???? ?? Normal ??? ?????. ?? ???????.")]
    [SerializeField] private bool usePressOnlyClickedState = false;

    [Tooltip("?? ?? ??? ?? ?? ??? ???? ?????.")]
    [SerializeField, Min(0f)] private float pressOnlyClickPulseDuration;

    [Header("Hover Hit Area")]
    [Tooltip("?? ??? ??? ?????. ???? ? ????? ?? RectTransform? ?????.")]
    [SerializeField] private RectTransform hoverHitArea;

    [Tooltip("?? ?? ???? ???? ?? ??? ??? ?? ?????.")]
    [SerializeField] private float hoverExitPadding = 4f;

    [Tooltip("???? ?? ?? ??? ?? ? ??? ??? ??????? ?? ?????.")]
    [SerializeField] private float hoverExitDelay = 0.05f;

    private static ButtonAnimationCoroutine currentClickedButton;

    private Vector3 originButtonPosition;
    private Vector3 originButtonScale;
    private Quaternion originHoverRotation;

    private bool isPointerInside;
    private bool modalHighlight;
    private bool isClicked;
    private bool hasCachedOriginValues;
    private bool hasCachedHoverRotation;
    private bool wasBlocked;
    private bool interactionEnabled = true;

    private Coroutine visualCoroutine;

    // Press Only ????? Button? ?? Color Tint? ?? ?????.
    private Coroutine pressOnlyResetCoroutine;

    public void SetClickSoundEnabled(bool enabled)
    {
        // ?? ?? ???? ???? ?????. ? ??????? SFX? ???? ????.
    }

    private Rect cachedHoverScreenRect;
    private bool hasCachedHoverScreenRect;
    private float pointerOutsideTime;

    private void Awake()
    {
        ResolveHoverHitArea();
        CacheOriginValuesIfNeeded();
        CacheHoverRotationOriginIfNeeded();

        wasBlocked = IsInteractionBlocked();
        ForceClearState(false);
    }

    private void OnEnable()
    {
        ResolveHoverHitArea();
        CacheOriginValuesIfNeeded();
        CacheHoverRotationOriginIfNeeded();

        wasBlocked = IsInteractionBlocked();
        ForceClearState(false);
    }

    private void Update()
    {
        CacheOriginValuesIfNeeded();
        CacheHoverRotationOriginIfNeeded();

        bool isBlocked = IsInteractionBlocked();

        // StartImage? ?? ????? ?? ?? ??? ?? ??????.
        if (isBlocked && !wasBlocked)
        {
            ForceClearState(false);
        }

        wasBlocked = isBlocked;

        if (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer)
        {
            bool focused = !hoverScaleOnly && !isBlocked && GamepadNavigationRouter.IsGamepadFocused(transform);
            if (focused && !isPointerInside) OnPointerEnter(null);
            else if (!focused && isPointerInside) ApplyPointerExitState();
            pointerOutsideTime = 0f;
            return;
        }

        // PointerExit ???? ???? ???? UI?? ??? ?? ?? ? ????
        // ?? ??? ??? ??? ?? ?? ?? ???? ?? ?????.
        if (!isBlocked && isPointerInside && hasCachedHoverScreenRect)
        {
            if (cachedHoverScreenRect.Contains(GamepadNavigationRouter.HoverScreenPosition))
            {
                pointerOutsideTime = 0f;
            }
            else
            {
                pointerOutsideTime += Time.unscaledDeltaTime;

                if (pointerOutsideTime >= Mathf.Max(0f, hoverExitDelay))
                {
                    ApplyPointerExitState();
                }
            }
        }
    }

    private void OnDisable()
    {
        if (pressOnlyResetCoroutine != null)
        {
            StopCoroutine(pressOnlyResetCoroutine);
            pressOnlyResetCoroutine = null;
        }
        ForceClearState(false);
    }

    /// <summary>
    /// ?? ??? ?? ?? StartImage ??? ?? ??? ?? ??? ?????.
    /// </summary>
    private bool IsInteractionBlocked()
    {
        if (!interactionEnabled ||
            (startImageObject != null && startImageObject.activeInHierarchy))
        {
            return true;
        }

        // ButtonAnimationCoroutine receives pointer events independently of Button.onClick.
        // ????? Button??? ??/?? ?????? ???? ????.
        Button owningButton = GetComponent<Button>();
        if (owningButton == null)
        {
            owningButton = GetComponentInParent<Button>();
        }

        return owningButton != null &&
               (!owningButton.isActiveAndEnabled || (!hoverScaleOnly && !owningButton.interactable));
    }

    /// <summary>
    /// ?? UI?? Hover/Click ?? ??? ?? ??? ??? ???.
    /// ????? ? ?? Hover/Click ??? ?? ?? ??? ?????.
    /// </summary>
    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;

        if (!interactionEnabled)
        {
            ForceClearState(false);
            wasBlocked = true;
            return;
        }

        wasBlocked = IsInteractionBlocked();
        ForceClearState(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if ((hoverScaleOnly && GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer) ||
            IsInteractionBlocked())
        {
            return;
        }

        CacheHoverScreenRect(eventData);
        pointerOutsideTime = 0f;

        if (clearClickedStateWhenAnotherButtonHovered)
        {
            ClearOtherClickedButton();
        }

        isPointerInside = true;

        StartVisualAnimationIfNeeded();
    }

    internal void KeepModalHighlight()
    {
        modalHighlight = true;
        StartVisualAnimationIfNeeded();
    }

    internal void RestoreModalHover(bool hovered, PointerEventData pointer)
    {
        modalHighlight = false;
        isClicked = false;
        if (currentClickedButton == this)
            currentClickedButton = null;
        if (hovered)
            OnPointerEnter(pointer);
        else
            ApplyPointerExitState();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (IsInteractionBlocked())
        {
            return;
        }

        Vector2 pointerPosition = eventData != null
            ? eventData.position
            : GamepadNavigationRouter.HoverScreenPosition;

        // ???? ?? ?? ?? ?? ?? ??? Exit ???? ???? ?????.
        if (hasCachedHoverScreenRect &&
            cachedHoverScreenRect.Contains(pointerPosition))
        {
            pointerOutsideTime = 0f;
            return;
        }

        // Update?? hoverExitDelay?? ?? ?? ?? ????? ??? ? ?????.
        pointerOutsideTime = 0f;
    }

    private void CacheHoverScreenRect(PointerEventData eventData)
    {
        RectTransform hitArea = GetHoverHitArea();

        if (hitArea == null)
        {
            hasCachedHoverScreenRect = false;
            return;
        }

        Camera eventCamera = eventData != null
            ? eventData.enterEventCamera
            : null;

        Vector3[] corners = new Vector3[4];
        hitArea.GetWorldCorners(corners);

        Vector2 first = RectTransformUtility.WorldToScreenPoint(
            eventCamera,
            corners[0]
        );

        float minX = first.x;
        float maxX = first.x;
        float minY = first.y;
        float maxY = first.y;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 screenPoint =
                RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    corners[i]
                );

            minX = Mathf.Min(minX, screenPoint.x);
            maxX = Mathf.Max(maxX, screenPoint.x);
            minY = Mathf.Min(minY, screenPoint.y);
            maxY = Mathf.Max(maxY, screenPoint.y);
        }

        float padding = Mathf.Max(0f, hoverExitPadding);

        cachedHoverScreenRect = Rect.MinMaxRect(
            minX - padding,
            minY - padding,
            maxX + padding,
            maxY + padding
        );

        hasCachedHoverScreenRect = true;
    }

    private void ApplyPointerExitState()
    {
        isPointerInside = false;
        hasCachedHoverScreenRect = false;
        pointerOutsideTime = 0f;

        if (isClicked &&
            keepClickedStateWhenPointerExit &&
            usePersistentClickedState)
        {
            StartVisualAnimationIfNeeded();
            return;
        }

        isClicked = false;

        if (currentClickedButton == this)
        {
            currentClickedButton = null;
        }

        StartVisualAnimationIfNeeded();
    }

    private void ResolveHoverHitArea()
    {
        if (hoverHitArea != null)
        {
            return;
        }

        hoverHitArea = transform as RectTransform;
    }

    private RectTransform GetHoverHitArea()
    {
        ResolveHoverHitArea();
        return hoverHitArea;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!usePressOnlyClickedState || IsInteractionBlocked()) return;

        if (pressOnlyResetCoroutine != null)
        {
            StopCoroutine(pressOnlyResetCoroutine);
            pressOnlyResetCoroutine = null;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!usePressOnlyClickedState || IsInteractionBlocked()) return;
        SchedulePressOnlyNormalReset();
    }

    // ?? ???? ?? ??? ? Button ??? ??/?? ??? ?????.
    private void SchedulePressOnlyNormalReset(float pulseDuration = 0f)
    {
        if (pressOnlyResetCoroutine != null) StopCoroutine(pressOnlyResetCoroutine);
        pressOnlyResetCoroutine = StartCoroutine(ResetPressOnlyToNormalAfterClick(pulseDuration));
    }

    private IEnumerator ResetPressOnlyToNormalAfterClick(float pulseDuration)
    {
        // Button.onClick / EventSystem? ?? ?? ?? ??? ?????.
        yield return new WaitForEndOfFrame();
        if (!usePressOnlyClickedState || IsInteractionBlocked())
        {
            pressOnlyResetCoroutine = null;
            yield break;
        }

        Button button = GetComponent<Button>();
        if (button == null) button = GetComponentInParent<Button>();

        EventSystem eventSystem = EventSystem.current;
        if (button != null && eventSystem != null)
        {
            if (eventSystem.currentSelectedGameObject == button.gameObject)
                eventSystem.SetSelectedGameObject(null);

            // Selectable.currentSelectionState? ?? ??? ??? ?????.
            // ?? Normal? ??? Button? ??? ?? ???? ?????.
            button.OnPointerExit(new PointerEventData(eventSystem));
        }

        isClicked = pulseDuration > 0f;
        isPointerInside = false;
        hasCachedHoverScreenRect = false;
        pointerOutsideTime = 0f;
        if (currentClickedButton == this) currentClickedButton = null;
        StartVisualAnimationIfNeeded();

        if (isClicked)
        {
            yield return new WaitForSecondsRealtime(pulseDuration);
            isClicked = false;
            StartVisualAnimationIfNeeded();
        }
        pressOnlyResetCoroutine = null;
    }

    public void OnPointerClick(PointerEventData eventData) => PlayClickFeedback();

    public void PlayClickFeedback()
    {
        if (!isActiveAndEnabled || hoverScaleOnly || IsInteractionBlocked())
        {
            return;
        }

        if (usePressOnlyClickedState)
        {
            SchedulePressOnlyNormalReset(pressOnlyClickPulseDuration);
            return;
        }

        if (toggleClickState)
        {
            isClicked = !isClicked;
        }
        else
        {
            isClicked = true;
        }

        if (isClicked)
        {
            if (currentClickedButton != null &&
                currentClickedButton != this)
            {
                currentClickedButton.ForceClearState(false);
            }

            currentClickedButton = this;
        }
        else if (currentClickedButton == this)
        {
            currentClickedButton = null;
        }

        StartVisualAnimationIfNeeded();
    }

    public void ForceSetClickedState(bool clicked, bool animate)
    {
        isClicked = clicked;
        isPointerInside = false;
        hasCachedHoverScreenRect = false;
        pointerOutsideTime = 0f;

        if (clicked)
        {
            if (currentClickedButton != null &&
                currentClickedButton != this)
            {
                currentClickedButton.ForceClearState(false);
            }

            currentClickedButton = this;
        }
        else if (currentClickedButton == this)
        {
            currentClickedButton = null;
        }

        if (animate && !IsInteractionBlocked())
        {
            StartVisualAnimationIfNeeded();
        }
        else
        {
            StopVisualAnimation();
            ApplyVisualStateImmediately();
        }
    }

    public void ForceClearState(bool animate)
    {
        isClicked = false;
        isPointerInside = false;
        hasCachedHoverScreenRect = false;
        pointerOutsideTime = 0f;

        if (currentClickedButton == this)
        {
            currentClickedButton = null;
        }

        if (animate && !IsInteractionBlocked())
        {
            StartVisualAnimationIfNeeded();
        }
        else
        {
            StopVisualAnimation();
            ApplyVisualStateImmediately();
        }
    }

    private void ClearOtherClickedButton()
    {
        if (IsInteractionBlocked())
        {
            return;
        }

        if (currentClickedButton == null ||
            currentClickedButton == this)
        {
            return;
        }

        currentClickedButton.ForceClearState(true);
    }

    private void CacheOriginValuesIfNeeded()
    {
        if (hasCachedOriginValues || buttonContent == null)
        {
            return;
        }

        // ??? ?? ?? ??? ButtonContent? Scale? 0? ? ????.
        // ? ?? ?? Scale? ???? ?? Hover ??? ???? ?
        // ???? ?? Scale 0?? ??? ??? ?? ???.
        if (buttonContent.localScale.sqrMagnitude <= 0.000001f)
        {
            return;
        }

        CacheOriginValues();
        hasCachedOriginValues = true;
    }

    private void CacheOriginValues()
    {
        if (buttonContent == null)
        {
            return;
        }

        originButtonPosition = buttonContent.anchoredPosition;
        originButtonScale = buttonContent.localScale;
    }

    private void CacheHoverRotationOriginIfNeeded()
    {
        if (hasCachedHoverRotation ||
            !useHoverZRotation ||
            hoverRotationTarget == null)
        {
            return;
        }

        originHoverRotation = hoverRotationTarget.localRotation;
        hasCachedHoverRotation = true;
    }

    private void StartVisualAnimationIfNeeded()
    {
        if (IsInteractionBlocked())
        {
            StopVisualAnimation();
            ApplyVisualStateImmediately();
            return;
        }

        if (!isActiveAndEnabled ||
            !gameObject.activeInHierarchy)
        {
            ApplyVisualStateImmediately();
            return;
        }

        // ?? ?? ???? ??? ???? ?? ?? ?? ??? ?? ?????.
        if (visualCoroutine == null)
        {
            visualCoroutine = StartCoroutine(AnimateVisualState());
        }
    }

    private void StopVisualAnimation()
    {
        if (visualCoroutine == null)
        {
            return;
        }

        StopCoroutine(visualCoroutine);
        visualCoroutine = null;
    }

    private IEnumerator AnimateVisualState()
    {
        while (true)
        {
            if (IsInteractionBlocked())
            {
                isPointerInside = false;
                isClicked = false;

                if (currentClickedButton == this)
                {
                    currentClickedButton = null;
                }

                visualCoroutine = null;
                ApplyVisualStateImmediately();
                yield break;
            }

            float buttonT = GetFrameT(hoverDuration);

            if (buttonContent != null)
            {
                if (UsesButtonPositionAnimation())
                {
                    buttonContent.anchoredPosition =
                        Vector3.Lerp(
                            buttonContent.anchoredPosition,
                            GetTargetButtonPosition(),
                            buttonT
                        );
                }

                buttonContent.localScale =
                    Vector3.Lerp(
                        buttonContent.localScale,
                        GetTargetButtonScale(),
                        buttonT
                    );
            }

            if (UsesHoverZRotation())
            {
                float rotationT = GetFrameT(hoverRotationDuration);
                hoverRotationTarget.localRotation =
                    Quaternion.Slerp(
                        hoverRotationTarget.localRotation,
                        GetTargetHoverRotation(),
                        rotationT
                    );
            }

            if (HasReachedCurrentTarget())
            {
                ApplyVisualStateImmediately();
                visualCoroutine = null;
                yield break;
            }

            yield return null;
        }
    }

    private static float GetFrameT(float duration)
    {
        if (duration <= 0f)
        {
            return 1f;
        }

        return 1f -
               Mathf.Exp(
                   -8f *
                   Time.unscaledDeltaTime /
                   duration
               );
    }

    private bool HasReachedCurrentTarget()
    {
        const float positionThreshold = 0.01f;
        const float scaleThreshold = 0.0001f;

        if (buttonContent != null)
        {
            if (UsesButtonPositionAnimation() &&
                (buttonContent.anchoredPosition -
                 (Vector2)GetTargetButtonPosition()).sqrMagnitude >
                positionThreshold * positionThreshold)
            {
                return false;
            }

            if ((buttonContent.localScale -
                 GetTargetButtonScale()).sqrMagnitude >
                scaleThreshold)
            {
                return false;
            }
        }

        if (UsesHoverZRotation() &&
            Quaternion.Angle(
                hoverRotationTarget.localRotation,
                GetTargetHoverRotation()) > 0.05f)
        {
            return false;
        }

        return true;
    }

    private void ApplyVisualStateImmediately()
    {
        CacheOriginValuesIfNeeded();
        CacheHoverRotationOriginIfNeeded();

        if (buttonContent != null && hasCachedOriginValues)
        {
            if (UsesButtonPositionAnimation())
            {
                buttonContent.anchoredPosition =
                    GetTargetButtonPosition();
            }

            buttonContent.localScale =
                GetTargetButtonScale();
        }

        if (UsesHoverZRotation())
        {
            hoverRotationTarget.localRotation =
                GetTargetHoverRotation();
        }
    }

    /// <summary>
    /// ?? ?? ???? ??? ???? ?? ?????? ?????.
    /// </summary>
    private bool UsesButtonPositionAnimation()
    {
        return hoverButtonMoveOffset.sqrMagnitude >
               0.000001f;
    }

    private bool UsesHoverZRotation()
    {
        CacheHoverRotationOriginIfNeeded();
        return useHoverZRotation &&
               hoverRotationTarget != null &&
               hasCachedHoverRotation;
    }

    private Quaternion GetTargetHoverRotation()
    {
        if (isPointerInside || modalHighlight)
        {
            return originHoverRotation *
                   Quaternion.Euler(0f, 0f, hoverZRotationAngle);
        }

        return originHoverRotation;
    }

    private Vector3 GetTargetButtonPosition()
    {
        if (isPointerInside || isClicked || modalHighlight)
        {
            return originButtonPosition +
                   hoverButtonMoveOffset;
        }

        return originButtonPosition;
    }

    private Vector3 GetTargetButtonScale()
    {
        if (isPointerInside || isClicked || modalHighlight)
        {
            return hoverButtonScale;
        }

        return originButtonScale;
    }
}
