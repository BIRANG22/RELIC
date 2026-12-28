using Relic.Gameplay.Data;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// BattleCharacterPanel의 스킬 버튼 호버/선택 시각 효과를 적용합니다.
/// Back 색상은 버튼 사용 가능 여부에 따라 변경하며, Skill_Background2의 선택 효과는 유지합니다.
/// </summary>
public enum BattleCharacterSkillLineFeedbackMode
{
    AutoSkill,
    Instant,
    PersistentExternal
}

public class BattleCharacterSkillHoverUI : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler
{
    [Header("Hover Target")]
    [SerializeField] private Image normalBackgroundImage;
    [SerializeField] private Image hoverBackgroundImage;
    [SerializeField] private RectTransform scaleTarget;
    [SerializeField] private Image lineImage;
    [SerializeField] private GameObject gamepadFocusIndicator;

    [Header("Back Color")]
    [SerializeField] private Image backImage;
    [SerializeField] private Color interactableBackColor = new Color32(0x16, 0x19, 0x1C, 0xFF);
    [SerializeField] private Color nonInteractableBackColor = new Color32(0x10, 0x12, 0x14, 0xFF);

    [Header("Selection Line")]
    [SerializeField] private Color normalLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [SerializeField] private Color selectedLineColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    [SerializeField, Min(0f)] private float skillLineClickFeedbackDuration = 0.15f;
    [SerializeField] private BattleCharacterSkillLineFeedbackMode lineFeedbackMode = BattleCharacterSkillLineFeedbackMode.AutoSkill;

    [Header("Reservation Result Line")]
    [SerializeField, Tooltip("타임라인에 장착되거나 취소에 성공했을 때 Line 색")] private Color registeredLineColor = new Color32(0x44, 0x68, 0x9F, 0xFF);
    [SerializeField, Tooltip("눌렀지만 장착되지 않았을 때 Line 색")] private Color rejectedLineColor = new Color32(0xE0, 0x3B, 0x3B, 0xFF);
    [SerializeField, Min(0.05f)] private float reservationLineDuration = 0.6f;

    [Header("Hover Scale")]
    [SerializeField, Min(1f)] private float hoverScale = 1.05f;
    [SerializeField, Min(0f)] private float scaleLerpSpeed = 14f;

    [Header("Hover Alpha Breath")]
    [SerializeField, Range(0, 255)] private byte minimumAlpha = 150;
    [SerializeField, Range(0, 255)] private byte maximumAlpha = 255;
    [SerializeField, Min(0f)] private float alphaBreathSpeed = 3f;

    [Header("Direction Click Feedback")]
    [SerializeField, Min(0f)] private float directionClickFeedbackDuration = 0.15f;

    [Header("Tooltip Click Feedback")]
    [Tooltip("스킬 클릭 시 툴팁을 잠깐 숨겼다가 다시 표시하기까지의 시간입니다.")]
    [SerializeField, Min(0f)] private float tooltipClickRestartDelay = 0.06f;

    [Header("Click Feedback")]
    [SerializeField] private BattleUiCornerFeedback clickFeedbackPrefab;

    [Header("Auto Find")]
    [SerializeField] private bool autoFindReferences = true;
    [SerializeField] private string hoverBackgroundObjectName = "Skill_Background2";

    private Vector3 normalScale = Vector3.one;
    private bool scaleCaptured;
    internal bool AllowDisabledHover { get; set; }
    internal bool ResourceUnavailable { get; set; }
    private bool disabledHoverTintApplied;
    private RectTransform entrySlot;
    private float entryBaseY;
    private RectTransform keySlot;
    private Vector2 keyBasePosition;
    private (Transform child, Vector3 baseline)[] skillScaleTargets;
    private bool isPointerOver;
    private bool isGamepadFocused;
    internal bool HasGamepadFocusIndicator => gamepadFocusIndicator != null;
    internal bool KeepsGamepadTooltip => isGamepadFocused && isActiveAndEnabled && IsInteractable();
    private bool isSelected;
    private float directionClickFeedbackUntil = -1f;
    private float skillLineClickFeedbackUntil = -1f;
    private bool pointerInside;
    private bool pressedWhileDisabled;
    private float reservationLineUntil = -1f;
    private Color reservationLineColor;
    private bool reservationLineApplied;
    private Color reservationLineBaseColor;
    private PlayerSkillReservationController reservationController;
    private BattleTimelineController battleTimelineController;
    private SkillMasterData skillData;
    private CharacterRuntimeData previewRuntime;
    private bool suppressHoveredTooltip;
    private Action<SkillMasterData> skillInfoHandler;
    private Action skillInfoExitHandler;
    private Func<bool> persistentSelectionProvider;
    private Coroutine tooltipClickFeedbackRoutine;

