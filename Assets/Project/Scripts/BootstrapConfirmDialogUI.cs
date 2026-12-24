using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public class BootstrapConfirmDialogUI : MonoBehaviour
{
    [Header("Message")]
    [SerializeField] private TMP_Text tmpMessageText;
    [SerializeField] private Text legacyMessageText;

    [Header("Dustium")]
    [SerializeField] private Image dustiumIcon;
    [SerializeField] private Sprite blueDustiumSprite;
    private Sprite originalDustiumSprite;
    private Color originalDustiumColor;
    private Vector2 originalDustiumSize;
    private bool dustiumStyleCached;
    [SerializeField] private TMP_Text dustiumValue;

    [Header("Buttons")]
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;
    [SerializeField] private GameObject yesHover;
    [SerializeField] private GameObject noHover;
    [SerializeField] private Vector3 hoverScaleMultiplier = new Vector3(1.1f, 1.1f, 1f);
    [SerializeField, Min(0f)] private float hoverScaleDuration = 0.2f;
    [SerializeField] private TMP_Text tmpYesButtonText;
    [SerializeField] private TMP_Text tmpNoButtonText;
    [SerializeField] private Text legacyYesButtonText;
    [SerializeField] private Text legacyNoButtonText;

    [Header("Gamepad")]
    [SerializeField] private GamepadNavigationScope gamepadScope;
    [SerializeField] private GameObject confirmGamepad;
    [SerializeField] private RawImage confirmGamepadIcon;

    [Header("Auto Bind")]
    [SerializeField] private bool autoBindReferences = true;

    private Action onYes;
    private Action onNo;
    private string configuredMessage = string.Empty;
    private string configuredYesText = string.Empty;
    private string configuredNoText = string.Empty;
    private Coroutine delayedTextRefreshCoroutine;
    private readonly List<RaycastResult> pointerHits = new();
    private EventSystem hoverEventSystem;
    private PointerEventData hoverPointer;
    private bool waitForMouseHover;
    private Vector2 mousePositionAtOpen;
    private Button highlightedButton;
    private Vector3? yesBaseScale;
    private Vector3? noBaseScale;
    private float yesScaleProgress;
    private float noScaleProgress;
    internal bool HasGamepadConfirmIcon => confirmGamepadIcon != null;

    private void Awake()
    {
        ResolveReferencesIfNeeded();

        RegisterButtonEvents();
        ApplyGamepadDialogLayout();
    }

    private void OnEnable()
    {
        ResolveReferencesIfNeeded();
        CaptureButtonScales();
        ResetButtonScales();
        RegisterButtonEvents();
        ApplyGamepadDialogLayout();
        HideGamepadHints();
        GamepadNavigationRouter.InputDeviceChanged += OnInputDeviceChanged;
        OnInputDeviceChanged();
        SetButtonHover(GamepadNavigationRouter.UsingGamepad ? noButton : null);
        Mouse mouse = Mouse.current;
        waitForMouseHover = !GamepadNavigationRouter.UsingGamepad && mouse != null;
        if (waitForMouseHover)
            mousePositionAtOpen = mouse.position.ReadValue();

        ReapplyConfiguredTexts();

        if (delayedTextRefreshCoroutine != null)
            StopCoroutine(delayedTextRefreshCoroutine);

        delayedTextRefreshCoroutine = StartCoroutine(ReapplyConfiguredTextsNextFrame());
    }

    private void OnDisable()
    {
        waitForMouseHover = false;
        SetButtonHover(null);
        ResetButtonScales();
        GamepadNavigationRouter.InputDeviceChanged -= OnInputDeviceChanged;
        HideGamepadHints();
        if (delayedTextRefreshCoroutine == null)
            return;

        StopCoroutine(delayedTextRefreshCoroutine);
        delayedTextRefreshCoroutine = null;
    }

    private void OnInputDeviceChanged()
    {
        if (GamepadNavigationRouter.UsingGamepad)
        {
            waitForMouseHover = false;
            if (confirmGamepad != null)
                confirmGamepad.SetActive(true);
            return;
        }

        HideGamepadHints();
        ClearButtonAnimationState();
    }

    private void LateUpdate()
    {
        UpdateButtonHover();
        float step = hoverScaleDuration > 0f ? Time.unscaledDeltaTime / hoverScaleDuration : 1f;
        UpdateButtonScale(yesButton, yesBaseScale.GetValueOrDefault(Vector3.one), ref yesScaleProgress, step);
        UpdateButtonScale(noButton, noBaseScale.GetValueOrDefault(Vector3.one), ref noScaleProgress, step);
    }

    private void UpdateButtonHover()
    {
        if (GamepadNavigationRouter.UsingGamepadPointer)
        {
            GameObject target = GamepadNavigationRouter.GamepadPointerTarget;
            SetButtonHover(target != null ? target.GetComponentInParent<Button>() : null);
            return;
        }

        if (GamepadNavigationRouter.UsingGamepad)
        {
            GameObject focused = gamepadScope != null ? gamepadScope.selected : null;
            SetButtonHover(focused != null ? focused.GetComponent<Button>() : null);
            return;
        }

        Mouse mouse = Mouse.current;
        EventSystem eventSystem = EventSystem.current;
        if (mouse == null || eventSystem == null)
        {
            SetButtonHover(null);
            return;
        }

        Vector2 position = mouse.position.ReadValue();
        if (waitForMouseHover && position == mousePositionAtOpen && !mouse.leftButton.isPressed)
        {
            ResetButtonTint(yesButton);
            ResetButtonTint(noButton);
            return;
        }

        if (hoverEventSystem != eventSystem)
        {
            hoverEventSystem = eventSystem;
            hoverPointer = new PointerEventData(eventSystem);
        }

        hoverPointer.position = position;
        eventSystem.RaycastAll(hoverPointer, pointerHits);
        Button hovered = pointerHits.Count > 0 && pointerHits[0].gameObject != null
            ? pointerHits[0].gameObject.GetComponentInParent<Button>()
            : null;

        if (waitForMouseHover && hovered != null && (hovered == yesButton || hovered == noButton))
        {
            hoverPointer.pointerCurrentRaycast = pointerHits[0];
            hovered.OnPointerEnter(hoverPointer);
        }
        waitForMouseHover = false;
        pointerHits.Clear();
        SetButtonHover(hovered);
    }

    private void SetButtonHover(Button hovered)
    {
        highlightedButton = hovered != null && hovered.IsInteractable() &&
            (hovered == yesButton || hovered == noButton) ? hovered : null;
        SetHoverVisible(yesHover, highlightedButton != null && highlightedButton == yesButton);
        SetHoverVisible(noHover, highlightedButton != null && highlightedButton == noButton);
    }

    private static void SetHoverVisible(GameObject hover, bool visible)
    {
        if (hover != null && hover.activeSelf != visible)
            hover.SetActive(visible);
    }

    private void UpdateButtonScale(Button button, Vector3 baseScale, ref float progress, float step)
    {
        if (button == null)
            return;

        float next = Mathf.MoveTowards(progress, button == highlightedButton ? 1f : 0f, step);
        if (next == progress)
            return;

        progress = next;
        Vector3 hoverScale = Vector3.Scale(baseScale, hoverScaleMultiplier);
        button.transform.localScale = Vector3.LerpUnclamped(baseScale, hoverScale, Mathf.SmoothStep(0f, 1f, progress));
    }

    private void CaptureButtonScales()
    {
        if (!yesBaseScale.HasValue && yesButton != null)
            yesBaseScale = GetVisibleBaseScale(yesButton);
        if (!noBaseScale.HasValue && noButton != null)
            noBaseScale = GetVisibleBaseScale(noButton);
    }

    private static Vector3 GetVisibleBaseScale(Button button)
    {
        Vector3 scale = button.transform.localScale;
        return scale == Vector3.zero ? Vector3.one : scale;
    }

    private void ResetButtonScales()
    {
        yesScaleProgress = noScaleProgress = 0f;
        // UIManager can reset an inactive dialog before its first OnEnable.
        if (yesButton != null && yesBaseScale.HasValue)
            yesButton.transform.localScale = yesBaseScale.Value;
        if (noButton != null && noBaseScale.HasValue)
            noButton.transform.localScale = noBaseScale.Value;
    }

    private void HideGamepadHints()
    {
        if (gamepadScope != null)
        {
            if (gamepadScope.yesHint != null)
                gamepadScope.yesHint.gameObject.SetActive(false);
            if (gamepadScope.noHint != null)
                gamepadScope.noHint.gameObject.SetActive(false);
        }

        if (confirmGamepad != null)
            confirmGamepad.SetActive(false);
        if (confirmGamepadIcon != null)
            confirmGamepadIcon.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        UnregisterButtonEvents();
    }

    public void Configure(string message, string yesText, string noText, Action yesAction, Action noAction, int? dustiumAmount = null, bool blueDustiumCost = false)
    {
        ResolveReferencesIfNeeded();
        RegisterButtonEvents();
        ApplyGamepadDialogLayout();

        onYes = yesAction;
        onNo = noAction;
        configuredMessage = message ?? string.Empty;
        configuredYesText = yesText ?? string.Empty;
        configuredNoText = noText ?? string.Empty;

        SetDustiumAmount(dustiumAmount, blueDustiumCost);
        ReapplyConfiguredTexts();
    }

    private void SetDustiumAmount(int? amount, bool blueDustiumCost)
    {
        if (dustiumIcon != null)
        {
            if (!dustiumStyleCached)
            {
                originalDustiumSprite = dustiumIcon.sprite;
                originalDustiumColor = dustiumIcon.color;
                originalDustiumSize = dustiumIcon.rectTransform.sizeDelta;
                dustiumStyleCached = true;
            }

            dustiumIcon.sprite = blueDustiumCost ? blueDustiumSprite : originalDustiumSprite;
            dustiumIcon.color = blueDustiumCost ? (Color)new Color32(0x46, 0x7C, 0xE5, 0xFF) : originalDustiumColor;
            dustiumIcon.rectTransform.sizeDelta = amount.HasValue && !blueDustiumCost
                ? new Vector2(40f, 40f)
                : originalDustiumSize;
            dustiumIcon.gameObject.SetActive(amount.HasValue);
        }
        if (dustiumValue != null)
        {
            dustiumValue.gameObject.SetActive(amount.HasValue);
            string value = !amount.HasValue ? string.Empty
                : blueDustiumCost ? $"<size=24>-{amount.Value}</size>" : $"+{amount.Value}";
            SetTmpText(dustiumValue, value);
        }
    }

    private void ApplyGamepadDialogLayout()
    {
        // Compatibility for already-authored/loaded dialog instances. New prefabs assign this reference.
        if (gamepadScope == null) gamepadScope = GetComponent<GamepadNavigationScope>();
        if (gamepadScope != null)
        {
            gamepadScope.directConfirmation = true;
            gamepadScope.yesButton = yesButton;
            gamepadScope.cancelButton = noButton;
            gamepadScope.firstSelection = noButton != null ? noButton.gameObject : null;
            gamepadScope.selected = gamepadScope.firstSelection;
            gamepadScope.horizontalList = true;
            gamepadScope.verticalList = false;
        }
        var yesRect = yesButton != null ? yesButton.transform as RectTransform : null;
        var noRect = noButton != null ? noButton.transform as RectTransform : null;
        if (yesRect == null || noRect == null || yesRect.parent != noRect.parent) return;
        if (yesRect.anchoredPosition.x > noRect.anchoredPosition.x)
        {
            var yesPosition = yesRect.anchoredPosition;
            var noPosition = noRect.anchoredPosition;
            float x = yesPosition.x; yesPosition.x = noPosition.x; noPosition.x = x;
            yesRect.anchoredPosition = yesPosition; noRect.anchoredPosition = noPosition;
        }
    }

    public void OnClickYes()
    {
        Action callback = onYes;
        callback?.Invoke();
    }

    public void OnClickNo()
    {
        Action callback = onNo;
        callback?.Invoke();
    }

    public void ClearButtonAnimationState()
    {
        SetButtonHover(null);
        ResetButtonScales();
        ButtonAnimationCoroutine[] buttonAnimations = GetComponentsInChildren<ButtonAnimationCoroutine>(true);

        for (int i = 0; i < buttonAnimations.Length; i++)
        {
            if (buttonAnimations[i] != null)
                buttonAnimations[i].ForceClearState(false);
        }

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null &&
            eventSystem.currentSelectedGameObject != null &&
            eventSystem.currentSelectedGameObject.transform.IsChildOf(transform))
        {
            eventSystem.SetSelectedGameObject(null);
        }

        if (eventSystem != null)
        {
            var pointer = new PointerEventData(eventSystem);
            yesButton?.OnPointerExit(pointer);
            noButton?.OnPointerExit(pointer);
        }

        ResetButtonTint(yesButton);
        ResetButtonTint(noButton);
    }

    private static void ResetButtonTint(Button button)
    {
        if (button == null || button.transition != Selectable.Transition.ColorTint || button.targetGraphic == null)
            return;

        ColorBlock colors = button.colors;
        Color color = button.IsInteractable() ? colors.normalColor : colors.disabledColor;
        button.targetGraphic.CrossFadeColor(color * colors.colorMultiplier, 0f, true, true);
    }

    private void SetMessage(string message)
    {
        if (tmpMessageText != null)
            SetTmpText(tmpMessageText, message);

        if (legacyMessageText != null)
            legacyMessageText.text = message;
    }

    internal void RefreshGamepadConfirmIcon(GamepadControlProfile profile, Gamepad pad)
    {
        TMP_SpriteAsset icons = profile.Icons(pad);
        if (icons == null)
            icons = profile.xboxIcons;

        SetGamepadIcon(confirmGamepadIcon, icons, profile.Confirm);
    }

    private static void SetGamepadIcon(RawImage icon, TMP_SpriteAsset icons, GamepadButton button)
    {
        if (icon == null)
            return;

        int index = Array.IndexOf(GamepadControlProfile.RebindableButtons, button);
        if (icons != null && icons.spriteSheet != null && index >= 0 && index < icons.spriteCharacterTable.Count)
        {
            uint glyphIndex = icons.spriteCharacterTable[index].glyphIndex;
            foreach (var glyph in icons.spriteGlyphTable)
            {
                if (glyph.index != glyphIndex)
                    continue;

                Texture atlas = icons.spriteSheet;
                var rect = glyph.glyphRect;
                Rect uv = new Rect((float)rect.x / atlas.width, (float)rect.y / atlas.height,
                    (float)rect.width / atlas.width, (float)rect.height / atlas.height);
                if (icon.texture != atlas)
                    icon.texture = atlas;
                if (icon.uvRect != uv)
                    icon.uvRect = uv;
                if (!icon.gameObject.activeSelf)
                    icon.gameObject.SetActive(true);
                return;
            }
        }

        if (icon.gameObject.activeSelf)
            icon.gameObject.SetActive(false);
    }

    private void SetButtonTexts(string yesText, string noText)
    {
        if (tmpYesButtonText != null)
            SetTmpText(tmpYesButtonText, yesText);

        if (legacyYesButtonText != null)
            legacyYesButtonText.text = yesText;

        if (tmpNoButtonText != null)
            SetTmpText(tmpNoButtonText, noText);

        if (legacyNoButtonText != null)
            legacyNoButtonText.text = noText;
    }

    public void RefreshTextMeshes()
    {
        RefreshTmpText(tmpMessageText);
        RefreshTmpText(tmpYesButtonText);
        RefreshTmpText(tmpNoButtonText);
    }

    private static void SetTmpText(TMP_Text target, string value)
    {
        if (target == null)
            return;

        target.text = value ?? string.Empty;
        RefreshTmpText(target);
    }

    private static void RefreshTmpText(TMP_Text target)
    {
        if (target == null)
            return;

        target.SetAllDirty();
        LocaleTMPFontGuard.Prepare(target);
        target.ForceMeshUpdate(true, true);
    }

    private void RegisterButtonEvents()
    {
        if (yesButton != null)
        {
            yesButton.onClick.RemoveListener(OnClickYes);
            yesButton.onClick.AddListener(OnClickYes);
        }

        if (noButton != null)
        {
            noButton.onClick.RemoveListener(OnClickNo);
            noButton.onClick.AddListener(OnClickNo);
        }
    }

    private void UnregisterButtonEvents()
    {
        if (yesButton != null)
            yesButton.onClick.RemoveListener(OnClickYes);

        if (noButton != null)
            noButton.onClick.RemoveListener(OnClickNo);
    }

    private void ResolveReferencesIfNeeded()
    {
        // CHECK �������� �޽����� ���� Hierarchy�� Slogan�� �켱 ����Ѵ�.
        // ���� Inspector ������ ���� �־ �� Slogan�� ���� Ȯ�� ������ ǥ�õǾ�� �Ѵ�.
        ResolveMessageTextIfNeeded();

        if (!autoBindReferences)
            return;

        ResolveButtonsIfNeeded();
        ResolveButtonTextsIfNeeded();
    }

    private void ResolveMessageTextIfNeeded()
    {
        TMP_Text namedSlogan = FindTmpTextByObjectName("Slogan");
        if (namedSlogan != null)
        {
            tmpMessageText = namedSlogan;
            // ���� Ȯ�� ������ ���� ���� ������Ʈ�� ����� �ʵ��� ��ȣ�մϴ�.
            LocalizedTMPText.ProtectDynamicOwnership(namedSlogan);
        }
        else if (tmpMessageText == null)
        {
            TMP_Text[] tmpTexts = GetComponentsInChildren<TMP_Text>(true);

            for (int i = 0; i < tmpTexts.Length; i++)
            {
                if (tmpTexts[i] == null)
                    continue;

                if (IsButtonText(tmpTexts[i].transform))
                    continue;

                tmpMessageText = tmpTexts[i];
                break;
            }
        }

        if (tmpMessageText != null)
            LocalizedTMPText.ProtectDynamicOwnership(tmpMessageText);

        Text namedLegacySlogan = FindLegacyTextByObjectName("Slogan");
        if (namedLegacySlogan != null)
        {
            legacyMessageText = namedLegacySlogan;
        }
        else if (legacyMessageText == null)
        {
            Text[] legacyTexts = GetComponentsInChildren<Text>(true);

            for (int i = 0; i < legacyTexts.Length; i++)
            {
                if (legacyTexts[i] == null)
                    continue;

                if (IsButtonText(legacyTexts[i].transform))
                    continue;

                legacyMessageText = legacyTexts[i];
                break;
            }
        }
    }

    private TMP_Text FindTmpTextByObjectName(string objectName)
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null && string.Equals(text.gameObject.name, objectName, StringComparison.OrdinalIgnoreCase))
                return text;
        }

        return null;
    }

    private Text FindLegacyTextByObjectName(string objectName)
    {
        Text[] texts = GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Text text = texts[i];
            if (text != null && string.Equals(text.gameObject.name, objectName, StringComparison.OrdinalIgnoreCase))
                return text;
        }

        return null;
    }

    private void ReapplyConfiguredTexts()
    {
        SetMessage(configuredMessage);
        SetButtonTexts(configuredYesText, configuredNoText);
        RefreshTextMeshes();
    }

    private IEnumerator ReapplyConfiguredTextsNextFrame()
    {
        yield return null;
        delayedTextRefreshCoroutine = null;

        ResolveReferencesIfNeeded();
        ReapplyConfiguredTexts();
    }

    private void ResolveButtonsIfNeeded()
    {
        if (yesButton != null && noButton != null)
            return;

        Button[] buttons = GetComponentsInChildren<Button>(true);

        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];

            if (button == null)
                continue;

            string lowerName = button.gameObject.name.ToLowerInvariant();

            if (yesButton == null &&
                (lowerName.Contains("yes") || lowerName.Contains("ok") || lowerName.Contains("confirm") || lowerName.Contains("accept")))
            {
                yesButton = button;
                continue;
            }

            if (noButton == null &&
                (lowerName.Contains("no") || lowerName.Contains("cancel") || lowerName.Contains("close") || lowerName.Contains("back")))
            {
                noButton = button;
                continue;
            }
        }

        if (yesButton == null && buttons.Length > 0)
            yesButton = buttons[0];

        if (noButton == null && buttons.Length > 1)
            noButton = buttons[1];
    }

    private void ResolveButtonTextsIfNeeded()
    {
        if (yesButton != null)
        {
            if (tmpYesButtonText == null)
                tmpYesButtonText = yesButton.GetComponentInChildren<TMP_Text>(true);

            if (legacyYesButtonText == null)
                legacyYesButtonText = yesButton.GetComponentInChildren<Text>(true);
        }

        if (noButton != null)
        {
            if (tmpNoButtonText == null)
                tmpNoButtonText = noButton.GetComponentInChildren<TMP_Text>(true);

            if (legacyNoButtonText == null)
                legacyNoButtonText = noButton.GetComponentInChildren<Text>(true);
        }

        // The dialog writes both labels at runtime, including when the dialog is reused.
        // Disable stale prefab-level static bindings so they cannot replace labels with Untranslated.
        if (tmpYesButtonText != null)
            LocalizedTMPText.ProtectDynamicOwnership(tmpYesButtonText);
        if (tmpNoButtonText != null)
            LocalizedTMPText.ProtectDynamicOwnership(tmpNoButtonText);
    }

    private bool IsButtonText(Transform textTransform)
    {
        if (textTransform == null)
            return false;

        return textTransform.GetComponentInParent<Button>() != null;
    }
}
