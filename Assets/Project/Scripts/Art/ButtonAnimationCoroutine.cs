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
    [Header("시작 화면 차단")]
    [Tooltip("이 오브젝트가 활성화되어 있는 동안 버튼 입력이 동작하지 않습니다.")]
    [SerializeField] private GameObject startImageObject;

    [Header("Hover - Button Content")]
    [Tooltip("호버/클릭 상태에서 이동하거나 확대할 버튼 영역입니다.")]
    [SerializeField] private RectTransform buttonContent;

    [Tooltip("호버/클릭 상태에서 원래 위치로부터 이동할 값입니다.")]
    [SerializeField] private Vector3 hoverButtonMoveOffset = Vector3.zero;

    [Tooltip("호버/클릭 상태에서 적용할 크기입니다.")]
    [SerializeField] private Vector3 hoverButtonScale = Vector3.one;

    [Tooltip("버튼 위치/크기가 목표 값으로 변경되는 속도입니다.")]
    [SerializeField] private float hoverDuration = 0.2f;

    [Header("Hover - Z Rotation")]
    [Tooltip("마우스 오버 시 지정한 이미지의 Z 회전 효과를 사용합니다.")]
    [SerializeField] private bool useHoverZRotation = false;

    [Tooltip("마우스 오버 시 Z축으로 회전시킬 이미지 또는 UI 오브젝트입니다.")]
    [SerializeField] private RectTransform hoverRotationTarget;

    [Tooltip("마우스 오버 시 원래 Z 회전값에 더할 각도입니다.")]
    [SerializeField] private float hoverZRotationAngle = 5f;

    [Tooltip("호버 회전 및 원래 회전으로 복귀하는 시간입니다.")]
    [SerializeField] private float hoverRotationDuration = 0.2f;

    [Header("Click State")]
    [Tooltip("Scale only on mouse hover, including when the button is unavailable.")]
    [SerializeField] private bool hoverScaleOnly;

    [Tooltip("같은 버튼을 다시 클릭하면 선택 상태를 해제합니다.")]
    [SerializeField] private bool toggleClickState = true;

    [Tooltip("포인터가 버튼 밖으로 나가도 클릭 상태를 유지할지 결정합니다.")]
    [SerializeField] private bool keepClickedStateWhenPointerExit = true;

    [Tooltip("클릭된 상태를 지속적으로 유지할지 결정합니다.")]
    [SerializeField] private bool usePersistentClickedState = false;

    [Tooltip("다른 버튼에 호버했을 때 기존 클릭 상태를 해제합니다.")]
    [SerializeField] private bool clearClickedStateWhenAnotherButtonHovered = true;

    [Tooltip("마우스를 놓은 후 Unity Button의 선택을 해제하고 실제 Normal 상태로 복귀합니다. 기본 비활성화입니다.")]
    [SerializeField] private bool usePressOnlyClickedState = false;

    [Tooltip("누름 전용 버튼의 클릭 확대 효과를 유지하는 시간입니다.")]
    [SerializeField, Min(0f)] private float pressOnlyClickPulseDuration;

    [Header("Hover Hit Area")]
    [Tooltip("호버 판정에 사용할 영역입니다. 비워두면 이 스크립트가 붙은 RectTransform을 사용합니다.")]
    [SerializeField] private RectTransform hoverHitArea;

    [Tooltip("호버 영역 바깥으로 판정하기 전에 추가로 허용할 픽셀 범위입니다.")]
    [SerializeField] private float hoverExitPadding = 4f;

    [Tooltip("포인터가 호버 영역 밖으로 나간 뒤 실제로 호버를 해제하기까지의 지연 시간입니다.")]
    [SerializeField] private float hoverExitDelay = 0.05f;

    private static ButtonAnimationCoroutine currentClickedButton;

    private Vector3 originButtonPosition;
    private Vector3 originButtonScale;
    private Quaternion originHoverRotation;

    private bool isPointerInside;
    internal bool IsHovered => isPointerInside;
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

    [Header("Menu Panel")]
    [SerializeField] private Graphic menuBack;
    [SerializeField] private TMPro.TMP_Text menuLabel;
    [SerializeField] private RectTransform menuLeftArrow;
    [SerializeField] private RectTransform menuRightArrow;
    [SerializeField, Min(0f)] private float menuArrowGap = 8f;
    private float menuFade;

    private void SetMenuFade(float progress)
    {
        menuFade = progress;
        if (menuBack == null) return;
        bool visible = progress > 0f;
        if (menuBack.gameObject.activeSelf != visible)
            menuBack.gameObject.SetActive(visible);
        menuBack.canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, progress));
    }

    private void AlignMenuArrows(TMPro.TMP_TextInfo info)
    {
        if (menuLeftArrow == null || menuRightArrow == null) return;

        float left = float.PositiveInfinity;
        float right = float.NegativeInfinity;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;
            left = Mathf.Min(left, ch.bottomLeft.x);
            right = Mathf.Max(right, ch.topRight.x);
        }
        if (left > right) return;

        // TMP vertices are local to the label. Keep the authored vertical alignment.
        PositionMenuArrow(menuLeftArrow, left, -1f);
        PositionMenuArrow(menuRightArrow, right, 1f);
    }

    private void PositionMenuArrow(RectTransform arrow, float edge, float side)
    {
        Vector3 point = menuLabel.rectTransform.TransformPoint(new Vector3(edge, 0f, 0f));
        Vector3 pos = arrow.localPosition;
        float halfWidth = arrow.rect.width * Mathf.Abs(arrow.localScale.x) * 0.5f;
        pos.x = arrow.parent.InverseTransformPoint(point).x + side * (menuArrowGap + halfWidth);
        arrow.localPosition = pos;
    }

    private bool isMenuPanelButton;
    private Graphic[] menuGraphics;

    private void UpdateMenuHoverColor()
    {
        if (!isMenuPanelButton || buttonContent == null) return;

        menuGraphics ??= buttonContent.GetComponentsInChildren<Graphic>(true);
        float shade = (isPointerInside ? 0xDD : 0xCC) / 255f;
        foreach (Graphic graphic in menuGraphics)
        {
            if (graphic == null || !(graphic is TMPro.TMP_Text ||
                graphic.name == "arrow_L" || graphic.name == "arrow_R")) continue;

            graphic.color = new Color(shade, shade, shade, graphic.color.a);
        }
    }

    private bool IsInsideMenuPanel()
    {
        for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            if (parent.name == "MenuPanel" || parent.name == "MenuPanel(Clone)")
                return true;
        return false;
    }

    private void OnEnable()
    {
        isMenuPanelButton = IsInsideMenuPanel();
        SetMenuFade(0f);
        if (menuLabel != null)
        {
            menuLabel.OnPreRenderText += AlignMenuArrows;
            AlignMenuArrows(menuLabel.textInfo);
        }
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

        if (menuBack != null)
        {
            float target = !isBlocked && (isPointerInside || modalHighlight) ? 1f : 0f;
            if (menuFade != target)
                SetMenuFade(hoverDuration <= 0f ? target :
                    Mathf.MoveTowards(menuFade, target, Time.unscaledDeltaTime / hoverDuration));
        }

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
        if (menuLabel != null)
            menuLabel.OnPreRenderText -= AlignMenuArrows;
        SetMenuFade(0f);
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

        // Menu arrows use pointer events. A cached pre-zoom rect can disagree with the live hit area.
        if (!isMenuPanelButton)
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

        if (isMenuPanelButton)
        {
            ApplyPointerExitState();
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
        UpdateMenuHoverColor();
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
        Vector3 scaleFrom = buttonContent != null ? buttonContent.localScale : Vector3.one;
        Vector3 scaleTarget = GetTargetButtonScale();
        float scaleStart = Time.unscaledTime;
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
            bool scaleComplete = true;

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

                Vector3 target = GetTargetButtonScale();
                if (isMenuPanelButton && hoverDuration > 0f)
                {
                    if (target != scaleTarget)
                    {
                        scaleFrom = buttonContent.localScale;
                        scaleTarget = target;
                        scaleStart = Time.unscaledTime;
                    }

                    float progress = (Time.unscaledTime - scaleStart) / hoverDuration;
                    scaleComplete = progress >= 1f;
                    buttonContent.localScale = Vector3.Lerp(scaleFrom, scaleTarget,
                        Mathf.SmoothStep(0f, 1f, progress));
                }
                else
                {
                    buttonContent.localScale = Vector3.Lerp(buttonContent.localScale, target, buttonT);
                }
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

            if (scaleComplete && HasReachedCurrentTarget())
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
        UpdateMenuHoverColor();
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
