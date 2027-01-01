using Relic.Gameplay.Data;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;

public class Setting : MonoBehaviour
{
    [Header("Character Info")]
    [SerializeField] private TMP_Text characterNameText;
    [SerializeField] private TMP_Text characterInfoText;

    [Header("Character Profile")]
    private GameObject characterProfileInstance;
    private RectTransform characterProfileRoot;
    private RawImage profileVisual;
    private static readonly Color32 LockedProfileColor = new Color32(0x44, 0x44, 0x44, 0xFF);
    private CanvasGroup characterProfileFadeGroup;
    private float characterProfileFadeAlpha = 1f;
    [SerializeField, Min(0.01f)] private float profileSpriteUnitsToUI = 100f;
    [SerializeField, Min(0.25f)] private float profileRenderResolutionScale = 1f;
    [SerializeField] private Vector2 profileRenderOffset = Vector2.zero;
    [SerializeField] private int profileRendererIndex = -1;
    [SerializeField] private Vector3 profilePrefabPosition = Vector3.zero;
    [SerializeField] private Vector3 profilePrefabScale = Vector3.one;
    private Transform profilePrefabTransformRoot;
    private bool profilePrefabUsesRenderTexture;
    private GameObject currentProfilePrefab;
    private string profileCharacterId;

    [Header("Character Info Panel")]
    [SerializeField] private CharacterInfoPanel characterInfoPanel;

    [Header("Setting Panel Scripts")]
    [SerializeField] private RuneSettingPanel runeSettingPanelScript;
    [SerializeField] private SkillSettingPanel skillSettingPanelScript;
    [SerializeField] private CharPick charPick;

    [Header("Character Level UI")]
    [SerializeField] private TMP_Text characterLevelText;
    [SerializeField] private TMP_Text cumulativeExpText;
    [SerializeField] private TMP_Text characterExpText;
    [SerializeField] private Image expFill;
    [SerializeField] private Button expButton;
    private TMP_Text expButtonLabel;

    [Header("Character Level Number Change Effect")]
    [Tooltip("??/??? ??? ?? ? ?? ??? ? ??? ??? ???? ?????.")]
    [SerializeField, Min(0f)] private float levelNumberChangeDuration = 0.2f;

    [Header("Test Level Settings")]
    [SerializeField] private int maxTestLevel = 30;
    [SerializeField] private Button testLevelUpButton;
    [SerializeField] private Button testLevelDownButton;
    [SerializeField] private float testLevelHoldStartDelay = 0.35f;
    [SerializeField] private float testLevelHoldRepeatInterval = 0.08f;

    [Header("Test Level Cheat Keys")]
    [SerializeField] private bool enableTestLevelCheatKeys = true;
    [SerializeField] private Key levelDownCheatKey = Key.O;
    [SerializeField] private Key levelUpCheatKey = Key.P;

    [Header("Preset UI")]
    [SerializeField] private Button[] presetButtons = new Button[4];
    [SerializeField] private bool enablePresetButtons = false;
    [SerializeField] private Color presetNormalColor = Color.white;
    [SerializeField] private Color presetSelectedColor = new Color(1f, 0.78f, 0.25f, 1f);

    [Header("Setting Area Tabs")]
    [SerializeField] private GameObject skillArea;
    [SerializeField] private GameObject runeArea;
    [SerializeField, HideInInspector] private Button previewButton;
    [SerializeField, HideInInspector] private Button skillButton;
    [SerializeField, HideInInspector] private Button runeButton;
    [SerializeField, HideInInspector] private Color tabNormalColor = Color.white;
    [SerializeField, HideInInspector] private Color tabSelectedColor = new Color(1f, 0.78f, 0.25f, 1f);

    [Header("Setting Area Slide Effect")]
    [Tooltip("?? ???? ?? ??? BackGround???. ?? ??? ???? ????.")]
    [SerializeField, HideInInspector] private RectTransform skillAreaBackGround;
    [Tooltip("?? ???? ?? ??? SkillSettingPanel???. ?? ??? ???? ????.")]
    [SerializeField, HideInInspector] private RectTransform skillSettingPanelRect;
    [Tooltip("? ???? ?? ??? BackGround???. ?? ??? ???? ????.")]
    [SerializeField, HideInInspector] private RectTransform runeAreaBackGround;
    [Tooltip("? ???? ?? ??? RuneSettingPanel???. ?? ??? ???? ????.")]
    [SerializeField, HideInInspector] private RectTransform runeSettingPanelRect;
    [Tooltip("??? ?? ???? ???? ?????.")]
    [SerializeField, HideInInspector] private float areaMoveDuration = 0.25f;

    [Header("Setting Area Tab Sound Effect")]
    [Range(0f, 1f)]
    [SerializeField, HideInInspector] private float tabTransitionSfxVolume = 1f;

    [Header("Setting Area Tab Scale Effect")]
    [SerializeField, HideInInspector] private float tabHoverScale = 1.08f;
    [SerializeField, HideInInspector] private float tabBreathMaxScale = 1.12f;
    [SerializeField, HideInInspector] private float tabSelectedScale = 1.2f;
    [SerializeField, HideInInspector] private float tabScaleInDuration = 0.12f;
    [SerializeField, HideInInspector] private float tabScaleOutDuration = 0.10f;
    [SerializeField, HideInInspector] private float tabBreathSpeed = 3.5f;

    [Header("Shared Info Area")]
    [SerializeField, HideInInspector] private RectTransform infoArea;

    [Header("Warning UI")]
    [SerializeField] private SettingWarningUI warningUI;

    private string currentCharacterId;
    private GameObject unlockChar;
    private TMP_Text unlockConditionText;
    private bool IsLockedPreview => LobbyCharacterAccess.IsLocked(currentCharacterId);
    private CharacterMasterData currentMasterData;
    private CharacterRuntimeData currentRuntimeData;

    private enum SettingTab
    {
        Preview,
        Skill,
        Rune
    }

    private int currentPartyIndex = -1;
    private int pendingPartyIndex = -1;
    private string pendingWorldCharacterId;
    private SettingTab currentTab = SettingTab.Preview;

    private CharacterSettingTabButtonScaleEffect previewButtonScaleEffect;
    private CharacterSettingTabButtonScaleEffect skillButtonScaleEffect;
    private CharacterSettingTabButtonScaleEffect runeButtonScaleEffect;
    private Coroutine areaMoveCoroutine;
    private Coroutine levelNumberChangeCoroutine;
    private bool hasDisplayedLevelValues;
    private int displayedLevel;
    private int displayedExp;
    private string displayedLevelCharacterId;

    [Header("Character Setting Fade")]
    [SerializeField] private float characterSettingFadeDuration = 0.18f;

    private CanvasGroup characterSettingCanvasGroup;
    private Transform profileGradtionTransform;
    private readonly List<CanvasGroup> characterSettingFadeTargets = new List<CanvasGroup>();
    private Coroutine characterSettingFadeCoroutine;
    private bool characterSettingClosing;

