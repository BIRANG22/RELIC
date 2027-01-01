using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public partial class OptionPanelUI : MonoBehaviour
{
    private const string SoundContentName = "SoundContent";
    private const string ResolutionContentName = "ResolutionContent";

    private const string WindowedLabelKey = "ui.option.display_mode.windowed";
    private const string BorderlessLabelKey = "ui.option.display_mode.borderless";
    private const string FullscreenLabelKey = "ui.option.display_mode.fullscreen";
    private const string ControlContentName = "ControlContent";

    [Header("Tab Buttons")]
    [SerializeField] private Button gameButton;
    [SerializeField] private Button graphicButton;
    [SerializeField] private Button audioButton;
    [SerializeField] private Button controlButton;

    [Header("Contents")]
    [SerializeField] private GameObject gameContent;
    [SerializeField] private GameObject soundContent;
    [SerializeField] private GameObject resolutionContent;
    [SerializeField] private GameObject controlContent;
    [SerializeField] private RectTransform control;

    [System.Serializable]
    private sealed class ShortcutRow
    {
        public BattleShortcutAction action;
        public Button keyButton;
        public TMP_Text nameText;
        public TMP_Text keyText;
        [System.NonSerialized] public UnityEngine.Events.UnityAction listener;
        [System.NonSerialized] public Color normalButtonColor;
        [System.NonSerialized] public Color normalTextColor;
        [System.NonSerialized] public bool colorsCaptured;
        [System.NonSerialized] public Image lockIcon;

        public void CaptureColors()
        {
            if (colorsCaptured || keyText == null)
                return;

            normalTextColor = keyText.color;
            normalButtonColor = keyButton != null && keyButton.image != null ? keyButton.image.color : Color.white;
            colorsCaptured = true;
        }
    }

    [Header("Scene Shortcut Rows")]
    [SerializeField] private ShortcutRow[] shortcutRows;
    [SerializeField] private Image controlLockTemplate;
    [SerializeField] private ShortcutRow confirmOrMenuGuide;
    [SerializeField] private ShortcutRow panelActionGuide;
    [SerializeField] private ShortcutRow escapeGuide;
    [SerializeField] private ShortcutRow fourthConsumableGuide;
    [SerializeField] private Button shortcutResetButton;
    [SerializeField] private TMP_Text shortcutResetText;
    [SerializeField] private TMP_Text shortcutResetHint;

    [Header("Frame rate limit")]
    [SerializeField] private Button frameRatePreviousButton;
    [SerializeField] private Button frameRateNextButton;
    [SerializeField] private TMP_Text frameRateLabel;
    [SerializeField] private TMP_Text frameRateValueText;
    private static readonly int[] FrameRates = { 60, 120, DesktopFrameRate.Unlimited };
    private int? pendingFrameRate;

    [Header("Resolution")]
    [SerializeField] private Button resolutionPreviousButton;
    [SerializeField] private Button resolutionNextButton;
    [SerializeField] private TMP_Text resolutionValueText;
    [Tooltip("Font database for resolution numbers. Assign the existing LocaleFontDatabase asset if it is outside Resources.")]
    [SerializeField] private LocaleFontDatabase resolutionFontDatabase;

    [Header("Display Mode Arrows")]
    [SerializeField] private Button displayModePreviousButton;
    [SerializeField] private Button displayModeNextButton;
    [SerializeField] private TMP_Text displayModeValueText;
    [SerializeField] private bool useLocalizedDisplayModeNames = true;
    [SerializeField] private string windowedName = "창화면";
    [SerializeField] private string borderlessName = "테두리 없는 화면";
    [SerializeField] private string fullscreenName = "전체화면";

    [Header("Battle Presentation Speed")]
    [SerializeField] private Button battlePresentationSpeedPreviousButton;
    [SerializeField] private Button battlePresentationSpeedNextButton;
    [SerializeField] private TextMeshProUGUI battlePresentationSpeedLabel;


    [Header("Background Audio")]
    [SerializeField] private Button backgroundAudioPreviousButton;
    [SerializeField] private Button backgroundAudioNextButton;
    [SerializeField] private TMP_Text backgroundAudioValueText;
    [SerializeField] private string backgroundAudioOnKey = "ui.option.background_audio.on";
    [SerializeField] private string backgroundAudioOffKey = "ui.option.background_audio.off";

    [Header("Trailer")]
    [SerializeField] private Button trailerPreviousButton;
    [SerializeField] private Button trailerNextButton;
    [SerializeField] private TMP_Text trailerValueText;

    [Header("Language Arrows")]
    [SerializeField] private Button languagePreviousButton;
    [SerializeField] private Button languageNextButton;
    [SerializeField] private TMP_Text languageValueText;
    [Tooltip("Language cycling order, using locale codes.")]
    [SerializeField] private string[] languageOrder = { "ko", "en", "zh-Hans", "zh-Hant", "ja", "es" };
    private bool languageReady;
    private int languageInitVersion;

    [Header("Settings Confirmation")]
    [SerializeField] private Button saveOptionsButton;
    [SerializeField] private TMP_Text saveOptionsHint;
    private Locale languageBeforePreview;
    private Locale pendingLanguage;
    private int? pendingResolution;
    private ResolutionManager.DisplayMode? pendingDisplayMode;
    private ControlDeviceMode? pendingControlDeviceMode;

    internal bool HasPendingSettings =>
        pendingLanguage != null || BattlePresentationSpeedSettings.PreviewIndex.HasValue ||
        GamepadBattleHaptics.PreviewVibration.HasValue || pendingResolution.HasValue ||
        pendingDisplayMode.HasValue || pendingFrameRate.HasValue || pendingControlDeviceMode.HasValue;
    internal Button SaveOptionsButton => saveOptionsButton;
    internal TMP_Text SaveOptionsHint => saveOptionsHint;
    internal TMP_Text ShortcutResetHint => shortcutResetHint;
    internal string SaveOptionsLabel => LocalizedOptionText(
        "변경 내용 저장", "Save Changes", "変更を保存", "保存更改", "儲存變更", "Guardar cambios");

    [Header("Save Toast")]
    [SerializeField] private float saveToastDuration = 1.4f;
    [SerializeField] private int saveToastSortingOrder = 32100;

    private readonly Dictionary<BattleShortcutAction, ShortcutRow> keyboardRows = new();
    private BattleShortcutAction? capturingShortcut;
    private ShortcutRow reservationCancelRow;
    private ShortcutRow cycleCharacterRow;
    private static int reservationMouseFrame = -1;
    private bool IsCapturingReservation => capturingShortcut == BattleShortcutAction.Undo ||
        capturingShortcut == BattleShortcutAction.CancelReservation || capturingShortcut == BattleShortcutAction.CycleCharacter;
    internal static bool CapturingReservationMouseInput => reservationMouseFrame == Time.frameCount ||
        (captureOwner != null && captureOwner.isActiveAndEnabled && captureOwner.IsCapturingReservation);


#if UNITY_EDITOR
    private void OnValidate()
    {
        if (resolutionFontDatabase != null)
            return;

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:LocaleFontDatabase");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            LocaleFontDatabase candidate = UnityEditor.AssetDatabase.LoadAssetAtPath<LocaleFontDatabase>(path);
            if (candidate == null || candidate.CommonNumberFont == null)
                continue;
            resolutionFontDatabase = candidate;
            break;
        }
    }