    private void Awake()
    {
        ResolveReferences();
        CaptureNormalScale();
        ResetVisual(true);
    }

    private void OnEnable()
    {
        ResolveReferences();
        CaptureNormalScale();
        ResetVisual(true);
    }

    private void Update()
    {
        RestoreReservationLineBase();
        if (isPointerOver && !AllowDisabledHover && !IsInteractable()) ResetVisual(true);
        RefreshSelectedState();
        ApplyHighlightVisual();
        ApplySelectionLineVisual();
        ApplyScale(false);

        if (isSelected)
            ApplyBreathingAlpha();
    }

    private void LateUpdate()
    {
        ApplyBackColor();
        if (isGamepadFocused) ApplyGamepadBackTint(true);
        if (AllowDisabledHover)
            ApplyDisabledHoverTint(isPointerOver);
        // Unity keeps the selected tint after a click. Reapply the current
        // pointer state even when the same skill is registered again.
        if ((HasActiveSkillLine || isGamepadFocused) && lineImage != null && reservationLineUntil < 0f)
        {
            Color tint = GetRestLineTint();
            if (lineImage.canvasRenderer.GetColor() != tint)
                lineImage.CrossFadeColor(tint, 0f, true, true);
        }
        ApplyReservationLine();
    }

    private void OnDisable()
    {
        SetGamepadFocus(false);
        pointerInside = false;
        RestoreReservationLineBase();
        if (reservationLineUntil >= 0f && lineImage != null)
            lineImage.canvasRenderer.SetColor(GetRestLineTint());
        reservationLineUntil = -1f;
        disabledHoverTintApplied = false;
        directionClickFeedbackUntil = -1f;
        skillLineClickFeedbackUntil = -1f;
        if (tooltipClickFeedbackRoutine != null)
        {
            StopCoroutine(tooltipClickFeedbackRoutine);
            tooltipClickFeedbackRoutine = null;
        }
        ClearSkillRangePreview();
        ResetVisual(true);
        ApplySelectionLineVisual();
        skillInfoExitHandler?.Invoke();
    }

    public void Configure(
        Image normalBackground,
        Image hoverBackground,
        RectTransform target,
        SkillMasterData previewSkillData = null,
        CharacterRuntimeData runtimeData = null,
        Action<SkillMasterData> onSkillHovered = null,
        Action onSkillHoverExited = null)
    {
        if (normalBackground != null)
            normalBackgroundImage = normalBackground;

        if (hoverBackground != null)
            hoverBackgroundImage = hoverBackground;

        if (target != null && target != scaleTarget)
        {
            if (scaleCaptured && scaleTarget != null) scaleTarget.localScale = normalScale;
            scaleTarget = target;
            scaleCaptured = false;
        }

        skillData = previewSkillData;
        previewRuntime = runtimeData;
        skillInfoHandler = onSkillHovered;
        skillInfoExitHandler = onSkillHoverExited;

        // Reconfiguration can happen while hovered. Keep the original baseline.
        ResolveReferences();
        CaptureNormalScale();
        ResetVisual(true);
    }


    public void SetSkillRangePreview(SkillMasterData previewSkillData)
    {
        skillData = previewSkillData;
        ApplyBackColor();

        if (skillData == null && isPointerOver)
        {
            ClearSkillRangePreview();
            ResetVisual(false);
        }
    }

    public void SetPreviewCharacter(CharacterRuntimeData runtimeData)
    {
        previewRuntime = runtimeData;
    }



    public void ShowClickSelectionFeedback()
    {
        PlayTooltipClickFeedback();

        if (skillData != null)
            BattleUiCornerFeedback.Spawn(clickFeedbackPrefab, transform as RectTransform);

        // Flip / ResetButton처럼 클릭 즉시 처리되는 버튼은
        // 일반 스킬과 동일하게 잠깐 선택색을 보여준 뒤 원래 Line 색으로 돌아옵니다.
        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.Instant)
        {
            skillLineClickFeedbackUntil = Time.unscaledTime + skillLineClickFeedbackDuration;
            ApplySelectionLineVisual();
            return;
        }

