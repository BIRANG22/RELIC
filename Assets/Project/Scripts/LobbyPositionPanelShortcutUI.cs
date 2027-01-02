using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;

/// <summary>
/// BackgroundPanel/Lobby_Icon의 아이콘 버튼과 PositionPanel 패널을 Inspector에서 연결해
/// 월드 오브젝트를 다시 클릭하지 않고도 공용 모달 사이를 전환합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyPositionPanelShortcutUI : MonoBehaviour
{
    [Serializable]
    private sealed class ShortcutEntry
    {
        [Tooltip("클릭할 Lobby_Icon 버튼입니다. 예: Icon_01")]
        public Button iconButton;

        [Tooltip("이 아이콘으로 열 PositionPanel의 패널입니다. 예: ErosionSelectPanel")]
        public GameObject targetPanel;

        [Tooltip("Mainicon/Icon에 표시할 원본 이미지입니다. 예: Icon_01/Icon")]
        public Image iconImage;

        [Tooltip("선택된 메뉴 아래의 빛과 마름모 표시입니다.")]
        public GameObject selectionIndicator;

        [Tooltip("이 아이콘으로 접근하는 로비 기능입니다.")]
        public LobbyFeature feature;

        [Tooltip("잠겨 있을 때 표시할 Unlock 오브젝트입니다.")]
        public GameObject lockedIndicator;

        [Tooltip("Mainicon/MainText에 표시할 로컬라이제이션 키입니다.")]
        [FormerlySerializedAs("displayName")]
        public string localizationKey;
    }

    [Header("Lobby Icon Shortcuts")]
    [SerializeField] private ShortcutEntry[] shortcuts = Array.Empty<ShortcutEntry>();
    [SerializeField] private Button readyButton;

    [Header("Current Selection Display")]
    [Tooltip("현재 선택된 Shortcut의 Sprite를 표시할 Mainicon/Icon 이미지입니다.")]
    [SerializeField] private Image mainIconImage;
    [Tooltip("현재 선택된 패널 이름을 표시할 Mainicon/MainText입니다.")]
    [SerializeField] private TMP_Text mainText;

    private const float LobbyChildIconHoverSelectedScale = 1.1f;

    [Header("Lobby Icon Selection Scale")]
    [Tooltip("Lobby_Icon의 선택/호버 스케일 전환에 걸리는 시간(초)입니다.")]
    [SerializeField] private float iconScaleDuration = 0.15f;

    private readonly Dictionary<Button, UnityAction> boundListeners = new();
    private readonly Dictionary<Transform, Vector3> iconBaseScales = new();
    private readonly Dictionary<Button, LobbyPositionShortcutHoverRelay> hoverRelays = new();
    private readonly HashSet<Button> hoveredButtons = new();
    private readonly Dictionary<Transform, Coroutine> iconScaleRoutines = new();

    private Coroutine deferredMainDisplayRoutine;
    private bool previouslyUnlockedByDebug;
    private bool previouslyUnlockedCrafting;
    private bool previouslyUnlockedResonance;
    private bool previouslyUnlockedErosion;
    private GameObject selectedTargetPanel;
    internal Button LastOpenedIcon { get; private set; }

    internal bool CanOpenShortcut(Button icon)
    {
        if (icon == null || shortcuts == null) return false;
        foreach (var entry in shortcuts)
            if (entry != null && entry.iconButton == icon)
                return entry.targetPanel != null && LobbyFeatureLocks.IsUnlocked(entry.feature);
        return false;
    }

    /// <summary>잠겨 있어 누르면 엘릭의 안내 대사가 나오는 아이콘인지 확인합니다.</summary>
    internal bool IsLockedShortcut(Button icon)
    {
        if (icon == null || shortcuts == null) return false;
        foreach (var entry in shortcuts)
            if (entry != null && entry.iconButton == icon)
                return entry.targetPanel != null && !LobbyFeatureLocks.IsUnlocked(entry.feature);
        return false;
    }
    private bool readySelected;

    private void OnEnable()
    {
        CacheIconBaseScales();
        BindButtons();
        BindHoverRelays();
        GamepadNavigationRouter.InputDeviceChanged += ClearMouseHoverOnGamepad;
        previouslyUnlockedByDebug = LobbyFeatureLocks.OverrideUnlocked;
        previouslyUnlockedCrafting = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Crafting);
        previouslyUnlockedResonance = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Resonance);
        previouslyUnlockedErosion = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Erosion);
        RefreshShortcutVisuals(false);
        RefreshMainDisplayFromCurrentPanel();
    }

    private void Update()
    {
        RefreshFeatureLocks();

        // Lobby_Icon remains active outside BackgroundPanel, so OnDisable no longer
        // resets its selection when the shared modal closes via BackButton.
        if (selectedTargetPanel == null)
            return;

        LobbyPositionSharedModalBackground controller =
            FindFirstObjectByType<LobbyPositionSharedModalBackground>(FindObjectsInactive.Include);

        if (controller != null && controller.ActivePanel == selectedTargetPanel && controller.IsShowing)
            return;

        // Closing the modal clears selection while preserving the current hover.
        selectedTargetPanel = null;
        if (deferredMainDisplayRoutine != null)
        {
            StopCoroutine(deferredMainDisplayRoutine);
            deferredMainDisplayRoutine = null;
        }
        RefreshShortcutVisuals(true);
    }

    private void RefreshFeatureLocks()
    {
        bool debugOverride = LobbyFeatureLocks.OverrideUnlocked;
        bool crafting = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Crafting);
        bool resonance = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Resonance);
        bool erosion = LobbyFeatureLocks.IsUnlocked(LobbyFeature.Erosion);
        if (debugOverride == previouslyUnlockedByDebug && crafting == previouslyUnlockedCrafting &&
            resonance == previouslyUnlockedResonance && erosion == previouslyUnlockedErosion)
            return;

        previouslyUnlockedByDebug = debugOverride;
        previouslyUnlockedCrafting = crafting;
        previouslyUnlockedResonance = resonance;
        previouslyUnlockedErosion = erosion;

        var controller = FindFirstObjectByType<LobbyPositionSharedModalBackground>(FindObjectsInactive.Include);
        if (controller?.ActivePanel != null)
        {
            foreach (ShortcutEntry entry in shortcuts)
            {
                if (entry == null || entry.targetPanel != controller.ActivePanel ||
                    LobbyFeatureLocks.IsUnlocked(entry.feature))
                    continue;

                LobbyPositionSharedModalBackground.TryCloseActivePanel();
                selectedTargetPanel = null;
                break;
            }
        }

        RefreshShortcutVisuals(false);
    }

    private void OnDisable()
    {
        GamepadNavigationRouter.InputDeviceChanged -= ClearMouseHoverOnGamepad;
        if (deferredMainDisplayRoutine != null)
        {
            StopCoroutine(deferredMainDisplayRoutine);
            deferredMainDisplayRoutine = null;
        }

        StopAllIconScaleRoutines();
        hoveredButtons.Clear();
        selectedTargetPanel = null;
        readySelected = false;
        RefreshShortcutVisuals(false);
        UnbindHoverRelays();
        UnbindButtons();
    }

    private void BindButtons()
    {
        UnbindButtons();

        if (shortcuts == null)
            return;

        for (int i = 0; i < shortcuts.Length; i++)
        {
            ShortcutEntry entry = shortcuts[i];
            if (entry == null || entry.iconButton == null)
                continue;

            // The shortcut caption is separate from the active panel title.
            if (!string.IsNullOrWhiteSpace(entry.localizationKey) &&
                entry.iconButton.transform.Find("Text (TMP)") is Transform caption &&
                caption.TryGetComponent(out TMP_Text label))
            {
                string fallback = label.text;
                if (!caption.TryGetComponent(out LocalizedTMPText binding))
                    binding = caption.gameObject.AddComponent<LocalizedTMPText>();
                binding.Configure(entry.localizationKey, fallback, false);
            }

            UnityAction listener = () => OpenTargetPanel(entry);
            entry.iconButton.onClick.AddListener(listener);
            boundListeners[entry.iconButton] = listener;
        }
    }

    private void UnbindButtons()
    {
        foreach (KeyValuePair<Button, UnityAction> pair in boundListeners)
        {
            if (pair.Key != null)
                pair.Key.onClick.RemoveListener(pair.Value);
        }

        boundListeners.Clear();
    }

    private void OpenTargetPanel(ShortcutEntry entry)
    {
        GameObject targetPanel = entry.targetPanel;
        if (targetPanel == null || !LobbyFeatureLocks.TryOpen(entry.feature))
            return;

        if (LobbyPositionSharedModalBackground.IsPanelPresented(targetPanel))
            return;

        if (!LobbyPositionSharedModalBackground.PrepareForPanelSwitch(targetPanel))
            return;

        if (TryOpenErosionPanel(targetPanel))
        {
            ApplyMainDisplay(targetPanel);
            return;
        }

        if (TryOpenRelicShopPanel(targetPanel))
        {
            ApplyMainDisplay(targetPanel);
            return;
        }

        if (TryOpenCultureTankPanel(targetPanel))
        {
            ApplyMainDisplay(targetPanel);
            return;
        }

        if (TryOpenCharacterSettingPanel(targetPanel))
        {
            ApplyMainDisplay(targetPanel);
            return;
        }

        OpenFallbackPanel(targetPanel);
        ApplyMainDisplay(targetPanel);
    }


    private void RefreshMainDisplayFromCurrentPanel()
    {
        LobbyPositionSharedModalBackground controller =
            FindFirstObjectByType<LobbyPositionSharedModalBackground>(FindObjectsInactive.Include);

        if (controller == null || controller.ActivePanel == null)
            return;

        ApplyMainDisplay(controller.ActivePanel);
    }

    /// <summary>
    /// 월드 오브젝트 또는 Lobby_Icon 어느 경로로 패널을 열어도
    /// 해당 Shortcut의 Inspector Display Name과 Icon을 공용 Mainicon에 반영합니다.
    /// </summary>
    public static void RefreshForPanel(GameObject targetPanel)
    {
        if (targetPanel == null)
            return;

        LobbyPositionPanelShortcutUI[] shortcutUis =
            FindObjectsByType<LobbyPositionPanelShortcutUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        for (int i = 0; i < shortcutUis.Length; i++)
        {
            LobbyPositionPanelShortcutUI shortcutUi = shortcutUis[i];
            if (shortcutUi == null)
                continue;

            shortcutUi.ApplyMainDisplay(targetPanel);
            shortcutUi.ScheduleDeferredMainDisplay(targetPanel);
        }
    }

    private void ScheduleDeferredMainDisplay(GameObject targetPanel)
    {
        if (!isActiveAndEnabled || targetPanel == null)
            return;

        if (deferredMainDisplayRoutine != null)
            StopCoroutine(deferredMainDisplayRoutine);

        deferredMainDisplayRoutine = StartCoroutine(ApplyMainDisplayNextFrame(targetPanel));
    }

    private IEnumerator ApplyMainDisplayNextFrame(GameObject targetPanel)
    {
        yield return null;
        deferredMainDisplayRoutine = null;

        if (targetPanel != null)
            ApplyMainDisplay(targetPanel);
    }

    private void ApplyMainDisplay(GameObject targetPanel)
    {
        if (targetPanel == null || shortcuts == null)
            return;

        for (int i = 0; i < shortcuts.Length; i++)
        {
            ShortcutEntry entry = shortcuts[i];
            if (entry == null || entry.targetPanel != targetPanel)
                continue;

            if (mainIconImage != null)
            {
                Image sourceImage = entry.iconImage;
                if (sourceImage == null && entry.iconButton != null)
                {
                    Transform iconTransform = entry.iconButton.transform.Find("Icon");
                    if (iconTransform != null)
                        sourceImage = iconTransform.GetComponent<Image>();
                }

                if (sourceImage != null)
                {
                    mainIconImage.sprite = sourceImage.sprite;
                    mainIconImage.color = sourceImage.color;
                }
            }

            if (mainText != null)
            {
                LocalizedTMPText localizer = mainText.GetComponent<LocalizedTMPText>();
                if (localizer != null)
                    localizer.Configure(entry.localizationKey, string.Empty, false);
                else
                    mainText.text = GameLocalization.Get(entry.localizationKey);

                // Runtime-generated translated labels need their locale font before
                // TextMeshPro generates the mesh for the newly assigned CJK text.
                GlobalLocalizedTMPFontApplicator.ApplyToText(
                    mainText,
                    LocaleFontDatabaseProvider.LoadDefault(),
                    LocalizationSettings.SelectedLocale);
            }

            if (LobbyPositionSharedModalBackground.IsPanelPresented(targetPanel))
                LastOpenedIcon = entry.iconButton;
            selectedTargetPanel = targetPanel;
            RefreshShortcutVisuals(true);
            return;
        }
    }

    private void CacheIconBaseScales()
    {
        if (shortcuts == null)
            return;

        for (int i = 0; i < shortcuts.Length; i++)
        {
            ShortcutEntry entry = shortcuts[i];
            if (entry == null)
                continue;

            Transform iconTransform = GetShortcutChildIconTransform(entry);
            if (iconTransform != null && !iconBaseScales.ContainsKey(iconTransform))
                iconBaseScales.Add(iconTransform, iconTransform.localScale);
        }
    }

    private void RefreshShortcutVisuals(bool animate)
    {
        RefreshSelectionIndicators();
        CacheIconBaseScales();

        if (shortcuts == null)
            return;

        for (int i = 0; i < shortcuts.Length; i++)
        {
            ShortcutEntry entry = shortcuts[i];
            if (entry == null)
                continue;

            bool locked = !LobbyFeatureLocks.IsUnlocked(entry.feature);
            bool selected = !locked && selectedTargetPanel != null && entry.targetPanel == selectedTargetPanel;
            bool hovered = entry.iconButton != null && hoveredButtons.Contains(entry.iconButton);

            if (entry.lockedIndicator != null && entry.lockedIndicator.activeSelf != locked)
                entry.lockedIndicator.SetActive(locked);

            if (entry.iconButton != null && entry.iconButton.TryGetComponent(out ActivateObjectsOnClick nameDisplay))
                nameDisplay.SetSelectionHidden(selected, locked);

            Transform icon = GetShortcutChildIconTransform(entry);
            if (icon != null && icon != entry.iconButton?.transform && icon.gameObject.activeSelf == locked)
                icon.gameObject.SetActive(!locked);

            Transform iconTransform = locked ? entry.lockedIndicator?.transform : icon;
            if (iconTransform == null)
                continue;

            if (!iconBaseScales.TryGetValue(iconTransform, out Vector3 iconBaseScale))
            {
                iconBaseScale = iconTransform.localScale;
                iconBaseScales[iconTransform] = iconBaseScale;
            }

            Vector3 iconTargetScale = (selected || hovered)
                ? iconBaseScale * LobbyChildIconHoverSelectedScale
                : iconBaseScale;
            StartIconScaleTransition(iconTransform, iconTargetScale, animate);
        }
    }

    private void StartIconScaleTransition(Transform iconTransform, Vector3 targetScale, bool animate)
    {
        if (iconTransform == null)
            return;

        if (iconScaleRoutines.TryGetValue(iconTransform, out Coroutine running) && running != null)
            StopCoroutine(running);

        iconScaleRoutines.Remove(iconTransform);

        if (!animate || !isActiveAndEnabled || !gameObject.activeInHierarchy || iconScaleDuration <= 0f)
        {
            iconTransform.localScale = targetScale;
            return;
        }

        Coroutine routine = StartCoroutine(AnimateIconScaleRoutine(iconTransform, targetScale));
        iconScaleRoutines[iconTransform] = routine;
    }

    private IEnumerator AnimateIconScaleRoutine(Transform iconTransform, Vector3 targetScale)
    {
        Vector3 startScale = iconTransform != null ? iconTransform.localScale : targetScale;
        float duration = Mathf.Max(0.0001f, iconScaleDuration);
        float elapsed = 0f;

        while (iconTransform != null && elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            iconTransform.localScale = Vector3.LerpUnclamped(startScale, targetScale, t);
            yield return null;
        }

        if (iconTransform != null)
            iconTransform.localScale = targetScale;

        if (iconTransform != null)
            iconScaleRoutines.Remove(iconTransform);
    }

    private void BindHoverRelays()
    {
        UnbindHoverRelays();

        if (shortcuts == null)
            return;

        for (int i = 0; i < shortcuts.Length; i++)
        {
            ShortcutEntry entry = shortcuts[i];
            if (entry == null || entry.iconButton == null)
                continue;

            Button button = entry.iconButton;
            LobbyPositionShortcutHoverRelay relay = button.GetComponent<LobbyPositionShortcutHoverRelay>();
            if (relay == null)
                relay = button.gameObject.AddComponent<LobbyPositionShortcutHoverRelay>();

            relay.Configure(
                () => HandleShortcutHoverChanged(button, true),
                () => HandleShortcutHoverChanged(button, false));
            hoverRelays[button] = relay;
        }
    }

    private void UnbindHoverRelays()
    {
        foreach (KeyValuePair<Button, LobbyPositionShortcutHoverRelay> pair in hoverRelays)
        {
            if (pair.Value != null)
                pair.Value.Configure(null, null);
        }

        hoverRelays.Clear();
    }

    private void ClearMouseHoverOnGamepad()
    {
        if (!GamepadNavigationRouter.UsingGamepad)
            return;

        hoveredButtons.Clear();
        foreach (Button button in hoverRelays.Keys)
        {
            if (button != null && button.TryGetComponent(out ActivateObjectsOnClick nameDisplay))
                nameDisplay.ClearPointerHover();
        }
        if (readyButton != null && readyButton.TryGetComponent(out ActivateObjectsOnClick readyNameDisplay))
            readyNameDisplay.ClearPointerHover();

        RefreshShortcutVisuals(true);
    }

    private void HandleShortcutHoverChanged(Button button, bool hovering)
    {
        if (button == null)
            return;

        if (hovering)
            hoveredButtons.Add(button);
        else
            hoveredButtons.Remove(button);

        // Lobby_Icon 비활성화 과정에서는 자식 HoverRelay.OnDisable이 먼저 호출될 수 있습니다.
        // 이 시점에는 코루틴을 시작하지 않고 현재 선택 상태에 맞춰 즉시 정리합니다.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            RefreshShortcutVisuals(false);
            return;
        }

        RefreshShortcutVisuals(true);
    }

    private void StopAllIconScaleRoutines()
    {
        foreach (Coroutine routine in iconScaleRoutines.Values)
        {
            if (routine != null)
                StopCoroutine(routine);
        }

        iconScaleRoutines.Clear();
    }

    internal void SetReadySelected(bool selected)
    {
        readySelected = selected;
        if (readyButton != null && readyButton.TryGetComponent(out ActivateObjectsOnClick nameDisplay))
            nameDisplay.SetSelectionHidden(selected);
        RefreshSelectionIndicators();
    }

    private void RefreshSelectionIndicators()
    {
        if (shortcuts != null)
        {
            foreach (ShortcutEntry entry in shortcuts)
            {
                if (entry == null)
                    continue;

                bool locked = !LobbyFeatureLocks.IsUnlocked(entry.feature);
                bool selected = !locked && selectedTargetPanel != null && entry.targetPanel == selectedTargetPanel;
                bool hovered = !locked && entry.iconButton != null && hoveredButtons.Contains(entry.iconButton);
                if (entry.selectionIndicator != null)
                    SetIndicatorVisible(entry.selectionIndicator.transform, selected || hovered, forceOpaque: true);
                else
                    RefreshSelectionIndicator(entry.iconButton, selected);
            }
        }

        RefreshSelectionIndicator(readyButton, readySelected);
    }

    private void RefreshSelectionIndicator(Button button, bool selected)
    {
        if (button == null)
            return;

        SetIndicatorVisible(button.transform.Find("Frame"), selected, forceOpaque: true);
    }

    private static void SetIndicatorVisible(Transform indicator, bool visible, bool forceOpaque = false)
    {
        if (indicator == null)
            return;

        if (indicator.TryGetComponent(out Graphic graphic))
        {
            graphic.raycastTarget = false;
            if (forceOpaque && graphic.color.a != 1f)
            {
                Color color = graphic.color;
                color.a = 1f;
                graphic.color = color;
            }
        }

        if (indicator.gameObject.activeSelf != visible)
            indicator.gameObject.SetActive(visible);
    }

    private static Transform GetShortcutChildIconTransform(ShortcutEntry entry)
    {
        if (entry == null)
            return null;

        if (entry.iconImage != null)
            return entry.iconImage.transform;

        if (entry.iconButton != null)
            return entry.iconButton.transform.Find("Icon");

        return null;
    }

    private static bool TryOpenErosionPanel(GameObject targetPanel)
    {
        LobbyErosionMirrorButton[] controllers = FindObjectsByType<LobbyErosionMirrorButton>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < controllers.Length; i++)
        {
            LobbyErosionMirrorButton controller = controllers[i];
            if (controller == null || !controller.ControlsPanel(targetPanel))
                continue;

            controller.OpenErosionSelectPanel();
            return true;
        }

        return false;
    }

    private static bool TryOpenRelicShopPanel(GameObject targetPanel)
    {
        LobbyRelicShopPresenter[] presenters = FindObjectsByType<LobbyRelicShopPresenter>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < presenters.Length; i++)
        {
            LobbyRelicShopPresenter presenter = presenters[i];
            if (presenter == null || !presenter.ControlsPanel(targetPanel))
                continue;

            presenter.Open();
            return true;
        }

        return false;
    }

    private static bool TryOpenCultureTankPanel(GameObject targetPanel)
    {
        LobbyCultureTankPanelPresenter[] presenters = FindObjectsByType<LobbyCultureTankPanelPresenter>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < presenters.Length; i++)
        {
            LobbyCultureTankPanelPresenter presenter = presenters[i];
            if (presenter == null || !presenter.ControlsPanel(targetPanel))
                continue;

            presenter.Open();
            return true;
        }

        return false;
    }

    /// <summary>
    /// CharacterSettingPanel은 Setting 컴포넌트가 공용 BackgroundPanel과 입력 차단의
    /// 소유자가 되도록 직접 활성화합니다. ShortcutUI가 임시 소유자가 되면
    /// Setting.OnEnable에서 소유권이 덮어써져 닫을 때 입력 차단이 남을 수 있습니다.
    /// </summary>
    private static bool TryOpenCharacterSettingPanel(GameObject targetPanel)
    {
        if (targetPanel == null)
            return false;

        Setting setting = targetPanel.GetComponent<Setting>();
        if (setting == null)
            return false;

        TitleManager.CloseTitleModePanelsExceptInScene(targetPanel);
        setting.OpenFromLobbyShortcut();
        return true;
    }

    private void OpenFallbackPanel(GameObject targetPanel)
    {
        LobbyPositionModalInputBlocker.Block(this);
        LobbyPositionSharedModalBackground.ShowForPanel(
            targetPanel,
            this,
            () => CloseFallbackPanel(targetPanel));
        targetPanel.SetActive(true);
    }

    private void CloseFallbackPanel(GameObject targetPanel)
    {
        if (targetPanel != null)
            targetPanel.SetActive(false);

        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    private void OnDestroy()
    {
        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);
    }
}


public sealed class LobbyPositionShortcutHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Action onEnter;
    private Action onExit;

    public void Configure(Action pointerEnter, Action pointerExit)
    {
        onEnter = pointerEnter;
        onExit = pointerExit;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.Dispatching)
            onEnter?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.Dispatching)
            onExit?.Invoke();
    }

    private void OnDisable()
    {
        onExit?.Invoke();
    }
}