    private void Awake()
    {
        BindCharacterInfoTextIfNeeded();
        ProtectDynamicCharacterInfoText();
        BindInfoAreaIfNeeded();
        BindSkillSettingPanelIfNeeded();
        BindProfileGradtionIfNeeded();
        ProtectDynamicCharacterName();

        // ? ?? ??? ????? ??? ??? ? ??? ?? ?????.
        if (skillArea != null)
            skillArea.SetActive(true);

        if (runeArea != null)
            runeArea.SetActive(true);

        if (warningUI == null)
            warningUI = FindFirstObjectByType<SettingWarningUI>(FindObjectsInactive.Include);

        if (charPick == null)
            charPick = FindFirstObjectByType<CharPick>(FindObjectsInactive.Include);

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.OnRuneChanged += RefreshCharacterInfo;

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.SetSettingController(this);

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.SetSettingController(this);

        InitPresetButtons();
        unlockChar = transform.Find("UnlockChar")?.gameObject;
        unlockConditionText = transform.Find("UnlockChar/Text")?.GetComponent<TMP_Text>();
        if (unlockChar != null)
        {
            foreach (var graphic in unlockChar.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            unlockChar.SetActive(false);
        }
        if (expButton != null)
        {
            expButtonLabel = expButton.transform.Find("Label")?.GetComponent<TMP_Text>();
            if (expButtonLabel != null) LocalizedTMPText.ProtectDynamicOwnership(expButtonLabel);
            if (unlockConditionText != null) LocalizedTMPText.ProtectDynamicOwnership(unlockConditionText);
            expButton.onClick.AddListener(RequestGrowthOrUnlock);
        }
        InitTestLevelHoldButtons();
    }

    /// <summary>
    /// A/D ??? ? ?? ??? Unity UI ?? ??????? ???? ??? ??.
    /// ? ??? Tab ?? ?? ????? ????.
    /// </summary>
    private void DisableTabButtonNavigation()
    {
        SetButtonNavigationNone(previewButton);
        SetButtonNavigationNone(skillButton);
        SetButtonNavigationNone(runeButton);
    }

    private static void SetButtonNavigationNone(Button button)
    {
        if (button == null)
            return;

        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;

        // ?? ? ??? Setting?? ?? ????.
        // EventSystem ?? ??? CharacterSelect? ???? ? ??? ???? ???
        // Button? Color Tint ??? Target Graphic ??? ???? ?? ??.
        button.transition = Selectable.Transition.None;
    }

    private void OnEnable()
    {
        BindSkillSettingPanelIfNeeded();
        BindCharacterInfoTextIfNeeded();
        ProtectDynamicCharacterInfoText();
        PrepareCharacterSettingFade();
        RefreshGrowthLabels(LobbyCharacterAccess.IsLocked(charPick?.CurrentButton?.CharacterId));
        ProtectDynamicCharacterName();

        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleChanged;

        ClaimSharedBackground();
        LobbyPositionSharedModalBackground.RestoreAfterReadyPanel();
        LobbyEquipPanelUI.TryCloseOpenReadyPanel();

        if (pendingPartyIndex >= 0 || pendingWorldCharacterId != null)
            characterSettingFadeCoroutine = StartCoroutine(OpenPendingSelection());
        else
            PlayCharacterSettingFadeIn();
    }

    private IEnumerator OpenPendingSelection()
    {
        // Keep the panel transparent until CharPick.Start finishes its default selection.
        yield return null;

        int partyIndex = pendingPartyIndex;
        string characterId = pendingWorldCharacterId;
        pendingPartyIndex = -1;
        pendingWorldCharacterId = null;
        if (characterId != null)
            SelectWorldCharacter(characterId);
        else if (partyIndex >= 0)
            OpenPartySetting(partyIndex);

        if (isActiveAndEnabled && !characterSettingClosing)
            PlayCharacterSettingFadeIn();
    }

    internal void OpenWorldCharacter(string characterId)
    {
        pendingPartyIndex = -1;
        if (isActiveAndEnabled)
        {
            pendingWorldCharacterId = null;
            SelectWorldCharacter(characterId);
            return;
        }

        pendingWorldCharacterId = characterId;
        gameObject.SetActive(true);
    }

    private void SelectWorldCharacter(string characterId)
    {
        if (charPick != null && !charPick.SelectViewedCharacterForSetting(characterId))
        {
            RefreshGrowthLabels(currentRuntimeData != null && IsLockedPreview);
            Debug.LogWarning("[Setting] CharacterSelect에서 캐릭터를 선택할 수 없습니다: " + characterId, this);
            return;
        }
        OpenCharacterSetting(characterId);
    }

    private void Start()
    {
        ShowAllSettingAreasStatic();
    }

    private void LateUpdate()
    {
        ApplyProfilePrefabTransform();
    }

    private void ApplyProfilePrefabTransform()
    {
        if (profilePrefabTransformRoot == null)
            return;
        profilePrefabTransformRoot.localPosition = profilePrefabUsesRenderTexture
            ? profilePrefabPosition
            : profilePrefabPosition * Mathf.Max(0.01f, profileSpriteUnitsToUI);
        profilePrefabTransformRoot.localScale = profilePrefabScale;
    }

    private void Update()
    {
        HandleTestLevelCheatKeys();
    }

    /// <summary>
    /// ?? ??? ?? ?????? ????.
    /// ??? ? ? ? ?? ? ??? ??? ? ??? ????,
    /// ?? ??? ?? ??/?? ???? ????.
    /// </summary>
    public void CycleTabByKeyboard()
    {
        // CharacterSettingPanel? ? ?? ??? ???????.
        // ??/?? ??? ? ???? ?? ?? ?????.
        ShowAllSettingAreasStatic();
    }

    private void OnDisable()
    {
        HideGamepadEffects();
        pendingPartyIndex = -1;
        pendingWorldCharacterId = null;
        if (unlockChar != null) unlockChar.SetActive(false);
        if (characterSettingFadeCoroutine != null)
        {
            StopCoroutine(characterSettingFadeCoroutine);
            characterSettingFadeCoroutine = null;
        }

        characterSettingClosing = false;
        StopLevelNumberChangeCoroutine();
        hasDisplayedLevelValues = false;
        displayedLevelCharacterId = null;
        ResetCharacterSettingFadeState();

        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleChanged;
        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);

        if (areaMoveCoroutine != null)
        {
            StopCoroutine(areaMoveCoroutine);
            areaMoveCoroutine = null;
        }

        ResetTabButtonScaleEffects();
    }

