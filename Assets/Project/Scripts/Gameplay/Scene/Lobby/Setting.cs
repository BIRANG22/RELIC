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
    [SerializeField] private TMP_Text characterExpText;

    [Header("Character Level Number Change Effect")]
    [Tooltip("레벨/경험치 수치가 변할 때 이전 값에서 새 값까지 숫자가 변화하는 시간입니다.")]
    [SerializeField, Min(0f)] private float levelNumberChangeDuration = 0.2f;

    [Header("Test Level Settings")]
    [SerializeField] private int testExpPerLevel = 1000;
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
    [Tooltip("스킬 영역에서 함께 이동할 BackGround입니다. 비어 있으면 자동으로 찾습니다.")]
    [SerializeField, HideInInspector] private RectTransform skillAreaBackGround;
    [Tooltip("스킬 영역에서 함께 이동할 SkillSettingPanel입니다. 비어 있으면 자동으로 찾습니다.")]
    [SerializeField, HideInInspector] private RectTransform skillSettingPanelRect;
    [Tooltip("룬 영역에서 함께 이동할 BackGround입니다. 비어 있으면 자동으로 찾습니다.")]
    [SerializeField, HideInInspector] private RectTransform runeAreaBackGround;
    [Tooltip("룬 영역에서 함께 이동할 RuneSettingPanel입니다. 비어 있으면 자동으로 찾습니다.")]
    [SerializeField, HideInInspector] private RectTransform runeSettingPanelRect;
    [Tooltip("영역이 목표 위치까지 이동하는 시간입니다.")]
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
    private Coroutine pendingPartyOpenCoroutine;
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

        // 탭 전환 중에도 오브젝트가 꺼지지 않도록 두 영역은 항상 활성화한다.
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
        InitTestLevelHoldButtons();
    }

    /// <summary>
    /// A/D 입력이 탭 버튼 사이의 Unity UI 자동 네비게이션으로 처리되지 않도록 한다.
    /// 탭 전환은 Tab 키와 직접 클릭으로만 처리한다.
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

        // 현재 탭 색상은 Setting에서 직접 관리한다.
        // EventSystem 선택 상태가 CharacterSelect로 이동해도 탭 색상이 깜빡이지 않도록
        // Button의 Color Tint 전환이 Target Graphic 색상을 덮어쓰지 않게 한다.
        button.transition = Selectable.Transition.None;
    }

    private void OnEnable()
    {
        BindSkillSettingPanelIfNeeded();
        BindCharacterInfoTextIfNeeded();
        ProtectDynamicCharacterInfoText();
        PrepareCharacterSettingFade();
        ProtectDynamicCharacterName();

        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleChanged;

        ClaimSharedBackground();
        LobbyPositionSharedModalBackground.RestoreAfterReadyPanel();
        LobbyEquipPanelUI.TryCloseOpenReadyPanel();

        PlayCharacterSettingFadeIn();

        if (pendingPartyIndex < 0)
            return;

        if (pendingPartyOpenCoroutine != null)
            StopCoroutine(pendingPartyOpenCoroutine);

        pendingPartyOpenCoroutine = StartCoroutine(OpenPendingPartySettingRoutine());
    }

    private IEnumerator OpenPendingPartySettingRoutine()
    {
        // 패널이 활성화된 첫 프레임의 Start/초기화가 끝난 뒤 선택 캐릭터를 적용합니다.
        yield return null;

        int partyIndex = pendingPartyIndex;
        pendingPartyIndex = -1;
        pendingPartyOpenCoroutine = null;

        if (partyIndex >= 0)
            OpenPartySetting(partyIndex);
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
    /// 외부 키보드 입력 컨트롤러에서 호출한다.
    /// 프리뷰 → 룬 → 스킬 → 프리뷰 순서로 한 단계만 전환하며,
    /// 버튼 클릭과 같은 등장/퇴장 효과음을 재생한다.
    /// </summary>
    public void CycleTabByKeyboard()
    {
        // CharacterSettingPanel의 탭 전환 버튼은 제거되었습니다.
        // 스킬/파편 영역은 한 화면에서 항상 고정 표시합니다.
        ShowAllSettingAreasStatic();
    }

    private void OnDisable()
    {
        ResetGamepadEffects();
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
        PlayCharacterSettingFadeIn();
    }

    private void ClaimSharedBackground()
    {
        LobbyPositionModalInputBlocker.Block(this);
        LobbyPositionSharedModalBackground.ShowForPanel(gameObject, this, CloseFromSharedBackground);
    }

    private void CloseFromSharedBackground()
    {
        // BackgroundPanel과 시각적으로 자연스럽게 이어지도록 CharacterSettingPanel도
        // 페이드 아웃을 끝낸 뒤 비활성화합니다.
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
    /// CharacterSettingPanel 루트 자체는 페이드하지 않고, Gradtion으로 이어지는 경로의
    /// 형제 가지들만 CanvasGroup으로 묶습니다. 이렇게 하면 Gradtion은 처음부터 그대로
    /// 보이고 나머지 UI만 부드럽게 나타나고 사라집니다.
    /// </summary>
    private void BuildCharacterSettingFadeTargets()
    {
        BindProfileGradtionIfNeeded();
        characterSettingFadeTargets.Clear();

        if (profileGradtionTransform == null)
        {
            AddCharacterSettingFadeTarget(transform);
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
        if (target == null)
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

        // 루트 CanvasGroup은 입력 차단에만 사용합니다. 알파를 변경하면 Gradtion도 같이 페이드됩니다.
        characterSettingCanvasGroup.alpha = 1f;
        characterSettingCanvasGroup.interactable = false;
        characterSettingCanvasGroup.blocksRaycasts = false;
        SetCharacterProfileFadeAlpha(0f);

        for (int i = 0; i < characterSettingFadeTargets.Count; i++)
        {
            if (characterSettingFadeTargets[i] != null)
                characterSettingFadeTargets[i].alpha = 0f;
        }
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
    /// CharacterSettingPanel/InfoText는 현재 선택 캐릭터에 따라 런타임에서 직접 갱신됩니다.
    /// 정적 로컬라이징 컴포넌트가 패널 전환 직후 이전 문구를 다시 덮어쓰지 못하게 보호합니다.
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
        // 기존 Button OnClick과 UIPanelButton의 클릭 효과음 연결은 건드리지 않는다.
        // 실제 마우스 클릭의 PointerDown 시점에서만 탭 전환 효과음을 먼저 재생한다.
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

    internal bool ShowingGamepadEffects { get; private set; }

    internal void ResetGamepadEffects() => ShowingGamepadEffects = false;

    internal void ToggleGamepadEffects(GameObject selection)
    {
        ShowingGamepadEffects = !ShowingGamepadEffects;
        if (ShowingGamepadEffects)
        {
            RefreshGamepadEffectTooltip(selection);
            return;
        }

        skillSettingPanelScript?.HideSkillTooltip(null);
        runeSettingPanelScript?.HideRuneTooltip();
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
        // 캐릭터를 전환할 때 이전 캐릭터의 스킬/룬 상태를 다시 저장하지 않는다.
        // 각 패널에서 변경한 내용은 기존 저장 시점에 처리한다.

        // CharacterSettingPanel에 들어올 때마다 항상 프리뷰 탭부터 표시한다.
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
    /// CharacterSettingPanel이 아직 비활성 상태면 슬롯 선택을 예약하고,
    /// 패널 활성화/초기화가 끝난 다음 해당 캐릭터를 엽니다.
    /// </summary>
    public void OpenPartySettingWhenActive(int partyIndex)
    {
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
            // 빈 슬롯이면 현재 파티에 아직 편성되지 않은 캐릭터 중
            // CharacterSelect에서 가장 앞에 있는 사용 가능한 캐릭터를 보여준다.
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
            // 외부의 Character1~3 슬롯에서 설정 화면을 연 경우에도
            // CharacterSelect의 CharBtn 선택 상태를 실제 파티 캐릭터와 맞춘다.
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
        if (currentRuntimeData == null)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        SaveBeforeBattle();

        /*
         * 여기서 실제 프리셋 변경 로직을 처리하면 됨.
         * 예:
         * currentRuntimeData.ActivePresetIndex = presetIndex;
         *
         * 단, CharacterRuntimeData에 ActivePresetIndex가 아직 없다면
         * 해당 필드를 추가해야 함.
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
    /// 사용자가 프리뷰/스킬/룬 버튼을 직접 눌렀을 때만 탭 이동 효과음을 재생한다.
    /// 초기화나 다른 스크립트에서 Show...Setting()을 호출하는 경우에는 재생하지 않는다.
    /// </summary>
    private void PlayUserTabTransitionSound(SettingTab targetTab)
    {
        SettingTab previousTab = currentTab;

        if (previousTab == targetTab)
            return;

        if (targetTab == SettingTab.Preview)
        {
            // 숨겨져 있던 스킬 또는 룬 영역이 다시 등장한다.
            PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaAppear);
            return;
        }

        if (previousTab == SettingTab.Preview)
        {
            // 프리뷰에서 스킬 또는 룬 탭으로 이동하면 한 영역이 나간다.
            PlayTabTransitionSound(AudioIds.Sfx.CharacterSettingAreaExit);
            return;
        }

        // 스킬과 룬 사이를 전환하면 기존 영역은 나가고 새 영역은 등장한다.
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
        currentPartyIndex = -1;

        // 캐릭터 정보가 없는 잠금 버튼을 선택해도 빈칸으로 보이지 않도록
        // 기본 안내 문구와 0 수치를 표시한다.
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

        if (characterLevelText != null)
            characterLevelText.text = "LV.1";

        if (characterExpText != null)
            characterExpText.text = "EXP 0";

        if (skillSettingPanelScript != null)
            skillSettingPanelScript.ClearForEmptyCharacter();

        if (runeSettingPanelScript != null)
            runeSettingPanelScript.ClearForEmptyCharacter();

        if (InfoTooltip.Instance != null)
            InfoTooltip.Instance.ClearFixedText();

        RefreshPresetButtons();
    }

    private void RefreshCharacterLevelInfo()
    {
        if (currentRuntimeData == null)
            return;

        int targetLevel = Mathf.Max(1, currentRuntimeData.Level);
        int targetExp = Mathf.Max(0, currentRuntimeData.Exp);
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
        int startLevel = displayedLevel;
        int startExp = displayedExp;
        int safeTargetLevel = Mathf.Max(1, targetLevel);
        int safeTargetExp = Mathf.Max(0, targetExp);

        float elapsed = 0f;
        while (elapsed < levelNumberChangeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / levelNumberChangeDuration);

            displayedLevel = Mathf.RoundToInt(Mathf.Lerp(startLevel, safeTargetLevel, progress));
            displayedExp = Mathf.RoundToInt(Mathf.Lerp(startExp, safeTargetExp, progress));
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

        if (characterExpText != null)
            characterExpText.text = "EXP " + Mathf.Max(0, displayedExp);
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
        int safeExpPerLevel = Mathf.Max(0, testExpPerLevel);
        currentRuntimeData.Level = safeLevel;
        currentRuntimeData.Exp = (safeLevel - 1) * safeExpPerLevel;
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
         * CharacterRuntimeData에 ActivePresetIndex 같은 값이 있다면 여기서 사용.
         * 지금은 임시로 선택 없음 처리.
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

        // EventSystem 포커스와 무관하게 실제 탭 상태를 기준으로 Glow를 동기화합니다.
        // CharBtn으로 캐릭터를 변경해 탭 UI가 다시 갱신되어도 현재 탭의 Glow가 유지됩니다.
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

        // GameData 소개문은 일반 큰따옴표(" "), 스마트 따옴표(“ ”) 둘 다 사용할 수 있습니다.
        // 따옴표 안에 줄바꿈이 있어도 시작/종료 따옴표 사이 전체를 중앙 정렬합니다.
        int firstQuote = introduction.IndexOf('“');
        char closingQuote = '”';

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

        // TMP 정렬 태그 안에서도 GameData 셀의 줄바꿈이 확실히 유지되도록
        // 인용문 내부의 실제 개행 문자를 <br> 태그로 변환합니다.
        quotedText = quotedText
            .Replace("\r\n", "<br>")
            .Replace("\r", "<br>")
            .Replace("\n", "<br>");

        return beforeQuote + "<align=\"center\">" + quotedText + "</align>" + afterQuote;
    }

    /// <summary>
    /// 새 CharacterSettingPanel 구조에서는 Skill_Area 자체에 SkillSettingPanel이 붙어 있습니다.
    /// 인스펙터에 예전 참조가 남아 있거나 비어 있어도 현재 Skill_Area의 컴포넌트를 우선 연결합니다.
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
        profilePrefabUsesRenderTexture = false;
        characterProfileRoot = null;
        characterProfileFadeGroup = null;
        characterProfileInstance = null;
        currentProfilePrefab = null;
        profileCharacterId = null;
    }

    private void BindCharacterInfoTextIfNeeded()
    {
        // 인스펙터 참조가 현재 CharacterSettingPanel 내부의 유효한 텍스트면 그대로 사용합니다.
        if (characterInfoText != null && characterInfoText.transform.IsChildOf(transform))
            return;

        characterInfoText = null;

        // 현재 계층 구조의 실제 이름은 InfoText입니다.
        // 다른 패널에 같은 이름의 TMP가 있어도 잘못 잡지 않도록 Setting 자신의 자식만 검색합니다.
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

        // 구 씬/프리팹 호환용 이름도 유지합니다.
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
/// 프리뷰/스킬/룬 버튼의 실제 마우스 클릭 시작 시점만 Setting에 전달한다.
/// Button의 기존 OnClick 및 UIPanelButton 효과음 연결은 변경하지 않는다.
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
    private Bounds? portraitBounds;

    public Transform PrefabTransformRoot { get; private set; }

    public GameObject Initialize(GameObject prefab, RectTransform target,
        float units, float resolution, Vector2 renderOffset, int rendererIndex,
        Vector3 prefabPosition, Vector3 prefabScale, int stageIndex = 0,
        bool unscaledAnimation = false, bool fitToPortrait = false)
    {
        root = target;
        unitsToUI = Mathf.Max(0.01f, units);
        resolutionScale = Mathf.Max(0.25f, resolution);
        offset = renderOffset;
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

        var visual = new GameObject("__ProfileCanvasVisuals", typeof(RectTransform), typeof(RawImage));
        visual.transform.SetParent(root, false);
        image = visual.GetComponent<RawImage>();
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        stage.SetActive(isActiveAndEnabled);
        if (fitToPortrait)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled)
                    continue;

                Bounds bounds = portraitBounds ?? renderer.bounds;
                bounds.Encapsulate(renderer.bounds);
                portraitBounds = bounds;
            }
        }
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
        previewCamera.orthographicSize = h / (2f * unitsToUI);
        Vector2 center = new Vector2((0.5f - root.pivot.x) * w,
            (0.5f - root.pivot.y) * h) / unitsToUI + offset;
        if (portraitBounds is Bounds bounds)
        {
            previewCamera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / previewCamera.aspect, 0.01f) * 1.08f;
            center = (Vector2)(bounds.center - origin) + offset;
        }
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