#endif

    private void OnEnable()
    {
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleTableReady;

        AutoFindReferences();
        ClearPendingSettings();
        if (saveOptionsButton != null)
            saveOptionsButton.onClick.AddListener(RequestSaveSettings);
        BindShortcutRows();
        BindControlDeviceSelectors();
        BindArrowSelectors();
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLanguageChanged;
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLanguageChanged;
        InitializeLanguageSelector();
        RefreshResolutionLabel();
        RefreshDisplayModeLabels();
        RefreshFrameRateLabels();
        RefreshOptionHeadingLabels();
        RefreshOptionHeadingLabelsWhenReady();
        BindTabButtons();
        RestoreActiveTab();
        RefreshBattlePresentationSpeedLabel();
        RefreshTabLabels();
        RefreshShortcutRows();
        BattleKeyboardShortcutBindings.Changed -= OnShortcutChanged;
        BattleKeyboardShortcutBindings.Changed += OnShortcutChanged;
    }

    private void OnDisable()
    {
        if (saveOptionsButton != null)
            saveOptionsButton.onClick.RemoveListener(RequestSaveSettings);
        ClearPendingSettings();
        UnbindControlDeviceSelectors();
        RestoreTabColors();
        languageInitVersion++;
        languageReady = false;
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLanguageChanged;
        UnbindTabButtons();
        UnbindArrowSelectors();
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        BattleKeyboardShortcutBindings.Changed -= OnShortcutChanged;
        capturingShortcut = null;
        RefreshShortcutRows();
        UnbindShortcutRows();
    }

    private void OnDestroy()
    {
        UnbindArrowSelectors();
        UnbindTabButtons();
    }

    private void BindTabButtons()
    {
        UnbindTabButtons();
        Transform buttons = transform.Find("Buttons");
        if (buttons == null)
            buttons = FindChildByName(transform, "Buttons");

        if (gameButton == null) gameButton = FindTabButton(buttons, "Game");
        if (graphicButton == null) graphicButton = FindTabButton(buttons, "Graphic");
        if (audioButton == null) audioButton = FindTabButton(buttons, "Audio");
        if (controlButton == null) controlButton = FindTabButton(buttons, "Control");

        if (gameButton != null) gameButton.onClick.AddListener(ShowGame);
        if (graphicButton != null) graphicButton.onClick.AddListener(ShowResolution);
        if (audioButton != null) audioButton.onClick.AddListener(ShowSound);
        if (controlButton != null) controlButton.onClick.AddListener(ShowControl);
    }

    private void UnbindTabButtons()
    {
        if (gameButton != null) gameButton.onClick.RemoveListener(ShowGame);
        if (graphicButton != null) graphicButton.onClick.RemoveListener(ShowResolution);
        if (audioButton != null) audioButton.onClick.RemoveListener(ShowSound);
        if (controlButton != null) controlButton.onClick.RemoveListener(ShowControl);
    }

    private static Button FindTabButton(Transform root, string name)
    {
        Transform child = FindChildByName(root, name);
        return child != null ? child.GetComponent<Button>() : null;
    }

    public void ShowGame()
    {
        ShowSingleContent(gameContent);
        RefreshLanguageLabel();
    }

    public void ShowSound()
    {
        ShowSingleContent(soundContent);
        RefreshBackgroundAudioLabel();
    }

    public void CycleBackgroundAudio()
    {
        AudioManager.SetBackgroundAudioEnabled(!AudioManager.BackgroundAudioEnabled);
        RefreshBackgroundAudioLabel();
    }

    private void RefreshBackgroundAudioLabel()
    {
        bool enabled = AudioManager.BackgroundAudioEnabled;
        SetSelectorLabel(backgroundAudioValueText, enabled ? backgroundAudioOnKey : backgroundAudioOffKey,
            enabled ? LocalizedOptionText("켜기", "On", "オン", "开启", "開啟", "Activado")
                    : LocalizedOptionText("끄기", "Off", "オフ", "关闭", "關閉", "Desactivado"));
    }

    private void ToggleTrailer()
    {
        OpeningVideoPlayer.Enabled = !OpeningVideoPlayer.Enabled;
        RefreshTrailerLabel();
    }

    private void RefreshTrailerLabel()
    {
        bool enabled = OpeningVideoPlayer.Enabled;
        SetSelectorLabel(trailerValueText, enabled ? backgroundAudioOnKey : backgroundAudioOffKey,
            enabled ? LocalizedOptionText("켜기", "On", "オン", "开启", "開啟", "Activado")
                    : LocalizedOptionText("끄기", "Off", "オフ", "关闭", "關閉", "Desactivado"));
    }

    public void ShowLanguage() => ShowGame();
    public void ShowResolution()
    {
        ShowSingleContent(resolutionContent);
        RefreshDisplayModeLabels();
        RefreshFrameRateLabels();
        RefreshResolutionLabel();
    }
    public void ShowControl() => ShowSingleContent(controlContent);
    public GameObject GamepadActiveContent => gameContent != null && gameContent.activeInHierarchy ? gameContent :
        resolutionContent != null && resolutionContent.activeInHierarchy ? resolutionContent :
        soundContent != null && soundContent.activeInHierarchy ? soundContent :
        controlContent != null && controlContent.activeInHierarchy ? controlContent : null;
    public Button GamepadActiveTab => GamepadActiveContent == gameContent ? gameButton :
        GamepadActiveContent == resolutionContent ? graphicButton :
        GamepadActiveContent == soundContent ? audioButton : controlButton;

    internal bool IsGamepadControlTab => controlContent != null && GamepadActiveContent == controlContent;

    internal bool IsGamepadControlScroll(ScrollRect scroll) =>
        control != null && scroll.content == control && IsGamepadControlTab;

    public void ShowPreviousTab() => MoveTab(-1);
    public void ShowNextTab() => MoveTab(1);

    private void MoveTab(int direction)
    {
        Button[] tabs = { gameButton, graphicButton, audioButton, controlButton };
        int current = System.Array.IndexOf(tabs, GamepadActiveTab);
        if (current < 0 && direction < 0)
            current = 0;

        for (int offset = 1; offset <= tabs.Length; offset++)
        {
            int index = (current + direction * offset + tabs.Length) % tabs.Length;
            Button tab = tabs[index];
            if (tab == null || !GamepadNavigationScope.IsUsable(tab.gameObject))
                continue;

            tab.onClick.Invoke();
            return;
        }
    }

    internal bool IsCapturingKeyboardShortcut => capturingShortcut.HasValue;

    public bool GamepadCancelCapture()
    {
        if (capturingPadBinding.HasValue) { EndPadCapture(); return true; }
        if (!capturingShortcut.HasValue) return false;
        capturingShortcut = null;
        RefreshShortcutRows();
        return true;
    }

    private void Update()
    {
        if (UpdatePadCapture()) return;
        if (!capturingShortcut.HasValue)
            return;

        if (Input.GetKeyDown(KeyCode.Backspace))
        {
            capturingShortcut = null;
            RefreshShortcutRows();
            return;
        }
        foreach (KeyCode key in System.Enum.GetValues(typeof(KeyCode)))
        {
            bool mouse = key >= KeyCode.Mouse0;
            if (key == KeyCode.None || key == KeyCode.Escape ||
                (mouse && (!IsCapturingReservation || key < KeyCode.Mouse1 || key > KeyCode.Mouse6)) ||
                !Input.GetKeyDown(key))
                continue;

            if (mouse) reservationMouseFrame = Time.frameCount;
            BattleKeyboardShortcutBindings.Set(capturingShortcut.Value, key);
            capturingShortcut = null;
            RefreshShortcutRows();
            return;
        }
    }

    internal void RequestSaveSettings()
    {
        UIManager manager = UIManager.Instance;
        if (manager != null && manager.IsConfirmDialogOpen)
            return;

        if (!HasPendingSettings)
        {
            ShowOptionWarning(LocalizedOptionText(
                "저장할 변경 내용이 없습니다.", "There are no changes to save.", "保存する変更がありません。",
                "没有要保存的更改。", "沒有要儲存的變更。", "No hay cambios que guardar."));
            return;
        }

        if (manager == null || !isActiveAndEnabled)
            return;

        ApplyPendingSettings();
        manager.ShowAcknowledgement(LocalizedOptionText(
            "변경 내용을 저장했습니다.", "Changes saved.", "変更を保存しました。",
            "已保存更改。", "已儲存變更。", "Se han guardado los cambios."));
    }

    private void ShowOptionWarning(string message)
    {
        if (SettingWarningUI.ShowMessage(message))
            return;

        TitleWarningUI titleWarning = TitleWarningUI.Instance;
        if (titleWarning == null)
            titleWarning = FindFirstObjectByType<TitleWarningUI>(FindObjectsInactive.Include);

        if (titleWarning != null)
            titleWarning.ShowAbove(message, GetComponentInParent<Canvas>());
    }

    internal void RequestCloseOption()
    {
        UIManager manager = UIManager.Instance;
        if (manager == null || manager.IsConfirmDialogOpen)
            return;

        if (!HasPendingSettings)
        {
            manager.HideOption();
            return;
        }

        string message = LocalizedOptionText(
            "변경 내용을 저장하지 않고 나갈까요?", "Exit without saving your changes?", "変更を保存せずに終了しますか？",
            "不保存更改就退出吗？", "不儲存變更就離開嗎？", "¿Salir sin guardar los cambios?");
        manager.ShowConfirmDialog(message,
            () =>
            {
                manager.HideConfirmDialog();
                if (isActiveAndEnabled)
                {
                    ClearPendingSettings();
                    manager.HideOption();
                }
            },
            manager.HideConfirmDialog);
    }

    private void ApplyPendingSettings()
    {
        if (pendingLanguage != null)
        {
            CloudPreferences.Options.SetString(GameLocalization.SelectedLanguagePreferenceKey, pendingLanguage.Identifier.Code);
            CloudPreferences.Options.Save();
            languageBeforePreview = null;
        }
        if (BattlePresentationSpeedSettings.PreviewIndex is int speed)
            BattlePresentationSpeedSettings.SetSelectedIndex(speed);
        if (GamepadBattleHaptics.PreviewVibration is bool vibration)
            GamepadBattleHaptics.SetVibrationEnabled(vibration);

        int? frameRate = pendingFrameRate;
        int? resolution = pendingResolution;
        ResolutionManager.DisplayMode? displayMode = pendingDisplayMode;
        ControlDeviceMode? deviceMode = pendingControlDeviceMode;
        ClearPendingSettings();

        if (frameRate.HasValue) DesktopFrameRate.Save(frameRate.Value);
        if (resolution.HasValue || displayMode.HasValue)
            ResolutionManager.ApplyDisplaySettings(resolution, displayMode, saveSelection: true);
        if (deviceMode.HasValue)
            SelectControlDevice(deviceMode.Value);

        RefreshLanguageLabel();
        RefreshResolutionLabel();
        RefreshDisplayModeLabels();
        RefreshFrameRateLabels();
        RefreshTabLabels();
    }

    private void ClearPendingSettings()
    {
        Locale restoreLanguage = languageBeforePreview;
        languageBeforePreview = null;
        pendingLanguage = null;
        BattlePresentationSpeedSettings.CancelPreview();
        GamepadBattleHaptics.CancelPreview();
        if (restoreLanguage != null)
            LocalizationSettings.SelectedLocale = restoreLanguage;
        pendingFrameRate = null;
        pendingResolution = null;
        pendingDisplayMode = null;
        pendingControlDeviceMode = null;
        UpdateSaveOptionsButton();
    }

    private void UpdateSaveOptionsButton()
    {
        if (saveOptionsButton != null)
            saveOptionsButton.interactable = HasPendingSettings;
    }

    public void SaveProgress()
    {
        bool saved = false;

        if (SaveSystem.Instance == null)
        {
            Debug.LogWarning("[OptionPanelUI] SaveSystem is not ready. Progress was not saved.");
        }
        else
        {
            saved = SaveSystem.Instance.SaveCurrentProgress();
        }

        SaveResultToastUI.Show(
            GameLocalization.Get(saved
                ? LocalizationKeys.SystemMessage.SaveSuccess
                : LocalizationKeys.SystemMessage.SaveFailed),
            saveToastDuration,
            saveToastSortingOrder);
    }

    /// <summary>
    /// Option 프리팹의 전투 배속 버튼 UnityEvent에서 호출됩니다.
    /// 전투 연출용 로컬 속도만 다음 단계로 순환합니다.
    /// </summary>
    public void CycleBattlePresentationSpeed() => NextBattlePresentationSpeed();
    public void PreviousBattlePresentationSpeed() => ChangeBattlePresentationSpeed(-1);
    public void NextBattlePresentationSpeed() => ChangeBattlePresentationSpeed(1);

    private void ChangeBattlePresentationSpeed(int direction)
    {
        int count = BattlePresentationSpeedSettings.OptionCount;
        if (count <= 0) return;
        int index = (BattlePresentationSpeedSettings.CurrentIndex + direction + count) % count;
        BattlePresentationSpeedSettings.Preview(index);
        UpdateSaveOptionsButton();
        RefreshBattlePresentationSpeedLabel();
    }

    private void AutoFindReferences()
    {
        if (gameContent == null)
            gameContent = FindChildGameObject("GameContent");
        if (soundContent == null)
            soundContent = FindChildGameObject("AudioContent") ?? FindChildGameObject(SoundContentName);

        if (resolutionContent == null)
            resolutionContent = FindChildGameObject(ResolutionContentName);

        if (controlContent == null)
            controlContent = FindChildGameObject(ControlContentName);

    }

    private async void InitializeLanguageSelector()
    {
        int version = ++languageInitVersion;
        languageReady = false;
        SetLanguageButtonsInteractable(false);
        try
        {
            await LocalizationSettings.InitializationOperation.Task;
            if (!this || !isActiveAndEnabled || version != languageInitVersion) return;
            languageReady = true;
            RefreshLanguageLabel();
        }
        catch (System.Exception e)
        {
            if (this && version == languageInitVersion)
                Debug.LogWarning("[OptionPanelUI] Language initialization failed: " + e.Message, this);
        }
    }

    public void PreviousLanguage() => CycleLanguage(-1);
    public void NextLanguage() => CycleLanguage(1);

    private void CycleLanguage(int direction)
    {
        if (!languageReady) return;
        var locales = GetOrderedLanguageLocales();
        if (locales.Count < 2) return;
        int index = locales.IndexOf(pendingLanguage ?? LocalizationSettings.SelectedLocale);
        int next = index < 0 ? (direction < 0 ? locales.Count - 1 : 0)
            : (index + direction + locales.Count) % locales.Count;
        Locale selected = locales[next];
        if (selected == null) return;
        if (pendingLanguage == null)
            languageBeforePreview = LocalizationSettings.SelectedLocale;
        pendingLanguage = selected == languageBeforePreview ? null : selected;
        if (pendingLanguage == null) languageBeforePreview = null;
        LocalizationSettings.SelectedLocale = selected;
        RefreshLanguageLabel();
        UpdateSaveOptionsButton();
    }

    private List<Locale> GetOrderedLanguageLocales()
    {
        var result = new List<Locale>();
        var available = LocalizationSettings.AvailableLocales.Locales;
        if (available == null) return result;
        if (languageOrder != null)
        {
            foreach (string code in languageOrder)
            {
                if (string.IsNullOrWhiteSpace(code)) continue;
                foreach (Locale locale in available)
                {
                    if (locale != null && string.Equals(locale.Identifier.Code, code.Trim(), System.StringComparison.OrdinalIgnoreCase) && !result.Contains(locale))
                        result.Add(locale);
                }
            }
        }
        foreach (Locale locale in available)
            if (locale != null && !result.Contains(locale)) result.Add(locale);
        return result;
    }

    private void OnSelectedLanguageChanged(Locale _)
    {
        RefreshLanguageLabel();
        RefreshDisplayModeLabels();
        RefreshShortcutRows();
    }

    private void SetLanguageButtonsInteractable(bool value)
    {
        if (languagePreviousButton != null) languagePreviousButton.interactable = value;
        if (languageNextButton != null) languageNextButton.interactable = value;
    }

    private void RefreshLanguageLabel()
    {
        if (!languageReady) return;
        SetLanguageButtonsInteractable(GetOrderedLanguageLocales().Count > 1);
        if (languageValueText == null) return;
        Locale locale = pendingLanguage ?? LocalizationSettings.SelectedLocale;
        languageValueText.text = locale == null ? string.Empty : GetLanguageDisplayName(locale);
        LocaleTMPFontGuard.PrepareLocalized(languageValueText, locale);
        languageValueText.ForceMeshUpdate();
    }

    private static string GetLanguageDisplayName(Locale locale)
    {
        switch (locale.Identifier.Code.ToLowerInvariant())
        {
            case "ko": case "ko-kr": return "한국어";
            case "en": case "en-us": case "en-gb": return "English";
            case "ja": case "ja-jp": return "日本語";
            case "zh-hans": case "zh-cn": return "简体中文";
            case "zh-hant": case "zh-tw": case "zh-hk": return "繁體中文";
            case "es": case "es-es": return "Español";
            default: return locale.LocaleName;
        }
    }

    public void PreviousResolution() => CycleResolution(-1);
    public void NextResolution() => CycleResolution(1);

    private void CycleResolution(int direction)
    {
        List<string> labels = ResolutionManager.GetSupportedResolutionLabels();
        if (labels == null || labels.Count == 0) return;
        int index = Mathf.Clamp(pendingResolution ?? ResolutionManager.CurrentResolutionIndex, 0, labels.Count - 1);
        int next = (index + direction + labels.Count) % labels.Count;
        pendingResolution = next == ResolutionManager.CurrentResolutionIndex ? null : next;
        RefreshResolutionLabel();
        UpdateSaveOptionsButton();
    }

    private void RefreshResolutionLabel()
    {
        List<string> labels = ResolutionManager.GetSupportedResolutionLabels();
        int count = labels != null ? labels.Count : 0;
        if (resolutionPreviousButton != null) resolutionPreviousButton.interactable = count > 1;
        if (resolutionNextButton != null) resolutionNextButton.interactable = count > 1;
        if (resolutionValueText == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(resolutionValueText);
        resolutionValueText.text = count > 0
            ? labels[Mathf.Clamp(pendingResolution ?? ResolutionManager.CurrentResolutionIndex, 0, count - 1)]
            : string.Empty;
        LocaleTMPFontGuard.Prepare(resolutionValueText);
        LocaleFontDatabase fontDatabase = resolutionFontDatabase != null
            ? resolutionFontDatabase : LocaleFontDatabaseProvider.LoadDefault();
        if (fontDatabase != null && fontDatabase.CommonNumberFont != null)
            resolutionValueText.font = fontDatabase.CommonNumberFont;
        resolutionValueText.ForceMeshUpdate();
    }

    private void BindArrowSelectors()
    {
        UnbindArrowSelectors();
        Transform audioRoot = soundContent != null ? soundContent.transform : transform;
        Transform backgroundAudio = FindChildByName(audioRoot, "BackgroundAudio");
        if (backgroundAudioPreviousButton == null) backgroundAudioPreviousButton = FindTabButton(backgroundAudio, "LeftButton");
        if (backgroundAudioNextButton == null) backgroundAudioNextButton = FindTabButton(backgroundAudio, "RightButton");
        if (backgroundAudioValueText == null) backgroundAudioValueText = FindSelectorText(backgroundAudio);
        if (backgroundAudioPreviousButton != null) backgroundAudioPreviousButton.onClick.AddListener(CycleBackgroundAudio);
        if (backgroundAudioNextButton != null && backgroundAudioNextButton != backgroundAudioPreviousButton)
            backgroundAudioNextButton.onClick.AddListener(CycleBackgroundAudio);
        RefreshBackgroundAudioLabel();
        if (trailerPreviousButton != null) trailerPreviousButton.onClick.AddListener(ToggleTrailer);
        if (trailerNextButton != null) trailerNextButton.onClick.AddListener(ToggleTrailer);
        RefreshTrailerLabel();
        Transform gameRoot = gameContent != null ? gameContent.transform : transform;
        Transform language = FindChildByName(gameRoot, "LanguageContent") ?? FindChildByName(gameRoot, "LanguageSelector");
        if (languagePreviousButton == null) languagePreviousButton = FindTabButton(language, "LeftButton");
        if (languageNextButton == null) languageNextButton = FindTabButton(language, "RightButton");
        if (languageValueText == null) languageValueText = FindSelectorText(language);
        ProtectLanguageValueOwnership();
        if (languagePreviousButton != null) languagePreviousButton.onClick.AddListener(PreviousLanguage);
        if (languageNextButton != null && languageNextButton != languagePreviousButton) languageNextButton.onClick.AddListener(NextLanguage);
        Transform speed = FindChildByName(transform, "BattleSpeedSelector");
        if (battlePresentationSpeedPreviousButton == null) battlePresentationSpeedPreviousButton = FindTabButton(speed, "LeftButton");
        if (battlePresentationSpeedNextButton == null) battlePresentationSpeedNextButton = FindTabButton(speed, "RightButton");
        if (speed != null)
        {
            TextMeshProUGUI value = FindSelectorText(speed) as TextMeshProUGUI;
            if (value != null && (battlePresentationSpeedLabel == null || !battlePresentationSpeedLabel.transform.IsChildOf(speed)))
                battlePresentationSpeedLabel = value;
        }
        if (battlePresentationSpeedPreviousButton != null) battlePresentationSpeedPreviousButton.onClick.AddListener(PreviousBattlePresentationSpeed);
        if (battlePresentationSpeedNextButton != null && battlePresentationSpeedNextButton != battlePresentationSpeedPreviousButton) battlePresentationSpeedNextButton.onClick.AddListener(NextBattlePresentationSpeed);
        Transform resolution = FindChildByName(resolutionContent != null ? resolutionContent.transform : transform, "ResolutionSelector");
        if (resolutionPreviousButton == null) resolutionPreviousButton = FindTabButton(resolution, "LeftButton");
        if (resolutionNextButton == null) resolutionNextButton = FindTabButton(resolution, "RightButton");
        if (resolutionValueText == null) resolutionValueText = FindSelectorText(resolution);
        if (resolutionPreviousButton != null) resolutionPreviousButton.onClick.AddListener(PreviousResolution);
        if (resolutionNextButton != null) resolutionNextButton.onClick.AddListener(NextResolution);
        Transform mode = FindChildByName(transform, "DisplayModeSelector");
        if (displayModePreviousButton == null) displayModePreviousButton = FindTabButton(mode, "LeftButton");
        if (displayModeNextButton == null) displayModeNextButton = FindTabButton(mode, "RightButton");
        if (displayModeValueText == null) displayModeValueText = FindSelectorText(mode);
        frameRatePreviousButton?.onClick.AddListener(PreviousFrameRate);
        frameRateNextButton?.onClick.AddListener(NextFrameRate);
        if (displayModePreviousButton != null) displayModePreviousButton.onClick.AddListener(PreviousDisplayMode);
        if (displayModeNextButton != null) displayModeNextButton.onClick.AddListener(NextDisplayMode);
    }

    private void ProtectLanguageValueOwnership()
    {
        if (languageValueText == null) return;
        // LocalizationIgnore alone permits a dynamic writer to remember "한국어"
        // and replay its translation on reopen. This value is already a locale name.
        if (!languageValueText.TryGetComponent<LocalizationAutoBindingIgnore>(out var binding))
            binding = languageValueText.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
        binding.PresenterControlsFont = true;
        LocalizedTMPText.ProtectDynamicOwnership(languageValueText);
        DynamicLocalizedTMPText dynamicWriter = languageValueText.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    private static TMP_Text FindSelectorText(Transform root)
    {
        Transform child = FindChildByName(root, "ValueText");
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private void UnbindArrowSelectors()
    {
        if (backgroundAudioPreviousButton != null) backgroundAudioPreviousButton.onClick.RemoveListener(CycleBackgroundAudio);
        if (backgroundAudioNextButton != null) backgroundAudioNextButton.onClick.RemoveListener(CycleBackgroundAudio);
        if (trailerPreviousButton != null) trailerPreviousButton.onClick.RemoveListener(ToggleTrailer);
        if (trailerNextButton != null) trailerNextButton.onClick.RemoveListener(ToggleTrailer);
        if (languagePreviousButton != null) languagePreviousButton.onClick.RemoveListener(PreviousLanguage);
        if (languageNextButton != null) languageNextButton.onClick.RemoveListener(NextLanguage);
        if (battlePresentationSpeedPreviousButton != null) battlePresentationSpeedPreviousButton.onClick.RemoveListener(PreviousBattlePresentationSpeed);
        if (battlePresentationSpeedNextButton != null) battlePresentationSpeedNextButton.onClick.RemoveListener(NextBattlePresentationSpeed);
        if (resolutionPreviousButton != null) resolutionPreviousButton.onClick.RemoveListener(PreviousResolution);
        if (resolutionNextButton != null) resolutionNextButton.onClick.RemoveListener(NextResolution);
        frameRatePreviousButton?.onClick.RemoveListener(PreviousFrameRate);
        frameRateNextButton?.onClick.RemoveListener(NextFrameRate);
        if (displayModePreviousButton != null) displayModePreviousButton.onClick.RemoveListener(PreviousDisplayMode);
        if (displayModeNextButton != null) displayModeNextButton.onClick.RemoveListener(NextDisplayMode);
    }

    private static readonly ResolutionManager.DisplayMode[] DisplayModes =
    {
        ResolutionManager.DisplayMode.Windowed,
        ResolutionManager.DisplayMode.BorderlessFullscreen,
        ResolutionManager.DisplayMode.ExclusiveFullscreen
    };

    public void PreviousDisplayMode() => CycleDisplayMode(-1);
    public void NextDisplayMode() => CycleDisplayMode(1);

    private void CycleDisplayMode(int direction)
    {
        int index = System.Array.IndexOf(DisplayModes, pendingDisplayMode ?? ResolutionManager.CurrentDisplayMode);
        if (index < 0) index = 0;
        index = (index + direction + DisplayModes.Length) % DisplayModes.Length;
        ResolutionManager.DisplayMode mode = DisplayModes[index];
        pendingDisplayMode = mode == ResolutionManager.CurrentDisplayMode ? null : mode;
        RefreshDisplayModeLabels();
        RefreshFrameRateLabels();
        RefreshResolutionLabel();
        UpdateSaveOptionsButton();
    }

    private void PreviousFrameRate() => CycleFrameRate(-1);
    private void NextFrameRate() => CycleFrameRate(1);

    private void CycleFrameRate(int direction)
    {
        int index = System.Array.IndexOf(FrameRates, pendingFrameRate ?? DesktopFrameRate.Current);
        int next = FrameRates[(index + direction + FrameRates.Length) % FrameRates.Length];
        pendingFrameRate = next == DesktopFrameRate.Current ? null : next;
        RefreshFrameRateLabels();
        UpdateSaveOptionsButton();
    }

    private void RefreshFrameRateLabels()
    {
        int fps = pendingFrameRate ?? DesktopFrameRate.Current;
        SetFrameRateText(frameRateLabel, LocalizedOptionText("프레임 제한", "Frame Rate Limit",
            "フレームレート上限", "帧率上限", "幀率上限", "Límite de FPS"));
        SetFrameRateText(frameRateValueText, fps == DesktopFrameRate.Unlimited
            ? LocalizedOptionText("제한 없음", "Unlimited", "無制限", "无限制", "無限制", "Sin límite")
            : $"{fps} FPS");
    }

    private static void SetFrameRateText(TMP_Text label, string value)
    {
        if (label == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(label);
        label.text = value;
        PrepareOptionLocalizedText(label);
    }

    private void RefreshDisplayModeLabels()
    {
        switch (pendingDisplayMode ?? ResolutionManager.CurrentDisplayMode)
        {
            case ResolutionManager.DisplayMode.BorderlessFullscreen:
                SetDisplayModeName(BorderlessLabelKey, borderlessName);
                break;
            case ResolutionManager.DisplayMode.ExclusiveFullscreen:
                SetDisplayModeName(FullscreenLabelKey, fullscreenName);
                break;
            default:
                SetDisplayModeName(WindowedLabelKey, windowedName);
                break;
        }
    }

    private void SetDisplayModeName(string key, string name)
    {
        if (useLocalizedDisplayModeNames)
        {
            SetSelectorLabel(displayModeValueText, key, name);
            return;
        }
        if (displayModeValueText == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(displayModeValueText);
        displayModeValueText.text = name;
        PrepareOptionLocalizedText(displayModeValueText);
        displayModeValueText.ForceMeshUpdate();
    }

    private static void SetSelectorLabel(TMP_Text label, string key, string fallback)
    {
        if (label == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(label);
        string value = GameLocalization.Get(key, fallback);
        label.text = string.IsNullOrWhiteSpace(value) || value == key || value == "Untranslated" || value == "미번역" || value == "未翻译" || value == "未翻訳" || value == "Sin traducir" ? fallback : value;
        PrepareOptionLocalizedText(label);
        label.ForceMeshUpdate();
    }

    private void OnLocaleTableReady(UnityEngine.Localization.Locale _)
    {
        RefreshLanguageLabel();
        RefreshDisplayModeLabels();
        RefreshFrameRateLabels();
        RefreshResolutionLabel();
        RefreshBackgroundAudioLabel();
        RefreshTrailerLabel();
        RefreshOptionHeadingLabels();
        RefreshTabLabels();
        RefreshShortcutRows();
    }

    // Option prefab header labels may retain an old missing key (and display "Untranslated").
    // The panel owns these four headings; dropdown captions and other dynamic values stay untouched.
    private void RefreshOptionHeadingLabels()
    {
        SetOptionHeading("BackgroundAudioLabel", "ui.option.background_audio.label",
            LocalizedOptionText("백그라운드 재생", "Background Audio", "バックグラウンド再生", "后台播放", "背景播放", "Audio en segundo plano"));
        SetOptionHeading("TrailerLabel", "ui.option.trailer.label",
            LocalizedOptionText("트레일러", "Trailer", "トレーラー", "预告片", "預告片", "Tráiler"));
        SetOptionHeading("Language_text", "ui.option.header.language", "언어");
        SetOptionHeading("LanguageText", "ui.option.header.language", "언어");
        SetOptionHeading("Resolution_text", "ui.option.header.resolution", "해상도");
        SetOptionHeading("ResolutionText", "ui.option.header.resolution", "해상도");
        SetOptionHeading("Sound_text", "ui.option.header.sound", "사운드");
        SetOptionHeading("SoundText", "ui.option.header.sound", "사운드");
        SetOptionHeading("Control_text", "ui.option.header.control", "조작");
        SetOptionHeading("ControlText", "ui.option.header.control", "조작");
    }


    private void SetOptionHeading(string objectName, string key, string koreanSource)
    {
        Transform child = FindChildByName(transform, objectName);
        if (child == null)
            return;

        TMP_Text label = child.GetComponent<TMP_Text>();
        if (label == null)
            return;

        LocalizedTMPText.ProtectDynamicOwnership(label);
        // Never leave the visible placeholder on an otherwise functional option panel.
        string translation = GameLocalization.Get(key, koreanSource);
        if (string.IsNullOrWhiteSpace(translation) ||
            translation == "Untranslated" || translation == "미번역" ||
            translation == "未翻译" || translation == "未翻訳" || translation == "Sin traducir")
            translation = koreanSource;
        label.text = translation;
        PrepareOptionLocalizedText(label);
        label.ForceMeshUpdate();
    }

    private async void RefreshOptionHeadingLabelsWhenReady()
    {
        try
        {
            await UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation.Task;
            if (!this || !isActiveAndEnabled)
                return;
            UnityEngine.Localization.Locale locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            if (locale != null)
                await UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase
                    .GetTableAsync(GameLocalization.TableName, locale).Task;
        }
        catch (System.Exception)
        {
            // Preserve the Korean source until the requested locale table becomes available.
        }

        if (this && isActiveAndEnabled)
        {
            RefreshOptionHeadingLabels();
            RefreshDisplayModeLabels();
            RefreshFrameRateLabels();
            RefreshResolutionLabel();
            RefreshBackgroundAudioLabel();
            RefreshTrailerLabel();
            RefreshTabLabels();
            RefreshShortcutRows();
        }
    }

    private void BindShortcutRows()
    {
        UnbindShortcutRows();
        keyboardRows.Clear();
        if (shortcutRows != null)
        {
            foreach (ShortcutRow row in shortcutRows)
            {
                if (row == null) continue;
                // Preserve serialized row IDs for gamepad navigation.
                BattleShortcutAction keyboardAction = row.action switch
                {
                    BattleShortcutAction.Compound => BattleShortcutAction.Consumable01,
                    BattleShortcutAction.Redo => BattleShortcutAction.Consumable02,
                    BattleShortcutAction.LegacyTimelineSlot05 => BattleShortcutAction.Consumable03,
                    _ => row.action
                };
                BindShortcutRow(row, keyboardAction);
            }
        }
        if (cycleCharacterRow == null)
        {
            var source = System.Array.Find(shortcutRows, row => row?.action == BattleShortcutAction.Character03);
            if (source?.nameText != null && source.keyButton != null)
            {
                Transform original = source.nameText.transform.parent;
                Transform copy = Instantiate(original, original.parent, false);
                copy.name = "CycleCharacter";
                var key = copy.Find(source.keyButton.name).GetComponent<Button>();
                cycleCharacterRow = new ShortcutRow
                {
                    action = BattleShortcutAction.CycleCharacter,
                    nameText = copy.Find(source.nameText.name).GetComponent<TMP_Text>(),
                    keyButton = key,
                    keyText = key.GetComponentInChildren<TMP_Text>(true)
                };
            }
        }
        BindShortcutRow(cycleCharacterRow, BattleShortcutAction.CycleCharacter);
        BindShortcutRow(fourthConsumableGuide, BattleShortcutAction.Consumable04);
        if (keyboardRows.TryGetValue(BattleShortcutAction.Undo, out ShortcutRow undo))
        {
            if (reservationCancelRow == null)
            {
                var original = (RectTransform)undo.keyButton.transform;
                Button extra = Instantiate(undo.keyButton, original.parent, false);
                extra.name = "ReservationCancelKeyButton";
                reservationCancelRow = new ShortcutRow
                {
                    action = BattleShortcutAction.CancelReservation,
                    keyButton = extra,
                    keyText = extra.GetComponentInChildren<TMP_Text>(true),
                    nameText = undo.nameText
                };
            }
            BindShortcutRow(reservationCancelRow, BattleShortcutAction.CancelReservation);
        }
        confirmOrMenuGuide?.keyButton?.onClick.AddListener(OnConfirmOrLogGuideClicked);
        panelActionGuide?.keyButton?.onClick.AddListener(ShowFixedControlWarning);
        escapeGuide?.keyButton?.onClick.AddListener(ShowFixedControlWarning);
        if (shortcutResetButton != null)
            shortcutResetButton.onClick.AddListener(ResetSelectedDeviceBindings);
    }

    private void UnbindShortcutRows()
    {
        if (shortcutRows != null)
            foreach (ShortcutRow row in shortcutRows)
                if (row?.keyButton != null && row.listener != null)
                    row.keyButton.onClick.RemoveListener(row.listener);
        if (reservationCancelRow?.keyButton != null && reservationCancelRow.listener != null)
            reservationCancelRow.keyButton.onClick.RemoveListener(reservationCancelRow.listener);
        confirmOrMenuGuide?.keyButton?.onClick.RemoveListener(OnConfirmOrLogGuideClicked);
        panelActionGuide?.keyButton?.onClick.RemoveListener(ShowFixedControlWarning);
        escapeGuide?.keyButton?.onClick.RemoveListener(ShowFixedControlWarning);
        if (cycleCharacterRow?.keyButton != null && cycleCharacterRow.listener != null)
            cycleCharacterRow.keyButton.onClick.RemoveListener(cycleCharacterRow.listener);
        if (fourthConsumableGuide?.keyButton != null && fourthConsumableGuide.listener != null)
            fourthConsumableGuide.keyButton.onClick.RemoveListener(fourthConsumableGuide.listener);
        if (shortcutResetButton != null)
            shortcutResetButton.onClick.RemoveListener(ResetSelectedDeviceBindings);
    }

    private void BindShortcutRow(ShortcutRow row, BattleShortcutAction keyboardAction)
    {
        if (row?.keyButton == null || row.keyText == null || row.nameText == null)
            return;
        LocalizedTMPText.ProtectDynamicOwnership(row.nameText);
        LocalizedTMPText.ProtectDynamicOwnership(row.keyText);
        row.CaptureColors();
        row.listener = () =>
        {
            if (showPadBindings)
            {
                if (row == fourthConsumableGuide) BeginPadBinding(GamepadControlProfile.Binding.Menu);
                else BeginPadCapture(row.action);
                return;
            }
            capturingShortcut = keyboardAction;
            RefreshShortcutRows();
        };
        row.keyButton.onClick.AddListener(row.listener);
        keyboardRows[keyboardAction] = row;
    }

    private void OnShortcutChanged(BattleShortcutAction _) => RefreshShortcutRows();

    private void RefreshShortcutRows()
    {
        if (!capturingPadBinding.HasValue && !capturingShortcut.HasValue)
            showPadBindings = ResolvePadBindings();
        RefreshDeviceLabels();
        if (shortcutResetButton != null)
        {
            shortcutResetButton.interactable = HasCustomBindingsForSelectedDevice();
        }
        if (shortcutResetText != null)
        {
            shortcutResetText.text = LocalizedOptionText("기본값으로 초기화", "Reset to defaults", "デフォルトに戻す", "恢复默认", "恢復預設", "Restablecer");
            PrepareOptionLocalizedText(shortcutResetText);
        }

        ArrangeControlGuideRows();
        if (showPadBindings) { RefreshPadRows(); return; }
        SetControlGuideRow(confirmOrMenuGuide, ConfirmOrSelectLabel(),
            LocalizedOptionText("좌클릭", "Left click", "左クリック", "鼠标左键", "滑鼠左鍵", "Clic izquierdo"));
        SetControlGuideRow(panelActionGuide, CancelControlLabel(),
            LocalizedOptionText("우클릭", "Right click", "右クリック", "鼠标右键", "滑鼠右鍵", "Clic derecho"));
        if (escapeGuide?.keyText != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(escapeGuide.keyText);
            escapeGuide.keyText.text = "ESC";
            PrepareOptionLocalizedText(escapeGuide.keyText);
        }

        foreach (BattleShortcutAction action in System.Enum.GetValues(typeof(BattleShortcutAction)))
        {
            if (!keyboardRows.TryGetValue(action, out ShortcutRow row))
                continue;

            TMP_Text keyText = row.keyText;
            if (action != BattleShortcutAction.CancelReservation)
            {
                row.nameText.text = GetShortcutActionName(action);
                PrepareOptionLocalizedText(row.nameText);
            }
            if (action >= BattleShortcutAction.Consumable01 && action <= BattleShortcutAction.Consumable04)
                row.nameText.transform.parent.SetAsLastSibling();

            bool duplicate = BattleKeyboardShortcutBindings.IsDuplicate(action);
            KeyCode key = BattleKeyboardShortcutBindings.Get(action);
            keyText.text = capturingShortcut == action ? "..." : key switch
            {
                KeyCode.None when action == BattleShortcutAction.CycleCharacter => "—",
                KeyCode.Mouse1 => LocalizedOptionText("우클릭", "Right click", "右クリック", "鼠标右键", "滑鼠右鍵", "Clic derecho"),
                KeyCode.Mouse2 => LocalizedOptionText("휠 클릭", "Middle click", "中クリック", "鼠标中键", "滑鼠中鍵", "Clic central"),
                _ => BattleKeyboardShortcutBindings.FormatKey(key)
            };
            if (capturingShortcut == action || key >= KeyCode.Mouse0)
                PrepareOptionLocalizedText(keyText);
            else
                LocaleTMPFontGuard.Prepare(keyText);
            keyText.color = duplicate ? new Color(1f, 0.22f, 0.22f) : row.normalTextColor;
            Button button = row.keyButton;
            if (button.image != null)
                button.image.color = duplicate ? new Color(0.48f, 0.05f, 0.05f, 0.98f) : row.normalButtonColor;
        }
    }

    private static void PlaceSecondaryKey(RectTransform primary, RectTransform secondary)
    {
        float spacing = (primary.rect.width + secondary.rect.width) * 0.5f + 16f;
        secondary.anchoredPosition = primary.anchoredPosition + Vector2.right * spacing;
    }

    private void SetControlLock(ShortcutRow row, bool locked)
    {
        if (row?.keyButton == null || controlLockTemplate == null)
            return;

        if (locked && row.lockIcon == null)
        {
            row.lockIcon = Instantiate(controlLockTemplate, row.keyButton.transform.parent, false);
            row.lockIcon.name = controlLockTemplate.name;
        }
        if (row.lockIcon != null)
            row.lockIcon.gameObject.SetActive(locked);
    }

    private void ArrangeControlGuideRows()
    {
        if (reservationCancelRow?.keyButton != null &&
            keyboardRows.TryGetValue(BattleShortcutAction.Undo, out ShortcutRow undo))
        {
            var primary = (RectTransform)undo.keyButton.transform;
            var secondary = (RectTransform)reservationCancelRow.keyButton.transform;
            secondary.gameObject.SetActive(!showPadBindings);
            PlaceSecondaryKey(primary, secondary);
        }

        if (shortcutRows != null)
        {
            for (int i = 0; i < shortcutRows.Length; i++)
            {
                SetControlLock(shortcutRows[i], showPadBindings && IsFixedPadRow(i));
                TMP_Text label = shortcutRows[i]?.nameText;
                if (label == null)
                    continue;

                Transform row = label.transform.parent;
                row.SetSiblingIndex(i);
                if (!showPadBindings)
                    row.gameObject.SetActive(true);
            }
        }

        if (cycleCharacterRow?.nameText != null)
        {
            Transform cycle = cycleCharacterRow.nameText.transform.parent;
            cycle.gameObject.SetActive(!showPadBindings);
            if (!showPadBindings) cycle.SetSiblingIndex((int)BattleShortcutAction.Character03 + 1);
        }

        // The fixed confirm/menu row already owns the template in the prefab.
        SetControlLock(panelActionGuide, true);
        if (controlLockTemplate != null) controlLockTemplate.gameObject.SetActive(!showPadBindings);
        if (escapeGuide?.keyButton != null)
            escapeGuide.keyButton.gameObject.SetActive(!showPadBindings);
        Transform confirmGuide = confirmOrMenuGuide?.nameText != null ? confirmOrMenuGuide.nameText.transform.parent : null;
        Transform cancelGuide = panelActionGuide?.nameText != null ? panelActionGuide.nameText.transform.parent : null;
        if (showPadBindings)
        {
            if (fourthConsumableGuide?.nameText != null)
                fourthConsumableGuide.nameText.transform.parent.SetSiblingIndex(PadBindingRowCount + 1);
            if (panelActionGuide?.keyButton != null && confirmOrMenuGuide?.keyButton != null)
                ((RectTransform)panelActionGuide.keyButton.transform).anchoredPosition =
                    ((RectTransform)confirmOrMenuGuide.keyButton.transform).anchoredPosition;
            confirmGuide?.SetSiblingIndex((int)GamepadControlProfile.Binding.Menu + 1);
            cancelGuide?.SetAsLastSibling();
        }
        else
        {
            confirmGuide?.SetSiblingIndex(0);
            cancelGuide?.SetSiblingIndex(1);
            if (cancelGuide != null && escapeGuide?.keyButton != null && panelActionGuide.keyButton != null)
            {
                var esc = (RectTransform)escapeGuide.keyButton.transform;
                var mouse = (RectTransform)panelActionGuide.keyButton.transform;
                if (esc.parent != cancelGuide)
                {
                    esc.SetParent(cancelGuide, false);
                    esc.anchoredPosition = mouse.anchoredPosition;
                }
                PlaceSecondaryKey(esc, mouse);
            }
        }

        if (escapeGuide?.nameText != null && escapeGuide.nameText.transform.parent != cancelGuide)
            escapeGuide.nameText.transform.parent.gameObject.SetActive(false);
        if (fourthConsumableGuide?.nameText != null)
            fourthConsumableGuide.nameText.transform.parent.gameObject.SetActive(true);
    }

    private void RefreshTabLabels()
    {
        SetButtonText(gameButton, LocalizedOptionText("게임", "Game", "ゲーム", "游戏", "遊戲", "Juego"));
        SetButtonText(graphicButton, LocalizedOptionText("그래픽", "Graphics", "グラフィック", "图形", "圖形", "Gráficos"));
        SetButtonText(audioButton, LocalizedOptionText("오디오", "Audio", "オーディオ", "音频", "音訊", "Audio"));
        SetButtonText(controlButton, LocalizedOptionText("조작", "Controls", "操作", "控制", "控制", "Controles"));
        SetButtonText(saveOptionsButton, SaveOptionsLabel);
    }

    private static void SetButtonText(Button button, string value)
    {
        if (button == null) return;
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(text);
        text.text = value;
        PrepareOptionLocalizedText(text);
    }

    private static string UseMemoryLabel(int slot) =>
        string.Format(LocalizedOptionText("{0}번 기억 사용", "Use Memory {0}", "記憶{0}を使用",
            "使用记忆{0}", "使用記憶{0}", "Usar memoria {0}"), slot);

    private static string GetShortcutActionName(BattleShortcutAction action)
    {
        if (action >= BattleShortcutAction.Consumable01 && action <= BattleShortcutAction.Consumable04)
        {
            string label = LocalizedOptionText("소모품 슬롯 {0}", "Consumable slot {0}", "消耗品枠 {0}",
                "消耗品栏位 {0}", "消耗品欄位 {0}", "Ranura de consumibles {0}");
            return string.Format(label, (int)action - (int)BattleShortcutAction.Consumable01 + 1);
        }
        switch (action)
        {
            case BattleShortcutAction.Move: return LocalizedOptionText("이동", "Move", "移動", "移动", "移動", "Mover");
            case BattleShortcutAction.Flip: return LocalizedOptionText("방향전환", "Change facing", "向き変更", "改变朝向", "改變朝向", "Cambiar orientación");
            case BattleShortcutAction.Undo: return LocalizedOptionText("예약 취소 / 실행 취소", "Cancel reservation / Undo", "予約取消 / 元に戻す", "取消预约 / 撤销", "取消預約 / 復原", "Cancelar reserva / Deshacer");
            case BattleShortcutAction.Skill01: return UseMemoryLabel(1);
            case BattleShortcutAction.Skill02: return UseMemoryLabel(2);
            case BattleShortcutAction.Skill03: return UseMemoryLabel(3);
            case BattleShortcutAction.Skill04: return LocalizedOptionText("해방기억 사용", "Use Liberation Memory", "解放記憶を使用", "使用解放记忆", "使用解放記憶", "Usar memoria liberada");
            case BattleShortcutAction.CycleCharacter: return LocalizedOptionText("캐릭터 순환", "Cycle characters", "キャラ順送り", "轮换角色", "輪換角色", "Alternar personajes");
            case BattleShortcutAction.Character01: return LocalizedOptionText("캐릭터 1 선택", "Select character 1", "キャラ1を選択", "选择角色1", "選擇角色1", "Elegir personaje 1");
            case BattleShortcutAction.Character02: return LocalizedOptionText("캐릭터 2 선택", "Select character 2", "キャラ2を選択", "选择角色2", "選擇角色2", "Elegir personaje 2");
            case BattleShortcutAction.Character03: return LocalizedOptionText("캐릭터 3 선택", "Select character 3", "キャラ3を選択", "选择角色3", "選擇角色3", "Elegir personaje 3");
            case BattleShortcutAction.TimelineLeft:
                return LocalizedOptionText("이전 타임라인 슬롯으로 이동", "Previous timeline slot", "前のタイムライン枠へ", "移到上一个时间轴栏位", "移到上一個時間軸欄位", "Ir a la ranura anterior");
            case BattleShortcutAction.TimelineRight:
                return LocalizedOptionText("다음 타임라인 슬롯으로 이동", "Next timeline slot", "次のタイムライン枠へ", "移到下一个时间轴栏位", "移到下一個時間軸欄位", "Ir a la ranura siguiente");
            default: return LocalizedOptionText("턴 종료", "End turn", "ターン終了", "结束回合", "結束回合", "Terminar turno");
        }
    }

    private static void PrepareOptionLocalizedText(TMP_Text text)
    {
        if (text == null) return;
        Locale locale = LocalizationSettings.SelectedLocale;
        if (locale != null)
            LocaleTMPFontGuard.PrepareLocalized(text, locale);
    }

    internal static string LocalizedOptionText(string ko, string en, string ja, string zhHans, string zhHant, string es)
    {
        Locale locale = LocalizationSettings.SelectedLocale;
        string code = locale == null ? "ko" : locale.Identifier.Code.ToLowerInvariant();
        if (code.StartsWith("en")) return en;
        if (code.StartsWith("ja")) return ja;
        if (code.Contains("hant") || code == "zh-tw" || code == "zh-hk") return zhHant;
        if (code.StartsWith("zh")) return zhHans;
        if (code.StartsWith("es")) return es;
        return ko;
    }



    private void RefreshBattlePresentationSpeedLabel()
    {
        if (battlePresentationSpeedLabel == null)
        {
            Transform speedButton = FindChildByName(transform, "BattleSpeedButton");
            if (speedButton != null)
                battlePresentationSpeedLabel = speedButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (battlePresentationSpeedLabel != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(battlePresentationSpeedLabel);
            battlePresentationSpeedLabel.text = $"{BattlePresentationSpeedSettings.CurrentDisplayMultiplier:0.0}X";
        }
        else
            Debug.LogWarning("[BattlePresentationSpeed] Speed label reference is missing.", this);
    }


    private void RestoreActiveTab()
    {
        // activeSelf preserves the tab state even while the option panel is closed.
        if (gameContent != null && gameContent.activeSelf) ShowGame();
        else if (resolutionContent != null && resolutionContent.activeSelf) ShowResolution();
        else if (soundContent != null && soundContent.activeSelf) ShowSound();
        else if (controlContent != null && controlContent.activeSelf) ShowControl();
        else if (gameContent != null) ShowGame();
        else if (resolutionContent != null) ShowResolution();
        else if (soundContent != null) ShowSound();
        else if (controlContent != null) ShowControl();
    }

    private readonly Dictionary<Button, ColorBlock> originalTabColors = new Dictionary<Button, ColorBlock>();

    private void SelectTabForContent(GameObject content)
    {
        ApplyTabColor(gameButton, content == gameContent);
        ApplyTabColor(graphicButton, content == resolutionContent);
        ApplyTabColor(audioButton, content == soundContent);
        ApplyTabColor(controlButton, content == controlContent);
    }

    private void ApplyTabColor(Button button, bool active)
    {
        if (button == null) return;
        if (!originalTabColors.TryGetValue(button, out ColorBlock original))
        {
            original = button.colors;
            originalTabColors.Add(button, original);
        }

        ColorBlock colors = original;
        // The active tab stays selected visually regardless of EventSystem focus.
        // Inactive tabs must not show the selected tint just because they have focus.
        colors.selectedColor = active ? original.selectedColor : original.normalColor;
        if (active)
        {
            colors.normalColor = original.selectedColor;
            colors.highlightedColor = original.selectedColor;
            colors.pressedColor = original.selectedColor;
        }
        button.colors = colors;
    }

    private void RestoreTabColors()
    {
        foreach (var entry in originalTabColors)
            if (entry.Key != null) entry.Key.colors = entry.Value;
        originalTabColors.Clear();
    }

    private void ShowSingleContent(GameObject activeContent)
    {
        if (activeContent == null)
            return;

        SetContentActive(gameContent, gameContent == activeContent);
        SetContentActive(resolutionContent, resolutionContent == activeContent);
        SetContentActive(soundContent, soundContent == activeContent);
        SetContentActive(controlContent, controlContent == activeContent);
        SelectTabForContent(activeContent);
    }

    private GameObject FindChildGameObject(string childName)
    {
        Transform child = FindChildByName(transform, childName);
        return child != null ? child.gameObject : null;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null || string.IsNullOrEmpty(childName))
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != root && child.name == childName)
                return child;
        }

        return null;
    }

    private static void SetContentActive(GameObject content, bool active)
    {
        if (content != null)
            content.SetActive(active);
    }
}

public sealed class SaveResultToastUI : MonoBehaviour
{
    private const string ToastObjectName = "Save Result Toast";
    private const string TextObjectName = "Message";
    private const int DefaultSortingOrder = 32100;

    private TextMeshProUGUI messageText;
    private Coroutine hideCoroutine;

    public static void Show(string message, float duration, int sortingOrder)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        SaveResultToastUI toast = FindFirstObjectByType<SaveResultToastUI>(FindObjectsInactive.Include);
        if (toast == null)
            toast = Create(Mathf.Max(DefaultSortingOrder, sortingOrder));
        else
            toast.ConfigureCanvas(Mathf.Max(DefaultSortingOrder, sortingOrder));

        toast.ShowMessage(message, duration);
    }

    private static SaveResultToastUI Create(int sortingOrder)
    {
        var toastObject = new GameObject(
            ToastObjectName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        SaveResultToastUI toast = toastObject.AddComponent<SaveResultToastUI>();
        toast.ConfigureCanvas(sortingOrder);
        toast.EnsureMessageText();
        return toast;
    }

    private void ConfigureCanvas(int sortingOrder)
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
        raycaster.enabled = false;
    }

    private void ShowMessage(string message, float duration)
    {
        EnsureMessageText();
        messageText.text = message;
        gameObject.SetActive(true);

        if (hideCoroutine != null)
            StopCoroutine(hideCoroutine);

        hideCoroutine = StartCoroutine(HideAfterDelay(Mathf.Max(0.1f, duration)));
    }

    private IEnumerator HideAfterDelay(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);

        hideCoroutine = null;
        Destroy(gameObject);
    }

    private void EnsureMessageText()
    {
        if (messageText != null)
            return;

        Transform existing = transform.Find(TextObjectName);
        if (existing != null)
            messageText = existing.GetComponent<TextMeshProUGUI>();

        if (messageText == null)
            messageText = CreateMessageText();
    }

    private TextMeshProUGUI CreateMessageText()
    {
        var textObject = new GameObject(
            TextObjectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));

        textObject.transform.SetParent(transform, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(520f, 96f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 34f;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.raycastTarget = false;

        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);

        return text;
    }
}