    internal void OpenFromLobbyShortcut()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            return;
        }

        if (!characterSettingClosing)
            return;

        if (characterSettingFadeCoroutine != null)
            StopCoroutine(characterSettingFadeCoroutine);

        characterSettingClosing = false;
        ClaimSharedBackground();
        RefreshGrowthLabels(currentRuntimeData != null && IsLockedPreview);
        PlayCharacterSettingFadeIn();
    }

    private void ClaimSharedBackground()
    {
        LobbyPositionModalInputBlocker.Block(this);
        LobbyPositionSharedModalBackground.ShowForPanel(gameObject, this, CloseFromSharedBackground);
    }

    private void CloseFromSharedBackground()
    {
        // BackgroundPanel? ????? ????? ????? CharacterSettingPanel?
        // ??? ??? ?? ? ???????.
        if (characterSettingClosing)
            return;

        characterSettingClosing = true;
        LobbyPositionSharedModalBackground.BeginBackgroundCloseForOwner(this);
        if (characterSettingFadeCoroutine != null)
            StopCoroutine(characterSettingFadeCoroutine);

        characterSettingFadeCoroutine = StartCoroutine(FadeOutAndCloseCharacterSetting());
    }

    private void BindProfileGradtionIfNeeded()
    {
        if (profileGradtionTransform != null)
            return;

        profileGradtionTransform = transform.Find("Profile_Area/Profile/Gradtion");
    }

    /// <summary>
    /// CharacterSettingPanel ?? ??? ????? ??, Gradtion?? ???? ???
    /// ?? ???? CanvasGroup?? ????. ??? ?? Gradtion? ???? ???
    /// ??? ??? UI? ???? ???? ?????.
    /// </summary>
    private void BuildCharacterSettingFadeTargets()
    {
        BindProfileGradtionIfNeeded();
        characterSettingFadeTargets.Clear();

        if (profileGradtionTransform == null)
        {
            // With Gradtion beside Profile, fade the whole profile area together.
            // Fading the panel root would also hide the unlock notice on entry.
            for (int i = 0; i < transform.childCount; i++)
                AddCharacterSettingFadeTarget(transform.GetChild(i));
            return;
        }

        Transform current = profileGradtionTransform;
        while (current != null && current != transform)
        {
            Transform parent = current.parent;
            if (parent == null)
                break;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform sibling = parent.GetChild(i);
                if (sibling == current || sibling == characterProfileRoot)
                    continue;

                AddCharacterSettingFadeTarget(sibling);
            }

            current = parent;
        }
    }

    private void AddCharacterSettingFadeTarget(Transform target)
    {
        if (target == null || target.gameObject == unlockChar)
            return;

        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null)
            group = target.gameObject.AddComponent<CanvasGroup>();

        if (!characterSettingFadeTargets.Contains(group))
            characterSettingFadeTargets.Add(group);
    }

    private void PrepareCharacterSettingFade()
    {
        BindProfileGradtionIfNeeded();
        BuildCharacterSettingFadeTargets();

        if (characterSettingCanvasGroup == null)
        {
            characterSettingCanvasGroup = GetComponent<CanvasGroup>();
            if (characterSettingCanvasGroup == null)
                characterSettingCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        if (characterSettingFadeCoroutine != null)
        {
            StopCoroutine(characterSettingFadeCoroutine);
            characterSettingFadeCoroutine = null;
        }

        characterSettingClosing = false;

        // ?? CanvasGroup? ?? ???? ?????. ??? ???? Gradtion? ?? ??????.
        characterSettingCanvasGroup.alpha = 1f;
        characterSettingCanvasGroup.interactable = false;
        characterSettingCanvasGroup.blocksRaycasts = false;
        SetCharacterSettingFadeTargetAlpha(0f);
    }

    private void PlayCharacterSettingFadeIn()
    {
        if (characterSettingCanvasGroup == null)
            PrepareCharacterSettingFade();

        characterSettingFadeCoroutine = StartCoroutine(FadeCharacterSettingVisuals(1f, true));
    }

    private IEnumerator FadeOutAndCloseCharacterSetting()
    {
        if (characterSettingCanvasGroup == null)
            PrepareCharacterSettingFade();

        characterSettingCanvasGroup.interactable = false;
        characterSettingCanvasGroup.blocksRaycasts = false;

        if (unlockChar != null) unlockChar.SetActive(false);
        yield return FadeCharacterSettingVisuals(0f, false);
        characterSettingFadeCoroutine = null;

        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    private IEnumerator FadeCharacterSettingVisuals(float targetAlpha, bool enableInputOnComplete)
    {
        if (characterSettingCanvasGroup == null)
            yield break;

        if (characterSettingFadeTargets.Count == 0)
            BuildCharacterSettingFadeTargets();

        float profileStartAlpha = characterProfileFadeAlpha;
        float[] startAlphas = new float[characterSettingFadeTargets.Count];
        for (int i = 0; i < characterSettingFadeTargets.Count; i++)
            startAlphas[i] = characterSettingFadeTargets[i] != null ? characterSettingFadeTargets[i].alpha : targetAlpha;

        float duration = Mathf.Max(0f, characterSettingFadeDuration);

        if (duration <= 0f)
        {
            SetCharacterSettingFadeTargetAlpha(targetAlpha);
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                SetCharacterProfileFadeAlpha(Mathf.Lerp(profileStartAlpha, targetAlpha, t));

                for (int i = 0; i < characterSettingFadeTargets.Count; i++)
                {
                    CanvasGroup group = characterSettingFadeTargets[i];
                    if (group != null)
                        group.alpha = Mathf.Lerp(startAlphas[i], targetAlpha, t);
                }

                yield return null;
            }

            SetCharacterSettingFadeTargetAlpha(targetAlpha);
        }

        if (enableInputOnComplete && !characterSettingClosing)
        {
            characterSettingCanvasGroup.interactable = true;
            characterSettingCanvasGroup.blocksRaycasts = true;
            characterSettingFadeCoroutine = null;
        }
    }

    private void SetCharacterProfileFadeAlpha(float alpha)
    {
        characterProfileFadeAlpha = alpha;
        if (characterProfileFadeGroup != null)
            characterProfileFadeGroup.alpha = alpha;
    }

    private void SetCharacterSettingFadeTargetAlpha(float alpha)
    {
        SetCharacterProfileFadeAlpha(alpha);
        for (int i = 0; i < characterSettingFadeTargets.Count; i++)
        {
            CanvasGroup group = characterSettingFadeTargets[i];
            if (group != null)
                group.alpha = alpha;
        }
    }

    private void ResetCharacterSettingFadeState()
    {
        if (characterSettingCanvasGroup == null)
            return;

        characterSettingCanvasGroup.alpha = 1f;
        characterSettingCanvasGroup.interactable = true;
        characterSettingCanvasGroup.blocksRaycasts = true;
        SetCharacterSettingFadeTargetAlpha(1f);
    }

    private void OnLocaleChanged(Locale _)
    {
        RefreshGrowthLabels(currentRuntimeData != null && IsLockedPreview);
        if (characterNameText != null && currentMasterData != null)
            characterNameText.text = GameDataLocalization.CharacterName(currentMasterData);

        BindCharacterInfoTextIfNeeded();
        ProtectDynamicCharacterInfoText();
        if (characterInfoText != null && currentMasterData != null)
        {
            characterInfoText.text = FormatCharacterIntroduction(
                GameDataLocalization.CharacterIntroduction(currentMasterData));
        }

        switch (currentTab)
        {
            case SettingTab.Preview:
                ApplyEmptyInfoText(string.Empty, GameLocalization.Get(LocalizationKeys.CharacterSetting.PreviewInfo));
                break;
            case SettingTab.Skill when skillSettingPanelScript == null || !skillSettingPanelScript.IsDisplayingSkillInfo:
                ApplyEmptyInfoText(
                    GameLocalization.Get(LocalizationKeys.CharacterSetting.SkillInfoTitle),
                    GameLocalization.Get(LocalizationKeys.CharacterSetting.SkillInfoEmpty));
                break;
            case SettingTab.Rune when runeSettingPanelScript == null || !runeSettingPanelScript.IsDisplayingRuneInfo:
                ApplyEmptyInfoText(
                    GameLocalization.Get(LocalizationKeys.CharacterSetting.RuneInfoTitle),
                    GameLocalization.Get(LocalizationKeys.CharacterSetting.RuneInfoEmpty));
                break;
        }
    }

    private void ProtectDynamicCharacterName()
    {
        if (characterNameText == null)
            return;

        if (characterNameText.GetComponent<LocalizationIgnore>() == null)
            characterNameText.gameObject.AddComponent<LocalizationIgnore>();
        if (characterNameText.GetComponent<LocalizationAutoBindingIgnore>() == null)
            characterNameText.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = characterNameText.GetComponent<LocalizedTMPText>();
        if (staticWriter != null)
            staticWriter.enabled = false;
        DynamicLocalizedTMPText dynamicWriter = characterNameText.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    /// <summary>
    /// CharacterSettingPanel/InfoText? ?? ?? ???? ?? ????? ?? ?????.
    /// ?? ????? ????? ?? ?? ?? ?? ??? ?? ???? ??? ?????.
    /// </summary>
    private void ProtectDynamicCharacterInfoText()
    {
        if (characterInfoText == null)
            return;

        if (characterInfoText.GetComponent<LocalizationIgnore>() == null)
            characterInfoText.gameObject.AddComponent<LocalizationIgnore>();
        if (characterInfoText.GetComponent<LocalizationAutoBindingIgnore>() == null)
            characterInfoText.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = characterInfoText.GetComponent<LocalizedTMPText>();
        if (staticWriter != null)
            staticWriter.enabled = false;

        DynamicLocalizedTMPText dynamicWriter = characterInfoText.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    private void OnDestroy()
    {
        ClearCharacterProfilePrefab();
        if (runeSettingPanelScript != null)
            runeSettingPanelScript.OnRuneChanged -= RefreshCharacterInfo;

        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    private void InitPresetButtons()
    {
        if (presetButtons == null)
            return;

        for (int i = 0; i < presetButtons.Length; i++)
        {
            if (presetButtons[i] == null)
                continue;

            int presetIndex = i;
            presetButtons[i].onClick.RemoveAllListeners();
            presetButtons[i].interactable = enablePresetButtons;
            presetButtons[i].navigation = new Navigation { mode = Navigation.Mode.None };

            if (enablePresetButtons)
                presetButtons[i].onClick.AddListener(() => SelectPreset(presetIndex));
        }
    }

    private void InitTabButtons()
    {
        // ?? Button OnClick? UIPanelButton? ?? ??? ??? ???? ???.
        // ?? ??? ??? PointerDown ????? ? ?? ???? ?? ????.
        SetupTabPointerSoundRelay(previewButton, SettingTab.Preview);
        SetupTabPointerSoundRelay(skillButton, SettingTab.Skill);
        SetupTabPointerSoundRelay(runeButton, SettingTab.Rune);

        InitTabButtonScaleEffects();
    }

    private void SetupTabPointerSoundRelay(Button button, SettingTab targetTab)
    {
        if (button == null)
            return;

        SettingTabPointerSoundRelay relay = button.GetComponent<SettingTabPointerSoundRelay>();
        if (relay == null)
            relay = button.gameObject.AddComponent<SettingTabPointerSoundRelay>();

        relay.Setup(this, (int)targetTab);
    }

    internal void HandleTabButtonPointerDown(int targetTabValue)
    {
        if (!System.Enum.IsDefined(typeof(SettingTab), targetTabValue))
            return;

        SettingTab targetTab = (SettingTab)targetTabValue;
        if (currentTab == targetTab)
            return;

        PlayUserTabTransitionSound(targetTab);
    }

    private void InitTestLevelHoldButtons()
    {
        InitTestLevelHoldButton(testLevelUpButton, true);
        InitTestLevelHoldButton(testLevelDownButton, false);
    }

    private void InitTestLevelHoldButton(Button targetButton, bool isLevelUpButton)
    {
        if (targetButton == null)
            return;

        SettingTestLevelHoldButton holdButton = targetButton.GetComponent<SettingTestLevelHoldButton>();

        if (holdButton == null)
            holdButton = targetButton.gameObject.AddComponent<SettingTestLevelHoldButton>();

        holdButton.Setup(this, isLevelUpButton, testLevelHoldStartDelay, testLevelHoldRepeatInterval);
    }

    internal CharBtn CycleGamepadCharacter(int direction) => charPick?.CycleSettingCharacter(direction);

    internal GameObject GetAdjacentGamepadRune(IReadOnlyList<GameObject> targets, GameObject current, int direction)
        => runeSettingPanelScript != null ? runeSettingPanelScript.GetAdjacentGamepadRune(targets, current, direction) : null;

    internal bool ShowingGamepadEffects => GamepadNavigationRouter.LobbyEffectsEnabled;

    // Character changes can rebuild the focused slot outside pointer event dispatch.
    internal bool SuppressGamepadTooltip => !ShowingGamepadEffects &&
        (GamepadNavigationRouter.Dispatching ||
         (GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer));

    internal void ToggleGamepadEffects(GameObject selection)
    {
        if (GamepadNavigationRouter.ToggleLobbyEffects())
            RefreshGamepadEffectTooltip(selection);
        else
            HideGamepadEffects();
    }

    internal void HideGamepadEffects()
    {
        if (skillSettingPanelScript != null) skillSettingPanelScript.HideSkillTooltip(null);
        if (runeSettingPanelScript != null) runeSettingPanelScript.HideRuneTooltip();
    }

    internal void RefreshGamepadEffectTooltip(GameObject selection)
    {
        if (!ShowingGamepadEffects || selection == null)
            return;

        var skill = selection.GetComponentInParent<SkillIconButton>();
        if (skill != null && skill.CurrentSkillData != null)
            skillSettingPanelScript?.ShowSkillTooltip(skill, skill.CurrentSkillData);
        else
        {
            var rune = selection.GetComponentInParent<RuneIconButton>();
            if (rune != null)
                runeSettingPanelScript?.ShowRuneTooltip(rune.CurrentRuneData, rune.transform as RectTransform);
        }
    }

    public void OpenCharacterSetting(string characterId)
    {
        // ???? ??? ? ?? ???? ??/? ??? ?? ???? ???.
        // ? ???? ??? ??? ?? ?? ??? ????.

        // CharacterSettingPanel? ??? ??? ?? ??? ??? ????.
        if (currentTab == SettingTab.Preview)
            currentTab = SettingTab.Skill;

        ShowPreviewSetting();

        currentPartyIndex = -1;

        if (string.IsNullOrWhiteSpace(characterId))
        {
            Clear();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterNotSelected));
            return;
        }

        if (DataManager.Instance == null)
        {
            Clear();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.DataUnavailable));
            return;
        }

        if (!DataManager.Instance.CharacterDatabase.TryGet(characterId, out currentMasterData))
        {
            Clear();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterDataNotFound));
            return;
        }

        currentCharacterId = characterId;
        currentRuntimeData = DataManager.Instance.CharacterRuntimeStore.Get(characterId);

        if (currentRuntimeData == null)
        {
            Clear();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterDataNotFound));
            return;
        }

        RefreshAllPanels();
    }

    /// <summary>
    /// CharacterSettingPanel? ?? ??? ??? ?? ??? ????,
    /// ?? ???/???? ?? ?? ?? ???? ???.
    /// </summary>
    public void OpenPartySettingWhenActive(int partyIndex)
    {
        pendingWorldCharacterId = null;
        if (isActiveAndEnabled && gameObject.activeInHierarchy)
        {
            pendingPartyIndex = -1;
            OpenPartySetting(partyIndex);
            return;
        }

        pendingPartyIndex = partyIndex;
    }

    public void OpenPartySetting(int partyIndex)
    {
        SaveBeforeBattle();

        currentPartyIndex = partyIndex;

        if (DataManager.Instance == null)
        {
            Clear();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.DataUnavailable));
            return;
        }

        string characterId = DataManager.Instance.PartyRuntimeStore.GetCharacterId(partyIndex);

        if (string.IsNullOrWhiteSpace(characterId))
        {
            // ? ???? ?? ??? ?? ???? ?? ??? ?
            // CharacterSelect?? ?? ?? ?? ?? ??? ???? ????.
            if (charPick == null ||
                !charPick.TrySelectFirstUnassignedCharacterForSetting(out characterId))
            {
                Clear();
                ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.NoAvailableCharacter));
                return;
            }
        }
        else
        {
            // ??? Character1~3 ???? ?? ??? ? ????
            // CharacterSelect? CharBtn ?? ??? ?? ?? ???? ???.
            if (charPick != null)
                charPick.SelectViewedCharacterForSetting(characterId);
        }

        OpenCharacterSetting(characterId);
        currentPartyIndex = partyIndex;
    }

    private void RefreshAllPanels()
    {
        BindSkillSettingPanelIfNeeded();
        RefreshCharacterInfo();
        RefreshPresetButtons();

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.OpenCharacterSetting(currentCharacterId);

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.OpenCharacterSetting(currentCharacterId);

        ShowAllSettingAreasStatic();
    }

    public void SelectPreset(int presetIndex)
    {
        if (IsLockedPreview) return;
        if (currentRuntimeData == null)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        SaveBeforeBattle();

        /*
         * ??? ?? ??? ?? ??? ???? ?.
         * ?:
         * currentRuntimeData.ActivePresetIndex = presetIndex;
         *
         * ?, CharacterRuntimeData? ActivePresetIndex? ?? ???
         * ?? ??? ???? ?.
         */

        RefreshAllPanels();
    }

    public void OnClickPresetA() => SelectPreset(0);
    public void OnClickPresetB() => SelectPreset(1);
    public void OnClickPresetC() => SelectPreset(2);
    public void OnClickPresetD() => SelectPreset(3);


    private void OnPreviewButtonClicked()
    {
        ShowPreviewSetting();
    }

    private void OnSkillButtonClicked()
    {
        ShowSkillSetting();
    }

    private void OnRuneButtonClicked()
    {
        ShowRuneSetting();
    }

    public void OpenSkillSettingForSlot(SkillSlotButton slotButton)
    {
        if (slotButton == null || skillSettingPanelScript == null)
            return;

        PlayUserTabTransitionSound(SettingTab.Skill);
        ShowSkillSetting(openDefaultSlot: false);
        skillSettingPanelScript.OpenSkillSelectPanel(slotButton);
    }

    public void OpenRuneSettingForSlot(RuneSlotButton slotButton)
    {
        if (slotButton == null || runeSettingPanelScript == null)
            return;

        if (slotButton.IsLocked)
        {
            runeSettingPanelScript.HandleRuneSlotClick(slotButton);
            return;
        }

        PlayUserTabTransitionSound(SettingTab.Rune);
        ShowRuneSetting();
        runeSettingPanelScript.SelectRuneSlotForSetting(slotButton);
    }

    /// <summary>
    /// ???? ???/??/? ??? ?? ??? ?? ? ?? ???? ????.
    /// ???? ?? ?????? Show...Setting()? ???? ???? ???? ???.
    /// </summary>
    private void PlayUserTabTransitionSound(SettingTab targetTab)
    {
        SettingTab previousTab = currentTab;

        if (previousTab == targetTab)
            return;

        if (targetTab == SettingTab.Preview)
        {
            // ??? ?? ?? ?? ? ??? ?? ????.
            PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaAppear);
            return;
        }

        if (previousTab == SettingTab.Preview)
        {
            // ????? ?? ?? ? ??? ???? ? ??? ???.
            PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaExit);
            return;
        }

        // ??? ? ??? ???? ?? ??? ??? ? ??? ????.
        PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaExit);
        PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaAppear);
    }

    private void PlayTabTransitionSound(string sfxId)
    {
        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(sfxId, tabTransitionSfxVolume);
    }

    public void ShowPreviewSetting()
    {
        ShowAllSettingAreasStatic();
        if (charPick != null)
            charPick.ShowCurrentPreviewNormal();
    }

    public void ShowSkillSetting()
    {
        ShowAllSettingAreasStatic();
    }

    private void ShowSkillSetting(bool openDefaultSlot)
    {
        ShowAllSettingAreasStatic();
    }

    public void ShowRuneSetting()
    {
        ShowAllSettingAreasStatic();
    }

    private void ShowAllSettingAreasStatic()
    {
        if (skillArea != null && !skillArea.activeSelf)
            skillArea.SetActive(true);

        if (runeArea != null && !runeArea.activeSelf)
            runeArea.SetActive(true);

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.SetSkillSelectPanelEnabledForTab(true);

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.SetRuneSelectPanelEnabledForTab(true);
    }

    public void SaveBeforeBattle()
    {
        if (skillSettingPanelScript != null)
            skillSettingPanelScript.SaveBeforeBattle();

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.SaveBeforeBattle();
    }

    private void RefreshCharacterInfo()
    {
        BindCharacterInfoTextIfNeeded();
        ProtectDynamicCharacterInfoText();

        if (currentMasterData == null || currentRuntimeData == null)
        {
            Clear();
            return;
        }

        if (characterNameText != null)
            characterNameText.text = GameDataLocalization.CharacterName(currentMasterData);

        if (characterInfoText != null)
            characterInfoText.text = FormatCharacterIntroduction(
                GameDataLocalization.CharacterIntroduction(currentMasterData));

        if (characterInfoPanel != null)
            characterInfoPanel.SetCharacter(currentMasterData, currentRuntimeData);

        RefreshCharacterProfilePrefab();
        RefreshCharacterLevelInfo();
    }

    public void Clear()
    {
        BindSkillSettingPanelIfNeeded();
        currentCharacterId = null;
        currentMasterData = null;
        currentRuntimeData = null;
        if (expButton != null) expButton.interactable = false;
        RefreshGrowthLabels(false);
        currentPartyIndex = -1;

        // ??? ??? ?? ?? ??? ???? ???? ??? ???
        // ?? ?? ??? 0 ??? ????.
        if (characterNameText != null)
            characterNameText.text = GameLocalization.Get(LocalizationKeys.Character.Locked);

        if (characterInfoText != null)
            characterInfoText.text = "";

        if (characterInfoPanel != null)
            characterInfoPanel.Clear();

        ClearCharacterProfilePrefab();

        StopLevelNumberChangeCoroutine();
        hasDisplayedLevelValues = false;
        displayedLevelCharacterId = null;

        displayedLevel = 1;
        displayedExp = 0;
        ApplyDisplayedLevelValues();

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.ClearForEmptyCharacter();

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.ClearForEmptyCharacter();

        if (InfoTooltip.Instance != null)
            InfoTooltip.Instance.ClearFixedText();

        RefreshPresetButtons();
    }

    internal void RefreshUnlockPreview()
    {
        if (isActiveAndEnabled && IsLockedPreview) RefreshCharacterLevelInfo();
    }

    private void TryUnlockInes()
    {
        var data = DataManager.Instance;
        var player = data?.PlayerRuntimeStore?.Data;
        var character = currentRuntimeData;
        if (player == null || data.CharacterRuntimeStore.Get(currentCharacterId) != character)
            return;
        if (!LobbyCharacterAccess.GetInesProgress(out _))
        {
            RefreshCharacterLevelInfo();
            ShowWarning(GameLocalization.Get("warning.character.unlock_requirements",
                "\uD574\uAE08 \uC870\uAC74\uC744 \uCDA9\uC871\uD558\uC9C0 \uBABB\uD588\uC2B5\uB2C8\uB2E4."));
            return;
        }

        bool previous = character.IsUnlocked;
        player.InesUnlocked = true;
        character.IsUnlocked = true;
        if (SaveSystem.Instance?.SaveCurrentProgress() != true)
        {
            player.InesUnlocked = false;
            character.IsUnlocked = previous;
            ShowWarning(GameLocalization.Get(LocalizationKeys.SystemMessage.SaveFailed));
            return;
        }

        RefreshAllPanels();
        foreach (var point in FindObjectsByType<LobbyCharacterSpawnPoint>(FindObjectsSortMode.None))
            if (point.CharacterId == currentCharacterId) point.Spawn();
        foreach (var picker in FindObjectsByType<CharPick>(FindObjectsSortMode.None))
            picker.RefreshReadyAvailability();
    }
    private void RequestGrowthOrUnlock()
    {
        if (currentRuntimeData == null || characterSettingClosing) return;
        if (IsLockedPreview)
        {
            TryUnlockInes();
            return;
        }
        var ui = UIManager.Instance;
        var character = currentRuntimeData;
        if (ui == null || ui.IsConfirmDialogOpen || character == null || characterSettingClosing)
            return;

        int level = character.Level;
        int exp = character.Exp;
        int price = BattleStageClearExperienceService.GetGrowthCost(character);
        if (price == 0)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.MaxLevel));
            return;
        }

        if (!CanAffordGrowth(price)) return;
        string message = GameLocalization.Get(LocalizationKeys.Dialog.CharacterGrowthConfirm)
            + $"\n<size=24>Lv.{level} \u2192 Lv.{level + 1}</size>";
        ui.ShowConfirmDialog(message, () =>
        {
            ui.HideConfirmDialog();
            if (this == null || !isActiveAndEnabled || characterSettingClosing ||
                currentRuntimeData != character || character.Level != level || character.Exp != exp ||
                DataManager.Instance?.CharacterRuntimeStore?.Get(currentCharacterId) != character)
                return;

            if (!CanAffordGrowth(price)) return;
            var lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
            lobby.BlueDustium -= price;
            character.Level = level + 1;
            character.Exp = BattleStageClearExperienceService.GetCumulativeExperienceForLevel(character.Level);
            if (SaveSystem.Instance?.SaveCurrentProgress() != true)
            {
                lobby.BlueDustium += price;
                character.Level = level;
                character.Exp = exp;
                ShowWarning(GameLocalization.Get(LocalizationKeys.SystemMessage.SaveFailed));
                return;
            }

            LobbyBlueDustiumHudUI.RefreshAll();
            RefreshAfterLevelChanged();
        }, ui.HideConfirmDialog, price, blueDustiumCost: true);
    }

    private bool CanAffordGrowth(int price)
    {
        var lobby = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby != null && lobby.BlueDustium >= price) return true;
        ShowWarning(SettingWarningUI.GetInsufficientBlueDustiumMessage());
        return false;
    }

    private void RefreshGrowthLabels(bool locked)
    {
        if (characterSettingClosing) return;
        // CharPick can refresh its previous selection before the requested world character is bound.
        if (pendingWorldCharacterId != null)
            locked = LobbyCharacterAccess.IsLocked(pendingWorldCharacterId);
        else if (pendingPartyIndex >= 0)
            locked = false;
        if (profileVisual != null)
            profileVisual.color = locked ? (Color)LockedProfileColor : Color.white;
        if (unlockChar != null && unlockChar.activeSelf != locked)
            unlockChar.SetActive(locked);
        if (expButtonLabel != null)
            LocaleTMPFontGuard.SetText(expButtonLabel, GameLocalization.Get(locked
                ? LocalizationKeys.CharacterSetting.Unlock
                : LocalizationKeys.CharacterSetting.Growth));
        if (!locked || unlockConditionText == null) return;

        LobbyCharacterAccess.GetInesProgress(out int count);
        string line = GameLocalization.Format(LocalizationKeys.CharacterSetting.UnlockLevel,
            LobbyCharacterAccess.RequiredMercenaries, LobbyCharacterAccess.RequiredLevel, count);
        unlockConditionText.richText = true;
        unlockConditionText.overrideColorTags = false;
        LocaleTMPFontGuard.SetText(unlockConditionText, count >= LobbyCharacterAccess.RequiredMercenaries
            ? $"<color=#DDDDDD>{line}</color>" : line);
        unlockConditionText.gameObject.SetActive(true);
    }

    private void RefreshCharacterLevelInfo()
    {
        if (currentRuntimeData == null)
            return;

        bool locked = IsLockedPreview;
        RefreshGrowthLabels(locked);
        if (expButton != null)
            expButton.interactable = locked || BattleStageClearExperienceService.GetGrowthCost(currentRuntimeData) > 0;
        int targetLevel = Mathf.Max(1, currentRuntimeData.Level);
        int targetExp = BattleStageClearExperienceService.NormalizeStoredCumulativeExperience(currentRuntimeData, targetLevel);
        bool characterChanged = !string.Equals(displayedLevelCharacterId, currentCharacterId, System.StringComparison.Ordinal);

        if (!Application.isPlaying || !hasDisplayedLevelValues || characterChanged || levelNumberChangeDuration <= 0f)
        {
            SetLevelValuesImmediate(targetLevel, targetExp);
            return;
        }

        if (displayedLevel == targetLevel && displayedExp == targetExp)
        {
            ApplyDisplayedLevelValues();
            return;
        }

        StopLevelNumberChangeCoroutine();
        levelNumberChangeCoroutine = StartCoroutine(AnimateLevelNumberValues(targetLevel, targetExp));
    }

    private void SetLevelValuesImmediate(int level, int exp)
    {
        StopLevelNumberChangeCoroutine();

        displayedLevel = Mathf.Max(1, level);
        displayedExp = Mathf.Max(0, exp);
        displayedLevelCharacterId = currentCharacterId;
        hasDisplayedLevelValues = true;

        ApplyDisplayedLevelValues();
    }

    private IEnumerator AnimateLevelNumberValues(int targetLevel, int targetExp)
    {
        int startExp = displayedExp;
        int safeTargetLevel = Mathf.Max(1, targetLevel);
        int safeTargetExp = Mathf.Max(0, targetExp);

        float elapsed = 0f;
        while (elapsed < levelNumberChangeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / levelNumberChangeDuration);

            displayedExp = Mathf.RoundToInt(Mathf.Lerp(startExp, safeTargetExp, progress));
            displayedLevel = BattleStageClearExperienceService.CalculateLevelFromCumulativeExperience(displayedExp);
            ApplyDisplayedLevelValues();

            yield return null;
        }

        displayedLevel = safeTargetLevel;
        displayedExp = safeTargetExp;
        displayedLevelCharacterId = currentCharacterId;
        ApplyDisplayedLevelValues();
        levelNumberChangeCoroutine = null;
    }

    private void ApplyDisplayedLevelValues()
    {
        if (characterLevelText != null)
            characterLevelText.text = "LV." + Mathf.Max(1, displayedLevel);

        int required = BattleStageClearExperienceService.GetRequiredExperienceForNextLevel(displayedLevel);
        int levelStart = BattleStageClearExperienceService.GetCumulativeExperienceForLevel(displayedLevel);
        int current = Mathf.Clamp(displayedExp - levelStart, 0, required);
        bool maxLevel = required == 0;

        if (cumulativeExpText != null)
            cumulativeExpText.text = "EXP " + displayedExp.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        if (characterExpText != null)
            characterExpText.text = maxLevel ? "MAX" : System.FormattableString.Invariant($"{current:N0} / {required:N0}");
        if (expFill != null)
            expFill.fillAmount = maxLevel ? 1f : (float)current / required;
    }

    private void StopLevelNumberChangeCoroutine()
    {
        if (levelNumberChangeCoroutine == null)
            return;

        StopCoroutine(levelNumberChangeCoroutine);
        levelNumberChangeCoroutine = null;
    }

    private void HandleTestLevelCheatKeys()
    {
        if (!enableTestLevelCheatKeys)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (levelDownCheatKey != Key.None && keyboard[levelDownCheatKey].wasPressedThisFrame)
            OnClickTestLevelDown();

        if (levelUpCheatKey != Key.None && keyboard[levelUpCheatKey].wasPressedThisFrame)
            OnClickTestLevelUp();
    }

    public void OnClickTestLevelDown()
    {
        if (IsLockedPreview) return;
        if (currentRuntimeData == null)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        currentRuntimeData.Level = Mathf.Max(1, currentRuntimeData.Level - 1);
        ApplyTestExpByCurrentLevel();
        RefreshAfterLevelChanged();
    }

    public void OnClickTestLevelUp()
    {
        if (IsLockedPreview) return;
        if (currentRuntimeData == null)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        int safeMaxLevel = GetSafeMaxTestLevel();

        if (currentRuntimeData.Level >= safeMaxLevel)
        {
            currentRuntimeData.Level = safeMaxLevel;
            ApplyTestExpByCurrentLevel();
            RefreshAfterLevelChanged();
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.MaxLevel));
            return;
        }

        currentRuntimeData.Level = Mathf.Min(safeMaxLevel, currentRuntimeData.Level + 1);
        ApplyTestExpByCurrentLevel();
        RefreshAfterLevelChanged();
    }

    public void SetTestLevelDirect(int level)
    {
        if (IsLockedPreview) return;
        if (currentRuntimeData == null)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        int safeMaxLevel = GetSafeMaxTestLevel();
        currentRuntimeData.Level = Mathf.Clamp(level, 1, safeMaxLevel);
        ApplyTestExpByCurrentLevel();
        RefreshAfterLevelChanged();

        if (level > safeMaxLevel)
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.MaxLevel));
    }

    private void ApplyTestExpByCurrentLevel()
    {
        if (currentRuntimeData == null)
            return;

        int safeLevel = Mathf.Clamp(currentRuntimeData.Level, 1, GetSafeMaxTestLevel());
        currentRuntimeData.Level = safeLevel;
        currentRuntimeData.Exp = BattleStageClearExperienceService.GetCumulativeExperienceForLevel(safeLevel);
    }

    private int GetSafeMaxTestLevel()
    {
        return Mathf.Max(1, maxTestLevel);
    }

    private void RefreshAfterLevelChanged()
    {
        SaveBeforeBattle();

        RefreshCharacterInfo();
        RefreshPresetButtons();

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.RefreshByCurrentLevel();

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.RefreshByCurrentLevel();

        if (characterInfoPanel != null)
            characterInfoPanel.Refresh();
    }

    private void RefreshPresetButtons()
    {
        if (presetButtons == null)
            return;

        /*
         * CharacterRuntimeData? ActivePresetIndex ?? ?? ??? ??? ??.
         * ??? ??? ?? ?? ??.
         */
        int activePresetIndex = -1;

        for (int i = 0; i < presetButtons.Length; i++)
        {
            if (presetButtons[i] == null)
                continue;

            presetButtons[i].interactable = enablePresetButtons;
            presetButtons[i].navigation = new Navigation { mode = Navigation.Mode.None };

            Image image = presetButtons[i].GetComponent<Image>();

            if (image != null)
                image.color = i == activePresetIndex ? presetSelectedColor : presetNormalColor;
        }
    }

    private void RefreshTabButtons()
    {
        SetButtonColor(previewButton, currentTab == SettingTab.Preview ? tabSelectedColor : tabNormalColor);
        SetButtonColor(skillButton, currentTab == SettingTab.Skill ? tabSelectedColor : tabNormalColor);
        SetButtonColor(runeButton, currentTab == SettingTab.Rune ? tabSelectedColor : tabNormalColor);

        // EventSystem ???? ???? ?? ? ??? ???? Glow? ??????.
        // CharBtn?? ???? ??? ? UI? ?? ????? ?? ?? Glow? ?????.
        SetTabButtonGlowSelected(previewButton, currentTab == SettingTab.Preview);
        SetTabButtonGlowSelected(skillButton, currentTab == SettingTab.Skill);
        SetTabButtonGlowSelected(runeButton, currentTab == SettingTab.Rune);

        RefreshTabButtonScaleEffects();
    }

    private static void SetTabButtonGlowSelected(Button button, bool selected)
    {
        if (button == null)
            return;

        SelectedButtonBorderGlow glow = button.GetComponent<SelectedButtonBorderGlow>();
        if (glow == null)
            glow = button.GetComponentInChildren<SelectedButtonBorderGlow>(true);

        if (glow != null)
            glow.SetSelected(selected);
    }

    private void InitTabButtonScaleEffects()
    {
        previewButtonScaleEffect = InitTabButtonScaleEffect(previewButton);
        skillButtonScaleEffect = InitTabButtonScaleEffect(skillButton);
        runeButtonScaleEffect = InitTabButtonScaleEffect(runeButton);

        RefreshTabButtonScaleEffects();
    }

    private CharacterSettingTabButtonScaleEffect InitTabButtonScaleEffect(Button button)
    {
        if (button == null)
            return null;

        CharacterSettingTabButtonScaleEffect effect = button.GetComponent<CharacterSettingTabButtonScaleEffect>();

        if (effect == null)
            effect = button.gameObject.AddComponent<CharacterSettingTabButtonScaleEffect>();

        effect.Setup(
            tabHoverScale,
            tabBreathMaxScale,
            tabSelectedScale,
            tabScaleInDuration,
            tabScaleOutDuration,
            tabBreathSpeed);

        return effect;
    }

    private void RefreshTabButtonScaleEffects()
    {
        if (previewButtonScaleEffect == null && previewButton != null)
            previewButtonScaleEffect = InitTabButtonScaleEffect(previewButton);

        if (skillButtonScaleEffect == null && skillButton != null)
            skillButtonScaleEffect = InitTabButtonScaleEffect(skillButton);

        if (runeButtonScaleEffect == null && runeButton != null)
            runeButtonScaleEffect = InitTabButtonScaleEffect(runeButton);

        if (previewButtonScaleEffect != null)
            previewButtonScaleEffect.SetSelected(currentTab == SettingTab.Preview);

        if (skillButtonScaleEffect != null)
            skillButtonScaleEffect.SetSelected(currentTab == SettingTab.Skill);

        if (runeButtonScaleEffect != null)
            runeButtonScaleEffect.SetSelected(currentTab == SettingTab.Rune);
    }

    private void ResetTabButtonScaleEffects()
    {
        if (previewButtonScaleEffect != null)
            previewButtonScaleEffect.ResetScaleImmediate();

        if (skillButtonScaleEffect != null)
            skillButtonScaleEffect.ResetScaleImmediate();

        if (runeButtonScaleEffect != null)
            runeButtonScaleEffect.ResetScaleImmediate();
    }

    private void BindAreaSlideTargetsIfNeeded()
    {
        if (skillArea != null)
        {
            if (skillAreaBackGround == null)
                skillAreaBackGround = FindDirectChildRectTransform(skillArea.transform, "BackGround");

            if (skillSettingPanelRect == null)
            {
                if (skillSettingPanelScript != null)
                    skillSettingPanelRect = skillSettingPanelScript.transform as RectTransform;
                else
                    skillSettingPanelRect = FindDirectChildRectTransform(skillArea.transform, "SkillSettingPanel");
            }
        }

        if (runeArea != null)
        {
            if (runeAreaBackGround == null)
                runeAreaBackGround = FindDirectChildRectTransform(runeArea.transform, "BackGround");

            if (runeSettingPanelRect == null)
            {
                if (runeSettingPanelScript != null)
                    runeSettingPanelRect = runeSettingPanelScript.transform as RectTransform;
                else
                    runeSettingPanelRect = FindDirectChildRectTransform(runeArea.transform, "RuneSettingPanel");
            }
        }
    }

    private RectTransform FindDirectChildRectTransform(Transform parent, string childName)
    {
        if (parent == null)
            return null;

        Transform child = parent.Find(childName);
        return child as RectTransform;
    }

    private void MoveSettingAreas(bool showSkillArea, bool showRuneArea)
    {
        ShowAllSettingAreasStatic();
    }

    private IEnumerator MoveSettingAreasRoutine(float skillTargetX, float runeTargetY)
    {
        Vector2 skillBackGroundStart = GetAnchoredPosition(skillAreaBackGround);
        Vector2 skillPanelStart = GetAnchoredPosition(skillSettingPanelRect);
        Vector2 runeBackGroundStart = GetAnchoredPosition(runeAreaBackGround);
        Vector2 runePanelStart = GetAnchoredPosition(runeSettingPanelRect);

        float duration = Mathf.Max(0.01f, areaMoveDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            SetAnchoredPositionX(skillAreaBackGround, Mathf.Lerp(skillBackGroundStart.x, skillTargetX, easedT));
            SetAnchoredPositionX(skillSettingPanelRect, Mathf.Lerp(skillPanelStart.x, skillTargetX, easedT));
            SetAnchoredPositionY(runeAreaBackGround, Mathf.Lerp(runeBackGroundStart.y, runeTargetY, easedT));
            SetAnchoredPositionY(runeSettingPanelRect, Mathf.Lerp(runePanelStart.y, runeTargetY, easedT));

            yield return null;
        }

        SetAnchoredPositionX(skillAreaBackGround, skillTargetX);
        SetAnchoredPositionX(skillSettingPanelRect, skillTargetX);
        SetAnchoredPositionY(runeAreaBackGround, runeTargetY);
        SetAnchoredPositionY(runeSettingPanelRect, runeTargetY);

        areaMoveCoroutine = null;
    }

    private Vector2 GetAnchoredPosition(RectTransform target)
    {
        return target != null ? target.anchoredPosition : Vector2.zero;
    }

    private void SetAnchoredPositionX(RectTransform target, float x)
    {
        if (target == null)
            return;

        Vector2 position = target.anchoredPosition;
        position.x = x;
        target.anchoredPosition = position;
    }

    private void SetAnchoredPositionY(RectTransform target, float y)
    {
        if (target == null)
            return;

        Vector2 position = target.anchoredPosition;
        position.y = y;
        target.anchoredPosition = position;
    }

    private static string FormatCharacterIntroduction(string introduction)
    {
        if (string.IsNullOrEmpty(introduction))
            return string.Empty;

        // GameData ???? ?? ????(" "), ??? ???(" ") ? ? ??? ? ????.
        // ??? ?? ???? ??? ??/?? ??? ?? ??? ?? ?????.
        int firstQuote = introduction.IndexOf('"');
        char closingQuote = '"';

        if (firstQuote < 0)
        {
            firstQuote = introduction.IndexOf('\"');
            closingQuote = '\"';
        }

        if (firstQuote < 0)
            return introduction;

        int secondQuote = introduction.IndexOf(closingQuote, firstQuote + 1);
        if (secondQuote < 0)
            return introduction;

        string beforeQuote = introduction.Substring(0, firstQuote);
        string quotedText = introduction.Substring(firstQuote, secondQuote - firstQuote + 1);
        string afterQuote = introduction.Substring(secondQuote + 1);

        // TMP ?? ?? ???? GameData ?? ???? ??? ?????
        // ??? ??? ?? ?? ??? <br> ??? ?????.
        quotedText = quotedText
            .Replace("\r\n", "<br>")
            .Replace("\r", "<br>")
            .Replace("\n", "<br>");

        return beforeQuote + "<align=\"center\">" + quotedText + "</align>" + afterQuote;
    }

    /// <summary>
    /// ? CharacterSettingPanel ????? Skill_Area ??? SkillSettingPanel? ?? ????.
    /// ????? ?? ??? ?? ??? ?? ??? ?? Skill_Area? ????? ?? ?????.
    /// </summary>
    private void BindSkillSettingPanelIfNeeded()
    {
        if (skillArea == null)
        {
            Transform skillAreaTransform = transform.Find("Skill_Area");
            if (skillAreaTransform != null)
                skillArea = skillAreaTransform.gameObject;
        }

        SkillSettingPanel currentPanel = null;

        if (skillArea != null)
            currentPanel = skillArea.GetComponent<SkillSettingPanel>();

        if (currentPanel == null)
        {
            SkillSettingPanel[] panels = GetComponentsInChildren<SkillSettingPanel>(true);
            if (panels != null && panels.Length > 0)
                currentPanel = panels[0];
        }

        if (currentPanel == null)
            return;

        skillSettingPanelScript = currentPanel;
        skillSettingPanelScript.SetSettingController(this);
    }

    private void RefreshCharacterProfilePrefab()
    {
        CharacterIconDatabase iconDatabase = DataManager.Instance?.CharacterIconDatabase;
        if (iconDatabase == null || string.IsNullOrWhiteSpace(currentCharacterId) ||
            !iconDatabase.TryGetProfilePrefab(currentCharacterId, out var prefab))
        {
            ClearCharacterProfilePrefab();
            return;
        }

        RectTransform parent = transform.Find("Profile_Area/Profile") as RectTransform;
        if (parent == null)
        {
            ClearCharacterProfilePrefab();
            Debug.LogWarning("[Setting] Profile_Area/Profile RectTransform not found.", this);
            return;
        }

        if (characterProfileInstance != null && currentProfilePrefab == prefab &&
            profileCharacterId == currentCharacterId && characterProfileRoot != null &&
            characterProfileRoot.parent == parent)
            return;

        ClearCharacterProfilePrefab();
        var root = new GameObject(prefab.name + " (Profile)", typeof(RectTransform), typeof(CanvasGroup));
        characterProfileRoot = root.GetComponent<RectTransform>();
        characterProfileRoot.SetParent(parent, false);
        characterProfileRoot.anchorMin = Vector2.zero;
        characterProfileRoot.anchorMax = Vector2.one;
        characterProfileRoot.pivot = parent.pivot;
        characterProfileRoot.offsetMin = Vector2.zero;
        characterProfileRoot.offsetMax = Vector2.zero;
        characterProfileRoot.localRotation = Quaternion.identity;
        characterProfileRoot.localScale = Vector3.one;
        Transform gradtion = parent.Find("Gradtion");
        if (gradtion != null)
            characterProfileRoot.SetSiblingIndex(gradtion.GetSiblingIndex());
        characterProfileFadeGroup = root.GetComponent<CanvasGroup>();
        characterProfileFadeGroup.interactable = false;
        characterProfileFadeGroup.blocksRaycasts = false;
        characterProfileFadeGroup.alpha = characterProfileFadeAlpha;

        currentProfilePrefab = prefab;
        profileCharacterId = currentCharacterId;
        if (prefab.GetComponentInChildren<SpriteRenderer>(true) != null ||
            prefab.GetComponentInChildren<MeshRenderer>(true) != null ||
            prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
        {
            var preview = root.AddComponent<SettingProfileRenderTexture>();
            characterProfileInstance = preview.Initialize(prefab, characterProfileRoot,
                profileSpriteUnitsToUI, profileRenderResolutionScale,
                profileRenderOffset, profileRendererIndex, profilePrefabPosition, profilePrefabScale);
            profilePrefabTransformRoot = preview.PrefabTransformRoot;
            profileVisual = preview.Visual;
            profilePrefabUsesRenderTexture = true;
        }
        else
        {
            var content = new GameObject("__ProfilePrefabTransform", typeof(RectTransform));
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.SetParent(characterProfileRoot, false);
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.pivot = characterProfileRoot.pivot;
            contentRect.offsetMin = contentRect.offsetMax = Vector2.zero;
            profilePrefabTransformRoot = contentRect;
            profilePrefabUsesRenderTexture = false;
            ApplyProfilePrefabTransform();
            characterProfileInstance = Instantiate(prefab, contentRect, false);
            foreach (var canvas in characterProfileInstance.GetComponentsInChildren<Canvas>(true))
                canvas.overrideSorting = false;
            characterProfileInstance.SetActive(true);
        }
    }

    private void ClearCharacterProfilePrefab()
    {
        if (characterProfileRoot != null)
        {
            characterProfileRoot.gameObject.SetActive(false);
            Destroy(characterProfileRoot.gameObject);
        }
        profilePrefabTransformRoot = null;
        profileVisual = null;
        profilePrefabUsesRenderTexture = false;
        characterProfileRoot = null;
        characterProfileFadeGroup = null;
        characterProfileInstance = null;
        currentProfilePrefab = null;
        profileCharacterId = null;
    }

    private void BindCharacterInfoTextIfNeeded()
    {
        // ???? ??? ?? CharacterSettingPanel ??? ??? ???? ??? ?????.
        if (characterInfoText != null && characterInfoText.transform.IsChildOf(transform))
            return;

        characterInfoText = null;

        // ?? ?? ??? ?? ??? InfoText???.
        // ?? ??? ?? ??? TMP? ??? ?? ?? ??? Setting ??? ??? ?????.
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text candidate = texts[i];
            if (candidate != null && candidate.name == "InfoText")
            {
                characterInfoText = candidate;
                return;
            }
        }

        // ? ?/??? ??? ??? ?????.
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text candidate = texts[i];
            if (candidate != null && candidate.name == "CharacterInfoText")
            {
                characterInfoText = candidate;
                return;
            }
        }
    }


    private void BindInfoAreaIfNeeded()
    {
        if (infoArea != null)
            return;

        RectTransform[] rectTransforms = transform.root.GetComponentsInChildren<RectTransform>(true);

        for (int i = 0; i < rectTransforms.Length; i++)
        {
            if (rectTransforms[i] != null && rectTransforms[i].name == "InfoArea")
            {
                infoArea = rectTransforms[i];
                return;
            }
        }
    }

    private void SetSharedInfoArea(bool clearText)
    {
        BindInfoAreaIfNeeded();

        if (infoArea != null)
            infoArea.gameObject.SetActive(true);

        if (InfoTooltip.Instance == null)
            return;

        if (infoArea != null)
            InfoTooltip.Instance.SetFixedRoot(infoArea);

        if (clearText)
            InfoTooltip.Instance.ClearFixedText();
    }

    private void ApplyEmptyInfoText(string title, string effect)
    {
        if (skillSettingPanelScript != null)
            skillSettingPanelScript.SetEmptyInfoText(title, effect);

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.SetEmptyInfoText(title, effect);
    }

    private void SetButtonColor(Button button, Color color)
    {
        if (button == null)
            return;

        Graphic targetGraphic = button.targetGraphic;

        if (targetGraphic == null)
            targetGraphic = button.GetComponent<Graphic>();

        if (targetGraphic != null)
            targetGraphic.color = color;
    }

    private void ShowWarning(string message)
    {
        if (warningUI == null)
            warningUI = FindFirstObjectByType<SettingWarningUI>(FindObjectsInactive.Include);

        if (warningUI != null)
            warningUI.Show(message);
        else
            Debug.LogWarning("[Setting] " + message);
    }
}