        // Compound처럼 별도의 그리드 대상 선택 상태를 갖는 버튼은
        // 선택이 끝날 때까지 Line 선택색을 유지합니다.
        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.PersistentExternal)
        {
            isSelected = true;
            skillLineClickFeedbackUntil = -1f;
            ApplySelectionLineVisual();
            return;
        }

        if (skillData == null)
            return;

        // 이동의 Line 색도 기억처럼 예약 결과가 정해진 뒤 표시합니다.
        if (skillData.Category == Category.Move)
        {
            isSelected = true;
            skillLineClickFeedbackUntil = -1f;
            ApplySelectionLineVisual();
            ApplyHighlightVisual();
            return;
        }

        // 기억의 Line 색은 장착 결과가 정해진 뒤 ShowReservationResult에서 표시합니다.
        if (skillData.RangeType == RangeType.Direction)
        {
            directionClickFeedbackUntil = Time.unscaledTime + directionClickFeedbackDuration;
            ApplyHighlightVisual();
            return;
        }

        ApplyHighlightVisual();
    }

    // 버튼을 누른 결과를 Line 색으로 잠깐 보여줍니다. (장착: 파란색, 실패: 빨간색)
    internal void ShowReservationResult(bool registered)
    {
        ResolveLineReference();
        if (lineImage == null || !isActiveAndEnabled)
            return;

        reservationLineColor = registered ? registeredLineColor : rejectedLineColor;
        reservationLineUntil = Time.unscaledTime + reservationLineDuration;
    }

    private void RestoreReservationLineBase()
    {
        if (!reservationLineApplied)
            return;

        reservationLineApplied = false;
        if (lineImage != null)
            lineImage.color = reservationLineBaseColor;
    }

    // Button의 ColorTint가 곱해지면 색이 어두워지므로, 표시하는 동안에는 틴트를 흰색으로 두고
    // 마지막에 원래 보이던 색으로 자연스럽게 되돌립니다.
    private void ApplyReservationLine()
    {
        if (reservationLineUntil < 0f || lineImage == null)
            return;

        Color restTint = GetRestLineTint();
        float remaining = reservationLineUntil - Time.unscaledTime;
        if (remaining <= 0f)
        {
            reservationLineUntil = -1f;
            lineImage.CrossFadeColor(restTint, 0f, true, true);
            return;
        }

        reservationLineBaseColor = lineImage.color;
        reservationLineApplied = true;
        float strength = Mathf.SmoothStep(0f, 1f, remaining / (reservationLineDuration * 0.4f));
        Color shown = Color.Lerp(reservationLineBaseColor * restTint, reservationLineColor, strength);
        shown.a = reservationLineBaseColor.a;
        lineImage.color = shown;
        lineImage.canvasRenderer.SetColor(Color.white);
    }

    private bool HasActiveSkillLine => skillScaleTargets != null && skillData != null && !externalLineFeedback;
    private bool SkillLineHovered => isGamepadFocused ||
        (HasActiveSkillLine && pointerInside &&
         (!GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.UsingGamepadPointer));

    private Color GetRestLineTint()
    {
        if (SkillLineHovered)
            return Color.white;

        if (!TryGetComponent(out Button button) || button.targetGraphic != lineImage ||
            button.transition != Selectable.Transition.ColorTint)
            return Color.white;

        ColorBlock colors = button.colors;
        Color tint = !HasActiveSkillLine && pointerInside && (button.IsInteractable() || AllowDisabledHover)
            ? colors.highlightedColor
            : button.IsInteractable() ? colors.normalColor : colors.disabledColor;
        return tint * colors.colorMultiplier;
    }

    public void SetLineFeedbackMode(
        BattleCharacterSkillLineFeedbackMode mode,
        Func<bool> selectionProvider = null)
    {
        lineFeedbackMode = mode;
        persistentSelectionProvider = selectionProvider;
        skillLineClickFeedbackUntil = -1f;
        RefreshSelectedState();
        ApplySelectionLineVisual();
    }

    private void PlayTooltipClickFeedback()
    {
        if (skillData == null || skillInfoHandler == null || skillInfoExitHandler == null)
            return;

        if (tooltipClickFeedbackRoutine != null)
            StopCoroutine(tooltipClickFeedbackRoutine);

        tooltipClickFeedbackRoutine = StartCoroutine(TooltipClickFeedbackRoutine());
    }

    private System.Collections.IEnumerator TooltipClickFeedbackRoutine()
    {
        // 등록 클릭이 들어왔다는 느낌이 나도록 현재 툴팁을 먼저 페이드아웃합니다.
        skillInfoExitHandler?.Invoke();

        float delay = Mathf.Max(0f, tooltipClickRestartDelay);
        float elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // 클릭 후에도 같은 스킬 위에 커서가 남아 있을 때만 다시 페이드인합니다.
        if (!suppressHoveredTooltip && isPointerOver && isActiveAndEnabled && IsInteractable() && skillData != null)
            skillInfoHandler?.Invoke(skillData);

        tooltipClickFeedbackRoutine = null;
    }

    public void SetSkillInfoHandler(Action<SkillMasterData> onSkillHovered, Action onSkillHoverExited = null)
    {
        skillInfoHandler = onSkillHovered;
        skillInfoExitHandler = onSkillHoverExited;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        if (GamepadNavigationRouter.Dispatching) SetGamepadFocus(true);
        bool canInteract = IsInteractable();
        if (!canInteract && !AllowDisabledHover)
            return;

        isPointerOver = true;
        EnsureNormalBackgroundVisible();
        ApplyBackColor();

        ApplyHighlightVisual();
        ApplySelectionLineVisual();
        ApplyScale(false);
        if (!canInteract)
            return;

        ShowSkillRangePreview();
        suppressHoveredTooltip = GamepadNavigationRouter.SuppressBattleFocusTooltip;
        if (!suppressHoveredTooltip) skillInfoHandler?.Invoke(skillData);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressedWhileDisabled = !IsInteractable();
    }

    // 비활성 버튼은 onClick이 오지 않으므로, 눌러도 실행되지 않았다는 표시를 여기서 합니다.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!pressedWhileDisabled || !AllowDisabledHover || IsInteractable() ||
            eventData.button != PointerEventData.InputButton.Left)
            return;

        EnsureBattleTimelineController();
        if (battleTimelineController != null && battleTimelineController.IsPlayerReservationInputActive)
            ShowReservationResult(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        if (GamepadNavigationRouter.Dispatching) SetGamepadFocus(false);
        isPointerOver = false;
        ClearSkillRangePreview();
        ApplyBackColor();
        ApplyHighlightVisual();
        ApplySelectionLineVisual();
        ApplyScale(false);
        skillInfoExitHandler?.Invoke();
    }

    private void SetGamepadFocus(bool focused)
    {
        if (gamepadFocusIndicator == null) return;

        isGamepadFocused = focused;
        if (gamepadFocusIndicator.activeSelf != focused)
            gamepadFocusIndicator.SetActive(focused);
        if (lineImage != null && reservationLineUntil < 0f)
            lineImage.CrossFadeColor(GetRestLineTint(), 0f, true, true);
        ApplyGamepadBackTint(focused);
    }

    private void ApplyDisabledHoverTint(bool hovered)
    {
        if (!TryGetComponent(out Button button) || button.targetGraphic == null ||
            button.transition != Selectable.Transition.ColorTint)
            return;

        // 활성 상태의 전환은 Unity Button이 처리합니다.
        if (button.IsInteractable())
        {
            disabledHoverTintApplied = false;
            return;
        }

        if (disabledHoverTintApplied == hovered)
            return;

        disabledHoverTintApplied = hovered;
        ColorBlock colors = button.colors;
        Color tint = hovered ? colors.highlightedColor : colors.disabledColor;
        button.targetGraphic.CrossFadeColor(tint * colors.colorMultiplier, colors.fadeDuration, true, true);
    }

    private void ApplyGamepadBackTint(bool focused)
    {
        if (backImage == null || !TryGetComponent(out Button button) || button.targetGraphic != backImage)
            return;

        ColorBlock colors = button.colors;
        Color tint = focused ? colors.highlightedColor * colors.colorMultiplier : Color.white;
        if (!focused && button.transition == Selectable.Transition.ColorTint)
            tint = (button.IsInteractable() ? colors.normalColor : colors.disabledColor) * colors.colorMultiplier;
        if (backImage.canvasRenderer.GetColor() != tint)
            backImage.CrossFadeColor(tint, 0f, true, true);
    }

    private void ResetVisual(bool instant)
    {
        isPointerOver = false;
        EnsureNormalBackgroundVisible();
        ApplyBackColor();

        if (hoverBackgroundImage != null)
            hoverBackgroundImage.gameObject.SetActive(false);

        ApplySelectionLineVisual();
        ApplyScale(instant);
    }

    private void EnsureNormalBackgroundVisible()
    {
        if (normalBackgroundImage == null)
            return;

        normalBackgroundImage.gameObject.SetActive(true);
        normalBackgroundImage.enabled = true;

        Button button = GetComponent<Button>();
        if (button != null)
            button.transition = Selectable.Transition.None;
    }

    private void ApplyBreathingAlpha()
    {
        if (hoverBackgroundImage == null)
            return;

        float minAlpha = Mathf.Min(minimumAlpha, maximumAlpha);
        float maxAlpha = Mathf.Max(minimumAlpha, maximumAlpha);
        float wave = (Mathf.Sin(Time.unscaledTime * alphaBreathSpeed) + 1f) * 0.5f;
        byte alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(minAlpha, maxAlpha, wave));

        SetHoverAlpha(alpha);
    }

    private void SetHoverAlpha(byte alpha)
    {
        if (hoverBackgroundImage == null)
            return;

        Color32 color = hoverBackgroundImage.color;
        color.a = alpha;
        hoverBackgroundImage.color = color;
    }

    // 자원 표시는 버튼 좌표계에 고정하고 나머지 직계 자식만 확대합니다.
    internal void ConfigureSkillScale(Transform root, Transform back, Transform icon, Transform amount, RectTransform entry)
    {
        if (skillScaleTargets != null)
            return;

        var targets = new System.Collections.Generic.List<(Transform, Vector3)>(root.childCount);
        foreach (Transform child in root)
        {
            if (child != back && child != icon && child != amount)
                targets.Add((child, child.localScale));
        }
        skillScaleTargets = targets.ToArray();
        keySlot = root.Find("Key") as RectTransform;
        if (keySlot != null)
            keyBasePosition = keySlot.anchoredPosition;

        entrySlot = entry;
        if (entrySlot != null)
            entryBaseY = entrySlot.anchoredPosition.y;
    }

    private void ApplyScale(bool instant)
    {
        if (scaleTarget == null)
            return;

        float factor = isPointerOver ? hoverScale : 1f;
        float t = instant || scaleLerpSpeed <= 0f
            ? 1f
            : 1f - Mathf.Exp(-scaleLerpSpeed * Time.unscaledDeltaTime);

        if (skillScaleTargets != null)
        {
            // 하단 라인과 같은 비율로 슬롯 중심도 이동합니다.
            if (entrySlot != null)
            {
                Vector2 position = entrySlot.anchoredPosition;
                position.y = Mathf.Lerp(position.y, entryBaseY * factor, t);
                entrySlot.anchoredPosition = position;
            }

            // Key도 버튼 중심을 기준으로 좌상단 테두리를 따라 이동합니다.
            if (keySlot != null)
                keySlot.anchoredPosition = Vector2.Lerp(keySlot.anchoredPosition, keyBasePosition * factor, t);

            foreach (var (child, baseline) in skillScaleTargets)
            {
                if (child != null)
                    child.localScale = Vector3.Lerp(child.localScale, baseline * factor, t);
            }
            return;
        }

        CaptureNormalScale();
        scaleTarget.localScale = Vector3.Lerp(scaleTarget.localScale, normalScale * factor, t);
    }

    private void RefreshSelectedState()
    {
        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.PersistentExternal)
        {
            isSelected = persistentSelectionProvider != null && persistentSelectionProvider();
            return;
        }

        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.Instant)
        {
            isSelected = false;
            return;
        }

        EnsureReservationController();
        isSelected = reservationController != null &&
                     reservationController.IsGridSelectionActiveFor(previewRuntime, skillData);
    }

    private void ApplyHighlightVisual()
    {
        if (hoverBackgroundImage == null)
            return;

        bool showHighlight = skillData != null &&
                             (isSelected || IsDirectionClickFeedbackActive());
        hoverBackgroundImage.gameObject.SetActive(showHighlight);

        if (showHighlight)
            SetHoverAlpha(maximumAlpha);
    }

    private bool IsDirectionClickFeedbackActive()
    {
        return directionClickFeedbackUntil >= 0f &&
               Time.unscaledTime < directionClickFeedbackUntil;
    }

    private bool IsSkillLineClickFeedbackActive()
    {
        return skillLineClickFeedbackUntil >= 0f &&
               Time.unscaledTime < skillLineClickFeedbackUntil;
    }

    private bool externalLineFeedback;

    public void SetExternalLineFeedback(bool enabled)
    {
        externalLineFeedback = enabled;
    }

    private void ApplySelectionLineVisual()
    {
        if (externalLineFeedback)
            return;

        ResolveLineReference();

        if (lineImage == null)
            return;

        if (SkillLineHovered)
        {
            lineImage.color = new Color(1f, 1f, 1f, lineImage.color.a);
            return;
        }

        // ColorTint는 Line 원색에 곱해지므로 호버 중에는 자원 부족 음영을 제거합니다.
        if (ResourceUnavailable || !IsInteractable())
        {
            if (AllowDisabledHover)
            {
                Color baseColor = ResourceUnavailable && !isPointerOver
                    ? new Color32(0x77, 0x77, 0x77, 0xFF)
                    : Color.white;
                baseColor.a = lineImage.color.a;
                lineImage.color = baseColor;
            }
            return;
        }

        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.AutoSkill && skillData == null)
            return;

        bool showSelectedLine;

        if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.Instant)
        {
            showSelectedLine = IsSkillLineClickFeedbackActive();
        }
        else if (lineFeedbackMode == BattleCharacterSkillLineFeedbackMode.PersistentExternal)
        {
            showSelectedLine = isSelected;
        }
        else
        {
            // 기억과 이동은 ShowReservationResult에서만 색을 바꿉니다.
            showSelectedLine = false;
        }

        Color target = showSelectedLine ? selectedLineColor : normalLineColor;
        Color current = lineImage.color;
        current.r = target.r;
        current.g = target.g;
        current.b = target.b;
        lineImage.color = current;
    }

    private void ResolveLineReference()
    {
        if (lineImage != null)
            return;

        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child == null || child.name != "Line")
                continue;

            lineImage = child.GetComponent<Image>();
            if (lineImage != null)
                return;
        }
    }

    private void EnsureReservationController()
    {
        if (reservationController != null)
            return;

        reservationController = FindFirstObjectByType<PlayerSkillReservationController>(
            FindObjectsInactive.Include
        );
    }

    private void ShowSkillRangePreview()
    {
        if (skillData == null)
            return;

        EnsureBattleTimelineController();
        battleTimelineController?.ShowSkillHoverRangePreview(previewRuntime, skillData);
    }

    private void ClearSkillRangePreview()
    {
        EnsureBattleTimelineController();
        battleTimelineController?.ClearSkillHoverRangePreview();
    }

    private void EnsureBattleTimelineController()
    {
        if (battleTimelineController != null)
            return;

        battleTimelineController = FindFirstObjectByType<BattleTimelineController>(
            FindObjectsInactive.Include
        );
    }

    private bool IsInteractable()
    {
        Button button = GetComponent<Button>();
        return button == null || button.IsInteractable();
    }

    private void ResolveReferences()
    {
        if (scaleTarget == null)
            scaleTarget = GetComponent<RectTransform>();

        if (!autoFindReferences)
            return;

        Transform[] children = GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];

            if (child == null)
                continue;

            if (normalBackgroundImage == null && child.name == "Skill_Background")
                normalBackgroundImage = child.GetComponent<Image>();

            if (hoverBackgroundImage == null && child.name == hoverBackgroundObjectName)
                hoverBackgroundImage = child.GetComponent<Image>();

            if (backImage == null && child.name == "Back")
                backImage = child.GetComponent<Image>();

            if (lineImage == null && child.name == "Line")
                lineImage = child.GetComponent<Image>();
        }

    }

    private void ApplyBackColor()
    {
        Image target = backImage != null ? backImage : normalBackgroundImage;
        if (target == null)
            return;

        Color color = AllowDisabledHover || IsInteractable() || isGamepadFocused ? interactableBackColor : nonInteractableBackColor;
        if (target.color != color)
            target.color = color;
    }

    private void CaptureNormalScale()
    {
        if (scaleCaptured || scaleTarget == null)
            return;

        normalScale = scaleTarget.localScale;
        scaleCaptured = true;
    }
}