/// <summary>
/// ???/??/? ??? ?? ??? ?? ?? ??? Setting? ????.
/// Button? ?? OnClick ? UIPanelButton ??? ??? ???? ???.
/// </summary>
public sealed class SettingTabPointerSoundRelay : MonoBehaviour, IPointerDownHandler
{
    private Setting owner;
    private int targetTabValue;

    public void Setup(Setting setting, int tabValue)
    {
        owner = setting;
        targetTabValue = tabValue;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        owner?.HandleTabButtonPointerDown(targetTabValue);
    }
}


// Renders actual skinned sprite geometry rather than copying undeformed sprites.
public sealed class SettingProfileRenderTexture : MonoBehaviour
{
    private GameObject stage;
    private Camera previewCamera;
    private RenderTexture texture;
    private RawImage image;
    private RectTransform root;
    private float unitsToUI;
    private float resolutionScale;
    private Vector2 offset;
    private Vector3 origin;
    private Vector2 referenceFrameSize;

    public Transform PrefabTransformRoot { get; private set; }
    internal RawImage Visual => image;

    public GameObject Initialize(GameObject prefab, RectTransform target,
        float units, float resolution, Vector2 renderOffset, int rendererIndex,
        Vector3 prefabPosition, Vector3 prefabScale, int stageIndex = 0,
        bool unscaledAnimation = false, Vector2 referenceFrameSize = default, bool useTargetAsVisual = false)
    {
        root = target;
        unitsToUI = Mathf.Max(0.01f, units);
        resolutionScale = Mathf.Max(0.25f, resolution);
        offset = renderOffset;
        this.referenceFrameSize = referenceFrameSize;
        stage = new GameObject("__ProfileRenderStage");
        stage.SetActive(false);
        origin = new Vector3(10000f + stageIndex * 256f, 10000f, 0f);
        stage.transform.position = origin;
        var content = new GameObject("__ProfilePrefabTransform");
        PrefabTransformRoot = content.transform;
        PrefabTransformRoot.SetParent(stage.transform, false);
        PrefabTransformRoot.localPosition = prefabPosition;
        PrefabTransformRoot.localScale = prefabScale;
        var instance = Instantiate(prefab, PrefabTransformRoot, false);
        foreach (var child in instance.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = 0; // Default GameObject Layer
        foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (unscaledAnimation)
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            renderer.forceRenderingOff = false;
        ConfigureDefaultSorting(instance);
        instance.SetActive(true);

        var cameraObject = new GameObject("ProfileCamera", typeof(Camera));
        cameraObject.transform.SetParent(stage.transform, false);
        previewCamera = cameraObject.GetComponent<Camera>();
        previewCamera.orthographic = true;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = Color.clear;
        previewCamera.cullingMask = 1 << 0; // Default GameObject Layer
        previewCamera.nearClipPlane = 0.01f;
        previewCamera.farClipPlane = 200f;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.useOcclusionCulling = false;
        previewCamera.depth = -100f;
        var cameraData = previewCamera.GetUniversalAdditionalCameraData();
        cameraData.SetRenderer(rendererIndex);
        cameraData.renderPostProcessing = false;

        if (useTargetAsVisual)
        {
            image = root.GetComponent<RawImage>();
            if (image == null) image = root.gameObject.AddComponent<RawImage>();
        }
        else
        {
            var visual = new GameObject("__ProfileCanvasVisuals", typeof(RectTransform), typeof(RawImage));
            visual.transform.SetParent(root, false);
            image = visual.GetComponent<RawImage>();
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }
        image.raycastTarget = false;
        stage.SetActive(isActiveAndEnabled);
        UpdateTarget();
        return instance;
    }

    private void ConfigureDefaultSorting(GameObject instance)
    {
        int sortingId = SortingLayer.NameToID("Default");
        // Preserve the relative ordering of the original sorting layers and orders.
        var renderers = instance.GetComponentsInChildren<SpriteRenderer>(true);
        var groups = instance.GetComponentsInChildren<SortingGroup>(true);
        var keys = new SortedSet<long>();
        foreach (var r in renderers) keys.Add(SortKey(r.sortingLayerID, r.sortingOrder));
        foreach (var g in groups) keys.Add(SortKey(g.sortingLayerID, g.sortingOrder));
        var orders = new Dictionary<long, int>();
        int order = -keys.Count / 2;
        foreach (long key in keys) orders[key] = order++;
        foreach (var r in renderers)
        {
            r.sortingOrder = orders[SortKey(r.sortingLayerID, r.sortingOrder)];
            r.sortingLayerID = sortingId;
        }
        foreach (var g in groups)
        {
            g.sortingOrder = orders[SortKey(g.sortingLayerID, g.sortingOrder)];
            g.sortingLayerID = sortingId;
        }
    }

    private static long SortKey(int layerId, int order)
    {
        return ((long)SortingLayer.GetLayerValueFromID(layerId) << 32) + order;
    }

    private void LateUpdate() => UpdateTarget();

    private void UpdateTarget()
    {
        if (root == null || previewCamera == null || image == null)
            return;
        float w = Mathf.Max(1f, root.rect.width);
        float h = Mathf.Max(1f, root.rect.height);
        int width = Mathf.Clamp(Mathf.CeilToInt(w * resolutionScale), 1, 4096);
        int height = Mathf.Clamp(Mathf.CeilToInt(h * resolutionScale), 1, 4096);
        if (texture == null || texture.width != width || texture.height != height)
        {
            ReleaseTexture();
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            texture.name = "CharacterProfileRT";
            texture.Create();
            previewCamera.targetTexture = texture;
            image.texture = texture;
        }
        previewCamera.aspect = w / h;
        float displayUnits = unitsToUI;
        if (referenceFrameSize.x > 0f && referenceFrameSize.y > 0f)
            displayUnits *= Mathf.Min(w / referenceFrameSize.x, h / referenceFrameSize.y);

        previewCamera.orthographicSize = h / (2f * displayUnits);
        Vector2 center = new Vector2((0.5f - root.pivot.x) * w,
            (0.5f - root.pivot.y) * h) / displayUnits + offset;
        previewCamera.transform.position = origin + new Vector3(center.x, center.y, -20f);
        previewCamera.transform.rotation = Quaternion.identity;
    }

    private void OnEnable()
    {
        if (stage != null) stage.SetActive(true);
    }
    private void OnDisable()
    {
        if (stage != null) stage.SetActive(false);
    }
    private void ReleaseTexture()
    {
        if (previewCamera != null) previewCamera.targetTexture = null;
        if (image != null) image.texture = null;
        if (texture == null) return;
        texture.Release();
        Destroy(texture);
        texture = null;
    }
    private void OnDestroy()
    {
        ReleaseTexture();
        if (stage != null)
        {
            stage.SetActive(false);
            Destroy(stage);
        }
    }
}
