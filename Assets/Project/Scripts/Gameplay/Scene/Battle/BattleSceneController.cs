using System;
using System.Collections;
using Object = UnityEngine.Object;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Localization.Components;
using TMPro;
using Relic.Gameplay.Data;

public class BattleSceneController : MonoBehaviour
{
    private const string SharedPartyPresentationRootObjectName = "AllyRoot";

    public static bool IsBattleRoomIntroPlaying { get; private set; }
    public static event Action BattleRoomIntroStarted;
    public static event Action<string, string, bool> BattleRoomSelected;
    public static event Action BattleRoomIntroCompleted;
    [Header("Panels")]
    [SerializeField] private BattleMapPanel battleMapPanel;
    [SerializeField] private BattleRoomMapSelectionPresenter mapSelectionPresenter;
    [SerializeField] private GameObject erosionSelect;
    [SerializeField] private GameObject erosionPanel;
    [SerializeField] private GameObject explorationResultPanel;
    [SerializeField] private Transform erosionSlotContent;
    [SerializeField] private GameObject erosionSlotPrefab;

    private readonly List<GameObject> battleErosionSlotInstances = new();

    [Header("Battle Scene Transition")]
    [SerializeField] private BattleDiagonalSceneTransition battleTransition;
    [SerializeField] private BattleRoomPartyTransitionPresenter sharedPartyTransitionPresenter;

    [Header("Battle Map Intro Text")]
    [SerializeField] private BattleMapIntroText battleMapIntroText;
    [SerializeField] private bool playMapIntroOnStart = true;
    [SerializeField] private bool playBattleRoomIntroFromSceneController = false;

    [Header("Stage Entry Position Panel")]
    [SerializeField] private GameObject positionPanel;
    [SerializeField] private CanvasGroup positionPanelCanvasGroup;
    [SerializeField] private TMP_Text positionStageText;
    [SerializeField] private TMP_Text positionNameText;
    [SerializeField] private float positionPanelHoldDuration = 1.2f;
    [SerializeField] private float positionPanelFadeDuration = 0.35f;

    [Header("Initial Tutorial Party Entry")]
    [Min(0f)][SerializeField] private float initialTutorialPartyEntryDelay = 1.0f;

    [Header("Back2 Name")]
    [SerializeField] private TMP_Text back2NameText;

    [Header("Auto Return To Map")]
    [SerializeField] private bool autoDetectReturnToMap = true;
    [SerializeField] private Transform roomRoot;

    [Header("Shared Room Presentation")]
    [SerializeField] private GameObject sharedRoomRoot;
    [SerializeField] private StageBackgroundController sharedBackgroundController;
    [SerializeField] private MapVisualController sharedMapVisualController;
    [SerializeField] private GameObject sharedPartyPresentationRoot;
    [SerializeField] private MapRoomController sharedRoomPresentationController;
    private bool sharedPartyEntryPrepared;

    [Header("Runtime Default")]
    [SerializeField] private string defaultChapterId = "Chapter1";
    [SerializeField] private string defaultStage = "Stage1";

    [Header("Rooms")]
    [SerializeField] private GameObject battleRoom;
    [SerializeField] private GameObject eventRoom;
    [SerializeField] private GameObject restRoom;

    [Header("Tutorial Mode UI")]
    [SerializeField] private GameObject tutorialMode;
    [SerializeField] private Button tutorialSkipButton;
    [SerializeField] private TMP_Text tutorialSkipButtonText;

    [Header("Tutorial Entry Guide")]
    [SerializeField] private TutorialPanelController tutorialPanelPrefab;
    [SerializeField] private Transform tutorialPanelParent;

    [Header("New Tutorial Guide (after four dialogues)")]
    [SerializeField] private TutorialGuideController tutorialGuidePrefab;
    [SerializeField] private Transform tutorialGuideParent;

    private bool isTutorialSkipProcessing;

    [Header("Room Change Auto Close")]
    [SerializeField] private bool closeInventoryAndBagOnRoomActiveChange = true;
    [SerializeField] private string[] bagPanelObjectNames = { "BattleBagPanel", "BagPanel", "BagPanelUI" };
    [SerializeField] private float bagClosedX = 1100f;

    private MapRuntimeStore mapRuntimeStore;
    private MapRuntimeData mapRuntime;
    private bool isChangingRoom;
    internal bool IsRoomTransitionCoverPlaying => battleTransition != null && battleTransition.IsPlaying;
    private bool isOpeningMapFromController;
    private bool keepingRoomPresentation;
    private bool keepingBattleActors;
    private GameObject hiddenBattleHud;
    private bool isStarted;
    private bool wasAnyRoomActiveLastFrame;
    private GameObject lastActiveRoomLastFrame;

    private bool isAutoReturningToMap;
    private bool isRestoringExternallyDisabledRoom;
    private GameObject autoReturnRoomToKeepVisible;
    private string pendingRoomIntroMessage;
    private bool hasRoomPanelAutoCloseState;
    private bool lastAnyRoomActiveForPanelAutoClose;
    private GameObject lastActiveRoomForPanelAutoClose;
    private int lastNetworkAppliedNodeIndex = int.MinValue;
    private bool lastNetworkAppliedNodeCleared;
    private bool forceNextBattleRoomLoad;
    private bool pendingBattleRoomUsesBossIntro;
    private bool preserveBossIntroCameraPoseOnFinalize;
    private readonly BattleRoomIntroLoadGate battleRoomIntroLoadGate = new();
    private Coroutine deferredBossIntroRoutine;
    private Coroutine activeBossSpawnPresentationRoutine;
    private TimedObjectRevealSequence activeBossRevealSequence;
    private bool deferBattlePartyEntryUntilUncover;

    private BossCinematicUiRaycastBlocker bossCinematicUiBlocker;

    internal const float HiddenPanelY = -750f;
    internal const float VisiblePanelY = -375f;
    [SerializeField] private RectTransform panelBackground;
    [Tooltip("MainPanel/Background/Gear. 현재 패널 아이콘만 켜고 배경이 올라오는 만큼 기어를 회전합니다.")]
    [SerializeField] private PanelBackgroundGearIcon panelBackgroundGearIcon;
    [Tooltip("켜면 지도/휴식/보상 가방 패널이 아래에서 올라오는 연출 없이 항상 올라온 위치에 있습니다.")]
    [SerializeField] private bool keepRoomPanelsRaised = true;
    private float lastPanelBackgroundY = VisiblePanelY;
    private BattleRewardSkillPanelUI cachedRewardSkillPanel;
    private BattleRewardPanelUI cachedRewardPanel;
    private bool rewardPanelsSearched;
    private RectTransform panelGearSection;
    private PanelBackgroundGearIcon.PanelKind panelGearKind = PanelBackgroundGearIcon.PanelKind.None;
    private BattleCharacterPanelUI mainPanel;
    private BattleTimelineBarUI sharedTimelineBar;
    private Coroutine sectionEntrance;
    [SerializeField] private GameObject battleSection;
    [SerializeField] private GameObject battleLogRoot;
    [SerializeField] private GameObject shopSection;
    [SerializeField] private GameObject characterHud;

    internal bool IsRoomChangePending => isChangingRoom;

    private void Awake()
    {
        if (panelBackground != null)
            mainPanel = panelBackground.GetComponentInParent<BattleCharacterPanelUI>(true);
        if (mainPanel != null)
        {
            sharedTimelineBar = mainPanel.GetComponentInChildren<BattleTimelineBarUI>(true);
            SetCombatControlsVisible(false);
        }
        bossCinematicUiBlocker = gameObject.AddComponent<BossCinematicUiRaycastBlocker>();
        bossCinematicUiBlocker.BattleLogRoot = battleLogRoot;
        HideSharedNextButtonOnSceneStart();
        AutoFindRoomRootIfNeeded();
        AutoFindSharedRoomPresentationIfNeeded();
        AutoFindBattleMapIntroTextIfNeeded();
        battleMapPanel?.Close();
        InstallMapPanelAutoReturnWatcher();
        AutoFindErosionSelectIfNeeded();
        AutoFindBack2NameIfNeeded();
        PrepareBack2NameForDynamicUse();
        AutoFindTutorialModeUIIfNeeded();
        BindTutorialSkipButton();
        InstallErosionLevelList();
        InstallErosionSelectClickHandler();

        if (mapSelectionPresenter == null)
            mapSelectionPresenter = GetComponent<BattleRoomMapSelectionPresenter>();

        if (mapSelectionPresenter == null)
            mapSelectionPresenter = gameObject.AddComponent<BattleRoomMapSelectionPresenter>();
    }

    private void OnDestroy()
    {
        BattleBossCinematicInputGate.SetIntro(false);
        if (tutorialSkipButton != null)
            tutorialSkipButton.onClick.RemoveListener(OnTutorialSkipButtonClicked);
    }

    private void Update()
    {
        BattleRuntimeData runtime = DataManager.Instance?.BattleRuntimeStore?.Get();
        RefreshTutorialSkipButtonVisibility(runtime?.IsTutorialBattle == true);
        if (runtime == null)
            return;

        bool paused = Time.timeScale <= 0.0001f;
        bool settingsOpen = UIManager.Instance != null && UIManager.Instance.IsOptionPanelOpen;
        bool resultOpen = explorationResultPanel != null && explorationResultPanel.activeInHierarchy;
        runtime.ExplorationElapsedSeconds = BattleExplorationElapsedTime.Advance(
            runtime.ExplorationElapsedSeconds,
            Time.unscaledDeltaTime,
            paused,
            settingsOpen,
            resultOpen);
    }

    // Hide the focus artwork before TutorialMode is ever shown. The focus runner
    // is created after the opening dialogues, which is too late for scene entry.
    private bool initialFocusFrameHidden;

    private void AutoFindTutorialModeUIIfNeeded()
    {
        if (tutorialMode == null)
        {
            Transform found = FindSceneTransformByName("TutorialMode");
            if (found != null)
                tutorialMode = found.gameObject;
        }

        if (!initialFocusFrameHidden && tutorialMode != null)
        {
            Transform frame = FindChildRecursive(tutorialMode.transform, "HighlightFrame");
            if (frame != null)
            {
                frame.gameObject.SetActive(false);
                initialFocusFrameHidden = true;
            }
        }

        if (tutorialSkipButton == null && tutorialMode != null)
        {
            Transform skipTransform = FindChildRecursive(tutorialMode.transform, "SkipButton");
            if (skipTransform != null)
                tutorialSkipButton = skipTransform.GetComponent<Button>();
        }

        if (tutorialSkipButtonText == null && tutorialSkipButton != null)
            tutorialSkipButtonText = tutorialSkipButton.GetComponentInChildren<TMP_Text>(true);

        if (tutorialMode != null && tutorialMode.GetComponent<BattleFirstTutorialController>() == null)
            tutorialMode.AddComponent<BattleFirstTutorialController>();

        ConfigureTutorialSkipButtonLocalization();
    }

    private void ConfigureTutorialSkipButtonLocalization()
    {
        if (tutorialSkipButtonText == null)
            return;

        LocalizedTMPText localizer = tutorialSkipButtonText.GetComponent<LocalizedTMPText>();
        if (localizer == null)
            localizer = tutorialSkipButtonText.gameObject.AddComponent<LocalizedTMPText>();

        localizer.Configure(
            "ui.battle.text_tmp.baa7e6d7",
            "튜토리얼 스킵",
            false);
    }

    private void BindTutorialSkipButton()
    {
        AutoFindTutorialModeUIIfNeeded();

        if (tutorialSkipButton == null)
            return;

        tutorialSkipButton.onClick.RemoveListener(OnTutorialSkipButtonClicked);
        tutorialSkipButton.onClick.AddListener(OnTutorialSkipButtonClicked);
    }

    private void RefreshTutorialModeUI()
    {
        AutoFindTutorialModeUIIfNeeded();

        bool isTutorialBattle =
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true;

        if (tutorialMode != null)
            tutorialMode.SetActive(isTutorialBattle);

        RefreshTutorialSkipButtonVisibility(isTutorialBattle);
    }

    private void RefreshTutorialSkipButtonVisibility(bool isTutorialBattle)
    {
        if (tutorialSkipButton == null)
            return;

        // 튜토리얼 진행 중에는 방 이동이나 대화창 전환에도 스킵 버튼을 유지합니다.
        if (isTutorialBattle && tutorialMode != null && !tutorialMode.activeSelf)
            tutorialMode.SetActive(true);

        if (tutorialSkipButton.gameObject.activeSelf != isTutorialBattle)
            tutorialSkipButton.gameObject.SetActive(isTutorialBattle);

        tutorialSkipButton.interactable = isTutorialBattle && !isTutorialSkipProcessing;
    }

    private void OnTutorialSkipButtonClicked()
    {
        if (isTutorialSkipProcessing)
            return;

        bool isTutorialBattle =
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true;
        if (!isTutorialBattle)
            return;

        if (UIManager.Instance == null)
        {
            Debug.LogWarning("[BattleSceneController] 튜토리얼 스킵 확인창을 표시할 UIManager를 찾을 수 없습니다.", this);
            return;
        }

        if (UIManager.Instance.IsConfirmDialogOpen)
            return;

        UIManager.Instance.ShowConfirmDialog(
            GameLocalization.Get(
                "tutorial.skip.confirm",
                "튜토리얼을 건너뛰시겠습니까?"),
            ConfirmSkipTutorial,
            CancelSkipTutorial);
    }

    private async void ConfirmSkipTutorial()
    {
        if (isTutorialSkipProcessing)
            return;

        isTutorialSkipProcessing = true;
        UIManager.Instance?.HideConfirmDialog();

        if (tutorialSkipButton != null)
            tutorialSkipButton.interactable = false;

        // 스킵 처리로 런타임/파티 데이터가 바뀌기 전에 먼저 화면을 완전히 가립니다.
        // 그래야 전투 캐릭터가 로비용 데이터로 갱신되는 과정이 플레이어에게 노출되지 않습니다.
        CanvasMaterialSceneTransition sceneTransition = CanvasMaterialSceneTransition.Instance;
        if (sceneTransition == null)
        {
            sceneTransition = Object.FindFirstObjectByType<CanvasMaterialSceneTransition>(
                FindObjectsInactive.Include);
        }

        if (sceneTransition != null)
        {
            while (sceneTransition.IsPlaying)
                await Task.Yield();

            await sceneTransition.PlayCloseAsync();

            // 다음 Lobby 로드는 이미 닫힌 화면에서 시작하고, 로드 후 열림 연출만 재생합니다.
            SceneFlowManager.Instance?.UseAlreadyClosedTransitionForNextLoad();
        }

        BattleFirstTutorialController.Instance?.CloseTutorial();
        TutorialSettings.MarkTutorialSeen();

        DataManager dataManager = DataManager.Instance;
        if (dataManager != null)
        {
            BattleRunAbandonService.AbandonCurrentRun(dataManager);

            // 튜토리얼을 어느 시점에서 건너뛰더라도, 정상 완료했을 때와 동일하게
            // 힐트 / 헤이즈 / 카야를 로비 Ready 그리드에 등록해 둡니다.
            if (!TutorialBattleEntrySetup.TryPrepareLobbyPartyAfterTutorial(dataManager))
            {
                Debug.LogWarning(
                    "[BattleSceneController] 튜토리얼 스킵 후 로비 파티 배치를 복원하지 못했습니다.",
                    this);
            }
        }

        BattleRoomCleaner cleaner =
            Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        cleaner?.Clean();

        if (GameManager.Instance?.StateMachine == null)
        {
            Debug.LogError("[BattleSceneController] GameManager/StateMachine is missing. Cannot enter Lobby after tutorial skip.", this);
            isTutorialSkipProcessing = false;
            RefreshTutorialModeUI();

            // 상태 전환에 실패했다면 닫힌 화면을 다시 열어 전투 화면으로 복귀합니다.
            if (sceneTransition != null)
                await sceneTransition.PlayOpenAsync();

            return;
        }

        await GameManager.Instance.StateMachine.ChangeState(GameStateType.Lobby);
    }

    private void CancelSkipTutorial()
    {
        UIManager.Instance?.HideConfirmDialog();
    }

    private void HideSharedNextButtonOnSceneStart()
    {
        HideSceneObjectOnStart("NextButton");
        HideSceneObjectOnStart("NextStageButton");
        HideSceneObjectOnStart("ReturnButton");
    }

    private static void HideSceneObjectOnStart(string objectName)
    {
        Transform target = FindSceneTransformByName(objectName);

        if (target != null)
            target.gameObject.SetActive(false);
    }

    private void Start()
    {
        SteamBattleStateSynchronizer.EnsureForBattleScene(null, null);
        BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();
        BattleErosionEffectService.ApplyPartyStartEffects(
            DataManager.Instance?.CharacterRuntimeStore,
            battleRuntime);
        if (battleRuntime != null)
            DataManager.Instance.BattleRuntimeStore.Set(battleRuntime);
        InitializeRuntime();
        RefreshTutorialModeUI();
        // 결과 보고 이어하기에서는 튜토리얼 안내 패널을 다시 생성하지 않습니다.
        if (SaveSystem.Instance == null ||
            !SaveSystem.Instance.TryGetPendingResumeData(out ResumeData initialResume) ||
            initialResume.Phase != ResumePhase.ExplorationResult)
            TrySpawnTutorialEntryGuide();
        SetupBattleErosionGauge();
        PrimeBack2NameBeforePresentation();
        SetErosionSelectVisible(false);
        RefreshErosionScoreDisplay();
        CloseAllRooms();
        // 첫 노드의 위치 안내가 끝나기 전에는 공용 파티를 노출하지 않습니다.
        // 첫 Event를 열 때 OpenRoom이 입장 시작 위치를 준비한 뒤에만 다시 활성화합니다.
        SetSharedPartyPresentationVisible(false);

        if (battleMapPanel != null)
        {
            battleMapPanel.Prepare(mapRuntime);
            battleMapPanel.WarmUpViews(this);
        }

        if (!TryRestoreExplorationResultOnStart() &&
            !TryRestoreBattleRewardOnStart() &&
            !TryRestoreClearedMapSelectionOnStart() &&
            !TryOpenUnclearedCurrentNodeOnStart() && !TryOpenLayerZeroNodeOnNewRun())
        {
            // A new expedition must not silently skip its first event because
            // map generation or runtime initialization completed a frame late.
            StartCoroutine(RetryInitialRoomBeforeOpeningMap());
        }

        lastActiveRoomLastFrame = FindActiveRoomObject();
        wasAnyRoomActiveLastFrame = lastActiveRoomLastFrame != null;
        isStarted = true;
    }

    // The short interactive prompts can run without opening a TutorialGuide panel.
    public void SpawnTutorialGuideAfterDialogue(string indexId)
    {
        if (TutorialMapRoute.ShowTutorialGuide)
            ShowTutorialGuidePanel(indexId);

        if (!TutorialMapRoute.ShowTutorial)
            return;

        bool opening = string.Equals(indexId, "Index01", StringComparison.OrdinalIgnoreCase);
        bool monsterInfo = string.Equals(indexId, "Index04", StringComparison.OrdinalIgnoreCase);
        if (!opening && !monsterInfo)
            return;

        TutorialFocusGuideRunner runner = GetComponent<TutorialFocusGuideRunner>();
        if (runner == null) runner = gameObject.AddComponent<TutorialFocusGuideRunner>();
        if (monsterInfo)
            runner.BeginMonsterInfoAfterPanel(TutorialMapRoute.GetMapId(TutorialRoomProfile.MemoryBattle));
        else
            runner.BeginAfterPanel(TutorialMapRoute.GetMapId(TutorialRoomProfile.OpeningBattle));
    }

    private void ShowTutorialGuidePanel(string indexId)
    {
        if (tutorialGuidePrefab == null)
        {
            Debug.LogError("[BattleSceneController] TutorialGuidePrefab is not assigned.", this);
            return;
        }

        Transform parent = tutorialGuideParent != null ? tutorialGuideParent : tutorialPanelParent;
        if (parent == null)
        {
            Debug.LogError("[BattleSceneController] TutorialGuideParent is not assigned.", this);
            return;
        }

        TutorialGuideController panel = parent.GetComponentInChildren<TutorialGuideController>(true);
        if (panel == null)
        {
            panel = Instantiate(tutorialGuidePrefab, parent, false);
            panel.name = tutorialGuidePrefab.gameObject.name + "(Clone)";
        }

        panel.transform.SetAsLastSibling();
        panel.OpenIndex(indexId);
    }

    private void TrySpawnTutorialEntryGuide()
    {
        BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.Get();
        if (!TutorialGuideEntryPolicy.ShouldSpawn(battleRuntime))
        {
            RelicTrace.Log(
                $"[BattleSceneController] Tutorial entry guide skipped. " +
                $"RuntimeMissing:{battleRuntime == null}, IsDemoBattle:{battleRuntime?.IsDemoBattle == true}",
                this);
            return;
        }

        if (tutorialPanelPrefab == null)
        {
            Debug.LogError("[BattleSceneController] TutorialPanel prefab is not assigned.", this);
            return;
        }

        if (tutorialPanelParent == null)
        {
            Debug.LogError("[BattleSceneController] TutorialPanel parent is not assigned.", this);
            return;
        }

        TutorialPanelController panel = Instantiate(tutorialPanelPrefab, tutorialPanelParent, false);
        panel.transform.SetAsLastSibling();
        RelicTrace.Log("[BattleSceneController] Tutorial entry guide spawned.", panel);
    }

    private void RefreshErosionScoreDisplay()
    {
        Transform valueTransform = FindSceneTransformByName("Erosion_Value");
        if (valueTransform == null)
            return;

        TMP_Text valueText = valueTransform.GetComponent<TMP_Text>();
        if (valueText == null)
            return;

        int score = 0;
        if (DataManager.Instance != null &&
            DataManager.Instance.LobbyRuntimeStore != null &&
            DataManager.Instance.ErosionDatabase != null)
        {
            LobbyRuntimeData lobbyData = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
            List<string> selectedIds = lobbyData.SelectedErosionDifficultyIds;

            if (selectedIds != null)
            {
                for (int i = 0; i < selectedIds.Count; i++)
                {
                    string difficultyId = selectedIds[i];
                    if (string.IsNullOrWhiteSpace(difficultyId))
                        continue;

                    if (DataManager.Instance.ErosionDatabase.TryGet(difficultyId, out ErosionData erosionData) &&
                        erosionData != null)
                    {
                        score += erosionData.Score;
                    }
                }
            }
        }

        valueText.text = score.ToString();
    }

    private void AutoFindErosionSlotBindingsIfNeeded()
    {
        AutoFindErosionPanelIfNeeded();
        if (erosionPanel == null)
            return;

        if (erosionSlotContent == null)
            erosionSlotContent = FindChildRecursive(erosionPanel.transform, "Content");

        if (erosionSlotPrefab == null && erosionSlotContent != null)
        {
            Transform template = FindChildRecursive(erosionSlotContent, "ErosionSlot");
            if (template != null)
                erosionSlotPrefab = template.gameObject;
        }

        if (erosionSlotPrefab != null)
            erosionSlotPrefab.SetActive(false);
    }

    private void RefreshBattleErosionSlots()
    {
        AutoFindErosionSlotBindingsIfNeeded();
        ClearBattleErosionSlots();

        if (erosionSlotContent == null || erosionSlotPrefab == null)
        {
            return;
        }

        if (DataManager.Instance == null ||
            DataManager.Instance.LobbyRuntimeStore == null ||
            DataManager.Instance.ErosionDatabase == null)
        {
            return;
        }

        LobbyRuntimeData lobbyData = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        List<string> selectedIds = lobbyData.SelectedErosionDifficultyIds;
        if (selectedIds == null || selectedIds.Count == 0)
            return;

        for (int i = 0; i < selectedIds.Count; i++)
        {
            string difficultyId = selectedIds[i];
            if (string.IsNullOrWhiteSpace(difficultyId))
                continue;

            if (!DataManager.Instance.ErosionDatabase.TryGet(difficultyId, out ErosionData erosionData) ||
                erosionData == null)
            {
                continue;
            }

            GameObject slotInstance = Instantiate(erosionSlotPrefab, erosionSlotContent);
            slotInstance.name = $"ErosionSlot_{erosionData.DifficultyId}";

            // 패널이 화면에 표시되기 전에 고정 LocalizedTMPText를 끄고
            // 최종 번역 문자열을 먼저 적용합니다.
            // ErosionPanel을 켠 뒤 기본 문자열 -> 번역 문자열로 바뀌는 모습이 보이지 않게 합니다.
            PrepareBattleErosionSlotForImmediateDisplay(slotInstance.transform);
            BindBattleErosionSlot(slotInstance.transform, erosionData);
            slotInstance.SetActive(true);

            battleErosionSlotInstances.Add(slotInstance);
            StartCoroutine(RebindBattleErosionSlotNextFrame(slotInstance, erosionData));
        }
    }

    private IEnumerator RebindBattleErosionSlotNextFrame(GameObject slotInstance, ErosionData erosionData)
    {
        yield return null;

        if (slotInstance != null && erosionData != null)
            BindBattleErosionSlot(slotInstance.transform, erosionData);
    }

    private void ClearBattleErosionSlots()
    {
        for (int i = 0; i < battleErosionSlotInstances.Count; i++)
        {
            GameObject slot = battleErosionSlotInstances[i];
            if (slot != null)
                Destroy(slot);
        }

        battleErosionSlotInstances.Clear();
    }

    private static void PrepareBattleErosionSlotForImmediateDisplay(Transform slotRoot)
    {
        if (slotRoot == null)
            return;

        // ErosionSlot은 ErosionData를 기준으로 직접 번역 문자열을 바인딩합니다.
        // 프리팹에 남아 있는 LocalizedTMPText가 패널 활성화 시 텍스트를 다시 덮어쓰면
        // 한 프레임 동안 기본 문자열이 보일 수 있으므로 전투 슬롯에서는 비활성화합니다.
        LocalizedTMPText[] localizers = slotRoot.GetComponentsInChildren<LocalizedTMPText>(true);
        for (int i = 0; i < localizers.Length; i++)
        {
            if (localizers[i] != null)
                localizers[i].enabled = false;
        }
    }

    private static void BindBattleErosionSlot(Transform slotRoot, ErosionData erosionData)
    {
        if (slotRoot == null || erosionData == null)
            return;

        // 배틀에서는 로비 Erosion_Catalog에 실제로 표시됐던 최종 Sprite를 그대로 사용합니다.
        // 이렇게 하면 로비에서는 보이지만 DataManager의 ErosionIconDatabase가 null이라
        // 배틀에서만 아이콘이 사라지는 문제를 피할 수 있습니다.
        Sprite icon = null;
        ErosionDifficultyCatalogUI.TryGetDisplayedErosionIcon(erosionData.DifficultyId, out icon);

        // 로비 카탈로그 캐시가 없는 특수 진입 경로에서만 기존 DB 조회를 보조 fallback으로 사용합니다.
        if (icon == null)
            ErosionDifficultyCatalogUI.TryResolveErosionIcon(erosionData, out icon);

        ErosionDifficultyCatalogUI.BindErosionSlotView(slotRoot, erosionData, icon);
    }

    // 전투/튜토리얼 종료 결과 화면에서 종료했다면 전투를 재시작하지 않습니다.
    private bool TryRestoreExplorationResultOnStart()
    {
        SaveSystem save = SaveSystem.Instance;
        if (save == null ||
            !save.TryGetPendingResumeData(out ResumeData resume) ||
            resume.Phase != ResumePhase.ExplorationResult)
            return false;

        ExplorationResultPanelUI panel = explorationResultPanel != null
            ? explorationResultPanel.GetComponent<ExplorationResultPanelUI>()
            : null;
        if (panel == null)
            panel = Object.FindFirstObjectByType<ExplorationResultPanelUI>(FindObjectsInactive.Include);
        if (panel == null)
        {
            Debug.LogError("[BattleSceneController] 탐사 결과 이어하기 패널을 찾지 못했습니다.");
            return false;
        }

        CloseAllRooms();
        battleMapPanel?.Close();
        SetErosionSelectVisible(false);
        mapSelectionPresenter?.Hide();
        CloseInventoryAndBagPanelsImmediate();
        SetSharedPartyPresentationVisible(false);

        // 보상 화면 이어하기와 동일하게 종료된 전투방을 배경으로 표시합니다.
        if (battleRoom != null)
        {
            GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
            if (currentNode != null)
            {
                ShowRoomBackground(battleRoom, currentNode);
                ApplyRoomVisual(battleRoom, currentNode);
            }
            battleRoom.SetActive(true);
            BattleRoomLoader loader = battleRoom.GetComponentInChildren<BattleRoomLoader>(true);
            loader?.RestoreCompletedBattleCharacters();
        }

        panel.OpenSavedResult(resume.ExplorationResultDefeat,
            resume.ExplorationResultRewardMultiplier);
        save.ClearPendingResumeData();
        save.CompleteCheckpointAutosaveRestore();
        return true;
    }

    private bool TryRestoreBattleRewardOnStart()
    {
        if (SaveSystem.Instance == null ||
            !SaveSystem.Instance.TryGetPendingResumeData(out ResumeData resume) ||
            resume.Phase != ResumePhase.BattleReward)
        {
            return false;
        }

        BattleRewardPanelUI rewardPanel = Object.FindFirstObjectByType<BattleRewardPanelUI>(
            FindObjectsInactive.Include);
        if (rewardPanel == null)
        {
            Debug.LogWarning("[BattleSceneController] Saved battle reward panel was not found.");
            return false;
        }

        battleLogRoot?.GetComponentInChildren<BattleLogPanelUI>(true)?.RestoreRewardLog(resume);
        PrepareBattleRewardResumePresentation(rewardPanel);
        rewardPanel.SetContinueWithGainButton(false);
        bool memoryOffersUpdated = rewardPanel.OpenSavedRewards(resume, RestoreBattleRewardCompletionPresentation);
        SaveSystem.Instance.ClearPendingResumeData();
        SaveSystem.Instance.CompleteCheckpointAutosaveRestore();
        if (memoryOffersUpdated)
            SaveSystem.Instance.SaveCheckpoint(resume);
        return true;
    }

    private void PrepareBattleRewardResumePresentation(BattleRewardPanelUI rewardPanel)
    {
        CloseAllRooms();
        battleMapPanel?.Close();
        SetErosionSelectVisible(false);
        mapSelectionPresenter?.Hide();
        CloseInventoryAndBagPanelsImmediate();

        // A reward resume must show the completed battle grid, not the shared
        // map/event party. Recreate only character visuals at saved grid indices.
        // Do not restart the battle or spawn monsters.
        if (battleRoom != null)
        {
            GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
            if (currentNode != null)
            {
                ShowRoomBackground(battleRoom, currentNode);
                ApplyRoomVisual(battleRoom, currentNode);
            }
            SetSharedPartyPresentationVisible(false);
            battleRoom.SetActive(true);
            BattleRoomLoader loader = battleRoom.GetComponentInChildren<BattleRoomLoader>(true);
            loader?.RestoreCompletedBattleCharacters();
        }

        rewardPanel?.PrepareForResumePresentation();
        ShowBattleRewardBag();
    }

    private void RestoreBattleRewardCompletionPresentation()
    {
        BattleResultChecker resultChecker = Object.FindFirstObjectByType<BattleResultChecker>(
            FindObjectsInactive.Include);
        if (resultChecker != null)
        {
            resultChecker.RestoreBattleRewardCompletionPresentation();
            return;
        }

        Debug.LogWarning("[BattleSceneController] BattleResultChecker가 없어 보상 완료 Next UI를 복원할 수 없습니다.");
    }

    private void OnDisable()
    {
        BattleBossCinematicInputGate.SetIntro(false);
        BattleBossCinematicInputGate.SetPhase(false);
        CancelPendingBattleRoomIntro();
        SetBattleRoomIntroPlaying(false);
    }

    private void OnEnable()
    {
        if (isStarted && battleRoom != null && battleRoom.activeInHierarchy)
            RequestBattleRoomLoadOnce();
    }

    private void LateUpdate()
    {
        SyncPanelBackground();
        KeepExternalReturnRoomVisibleIfNeeded();
        UpdateRoomPanelAutoCloseState();

        if (!autoDetectReturnToMap)
        {
            UpdateLastActiveRoomState();
            return;
        }

        if (!isStarted)
            return;

        if (isChangingRoom || isOpeningMapFromController || isAutoReturningToMap)
        {
            UpdateLastActiveRoomState();
            return;
        }

        GameObject activeRoomObject = FindActiveRoomObject();
        bool anyRoomActive = activeRoomObject != null;
        bool mapPanelActive = IsMapPanelActive();

        if (activeRoomObject != null)
            lastActiveRoomLastFrame = activeRoomObject;

        if (wasAnyRoomActiveLastFrame && !anyRoomActive && mapPanelActive)
        {
            GameObject roomToKeepVisible = autoReturnRoomToKeepVisible != null
                ? autoReturnRoomToKeepVisible
                : lastActiveRoomLastFrame;

            if (roomToKeepVisible != null)
            {
                HideMapPanelImmediate();
                RestoreRoomObjectImmediate(roomToKeepVisible);
                _ = PlayAutoRoomToMapTransitionFromCurrentRoomAsync(roomToKeepVisible);
            }
            else
            {
                _ = PlayAutoRoomToMapAlreadyCoveredTransitionAsync();
            }

            wasAnyRoomActiveLastFrame = false;
            return;
        }

        wasAnyRoomActiveLastFrame = anyRoomActive;
    }

    private void InitializeRuntime()
    {
        mapRuntimeStore = DataManager.Instance.MapRuntimeStore;
        mapRuntime = mapRuntimeStore.Get();

        if (mapRuntime != null)
            return;

        mapRuntime = new MapRuntimeData
        {
            SelectedChapterId = defaultChapterId,
            CurrentStage = defaultStage,
            IsRunInitialized = false
        };

        mapRuntimeStore.Set(mapRuntime);
    }

    private void AutoFindRoomRootIfNeeded()
    {
        if (roomRoot != null)
            return;

        GameObject foundRoomRoot = GameObject.Find("RoomRoot");
        if (foundRoomRoot != null)
            roomRoot = foundRoomRoot.transform;
    }

    private void AutoFindSharedRoomPresentationIfNeeded()
    {
        if (sharedRoomRoot == null && roomRoot != null)
        {
            Transform sharedTransform = roomRoot.Find("SharedRoomRoot");
            if (sharedTransform != null)
                sharedRoomRoot = sharedTransform.gameObject;
        }

        if (sharedBackgroundController == null && sharedRoomRoot != null)
            sharedBackgroundController = sharedRoomRoot.GetComponentInChildren<StageBackgroundController>(true);

        if (sharedMapVisualController == null && sharedRoomRoot != null)
            sharedMapVisualController = sharedRoomRoot.GetComponent<MapVisualController>();

        if (sharedRoomPresentationController == null && sharedRoomRoot != null)
            sharedRoomPresentationController = sharedRoomRoot.GetComponent<MapRoomController>();

        if (sharedPartyPresentationRoot == null && sharedRoomRoot != null)
        {
            Transform sharedPartyTransform =
                FindChildRecursive(sharedRoomRoot.transform, SharedPartyPresentationRootObjectName);

            if (sharedPartyTransform != null)
                sharedPartyPresentationRoot = sharedPartyTransform.gameObject;
        }

        if (sharedRoomRoot != null && !sharedRoomRoot.activeSelf)
            sharedRoomRoot.SetActive(true);
    }

    private void AutoFindBattleMapIntroTextIfNeeded()
    {
        if (battleMapIntroText != null)
            return;

        battleMapIntroText = Object.FindFirstObjectByType<BattleMapIntroText>(FindObjectsInactive.Include);
    }

    private void ShowRoomBackground(
        GameObject room,
        GeneratedMapNodeData nodeData,
        bool useBossBackground = false,
        bool playBossRevealImmediately = true)
    {
        AutoFindSharedRoomPresentationIfNeeded();
        GameObject expeditionBackground = battleMapPanel?.ResolveExpeditionBackground(nodeData.BackgroundId);
        if (sharedBackgroundController != null)
        {
            sharedBackgroundController.ShowForMap(
                nodeData.MapId,
                nodeData.LayerIndex,
                useBossBackground,
                playBossRevealImmediately,
                expeditionBackground);
            return;
        }

        StageBackgroundController controller = room != null
            ? room.GetComponentInChildren<StageBackgroundController>(true)
            : null;

        if (controller == null)
        {
            string roomName = room != null ? room.name : "null";
            Debug.LogWarning($"[BattleSceneController] StageBackgroundController is missing in {roomName}.");
            return;
        }

        controller.ShowForMap(
            nodeData.MapId,
            nodeData.LayerIndex,
            useBossBackground,
            playBossRevealImmediately,
            expeditionBackground);
    }

    private void ApplyRoomVisual(GameObject room, GeneratedMapNodeData nodeData)
    {
        AutoFindSharedRoomPresentationIfNeeded();
        if (sharedMapVisualController != null)
        {
            sharedMapVisualController.ApplyMapVisual(nodeData?.MapId, room == eventRoom);
            return;
        }

        MapVisualController controller = room != null
            ? room.GetComponentInChildren<MapVisualController>(true)
            : null;

        controller?.ApplyMapVisual(nodeData?.MapId, room == eventRoom);
    }

    private void InstallMapPanelAutoReturnWatcher()
    {
        if (battleMapPanel == null)
            return;

        BattleMapPanelAutoReturnWatcher watcher = battleMapPanel.GetComponent<BattleMapPanelAutoReturnWatcher>();
        if (watcher == null)
            watcher = battleMapPanel.gameObject.AddComponent<BattleMapPanelAutoReturnWatcher>();

        watcher.Initialize(this);
    }

    private static void SetSectionY(RectTransform section, float y)
    {
        if (section == null) return;
        Vector2 position = section.anchoredPosition;
        if (Mathf.Approximately(position.y, y)) return;
        position.y = y;
        section.anchoredPosition = position;
    }

    private RectTransform ResolveActivePanelSection()
    {
        if (battleMapPanel != null && battleMapPanel.isActiveAndEnabled)
            return battleMapPanel.transform as RectTransform;
        if (IsActiveSelf(eventRoom))
            return eventRoom.transform as RectTransform;
        if (IsActiveSelf(restRoom))
            return restRoom.transform as RectTransform;
        if (IsActiveSelf(battleSection))
            return battleSection.transform as RectTransform;
        return null;
    }

    private void SyncPanelBackground()
    {
        RectTransform active = ResolveActivePanelSection();

        // 켜진 패널이 잠깐 없을 때는 배경을 내리지 않고 마지막 위치를 유지합니다.
        float y = active != null ? active.anchoredPosition.y : lastPanelBackgroundY;
        // 보스 입장 연출 중 전투 패널이 아직 없으면 배경도 전투 실행 중처럼 내려 둡니다.
        if (active == null && BattleBossCinematicInputGate.IsIntroPlaying)
            y = HiddenPanelY;
        lastPanelBackgroundY = y;
        SetSectionY(panelBackground, y);
        if (mainPanel != null)
            mainPanel.SyncBattleSlotWithBackground(y, active != null && active.gameObject == battleSection);

        // 새 패널은 제자리에서 바로 나타나고, 기어만 반시계로 회전합니다.
        // 전환/보상 연출로 화면이 가려진 동안에는 회전을 미뤘다가 연출이 끝난 뒤 재생합니다.
        if (panelBackgroundGearIcon != null)
            panelBackgroundGearIcon.Sync(ResolvePanelGearKind(active), Mathf.InverseLerp(HiddenPanelY, VisiblePanelY, y),
                !IsScreenCoveredByTransition() && !IsRewardPresentationActive());
    }

    // 기억(스킬) 보상 연출이나 전투 보상 진행 중에는 패널 변경 연출을 미루고, 연출이 끝난 뒤 재생합니다.
    private bool IsRewardPresentationActive()
    {
        if (!rewardPanelsSearched)
        {
            rewardPanelsSearched = true;
            cachedRewardSkillPanel = Object.FindFirstObjectByType<BattleRewardSkillPanelUI>(FindObjectsInactive.Include);
            cachedRewardPanel = Object.FindFirstObjectByType<BattleRewardPanelUI>(FindObjectsInactive.Include);
        }

        if (cachedRewardSkillPanel != null && cachedRewardSkillPanel.isActiveAndEnabled)
            return true;
        return cachedRewardPanel != null && cachedRewardPanel.IsGamepadRewardFlowActive;
    }

    // 방/지도 전환, 파티 전환, 씬 전환 연출로 화면이 가려져 있는 동안에는 기어 회전 연출을 생략합니다.
    private bool IsScreenCoveredByTransition()
    {
        if (battleTransition != null && battleTransition.IsPlaying)
            return true;
        if (sharedPartyTransitionPresenter != null && sharedPartyTransitionPresenter.IsPlaying)
            return true;
        CanvasMaterialSceneTransition sceneTransition = CanvasMaterialSceneTransition.Instance;
        if (sceneTransition != null && sceneTransition.IsPlaying)
            return true;
        SceneFlowManager flow = SceneFlowManager.Instance;
        return flow != null && flow.IsLoading;
    }

    // 배경이 따라가는 패널이 바뀔 때만 종류를 다시 계산합니다 (상점은 현재 노드 타입으로 구분).
    private PanelBackgroundGearIcon.PanelKind ResolvePanelGearKind(RectTransform active)
    {
        if (active == panelGearSection)
            return panelGearKind;

        panelGearSection = active;
        panelGearKind = PanelBackgroundGearIcon.PanelKind.None;
        if (active == null)
            return panelGearKind;

        GameObject section = active.gameObject;
        if (battleMapPanel != null && section == battleMapPanel.gameObject)
            panelGearKind = PanelBackgroundGearIcon.PanelKind.Map;
        else if (section == eventRoom)
        {
            GeneratedMapNodeData node = MapRuntimeProgressUtility.FindCurrentNode(DataManager.Instance?.MapRuntimeStore?.Get());
            panelGearKind = node != null && string.Equals(node.Type, "Shop", StringComparison.Ordinal)
                ? PanelBackgroundGearIcon.PanelKind.Shop
                : PanelBackgroundGearIcon.PanelKind.Event;
        }
        else if (section == restRoom)
            panelGearKind = PanelBackgroundGearIcon.PanelKind.Rest;
        else if (section == battleSection)
            panelGearKind = PanelBackgroundGearIcon.PanelKind.Battle;

        return panelGearKind;
    }

    private void StopSectionEntrance()
    {
        if (sectionEntrance != null) StopCoroutine(sectionEntrance);
        sectionEntrance = null;
    }

    private void RaiseSection(RectTransform section)
    {
        StopSectionEntrance();
        if (keepRoomPanelsRaised)
        {
            SetSectionY(section, VisiblePanelY);
            return;
        }

        if (section != null && section.gameObject.activeInHierarchy)
            sectionEntrance = StartCoroutine(RaiseSectionRoutine(section));
    }

    private IEnumerator RaiseSectionRoutine(RectTransform section)
    {
        const float duration = 0.4f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            if (section == null || !section.gameObject.activeInHierarchy)
                yield break;
            SetSectionY(section, Mathf.SmoothStep(HiddenPanelY, VisiblePanelY, elapsed / duration));
            yield return null;
        }
        SetSectionY(section, VisiblePanelY);
        sectionEntrance = null;
    }

    private void RevealMapChoices()
    {
        if (battleMapPanel == null || !battleMapPanel.isActiveAndEnabled) return;
        if (!keepingRoomPresentation)
            RaiseSection(battleMapPanel.transform as RectTransform);
        battleMapPanel.RevealChoices();
    }

    private void OpenMapPanelImmediate(bool waitForReveal = false, bool fromBattle = false)
    {
        SaveSystem.Instance?.CompleteCheckpointAutosaveRestore();
        if (battleMapPanel == null)
        {
            Debug.LogWarning("[BattleSceneController] BattleMapPanel is not assigned.");
            return;
        }

        BattleTurnExecutor turnExecutor =
            Object.FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        turnExecutor?.RestoreBattleExecutionUiAfterRoomEnd();

        keepingRoomPresentation = false;
        ActivateMapRoomForMap();
        ResetCameraForMap();
        RefreshBack2LocationName(MapRuntimeProgressUtility.FindCurrentNode(mapRuntime));

        SetActiveIfNotNull(characterHud, true);
        ShowMapUi(waitForReveal, fromBattle);
        sharedRoomPresentationController?.RefreshForMapSelection(
            MapRuntimeProgressUtility.FindCurrentNode(mapRuntime)?.MapId);
    }

    private void ShowMapUi(bool waitForReveal, bool fromBattle)
    {
        SetCombatControlsVisible(false);
        isOpeningMapFromController = true;
        try
        {
            RectTransform map = (RectTransform)battleMapPanel.transform;
            SetSectionY(map, keepRoomPanelsRaised || keepingRoomPresentation || !waitForReveal ? VisiblePanelY : HiddenPanelY);
            battleMapPanel.Open(mapRuntime, waitForReveal);
            if (fromBattle) ShowCompletedBattleLog();
            SetErosionSelectVisible(true);
        }
        finally
        {
            isOpeningMapFromController = false;
        }
    }

    internal void CaptureRewardLog(ResumeData resume)
    {
        battleLogRoot?.GetComponentInChildren<BattleLogPanelUI>(true)?.CaptureRewardLog(resume);
    }

    private void ShowCompletedBattleLog()
    {
        if (battleLogRoot == null) return;
        var log = battleLogRoot.GetComponentInChildren<BattleLogPanelUI>(true);
        bool available = log != null && log.HasCompletedBattle;
        if (available) battleLogRoot.transform.SetAsLastSibling();
        battleLogRoot.SetActive(available);
    }

    internal void ShowBattleRewardBag()
    {
        sharedTimelineBar?.SetCombatSlotsVisible(false);
        ShowCompletedBattleLog();
        if (battleSection == null) return;
        SetActiveIfNotNull(characterHud, true);
        battleSection.SetActive(true);
        battleSection.GetComponentInParent<BattleCharacterPanelUI>(true)?.SetRewardBagVisible(true);
        RaiseSection(battleSection.transform as RectTransform);
    }

    private void SetCombatControlsVisible(bool visible)
    {
        sharedTimelineBar?.SetCombatSlotsVisible(visible);
        SetActiveIfNotNull(battleLogRoot, visible);
    }

    private void HideBattleForMap()
    {
        StopSectionEntrance();
        BattleRoomCleaner cleaner = Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        cleaner?.FinishBattleKeepingActors();
        SetActiveIfNotNull(battleLogRoot, false);
        SetActiveIfNotNull(battleSection, false);
        // Disabling BattleRoom would also disable BattleView and its characters.
        Transform hud = battleRoom.transform.Find("BattleHUDCanvas");
        if (hud != null && hud.gameObject.activeSelf)
        {
            hiddenBattleHud = hud.gameObject;
            hiddenBattleHud.SetActive(false);
        }
        keepingBattleActors = true;
    }

    private void ShowMapInPlace(System.Action onCompleted, bool fromBattle, bool fromRest = false)
    {
        isChangingRoom = true;
        try
        {
            onCompleted?.Invoke();
            SaveSystem.Instance?.CompleteCheckpointAutosaveRestore();
            SetActiveIfNotNull(shopSection, false);
            if (fromBattle)
                HideBattleForMap();
            else if (fromRest)
            {
                restRoom.GetComponentInChildren<RestRoomController>(true)?.KeepSpawnRootForMap();
                restRoom.SetActive(false);
            }
            else
            {
                eventRoom.GetComponentInChildren<EventRoomController>(true)?.PrepareResultTitleOnMap(battleMapPanel);
                eventRoom.SetActive(false);
            }
            keepingRoomPresentation = true;
            sharedRoomPresentationController?.KeepCurrentPresentationForMap();
            ShowMapUi(waitForReveal: true, fromBattle: fromBattle);
            RevealMapChoices();
        }
        finally
        {
            isChangingRoom = false;
            UpdateLastActiveRoomState();
        }
    }

    private static void ResetCameraForMap()
    {
        BattleCameraController cameraController = BattleCameraController.Instance;
        if (cameraController != null)
        {
            cameraController.ForceReturnMapImmediate();
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            return;

        mainCamera.transform.position = new Vector3(0f, 0f, -20f);
        mainCamera.transform.rotation = Quaternion.identity;
    }

    private void HideMapPanelImmediate()
    {
        if (battleMapPanel != null && battleMapPanel.gameObject.activeSelf)
            SetActiveIfNotNull(battleLogRoot, false);
        if (battleMapPanel != null && battleMapPanel.gameObject.activeSelf)
            battleMapPanel.gameObject.SetActive(false);

        SetErosionSelectVisible(false);
    }

    private void AutoFindErosionSelectIfNeeded()
    {
        if (erosionSelect != null)
            return;

        Transform found = FindSceneTransformByName("ErosionSelect");
        if (found != null)
            erosionSelect = found.gameObject;
    }

    private void SetErosionSelectVisible(bool visible)
    {
        AutoFindErosionSelectIfNeeded();

        if (erosionSelect != null && erosionSelect.activeSelf != visible)
            erosionSelect.SetActive(visible);
        else if (visible && erosionSelect != null)
        {
            BattleErosionSelectedLevelsUI list = erosionSelect.GetComponent<BattleErosionSelectedLevelsUI>();
            if (list != null) list.HideImmediate();
        }

        if (visible)
            InstallErosionSelectClickHandler();
    }

    private void AutoFindErosionPanelIfNeeded()
    {
        if (erosionPanel != null)
            return;

        Transform found = FindSceneTransformByName("ErosionPanel");
        if (found != null)
            erosionPanel = found.gameObject;
    }

    private void InstallErosionLevelList()
    {
        AutoFindErosionSelectIfNeeded();
        if (erosionSelect == null) return;
        if (erosionSelect.GetComponent<BattleErosionSelectedLevelsUI>() == null)
            erosionSelect.AddComponent<BattleErosionSelectedLevelsUI>();
    }

    private void InstallErosionSelectClickHandler()
    {
        AutoFindErosionSelectIfNeeded();
        if (erosionSelect == null)
            return;

        if (erosionSelect.TryGetComponent(out BattleErosionSelectedLevelsUI list) && list.HasMapTabs)
            return;

        // The root observes the Back rectangle directly; no Button is required.
        Transform back = erosionSelect.transform.Find("Back");
        if (back != null)
        {
            Graphic graphic = back.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = true;
            BattleErosionSelectClickHandler obsolete = back.GetComponent<BattleErosionSelectClickHandler>();
            if (obsolete != null) Destroy(obsolete);
        }

        BattleErosionSelectClickHandler handler = erosionSelect.GetComponent<BattleErosionSelectClickHandler>();
        if (handler == null)
            handler = erosionSelect.AddComponent<BattleErosionSelectClickHandler>();
        handler.Initialize(ToggleErosionLevelList, back != null ? back.GetComponent<RectTransform>() : null);
    }

    private void ToggleErosionLevelList()
    {
        if (erosionSelect == null || !erosionSelect.activeInHierarchy)
            return;
        BattleErosionSelectedLevelsUI list = erosionSelect.GetComponent<BattleErosionSelectedLevelsUI>();
        if (list != null) list.Toggle();
    }

    private void ActivateMapRoomForMap()
    {
        HideRoomObjects();

        SetBattleRoomIntroPlaying(false);

        AutoFindSharedRoomPresentationIfNeeded();
        sharedMapVisualController?.ClearVisuals();
        SetSharedPartyPresentationVisible(true);
        sharedRoomPresentationController?.RefreshNow();
    }

    // Restore a tutorial node created through OpenTutorialMapDirect after a forced exit.
    // Unlike normal map nodes, this node may be absent from an older checkpoint's GeneratedNodes.
    private void RestoreTutorialCurrentNodeIfMissing()
    {
        DataManager data = DataManager.Instance;
        if (data?.BattleRuntimeStore?.Get()?.IsTutorialBattle != true ||
            data.MapDatabase == null || mapRuntime == null ||
            string.IsNullOrWhiteSpace(mapRuntime.CurrentMapId) ||
            mapRuntime.CurrentNodeIndex < 0)
            return;

        string mapId = mapRuntime.CurrentMapId;
        bool isTutorialRoute = TutorialMapRoute.IsTutorialMap(mapId);
        if (!isTutorialRoute || !data.MapDatabase.TryGet(mapId, out MapData mapData) || mapData == null)
            return;

        // A cleared node must not be replayed after rewards have been committed.
        if (MapRuntimeProgressUtility.IsCurrentNodeCleared(mapRuntime))
            return;

        GeneratedMapNodeData existing = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
        if (existing != null && string.Equals(existing.MapId, mapId, StringComparison.OrdinalIgnoreCase))
            return;

        mapRuntime.GeneratedNodes ??= new List<GeneratedMapNodeData>();
        mapRuntime.GeneratedNodes.RemoveAll(node => node != null && node.NodeIndex == mapRuntime.CurrentNodeIndex);
        mapRuntime.GeneratedNodes.Add(new GeneratedMapNodeData
        {
            NodeIndex = mapRuntime.CurrentNodeIndex,
            LayerIndex = mapRuntime.CurrentNodeIndex,
            MapId = mapId,
            Type = mapData.Type,
            EventId = mapData.EventId,
            IsMapIdOverride = true,
            Position = Vector2.zero,
            NextNodeIndices = new List<int>()
        });
        mapRuntimeStore?.Set(mapRuntime);
        Debug.LogWarning($"[BattleSceneController] Restored missing tutorial node for continue: {mapId} / Node:{mapRuntime.CurrentNodeIndex}", this);
    }

    private bool TryOpenUnclearedCurrentNodeOnStart()
    {
        RestoreTutorialCurrentNodeIfMissing();
        if (!MapRuntimeProgressUtility.HasUnclearedCurrentNode(mapRuntime))
            return false;

        GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
        if (currentNode == null)
            return false;

        mapRuntime.CurrentMapId = currentNode.MapId;
        mapRuntime.CurrentNodeIndex = currentNode.NodeIndex;

        string nodeKey = currentNode.NodeIndex.ToString();
        mapRuntime.VisitedMapIds ??= new List<string>();
        if (!mapRuntime.VisitedMapIds.Contains(nodeKey))
            mapRuntime.VisitedMapIds.Add(nodeKey);

        mapRuntimeStore.Set(mapRuntime);
        CaptureRoomEntrySaveCheckpoint();

        RelicTrace.Log(
            $"[BattleSceneController] Restore uncleared map node: " +
            $"{currentNode.MapId} / Node:{currentNode.NodeIndex} / {currentNode.Type}"
        );

        // Continue가 지도 대신 방으로 직행하는 경우에도, Runtime 적용은 이미 끝났다.
        // 이 시점 이후 Event/Battle의 확정 결과 checkpoint는 저장 가능해야 한다.
        SaveSystem.Instance?.CompleteCheckpointAutosaveRestore();
        HideMapPanelImmediate();

        // A resumed boss encounter bypasses the normal map-to-room transition.
        // Start the reveal from the same temporary Y = 1.5 framing as a normal
        // boss entrance. The intro-completion callback later restores map Y = 0
        // BEFORE the regular battle character-focus sequence begins.
        if (string.Equals(currentNode.Type, "Boss", StringComparison.OrdinalIgnoreCase) &&
            !(SaveSystem.Instance != null &&
              SaveSystem.Instance.WasBossIntroStartedForNode(currentNode.NodeIndex, currentNode.MapId)))
        {
            ResetCameraForMap();
            BattleCameraController cameraController = BattleCameraController.Instance;
            if (cameraController != null)
                cameraController.ForceReturnPanelDownImmediate();
            else if (Camera.main != null)
            {
                Transform cameraTransform = Camera.main.transform;
                Vector3 position = cameraTransform.position;
                position.y = 1.5f;
                cameraTransform.position = position;
            }
        }

        // Returning from Title may restore any tutorial room, not only the first battle.
        // Never consume a battle entry animation behind SceneTransitionManager.
        bool titleToTutorialBattle =
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            IsBattleNode(currentNode);
        if (titleToTutorialBattle)
            deferBattlePartyEntryUntilUncover = true;

        HandleSelectedMap(currentNode);
        if (titleToTutorialBattle)
        {
            StartCoroutine(PlayResumedTutorialBattleEntryAfterTitleTransition(currentNode));
        }
        else
        {
            StartSharedPartyEntryTransitionIfNeeded();
            CountPresentedRoomEntry(currentNode);
            PlayPendingRoomIntroText();
            PlayRoomPanelEntranceIfNeeded();
        }
        return true;
    }

    private IEnumerator PlayResumedTutorialBattleEntryAfterTitleTransition(GeneratedMapNodeData node)
    {
        BattleRoomLoader loader = battleRoom != null
            ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
            : null;
        while (battleRoom != null && battleRoom.activeInHierarchy &&
               loader != null && !loader.IsLoaded)
            yield return null;

        if (battleRoom == null || !battleRoom.activeInHierarchy || loader == null || !loader.IsLoaded)
        {
            deferBattlePartyEntryUntilUncover = false;
            yield break;
        }

        if (IsInitialTutorialBattleRoom())
        {
            // The dedicated presenter owns the title SceneTransition wait.
            Task entryTask = loader.PlayInitialTutorialPartyEntryAsync();
            while (!entryTask.IsCompleted)
                yield return null;
            if (entryTask.IsFaulted)
                Debug.LogException(entryTask.Exception, this);
        }
        else
        {
            // Tutorial's later battle still uses BattleRoom's normal presenter,
            // but only AFTER the persistent title transition root is hidden.
            CanvasMaterialSceneTransition titleTransition = CanvasMaterialSceneTransition.Instance;
            SceneFlowManager flow = SceneFlowManager.Instance;
            while (battleRoom != null && battleRoom.activeInHierarchy &&
                   ((flow != null && flow.IsLoading) ||
                    (titleTransition != null && titleTransition.IsTransitionRootActive)))
                yield return null;

            if (battleRoom == null || !battleRoom.activeInHierarchy)
            {
                deferBattlePartyEntryUntilUncover = false;
                yield break;
            }

            loader.PlayPreparedPartyEntry();
            BattleRoomPartyTransitionPresenter presenter =
                ResolveActiveBattleRoomPartyTransitionPresenter();
            // PlayPreparedPartyEntry schedules the animation immediately.
            while (presenter != null && presenter.IsPlaying)
                yield return null;
        }

        deferBattlePartyEntryUntilUncover = false;
        loader.BeginDeferredTutorialSequence();
        CountPresentedRoomEntry(node);
        PlayPendingRoomIntroText();
        PlayRoomPanelEntranceIfNeeded();
    }

    private bool TryOpenLayerZeroNodeOnNewRun()
    {
        if (mapRuntime == null || mapRuntime.CurrentNodeIndex >= 0)
            return false;

        GeneratedMapNodeData entryNode = MapRuntimeProgressUtility.FindStartNode(mapRuntime);
        if (entryNode == null)
        {
            Debug.LogWarning("[BattleSceneController] Generated map has no Layer 0 entry node.");
            return false;
        }

        mapRuntime.CurrentMapId = entryNode.MapId;
        mapRuntime.CurrentNodeIndex = entryNode.NodeIndex;
        mapRuntime.VisitedMapIds ??= new List<string>();

        string nodeKey = entryNode.NodeIndex.ToString();
        if (!mapRuntime.VisitedMapIds.Contains(nodeKey))
            mapRuntime.VisitedMapIds.Add(nodeKey);

        mapRuntimeStore.Set(mapRuntime);
        CaptureNewRoomEntry(entryNode);
        HideMapPanelImmediate();

        PrepareStageEntryPositionPanel();
        // Position_Panel is the stage-entry information panel. While it covers the map UI,
        // replace the editor default Back2 name with the actual first location.
        RefreshBack2LocationName(entryNode);
        StartCoroutine(PlayStageEntryThenOpenNodeRoutine(entryNode));
        return true;
    }

    // 지도에서 종료한 저장본은 마지막으로 클리어한 방을 다시 열 필요가 없습니다.
    // 결과/보상 패널 복원은 Start에서 이 메서드보다 먼저 처리합니다.
    private bool TryRestoreClearedMapSelectionOnStart()
    {
        if (mapRuntime == null || mapRuntime.CurrentNodeIndex < 0 ||
            mapRuntime.GeneratedNodes == null || mapRuntime.GeneratedNodes.Count == 0 ||
            !MapRuntimeProgressUtility.IsCurrentNodeCleared(mapRuntime))
            return false;

        // 진행 중인 튜토리얼은 지도 선택 화면으로 우회하지 않습니다.
        if (DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true)
            return false;

        // The final boss has no following map node. If the player closed the game
        // after claiming boss rewards but before confirming the result, restore the
        // successful exploration result instead of an unusable empty map.
        GeneratedMapNodeData clearedNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
        if (clearedNode != null &&
            string.Equals(clearedNode.Type, "Boss", StringComparison.OrdinalIgnoreCase))
        {
            ExplorationResultPanelUI resultPanel = explorationResultPanel != null
                ? explorationResultPanel.GetComponent<ExplorationResultPanelUI>()
                : null;
            if (resultPanel == null)
                resultPanel = Object.FindFirstObjectByType<ExplorationResultPanelUI>(FindObjectsInactive.Include);

            if (resultPanel != null)
            {
                CloseAllRooms();
                battleMapPanel?.Close();
                mapSelectionPresenter?.Hide();
                SetErosionSelectVisible(false);
                CloseInventoryAndBagPanelsImmediate();
                SetSharedPartyPresentationVisible(false);
                if (battleRoom != null)
                {
                    ShowRoomBackground(battleRoom, clearedNode);
                    ApplyRoomVisual(battleRoom, clearedNode);
                    battleRoom.SetActive(true);
                    BattleRoomLoader loader = battleRoom.GetComponentInChildren<BattleRoomLoader>(true);
                    loader?.RestoreCompletedBattleCharacters();
                }
                resultPanel.Open();
                SaveSystem.Instance?.CompleteCheckpointAutosaveRestore();
                return true;
            }

            Debug.LogError("[BattleSceneController] Cleared boss resume requires ExplorationResultPanelUI; refusing to open an empty map.", this);
            return true;
        }

        CloseAllRooms();
        OpenMapPanelImmediate();
        return true;
    }

    private IEnumerator RetryInitialRoomBeforeOpeningMap()
    {
        // Keep the map hidden while the fresh-run entry is being recovered.
        HideMapPanelImmediate();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            yield return null;
            if (mapRuntimeStore == null)
                mapRuntimeStore = DataManager.Instance?.MapRuntimeStore;
            mapRuntime = mapRuntimeStore?.Get();

            if (mapRuntime == null)
                continue;

            // Another controller may already have opened a room this frame.
            if (FindActiveRoomObject() != null)
                yield break;

            if ((mapRuntime.GeneratedNodes == null || mapRuntime.GeneratedNodes.Count == 0) &&
                battleMapPanel != null)
                battleMapPanel.Prepare(mapRuntime);

            if (TryOpenUnclearedCurrentNodeOnStart() || TryOpenLayerZeroNodeOnNewRun())
                yield break;
        }

        Debug.LogWarning(
            $"[BattleSceneController] Initial room was not available after retry. " +
            $"Node:{mapRuntime?.CurrentNodeIndex}, Map:{mapRuntime?.CurrentMapId}, " +
            $"Generated:{mapRuntime?.GeneratedNodes?.Count ?? 0}. Opening map as fallback.", this);
        // Never enter the exploration map while an unfinished tutorial is being resumed.
        if (DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true)
        {
            Debug.LogError($"[BattleSceneController] Tutorial continue cannot resolve current room. " +
                $"Map:{mapRuntime?.CurrentMapId}, Node:{mapRuntime?.CurrentNodeIndex}. " +
                "Keeping the exploration map closed instead of changing the tutorial route.", this);
            HideMapPanelImmediate();
            yield break;
        }
        OpenMapPanelImmediate();
    }

    private void PrepareStageEntryPositionPanel()
    {
        AutoFindStageEntryPositionPanelIfNeeded();

        if (positionPanel == null)
            return;

        ResolveStageEntryTexts(
            mapRuntime != null ? mapRuntime.CurrentStage : defaultStage,
            out string stageLabel,
            out string stageName);

        if (positionStageText != null)
            positionStageText.text = stageLabel;

        if (positionNameText != null)
            positionNameText.text = stageName;

        BattleUiGroups.Show(positionPanel);

        if (positionPanelCanvasGroup == null)
            positionPanelCanvasGroup = positionPanel.GetComponent<CanvasGroup>();

        if (positionPanelCanvasGroup == null)
            positionPanelCanvasGroup = positionPanel.AddComponent<CanvasGroup>();

        positionPanelCanvasGroup.alpha = 1f;
        positionPanelCanvasGroup.interactable = false;
        positionPanelCanvasGroup.blocksRaycasts = false;
    }

    private bool ShouldDeferInitialTutorialPartyEntry(GeneratedMapNodeData node)
    {
        if (node == null || !IsBattleNode(node))
            return false;

        DataManager data = DataManager.Instance;
        if (data?.BattleRuntimeStore?.Get()?.IsTutorialBattle != true)
            return false;

        var steps = data.TutorialDatabase?.GetForMap(node.MapId);
        return steps != null && steps.Count > 0;
    }

    private IEnumerator PlayStageEntryThenOpenNodeRoutine(GeneratedMapNodeData entryNode)
    {
        CanvasMaterialSceneTransition sceneTransition = CanvasMaterialSceneTransition.Instance;
        SceneFlowManager sceneFlow = SceneFlowManager.Instance;

        // 씬 전환이 화면을 가리고 있는 동안 Position_Intro는 이미 활성화되어 있다.
        // BattleScene의 Start가 호출된 직후에는 PlayOpenAsync가 아직 시작되지 않았을 수 있으므로
        // 최소 한 프레임 기다린 뒤, 씬 로드와 열림 전환이 모두 끝난 시점부터 표시 시간을 계산한다.
        yield return null;

        // First tutorial entry comes directly from the title, without a map-to-room
        // transition. Prepare the room while the title scene transition is still
        // covering the screen, then start the existing walking entrance when its
        // left/right panels begin opening. Do not wait for IsLoading to become false:
        // SceneFlowManager only clears it AFTER the opening animation finishes.
        if (ShouldDeferInitialTutorialPartyEntry(entryNode))
        {
            deferBattlePartyEntryUntilUncover = true;
            if (positionPanel != null)
                positionPanel.SetActive(false);

            HandleSelectedMap(entryNode);

            BattleRoomLoader loader = battleRoom != null
                ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
                : null;
            while (battleRoom != null && battleRoom.activeInHierarchy &&
                   loader != null && !loader.IsLoaded)
                yield return null;

            if (battleRoom == null || !battleRoom.activeInHierarchy ||
                loader == null || !loader.IsLoaded)
            {
                deferBattlePartyEntryUntilUncover = false;
                yield break;
            }

            // The title SceneTransitionManager must fully uncover the scene first.
            // TutorialMode owns the entry movement; BattleRoom's presenter is not used.
            Task tutorialEntryTask = loader.PlayInitialTutorialPartyEntryAsync();
            while (!tutorialEntryTask.IsCompleted)
                yield return null;
            if (tutorialEntryTask.IsFaulted)
                Debug.LogException(tutorialEntryTask.Exception, this);

            // Dialogue must start after the walking animation has finished.
            loader.BeginDeferredTutorialSequence();

            deferBattlePartyEntryUntilUncover = false;
            CountPresentedRoomEntry(entryNode);
            PlayPendingRoomIntroText();
            PlayRoomPanelEntranceIfNeeded();
            yield break;
        }

        while (sceneFlow != null && sceneFlow.IsLoading)
            yield return null;

        while (sceneTransition != null && sceneTransition.IsPlaying)
            yield return null;

        bool roomEntryStarted = false;
        bool deferFirstTutorialPartyEntry = ShouldDeferInitialTutorialPartyEntry(entryNode);
        if (positionPanel != null && positionPanel.activeSelf)
        {
            float holdDuration = Mathf.Max(0f, positionPanelHoldDuration);
            float holdElapsed = 0f;

            while (holdElapsed < holdDuration)
            {
                holdElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (deferFirstTutorialPartyEntry)
                deferBattlePartyEntryUntilUncover = true;
            HandleSelectedMap(entryNode);
            StartSharedPartyEntryTransitionIfNeeded();
            roomEntryStarted = true;

            float fadeDuration = Mathf.Max(0f, positionPanelFadeDuration);

            if (positionPanelCanvasGroup != null && fadeDuration > 0f)
            {
                float fadeElapsed = 0f;

                while (fadeElapsed < fadeDuration)
                {
                    fadeElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(fadeElapsed / fadeDuration);
                    positionPanelCanvasGroup.alpha = 1f - t;
                    yield return null;
                }
            }

            if (positionPanelCanvasGroup != null)
                positionPanelCanvasGroup.alpha = 0f;

            positionPanel.SetActive(false);
        }

        if (!roomEntryStarted)
        {
            if (deferFirstTutorialPartyEntry)
                deferBattlePartyEntryUntilUncover = true;
            HandleSelectedMap(entryNode);
            StartSharedPartyEntryTransitionIfNeeded();
        }

        // The first tutorial room is opened during scene initialization instead of
        // the normal map-to-room transition. Play the prepared walking entrance
        // once, after the position panel has finished fading out.
        if (deferFirstTutorialPartyEntry)
        {
            // The room loader may be waiting for its own intro sequence. Its party
            // objects do not exist until LoadBattleWhenDataManagerReady finishes.
            // Playing the entry before IsLoaded silently consumes no prepared actors.
            BattleRoomLoader tutorialLoader = battleRoom != null
                ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
                : null;

            while (battleRoom != null && battleRoom.activeInHierarchy &&
                   tutorialLoader != null && !tutorialLoader.IsLoaded)
                yield return null;

            if (battleRoom != null && battleRoom.activeInHierarchy &&
                tutorialLoader != null && tutorialLoader.IsLoaded)
            {
                // The loader may finish before the first rendered scene frame.
                // Wait for the entry room to be visible before playing the normal walk-in.
                yield return null;
                float entryWait = Mathf.Max(0f, initialTutorialPartyEntryDelay);
                while (entryWait > 0f && battleRoom != null && battleRoom.activeInHierarchy)
                {
                    entryWait -= Time.unscaledDeltaTime;
                    yield return null;
                }
                if (battleRoom == null || !battleRoom.activeInHierarchy)
                    yield break;

                Task tutorialEntryTask = tutorialLoader.PlayInitialTutorialPartyEntryAsync();
                while (!tutorialEntryTask.IsCompleted)
                    yield return null;
                if (tutorialEntryTask.IsFaulted)
                    Debug.LogException(tutorialEntryTask.Exception, this);
            }
            deferBattlePartyEntryUntilUncover = false;
        }

        CountPresentedRoomEntry(entryNode);
        PlayPendingRoomIntroText();
        PlayRoomPanelEntranceIfNeeded();
    }


    private void AutoFindBack2NameIfNeeded()
    {
        if (back2NameText != null)
            return;

        Transform back2 = FindSceneTransformByName("Back2");
        if (back2 == null)
            return;

        Transform nameTransform = FindChildRecursive(back2, "Name");
        if (nameTransform != null)
            back2NameText = nameTransform.GetComponent<TMP_Text>();
    }

    private void PrepareBack2NameForDynamicUse()
    {
        AutoFindBack2NameIfNeeded();
        if (back2NameText == null)
            return;

        // Back2 > Name은 지역명/턴을 런타임에서 직접 바꾸는 동적 텍스트입니다.
        // 씬에 남아 있는 정적 로컬라이저가 OnEnable/Start에서 기본 문구를 다시 덮어쓰지 않도록 합니다.
        LocalizedTMPText localizedTmp = back2NameText.GetComponent<LocalizedTMPText>();
        if (localizedTmp != null)
            localizedTmp.enabled = false;

        LocalizeStringEvent legacyLocalizer = back2NameText.GetComponent<LocalizeStringEvent>();
        if (legacyLocalizer != null)
            legacyLocalizer.enabled = false;
    }

    private void PrimeBack2NameBeforePresentation()
    {
        PrepareBack2NameForDynamicUse();

        if (mapRuntime == null)
            return;

        GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
        if (currentNode == null)
            currentNode = MapRuntimeProgressUtility.FindStartNode(mapRuntime);

        if (currentNode == null)
            return;

        bool isUnclearedCurrentBattle =
            currentNode.NodeIndex == mapRuntime.CurrentNodeIndex &&
            MapRuntimeProgressUtility.HasUnclearedCurrentNode(mapRuntime) &&
            IsBattleNode(currentNode);

        if (isUnclearedCurrentBattle)
            SetBack2TurnNumber(1);
        else
            RefreshBack2LocationName(currentNode);
    }

    public void SetBack2TurnNumber(int turnNumber)
    {
        AutoFindBack2NameIfNeeded();
        if (back2NameText == null)
            return;

        back2NameText.text = GameLocalization.Get(
            "battle.back2.turn_format", Mathf.Max(1, turnNumber));
    }

    private void RefreshBack2LocationName(GeneratedMapNodeData nodeData)
    {
        if (nodeData == null)
            return;

        AutoFindBack2NameIfNeeded();
        if (back2NameText == null)
            return;

        string locationName = ResolveBack2LocationName(nodeData);
        if (string.IsNullOrWhiteSpace(locationName))
            return;

        int progressNumber = Mathf.Max(1, nodeData.LayerIndex + 1);
        back2NameText.text = $"{progressNumber:D2} {locationName}";
    }

    private string ResolveBack2LocationName(GeneratedMapNodeData nodeData)
    {
        AutoFindSharedRoomPresentationIfNeeded();

        string backgroundName = nodeData.BackgroundId;
        if (string.IsNullOrWhiteSpace(backgroundName) && sharedBackgroundController != null)
            backgroundName = sharedBackgroundController.ResolveBackgroundPrefabName(nodeData.MapId, nodeData.LayerIndex);

        if (string.IsNullOrWhiteSpace(backgroundName))
        {
            StageBackgroundController fallbackController =
                Object.FindFirstObjectByType<StageBackgroundController>(FindObjectsInactive.Include);

            if (fallbackController != null)
                backgroundName = fallbackController.ResolveBackgroundPrefabName(nodeData.MapId, nodeData.LayerIndex);
        }

        switch (backgroundName)
        {
            case "St1_00":
                return GameLocalization.Get("battle.location.ruins_outskirts");
            case "St1_01":
                return GameLocalization.Get("battle.location.citadel_passage");
            case "St1_02":
                return GameLocalization.Get("battle.location.inner_plaza");
            case "Share_Restroom":
                return GameLocalization.Get("lobby.rest");
        }

        if (string.Equals(nodeData.Type, "Rest", StringComparison.OrdinalIgnoreCase))
            return GameLocalization.Get("lobby.rest");

        return backgroundName;
    }

    private void AutoFindStageEntryPositionPanelIfNeeded()
    {
        if (positionPanel == null)
        {
            Transform found = FindSceneTransformByName("Position_Intro")
                              ?? FindSceneTransformByName("Position_Panel")
                              ?? FindSceneTransformByName("PositionPanel");
            if (found != null)
                positionPanel = found.gameObject;
        }

        if (positionPanel == null)
            return;

        if (positionPanelCanvasGroup == null)
            positionPanelCanvasGroup = positionPanel.GetComponent<CanvasGroup>();

        if (positionStageText == null)
        {
            Transform stageTransform = FindChildRecursive(positionPanel.transform, "Stage_Text");
            if (stageTransform != null)
                positionStageText = stageTransform.GetComponent<TMP_Text>();
        }

        if (positionNameText == null)
        {
            Transform nameTransform = FindChildRecursive(positionPanel.transform, "Name_Text");
            if (nameTransform != null)
                positionNameText = nameTransform.GetComponent<TMP_Text>();
        }
    }

    private static Transform FindSceneTransformByName(string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return null;

        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        GameObject[] roots = scene.GetRootGameObjects();

        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindChildRecursive(roots[i].transform, targetName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void ResolveStageEntryTexts(string stageId, out string stageLabel, out string stageName)
    {
        switch (stageId?.Trim())
        {
            case "Stage2":
                stageLabel = "2구역";
                stageName = "모르덴 지하수로";
                break;

            case "Stage3":
                stageLabel = "3구역";
                stageName = "아우렐 묘지";
                break;

            case "Stage1":
            default:
                stageLabel = "1구역";
                stageName = "로데른 폐허";
                break;
        }
    }

    public async void OnMapNodeSelected(GeneratedMapNodeData nodeData)
    {
        if (nodeData == null)
            return;

        if (isChangingRoom)
            return;

        if (!MapRuntimeProgressUtility.IsNodeClickableFromCurrentProgress(mapRuntime, nodeData))
        {
            Debug.LogWarning(
                $"[BattleSceneController] Selectable next node validation failed: {nodeData.NodeIndex}");
            return;
        }

        // 방 내용은 실제로 이 노드를 선택한 순간 확정합니다.
        // 지도에 생성만 되고 지나가지 않은 방은 중복 방지 이력에 포함되지 않습니다.
        List<MapData> mapPool = DataManager.Instance.MapDatabase.GetAll();
        MapData resolvedMap = MapRoomSelectionResolver.ResolveForVisit(nodeData, mapRuntime, mapPool,
            DataManager.Instance.EventDatabase);
        if (resolvedMap == null && mapRuntime.ExpeditionRoute != null)
        {
            Debug.LogError($"[BattleSceneController] No unused map for {nodeData.Type} on layer {nodeData.LayerIndex}.", this);
            return;
        }
        MapRoomSelectionResolver.ApplyToNode(nodeData, resolvedMap);

        if (!string.IsNullOrWhiteSpace(nodeData.StageId))
            mapRuntime.CurrentStage = nodeData.StageId;
        mapRuntime.CurrentMapId = nodeData.MapId;
        mapRuntime.CurrentNodeIndex = nodeData.NodeIndex;

        string nodeKey = nodeData.NodeIndex.ToString();

        if (!mapRuntime.VisitedMapIds.Contains(nodeKey))
            mapRuntime.VisitedMapIds.Add(nodeKey);

        mapRuntimeStore.Set(mapRuntime);
        CaptureNewRoomEntry(nodeData);

        RelicTrace.Log(
            $"[BattleSceneController] Map Selected: " +
            $"{nodeData.MapId} / Node:{nodeData.NodeIndex} / {nodeData.Type}"
        );

        bool isBattleNode = IsBattleNode(nodeData);
        await PlayMapToRoomTransitionAsync(
            () =>
            {
                CleanupCompletedBattleRoom();
                deferBattlePartyEntryUntilUncover = isBattleNode;
                HandleSelectedMap(nodeData);

                if (!isBattleNode)
                    StartSharedPartyEntryTransitionIfNeeded();
            },
            () =>
            {
                if (!isBattleNode)
                    return;

                PlayPreparedBattleRoomPartyEntry();
                deferBattlePartyEntryUntilUncover = false;
            });

        CountPresentedRoomEntry(nodeData);
        PlayRoomPanelEntranceIfNeeded();
    }

    public void OnMapNodeSelectedByIndex(int nodeIndex)
    {
        if (mapRuntime?.GeneratedNodes == null)
            return;

        for (int i = 0; i < mapRuntime.GeneratedNodes.Count; i++)
        {
            GeneratedMapNodeData node = mapRuntime.GeneratedNodes[i];
            if (node == null || node.NodeIndex != nodeIndex)
                continue;

            OnMapNodeSelected(node);
            return;
        }

        Debug.LogWarning($"[BattleSceneController] Map node not found: {nodeIndex}");
    }

    /// <summary>
    /// 튜토리얼 고정 루트에서 지도를 열지 않고 지정한 MapId의 방으로 바로 이동합니다.
    /// 전투/이벤트 실행은 기존 BattleScene 기능을 그대로 사용합니다.
    /// </summary>
    public async void OpenTutorialMapDirect(string mapId, System.Action onCovered = null)
    {
        if (isChangingRoom || string.IsNullOrWhiteSpace(mapId) || DataManager.Instance == null)
            return;

        BattleRuntimeData battle = DataManager.Instance.BattleRuntimeStore?.Get();
        if (battle?.IsTutorialBattle != true)
        {
            Debug.LogWarning($"[BattleSceneController] Tutorial direct route requested outside tutorial: {mapId}");
            return;
        }

        if (DataManager.Instance.MapDatabase == null ||
            !DataManager.Instance.MapDatabase.TryGet(mapId, out MapData mapData) ||
            mapData == null)
        {
            Debug.LogError($"[BattleSceneController] Tutorial map data not found: {mapId}");
            return;
        }

        if (mapRuntimeStore == null)
            mapRuntimeStore = DataManager.Instance.MapRuntimeStore;

        mapRuntime = mapRuntimeStore?.Get();
        if (mapRuntime == null)
        {
            Debug.LogError("[BattleSceneController] Tutorial map runtime is missing.");
            return;
        }

        int nextNodeIndex = Mathf.Max(0, mapRuntime.CurrentNodeIndex + 1);
        var nextNode = new GeneratedMapNodeData
        {
            NodeIndex = nextNodeIndex,
            LayerIndex = nextNodeIndex,
            MapId = mapData.MapId,
            Type = mapData.Type,
            EventId = mapData.EventId,
            IsMapIdOverride = true,
            Position = Vector2.zero,
            NextNodeIndices = new List<int>()
        };

        mapRuntime.GeneratedNodes ??= new List<GeneratedMapNodeData>();
        mapRuntime.GeneratedNodes.RemoveAll(node => node != null && node.NodeIndex == nextNodeIndex);
        mapRuntime.GeneratedNodes.Add(nextNode);
        mapRuntime.CurrentMapId = nextNode.MapId;
        mapRuntime.CurrentNodeIndex = nextNode.NodeIndex;
        mapRuntime.CurrentStage = string.IsNullOrWhiteSpace(mapData.Stage)
            ? mapRuntime.CurrentStage
            : mapData.Stage.Trim();
        mapRuntime.VisitedMapIds ??= new List<string>();

        string nodeKey = nextNode.NodeIndex.ToString();
        if (!mapRuntime.VisitedMapIds.Contains(nodeKey))
            mapRuntime.VisitedMapIds.Add(nodeKey);

        mapRuntimeStore.Set(mapRuntime);
        CaptureNewRoomEntry(nextNode);
        HideMapPanelImmediate();

        RelicTrace.Log(
            $"[BattleSceneController] Tutorial direct room: {nextNode.MapId} / Node:{nextNode.NodeIndex} / {nextNode.Type}");

        // Use the same deferred walking entrance as a normal map-to-battle transition.
        // The direct tutorial route otherwise never calls PlayPreparedPartyEntry().
        bool isBattleNode = IsBattleNode(nextNode);
        GameObject roomToKeepVisible = FindActiveRoomObject();
        await PlayMapToRoomTransitionAsync(
            () =>
            {
                onCovered?.Invoke();

                if (roomToKeepVisible == battleRoom)
                    CleanupCompletedBattleRoom();

                HideMapPanelImmediate();
                deferBattlePartyEntryUntilUncover = isBattleNode;
                HandleSelectedMap(nextNode);
                if (!isBattleNode)
                    StartSharedPartyEntryTransitionIfNeeded();
            },
            () =>
            {
                if (!isBattleNode)
                    return;

                PlayPreparedBattleRoomPartyEntry();
                deferBattlePartyEntryUntilUncover = false;
            });

        CountPresentedRoomEntry(nextNode);
        PlayPendingRoomIntroText();
        PlayRoomPanelEntranceIfNeeded();
        UpdateLastActiveRoomState();
    }

    public void ShowExpeditionCompletion()
    {
        ExplorationResultPanelUI resultPanel =
            Object.FindFirstObjectByType<ExplorationResultPanelUI>(FindObjectsInactive.Include);
        if (resultPanel == null)
        {
            Debug.LogError("[BattleSceneController] ExplorationResultPanelUI is missing.", this);
            return;
        }

        BattleRewardCollector.Instance?.Clear();
        resultPanel.Open();
    }

    public void ReturnToMap()
    {
        ReturnToMap(null);
    }

    public void ReturnToMap(System.Action onCovered) => ReturnToMap(onCovered, false);

    public async void ReturnToMap(System.Action onCovered, bool fromBattleReward)
    {
        if (isChangingRoom)
            return;

        GameObject roomToKeepVisible = FindActiveRoomObject();
        bool battleToMap = fromBattleReward && battleRoom != null && roomToKeepVisible == battleRoom;
        // 휴식방도 이벤트방처럼 전환 연출 없이 제자리에서 맵 선택을 엽니다.
        bool restToMap = restRoom != null && roomToKeepVisible == restRoom;
        if ((battleToMap || restToMap || (eventRoom != null && roomToKeepVisible == eventRoom)) && battleMapPanel != null &&
            !(MapRuntimeProgressUtility.IsExpeditionEnd(mapRuntime) &&
              MapRuntimeProgressUtility.IsCurrentNodeCleared(mapRuntime)) &&
            !DemoBattleEndingPolicy.ShouldShow(DataManager.Instance?.BattleRuntimeStore?.Get(), mapRuntime))
        {
            ShowMapInPlace(onCovered, battleToMap, restToMap);
            return;
        }

        await PlayRoomToMapTransitionAsync(() =>
        {
            // 전환 화면이 방을 완전히 가린 시점에만 외부 UI 정리를 허용합니다.
            onCovered?.Invoke();

            BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.Get();
            if (MapRuntimeProgressUtility.IsExpeditionEnd(mapRuntime) &&
                MapRuntimeProgressUtility.IsCurrentNodeCleared(mapRuntime))
            {
                HideMapPanelImmediate();
                ShowExpeditionCompletion();
                return;
            }

            if (DemoBattleEndingPolicy.ShouldShow(battleRuntime, mapRuntime))
            {
                HideMapPanelImmediate();
                ShowExpeditionCompletion();
                return;
            }

            PrepareRoomForMapSelection(roomToKeepVisible);
            OpenMapPanelImmediate(waitForReveal: true, fromBattle: fromBattleReward);
        });

        UpdateLastActiveRoomState();
    }

    public void ReturnToMapPanel()
    {
        ReturnToMap();
    }

    public void OnBattleMapPanelEnabledExternally(GameObject enabledMapPanelObject)
    {
        if (!autoDetectReturnToMap)
            return;

        if (!isStarted)
            return;

        if (isOpeningMapFromController)
            return;

        if (battleMapPanel == null)
            return;

        if (enabledMapPanelObject != battleMapPanel.gameObject)
            return;

        if (isAutoReturningToMap)
        {
            HideMapPanelImmediate();
            return;
        }

        if (isChangingRoom)
            return;

        GameObject activeRoomObject = FindActiveRoomObject();
        if (activeRoomObject != null)
            lastActiveRoomLastFrame = activeRoomObject;

        GameObject roomToKeepVisible = autoReturnRoomToKeepVisible != null
            ? autoReturnRoomToKeepVisible
            : activeRoomObject != null
                ? activeRoomObject
                : lastActiveRoomLastFrame;

        if (roomToKeepVisible != null)
        {
            HideMapPanelImmediate();
            _ = PlayAutoRoomToMapTransitionFromCurrentRoomAsync(roomToKeepVisible);
            return;
        }

        if (!wasAnyRoomActiveLastFrame && !IsAnyRoomActive())
            return;

        _ = PlayAutoRoomToMapAlreadyCoveredTransitionAsync();
    }

    public void OnBattleRoomDisabledExternally(GameObject disabledRoomObject)
    {
        if (!autoDetectReturnToMap)
            return;

        if (!isStarted)
            return;

        if (disabledRoomObject == null)
            return;

        if (isChangingRoom || isOpeningMapFromController || isRestoringExternallyDisabledRoom)
            return;

        if (isAutoReturningToMap)
            return;

        if (!IsRoomObject(disabledRoomObject))
            return;

        autoReturnRoomToKeepVisible = disabledRoomObject;
        RestoreRoomObjectImmediate(disabledRoomObject);
        HideMapPanelImmediate();

        _ = PlayAutoRoomToMapTransitionFromCurrentRoomAsync(disabledRoomObject);
    }

    private async Task PlayAutoRoomToMapTransitionFromCurrentRoomAsync(GameObject roomToKeepVisible)
    {
        if (isChangingRoom)
            return;

        if (roomToKeepVisible == null)
            return;

        isAutoReturningToMap = true;
        autoReturnRoomToKeepVisible = roomToKeepVisible;
        RestoreRoomObjectImmediate(roomToKeepVisible);
        HideMapPanelImmediate();

        await PlayRoomToMapTransitionAsync(() =>
        {
            isAutoReturningToMap = false;
            autoReturnRoomToKeepVisible = null;
            PrepareRoomForMapSelection(roomToKeepVisible);
            OpenMapPanelImmediate(waitForReveal: true,
                fromBattle: battleRoom != null && roomToKeepVisible == battleRoom);
        });

        isAutoReturningToMap = false;
        autoReturnRoomToKeepVisible = null;
        UpdateLastActiveRoomState();
    }

    private async Task PlayAutoRoomToMapTransitionAsync()
    {
        if (isChangingRoom)
            return;

        GameObject roomToKeepVisible = FindActiveRoomObject();
        if (roomToKeepVisible == null)
        {
            await PlayAutoRoomToMapAlreadyCoveredTransitionAsync();
            return;
        }

        await PlayAutoRoomToMapTransitionFromCurrentRoomAsync(roomToKeepVisible);
    }

    private async Task PlayAutoRoomToMapAlreadyCoveredTransitionAsync()
    {
        if (isChangingRoom)
            return;

        await PlayRoomToMapAlreadyCoveredTransitionAsync(() =>
        {
            GameObject roomToKeepVisible = FindActiveRoomObject() ?? lastActiveRoomLastFrame;
            PrepareRoomForMapSelection(roomToKeepVisible);
            OpenMapPanelImmediate(waitForReveal: true,
                fromBattle: battleRoom != null && roomToKeepVisible == battleRoom);
        });

        UpdateLastActiveRoomState();
    }

    private async Task PlayMapToRoomTransitionAsync(
        System.Action onCovered,
        System.Action onUncoverStarted = null)
    {
        isChangingRoom = true;
        try
        {
            Task mapPartyExitTask = keepingBattleActors ? PlayActiveRoomPartyExitAsync() : PlaySharedPartyExitAsync();

            if (battleTransition == null)
            {
                await mapPartyExitTask;
                onCovered?.Invoke();
                onUncoverStarted?.Invoke();
                PlayPendingRoomIntroText();
                return;
            }

            await Task.WhenAll(
                battleTransition.PlayMapToRoomAsync(onCovered, onUncoverStarted),
                mapPartyExitTask);
            PlayPendingRoomIntroText();
        }
        finally
        {
            isChangingRoom = false;
            UpdateLastActiveRoomState();
        }
    }

    private async Task PlayRoomToMapTransitionAsync(System.Action onCovered)
    {
        isChangingRoom = true;
        try
        {
            Task partyExitTask = PlayActiveRoomPartyExitAsync();

            if (battleTransition == null)
            {
                await partyExitTask;
                onCovered?.Invoke();
                RevealMapChoices();
                return;
            }

            await Task.WhenAll(
                battleTransition.PlayRoomToMapAsync(onCovered, RevealMapChoices),
                partyExitTask);
        }
        finally
        {
            isChangingRoom = false;
            UpdateLastActiveRoomState();
        }
    }

    private BattleRoomPartyTransitionPresenter ResolveActiveBattleRoomPartyTransitionPresenter()
    {
        if (battleRoom == null || !battleRoom.activeInHierarchy)
            return null;

        return battleRoom.GetComponentInChildren<BattleRoomPartyTransitionPresenter>(true);
    }

    private static bool IsInitialTutorialBattleRoom()
    {
        DataManager data = DataManager.Instance;
        if (data?.BattleRuntimeStore?.Get()?.IsTutorialBattle != true) return false;
        string firstMapId = TutorialMapRoute.FirstMapId;
        string currentMapId = data.MapRuntimeStore?.Get()?.CurrentMapId;
        return !string.IsNullOrWhiteSpace(firstMapId) &&
               string.Equals(firstMapId, currentMapId, StringComparison.OrdinalIgnoreCase);
    }

    private Transform GetRoomActorRoot(GameObject room)
    {
        if (room == null)
            return null;
        if (room == battleRoom && room.TryGetComponent(out BattleRoomLoader loader) && loader.BattleView != null)
            return loader.BattleView.transform;
        return room.transform;
    }

    private Task PlayActiveRoomPartyExitAsync()
    {
        // Rest rooms change scenes without the party walking off screen.
        if (restRoom != null && restRoom.activeInHierarchy)
            return Task.CompletedTask;

        // The initial tutorial battle uses TutorialMode's exit presenter;
        // subsequent tutorial battles use BattleRoom's normal exit presenter.
        if (battleRoom != null && battleRoom.activeInHierarchy &&
            IsInitialTutorialBattleRoom())
        {
            TutorialPartyTransitionPresenter tutorialPresenter =
                Object.FindFirstObjectByType<TutorialPartyTransitionPresenter>(FindObjectsInactive.Include);
            return tutorialPresenter != null
                ? tutorialPresenter.PlayExitAsync(GetRoomActorRoot(battleRoom))
                : Task.CompletedTask;
        }

        BattleRoomPartyTransitionPresenter battlePresenter =
            ResolveActiveBattleRoomPartyTransitionPresenter();
        if (battlePresenter != null)
            return battlePresenter.PlayExitAsync(GetRoomActorRoot(battleRoom));

        return PlaySharedPartyExitAsync();
    }

    private Transform[] GetPartyTransitionRoots()
    {
        var roots = new List<Transform>(4);
        if (sharedPartyPresentationRoot != null && sharedPartyPresentationRoot.activeInHierarchy)
            roots.Add(sharedPartyPresentationRoot.transform);
        else if (sharedPartyPresentationRoot == null)
            sharedRoomPresentationController?.AddActivePartyRoots(roots);

        Transform room = GetRoomActorRoot(FindActiveRoomObject());
        if (room != null && room.gameObject.activeInHierarchy)
            roots.Add(room);
        return roots.ToArray();
    }

    private Task PlaySharedPartyExitAsync()
    {
        // RestRoom uses stationary character spawn points: no exit walk animation.
        if (restRoom != null && restRoom.activeInHierarchy)
        {
            sharedPartyEntryPrepared = false;
            return Task.CompletedTask;
        }
        sharedPartyEntryPrepared = false;
        AutoFindSharedRoomPresentationIfNeeded();
        if (sharedPartyTransitionPresenter == null)
        {
            return Task.CompletedTask;
        }

        Transform[] roots = GetPartyTransitionRoots();
        if (roots.Length == 0)
            return Task.CompletedTask;

        return sharedPartyTransitionPresenter.PlayExitAsync(roots);
    }

    private void StartSharedPartyEntryTransitionIfNeeded()
    {
        // RestRoom creates stationary party actors at its own spawn points.
        // The post-transition entry callback must not animate those actors.
        if (restRoom != null && restRoom.activeInHierarchy)
        {
            sharedPartyEntryPrepared = false;
            return;
        }

        if (battleRoom != null && battleRoom.activeInHierarchy)
            return;

        if (!sharedPartyEntryPrepared)
            PrepareSharedPartyEntryIfNeeded();

        if (sharedPartyTransitionPresenter == null ||
            !sharedPartyEntryPrepared ||
            sharedPartyTransitionPresenter.IsPlaying)
        {
            return;
        }

        sharedPartyEntryPrepared = false;
        _ = sharedPartyTransitionPresenter.PlayPreparedEntryAsync();
    }

    private void PlayPreparedBattleRoomPartyEntry()
    {
        // The transition uncover callback can run before the room intro/load gate
        // completes. PlayPreparedPartyEntry would otherwise consume the request
        // before BattleRoomLoader has created/prepared its party actors.
        StartCoroutine(PlayPreparedBattleRoomPartyEntryWhenReady());
    }

    private IEnumerator PlayPreparedBattleRoomPartyEntryWhenReady()
    {
        BattleRoomLoader loader = battleRoom != null
            ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
            : null;
        if (loader == null)
        {
            Debug.LogWarning("[BattleSceneController] BattleRoomLoader is missing; cannot play party entry.", this);
            yield break;
        }

        while (battleRoom != null && battleRoom.activeInHierarchy && !loader.IsLoaded)
            yield return null;

        if (battleRoom == null || !battleRoom.activeInHierarchy || !loader.IsLoaded)
            yield break;

        bool isTutorialBattle = DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true;
        loader.PlayPreparedPartyEntry(isTutorialBattle ? battleTransition : null);

        // Both continuing a run and restoring a run must reach the same tutorial
        // initialization after the entry presentation. The deferred entry route
        // does not call BeginDeferredTutorialSequence during LoadBattle.
        if (isTutorialBattle)
        {
            yield return null; // Allow the presenter to enter its playing state.
            BattleRoomPartyTransitionPresenter entryPresenter =
                ResolveActiveBattleRoomPartyTransitionPresenter();
            while (entryPresenter != null && entryPresenter.IsPlaying &&
                   battleRoom != null && battleRoom.activeInHierarchy)
                yield return null;

            if (battleRoom != null && battleRoom.activeInHierarchy && loader.IsLoaded)
                loader.BeginDeferredTutorialSequence();
        }
    }

    private void PrepareSharedPartyEntryIfNeeded()
    {
        // RestRoom owns its character positions; never apply shared entry offsets.
        if (restRoom != null && restRoom.activeInHierarchy)
        {
            sharedPartyEntryPrepared = false;
            return;
        }

        if (battleRoom != null && battleRoom.activeInHierarchy)
            return;

        AutoFindSharedRoomPresentationIfNeeded();
        if (sharedPartyTransitionPresenter == null)
        {
            return;
        }

        Transform[] roots = GetPartyTransitionRoots();
        if (roots.Length == 0)
            return;

        sharedPartyTransitionPresenter.PrepareEntry(roots);
        sharedPartyEntryPrepared = true;
    }

    private async Task PlayRoomToMapAlreadyCoveredTransitionAsync(System.Action onCovered)
    {
        isChangingRoom = true;
        try
        {
            if (battleTransition == null)
            {
                onCovered?.Invoke();
                RevealMapChoices();
                return;
            }

            await battleTransition.PlayRoomToMapAlreadyCoveredAsync(onCovered, RevealMapChoices);
        }
        finally
        {
            isChangingRoom = false;
            UpdateLastActiveRoomState();
        }
    }

    public void ApplyNetworkMapRuntime(MapRuntimeData runtime)
    {
        if (runtime == null || DataManager.Instance == null)
            return;

        if (mapRuntimeStore == null)
            mapRuntimeStore = DataManager.Instance.MapRuntimeStore;

        mapRuntime = runtime;
        bool isCurrentNodeCleared = MapRuntimeProgressUtility.IsCurrentNodeCleared(mapRuntime);

        if (lastNetworkAppliedNodeIndex == mapRuntime.CurrentNodeIndex &&
            lastNetworkAppliedNodeCleared == isCurrentNodeCleared)
        {
            return;
        }

        lastNetworkAppliedNodeIndex = mapRuntime.CurrentNodeIndex;
        lastNetworkAppliedNodeCleared = isCurrentNodeCleared;

        if (mapRuntime.CurrentNodeIndex >= 0 && !isCurrentNodeCleared)
        {
            GeneratedMapNodeData currentNode = MapRuntimeProgressUtility.FindCurrentNode(mapRuntime);
            if (currentNode != null)
            {
                forceNextBattleRoomLoad = IsBattleNode(currentNode);
                CaptureNewRoomEntry(currentNode);
                if (keepingBattleActors) CleanupCompletedBattleRoom();
                HideMapPanelImmediate();
                HandleSelectedMap(currentNode);
                StartSharedPartyEntryTransitionIfNeeded();
                CountPresentedRoomEntry(currentNode);
                PlayPendingRoomIntroText();
                PlayRoomPanelEntranceIfNeeded();
                UpdateLastActiveRoomState();
                return;
            }
        }

        CloseAllRooms();
        OpenMapPanelImmediate();
        UpdateLastActiveRoomState();
    }

    private void CaptureNewRoomEntry(GeneratedMapNodeData node)
    {
        if (IsBattleNode(node))
            BattleNodeRandom.BeginCombat(mapRuntime);
        CaptureRoomEntrySaveCheckpoint();
    }

    private void CaptureRoomEntrySaveCheckpoint()
    {
        // 방 선택 시점에는 체크포인트만 저장합니다. 침식도는 화면 공개 후 증가합니다.
        SaveSystem.Instance?.CaptureBattleRoomEntryCheckpoint();
    }

    private void CountPresentedRoomEntry(GeneratedMapNodeData nodeData)
    {
        if (nodeData != null)
            StartCoroutine(CountRoomEntryAfterReveal(nodeData));
    }

    private IEnumerator CountRoomEntryAfterReveal(GeneratedMapNodeData nodeData)
    {
        // 씬 전환 및 튜토리얼 입장 연출이 끝난 다음 프레임에 +3을 표시합니다.
        yield return null;
        SceneFlowManager flow = SceneFlowManager.Instance;
        while (flow != null && flow.IsLoading)
            yield return null;
        CanvasMaterialSceneTransition transition = CanvasMaterialSceneTransition.Instance;
        while (transition != null && transition.IsPlaying)
            yield return null;
        yield return null;
        BattleErosionRuntimeService.CountRoomEntry(nodeData);
    }

    private void SetupBattleErosionGauge()
    {
        Transform menuRoot = FindSceneTransformByName("MenuRoot");
        if (menuRoot == null)
            return;

        Transform erosionRoot = null;
        for (int i = 0; i < menuRoot.childCount; i++)
        {
            Transform child = menuRoot.GetChild(i);
            if (child != null && child.name == "Erosion")
            {
                erosionRoot = child;
                break;
            }
        }

        if (erosionRoot == null)
            return;

        BattleErosionGaugeUI gauge = erosionRoot.GetComponent<BattleErosionGaugeUI>();
        if (gauge == null)
        {
            Debug.LogWarning(
                "[BattleSceneController] MenuRoot/Erosion에 BattleErosionGaugeUI가 없습니다. " +
                "Erosion 오브젝트에 컴포넌트를 직접 추가하고 Fill/Value를 연결해 주세요.");
            return;
        }

        gauge.Initialize();
    }

    private void HandleSelectedMap(GeneratedMapNodeData nodeData)
    {
        if (nodeData == null)
            return;

        string stage = DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentStage;
        bool hasBattleMap = false;
        if (DataManager.Instance?.MapDatabase != null &&
            DataManager.Instance.MapDatabase.TryGet(nodeData.MapId, out MapData selectedMap) &&
            selectedMap != null)
        {
            stage = selectedMap.Stage;
            hasBattleMap = !string.IsNullOrWhiteSpace(selectedMap.BattleMapId) && selectedMap.BattleMapId != "0";
        }

        BattleRoomSelected?.Invoke(
            string.IsNullOrWhiteSpace(stage) ? defaultStage : stage,
            nodeData.Type,
            hasBattleMap);
        switch (nodeData.Type)
        {
            case "Common":
            case "Elite":
                OpenBattleMap(nodeData);
                break;

            case "Boss":
                OpenBossBattle(nodeData);
                break;

            case "Rest":
                OpenRestEvent(nodeData);
                break;

            case "Shop":
                OpenSpecialEvent(nodeData);
                break;

            case "Start":
                OpenSpecialEvent(nodeData);
                break;

            case "Special":
                OpenSpecialEvent(nodeData);
                break;

            // Tutorial rooms are routed by valid map content, not by the Tutorial type alone.
            case "Tutorial":
                if (IsBattleNode(nodeData))
                    OpenBattleMap(nodeData);
                else if (IsTutorialEventNode(nodeData))
                    OpenSpecialEvent(nodeData);
                else
                    Debug.LogError($"[BattleSceneController] Tutorial map has no valid BattleMapId or EventId: {nodeData.MapId}", this);
                break;

            default:
                Debug.LogWarning($"[BattleSceneController] Unhandled map node type: {nodeData.Type}");
                break;
        }
    }

    private void OpenBattleMap(GeneratedMapNodeData nodeData)
    {
        RelicTrace.Log($"[BattleSceneController] Battle room start: {nodeData.MapId}");
        pendingBattleRoomUsesBossIntro = false;
        pendingRoomIntroMessage = playBattleRoomIntroFromSceneController
            ? "battle.intro.battle_start"
            : null;
        ShowRoomBackground(battleRoom, nodeData);
        SetBack2TurnNumber(1);
        OpenRoom(battleRoom, "BattleRoom");
        ApplyRoomVisual(battleRoom, nodeData);
    }

    private void OpenBossBattle(GeneratedMapNodeData nodeData)
    {
        RelicTrace.Log($"[BattleSceneController] Boss battle start: {nodeData.MapId}");
        bool alreadyIntroduced = SaveSystem.Instance != null &&
            SaveSystem.Instance.WasBossIntroStartedForNode(nodeData.NodeIndex, nodeData.MapId);

        pendingBattleRoomUsesBossIntro = !alreadyIntroduced;
        if (!alreadyIntroduced)
            SaveSystem.Instance?.MarkCurrentBossIntroStarted();

        pendingRoomIntroMessage = playBattleRoomIntroFromSceneController
            ? "battle.intro.battle_start"
            : null;
        ShowRoomBackground(battleRoom, nodeData, true, false);
        if (alreadyIntroduced)
        {
            // Fast-forward the reveal VFX and its camera/shake sequence without replaying it.
            AutoFindSharedRoomPresentationIfNeeded();
            if (sharedBackgroundController?.CurrentBattleRoomIntroSequence is TimedObjectRevealSequence reveal)
                reveal.SkipToCompletedState();
        }
        SetBack2TurnNumber(1);
        OpenRoom(battleRoom, "BattleRoom");
        ApplyRoomVisual(battleRoom, nodeData);
    }

    private void OpenRestEvent(GeneratedMapNodeData nodeData)
    {
        RelicTrace.Log($"[BattleSceneController] Rest event start: {nodeData.MapId}");
        pendingBattleRoomUsesBossIntro = false;
        pendingRoomIntroMessage = GameLocalization.Get("battle.intro.rest_area", "휴식 구역");
        ShowRoomBackground(restRoom, nodeData);
        RefreshBack2LocationName(nodeData);
        sharedRoomPresentationController?.RefreshForMap(nodeData.MapId);
        OpenRoom(restRoom, "RestRoom");
        ApplyRoomVisual(restRoom, nodeData);
    }

    private void OpenSpecialEvent(GeneratedMapNodeData nodeData)
    {
        // Use the EventId supplied by the map database for Start, Shop and Special rooms.
        string eventId = EventIdUtility.Normalize(nodeData.EventId);
        // 저장된 지도 노드의 EventId가 구버전이면 현재 Map 데이터의 EventId를 사용합니다.
        if (DataManager.Instance?.MapDatabase != null &&
            DataManager.Instance.MapDatabase.TryGet(nodeData.MapId, out MapData currentMap) &&
            currentMap != null)
        {
            string mappedEventId = EventIdUtility.Normalize(currentMap.EventId);
            if (!string.IsNullOrWhiteSpace(mappedEventId) && mappedEventId != eventId)
            {
                Debug.LogWarning($"[BattleSceneController] Updating stale event mapping: {nodeData.MapId} / {eventId} -> {mappedEventId}");
                eventId = mappedEventId;
                nodeData.EventId = mappedEventId;
            }
        }

        RelicTrace.Log($"[BattleSceneController] Special event start: {nodeData.MapId} / Event:{eventId}");
        pendingBattleRoomUsesBossIntro = false;

        pendingRoomIntroMessage = ResolveEventRoomIntroMessage(nodeData, eventId);
        if (!string.IsNullOrEmpty(nodeData.BackgroundId))
            ShowRoomBackground(eventRoom, nodeData);
        EventRoomController eventController =
            eventRoom != null
                ? eventRoom.GetComponentInChildren<EventRoomController>(true)
                : null;

        if (eventController != null)
            eventController.SetEventId(eventId);

        // EventRoom의 OnEnable에서 이벤트 선택지/연출이 즉시 실행될 수 있으므로
        // MapVisual을 먼저 생성한 뒤 EventRoom을 활성화한다.
        // 이벤트방에 들어올 때 현재 PartyRuntimeStore 기준으로 동료 월드 오브젝트를 다시 생성합니다.
        // 튜토리얼 Event_T_01에서 합류한 헤이즈도 Event_T_02 진입 시 즉시 표시됩니다.
        RefreshBack2LocationName(nodeData);
        sharedRoomPresentationController?.RefreshForMap(nodeData.MapId, true);
        ApplyRoomVisual(eventRoom, nodeData);
        OpenRoom(eventRoom, "EventRoom");
    }

    private static string ResolveEventRoomIntroMessage(GeneratedMapNodeData nodeData, string eventIdOverride = null)
    {
        if (nodeData == null)
            return string.Empty;

        string eventId = EventIdUtility.Normalize(eventIdOverride ?? nodeData.EventId);
        if (string.IsNullOrWhiteSpace(eventId))
            return string.Empty;

        if (DataManager.Instance?.EventDatabase != null &&
            DataManager.Instance.EventDatabase.TryGetEvent(eventId, out EventDefinition definition) &&
            definition != null)
        {
            if (!string.IsNullOrWhiteSpace(definition.EventName))
                return GameDataLocalization.EventName(definition);
        }

        Debug.LogWarning($"[BattleSceneController] EventName을 찾을 수 없습니다: {eventId}");
        return eventId;
    }

    private void PrepareRoomForMapSelection(GameObject completedRoom)
    {
        BattleRoomCleaner cleaner =
            Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        cleaner?.PrepareForMapSelection();

        if (completedRoom == eventRoom && eventRoom != null)
            eventRoom.SetActive(false);

        AutoFindSharedRoomPresentationIfNeeded();
        sharedRoomPresentationController?.RefreshForMapSelection(
            MapRuntimeProgressUtility.FindCurrentNode(mapRuntime)?.MapId);
    }

    public bool TryPlaySharedMapVisualAction(string visualObjectId, string actionId)
    {
        AutoFindSharedRoomPresentationIfNeeded();
        return sharedMapVisualController != null &&
               sharedMapVisualController.TryPlayAction(visualObjectId, actionId);
    }

    public bool TryReverseSharedMapVisualAction(string visualObjectId, string actionId)
    {
        AutoFindSharedRoomPresentationIfNeeded();
        return sharedMapVisualController != null &&
               sharedMapVisualController.TryReverseAction(visualObjectId, actionId);
    }

    private void PlayMapIntroTextOnStart()
    {
        if (!playMapIntroOnStart)
            return;

        if (battleMapIntroText == null)
            AutoFindBattleMapIntroTextIfNeeded();

        if (battleMapIntroText != null)
            battleMapIntroText.Play(GameLocalization.Get("battle.intro.enter_battle_area", "전투 구역"));
    }

    private void PlayPendingRoomIntroText()
    {
        if (string.IsNullOrEmpty(pendingRoomIntroMessage))
            return;

        if (battleMapIntroText == null)
            AutoFindBattleMapIntroTextIfNeeded();

        string message = pendingRoomIntroMessage;
        pendingRoomIntroMessage = null;

        if (battleMapIntroText == null)
            return;

        if (eventRoom != null && eventRoom.activeInHierarchy)
            BattleMapIntroText.PlayRoomIntroSfx();

        // Resolve the battle-start entry only when showing the intro. At room-opening time
        // the locale table can still be loading, which otherwise caches "Untranslated".
        if (string.Equals(message, "battle.intro.battle_start", StringComparison.Ordinal))
        {
            StartCoroutine(PlayBattleStartIntroWhenReady());
            return;
        }

        battleMapIntroText.Play(message);
    }


    private IEnumerator PlayBattleStartIntroWhenReady()
    {
        var initialization = UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation;
        if (!initialization.IsDone)
            yield return initialization;

        var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
        if (locale != null)
        {
            var tableOperation = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase
                .GetTableAsync(GameLocalization.TableName, locale);
            if (!tableOperation.IsDone)
                yield return tableOperation;
        }

        if (battleMapIntroText == null)
            AutoFindBattleMapIntroTextIfNeeded();
        if (battleMapIntroText == null)
            yield break;

        if (locale == null)
        {
            Debug.LogError("[BattleSceneController] Cannot show battle start intro: selected locale is null.", this);
            yield break;
        }

        // Read the actual locale entry asynchronously. A synchronous GameLocalization.Get
        // can return the placeholder even when the String Table is present.
        var messageOperation = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase
            .GetLocalizedStringAsync(GameLocalization.TableName, "battle.intro.battle_start", locale,
                UnityEngine.Localization.Settings.FallbackBehavior.DontUseFallback);
        if (!messageOperation.IsDone)
            yield return messageOperation;

        string translated = messageOperation.Status == UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded
            ? messageOperation.Result : null;
        if (string.IsNullOrWhiteSpace(translated) || translated == "Untranslated" ||
            translated == "미번역" || translated == "未翻译" ||
            translated == "未翻訳" || translated == "Sin traducir" ||
            translated.StartsWith("No translation found for", StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogError($"[BattleSceneController] Could not load 'battle.intro.battle_start' " +
                $"from Text ({locale.Identifier.Code}). Status: {messageOperation.Status}.", this);
            yield break;
        }

        battleMapIntroText.Play(translated);
    }

    private void PlayRoomPanelEntranceIfNeeded()
    {
        if (restRoom != null && restRoom.activeInHierarchy)
        {
            RaiseSection(restRoom.transform as RectTransform);
            return;
        }
        if (eventRoom == null || !eventRoom.activeInHierarchy)
            return;

        EventRoomController eventController =
            eventRoom.GetComponentInChildren<EventRoomController>(true);
        eventController?.PlayEventChoiceEntranceAnimation();
    }

    private void OpenRoom(GameObject roomObject, string roomName)
    {
        mapSelectionPresenter?.Hide();

        if (battleMapPanel != null)
            battleMapPanel.Close();

        SetErosionSelectVisible(false);
        CloseInventoryAndBagPanelsImmediate();
        CloseAllRooms();

        if (roomObject == null)
        {
            Debug.LogWarning($"[BattleSceneController] {roomName} is not assigned.");
            return;
        }

        bool isBattleRoom = roomObject == battleRoom;
        bool isRestRoom = roomObject == restRoom;
        ResetCameraForNonBattleRoom(roomObject, isBattleRoom);
        // RestRoom spawns its own party at its configured allySpawnPoints.
        // Do not display the shared AllyRoot over the RestRoom characters.
        SetSharedPartyPresentationVisible(!isBattleRoom && !isRestRoom);

        if (isBattleRoom)
        {
            sharedPartyEntryPrepared = false;
            SetBattleRoomIntroPlaying(true);
        }
        else if (!isRestRoom)
        {
            // Prepare the shared entrance only for event rooms using AllyRoot.
            PrepareSharedPartyEntryIfNeeded();
        }
        else
        {
            // RestRoom has its own character spawn anchors and no shared entrance.
            sharedPartyEntryPrepared = false;
        }

        SetActiveIfNotNull(characterHud, isBattleRoom || isRestRoom);
        SetCombatControlsVisible(isBattleRoom);
        SetActiveIfNotNull(battleSection, isBattleRoom);
        roomObject.SetActive(true);

        if (isBattleRoom)
            RequestBattleRoomLoadOnce();
    }

    private static void ResetCameraForNonBattleRoom(GameObject roomObject, bool isBattleRoom)
    {
        if (roomObject == null || isBattleRoom)
            return;

        ResetCameraForMap();
    }

    private void CleanupCompletedBattleRoom()
    {
        if (keepingRoomPresentation)
        {
            sharedMapVisualController?.ClearVisuals();
            keepingRoomPresentation = false;
        }
        BattleRoomCleaner cleaner =
            Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        if (keepingBattleActors)
        {
            cleaner?.RemoveCompletedBattleActors();
            keepingBattleActors = false;
        }
        else
        {
            cleaner?.Clean();
        }
    }

    private void RequestBattleRoomLoadOnce()
    {
        if (battleRoom == null)
            return;

        CancelPendingBattleRoomIntro();

        if (pendingBattleRoomUsesBossIntro)
        {
            BattleBossCinematicInputGate.SetIntro(true);
            SetBattleRoomIntroPlaying(true);
            SuppressBattleRoomExecutionUiUntilPlayerInputReady();
            LoadBattleRoomNow();
            deferredBossIntroRoutine = StartCoroutine(PlayDeferredBossIntroRoutine());
            return;
        }

        IBattleRoomIntroSequence introSequence = ResolveBattleRoomIntroSequence();

        if (introSequence == null || introSequence.IsCompleted)
        {
            SetBattleRoomIntroPlaying(false);
        }
        else
        {
            SetBattleRoomIntroPlaying(true);
            SuppressBattleRoomExecutionUiUntilPlayerInputReady();
        }

        battleRoomIntroLoadGate.Request(
            introSequence,
            HandleBattleRoomIntroCompletedAndLoad
        );
    }

    private IBattleRoomIntroSequence ResolveBattleRoomIntroSequence()
    {
        IBattleRoomIntroSequence introSequence =
            BattleRoomIntroSequenceUtility.FindFirst(battleRoom);
        Transform actorRoot = GetRoomActorRoot(battleRoom);
        if (introSequence == null && actorRoot != null && actorRoot.gameObject != battleRoom)
            introSequence = BattleRoomIntroSequenceUtility.FindFirst(actorRoot.gameObject);

        if (introSequence != null)
            return introSequence;

        if (!pendingBattleRoomUsesBossIntro)
            return null;

        AutoFindSharedRoomPresentationIfNeeded();

        introSequence = sharedBackgroundController != null
            ? sharedBackgroundController.CurrentBattleRoomIntroSequence
            : null;

        if (introSequence != null)
            return introSequence;

        return BattleRoomIntroSequenceUtility.FindFirst(sharedRoomRoot);
    }

    private void SuppressBattleRoomExecutionUiUntilPlayerInputReady()
    {
        BattleTurnExecutor[] executors = battleRoom != null
            ? battleRoom.GetComponentsInChildren<BattleTurnExecutor>(true)
            : null;

        if (executors == null || executors.Length == 0)
        {
            executors = Object.FindObjectsByType<BattleTurnExecutor>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        }

        for (int i = 0; i < executors.Length; i++)
            executors[i]?.SuppressBattleExecutionUiUntilPlayerInputReady();
    }

    private void CancelPendingBattleRoomIntro()
    {
        BattleBossCinematicInputGate.SetIntro(false);
        battleRoomIntroLoadGate.Cancel();
        if (pendingBattleRoomUsesBossIntro) CloseBossIntroduceUi();

        if (deferredBossIntroRoutine != null)
        {
            BattleRoomLoader loader = battleRoom != null
                ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
                : null;
            loader?.FindDeferredBossSpawnPresentation()?.CancelPresentation();
            if (activeBossSpawnPresentationRoutine != null)
            {
                StopCoroutine(activeBossSpawnPresentationRoutine);
                activeBossSpawnPresentationRoutine = null;
            }
            if (activeBossRevealSequence != null)
            {
                activeBossRevealSequence.StopSequence();
                activeBossRevealSequence = null;
            }

            StopCoroutine(deferredBossIntroRoutine);
            deferredBossIntroRoutine = null;
        }
    }

    private IEnumerator PlayDeferredBossIntroRoutine()
    {
        // StartCoroutine must return before an early fallback can clear the handle.
        yield return null;

        BattleRoomLoader loader = battleRoom != null
            ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
            : null;

        while (battleRoom != null && battleRoom.activeInHierarchy &&
               loader != null && !loader.IsLoaded)
        {
            yield return null;
        }

        BattleRoomPartyTransitionPresenter partyPresenter =
            ResolveActiveBattleRoomPartyTransitionPresenter();
        while (partyPresenter != null && partyPresenter.IsPlaying)
            yield return null;

        // A resumed encounter must never reach the explicit reveal Play() call.
        if (!pendingBattleRoomUsesBossIntro)
        {
            CompleteDeferredBossIntro();
            yield break;
        }

        CompleteDeferredBossIntro();
    }

    private void CompleteDeferredBossIntro()
    {
        deferredBossIntroRoutine = null;

        BattleRoomLoader loader = battleRoom != null
            ? battleRoom.GetComponentInChildren<BattleRoomLoader>(true)
            : null;
        loader?.CompleteDeferredMonsterSpawn();

        if (!pendingBattleRoomUsesBossIntro)
        {
            FinalizeDeferredBossIntro();
            return;
        }

        BossSpawnPresentation presenter =
            loader?.FindDeferredBossSpawnPresentation();
        preserveBossIntroCameraPoseOnFinalize = false;
        if (presenter != null)
        {
            preserveBossIntroCameraPoseOnFinalize = presenter.KeepsCameraPoseOnPresentationEnd;
            deferredBossIntroRoutine = StartCoroutine(PlayDeferredBossSpawnPresentation(presenter));
            return;
        }

        PlayDeferredBossNameRevealOrFinalize();
    }

    private IEnumerator PlayDeferredBossSpawnPresentation(BossSpawnPresentation presenter)
    {
        // Boss animation/camera and the timed object reveal run concurrently.
        // Both must finish before battle input is unlocked.
        bool bossPresentationCompleted = false;
        activeBossSpawnPresentationRoutine = StartCoroutine(
            PlayBossSpawnPresentationAndNotify(presenter, () => bossPresentationCompleted = true));

        float delay = presenter != null ? presenter.ObjectRevealStartDelay : 0f;
        float elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        AutoFindSharedRoomPresentationIfNeeded();
        // A boss prefab can provide its own introduce UI; otherwise the scene UI (St1) is used.
        IBattleRoomIntroSequence revealSequence = presenter != null && presenter.HasIntroduceUi && sharedBackgroundController != null
            ? presenter.PlayIntroduceUi(sharedBackgroundController.BossIntroduceSceneSequence)
            : null;
        if (revealSequence == null)
        {
            bool revealStarted = sharedBackgroundController != null &&
                sharedBackgroundController.PlayCurrentBossReveal();
            revealSequence = revealStarted
                ? sharedBackgroundController.BossIntroduceSceneSequence
                : null;
        }
        activeBossRevealSequence = revealSequence as TimedObjectRevealSequence;

        while (!bossPresentationCompleted ||
               (activeBossRevealSequence != null && !activeBossRevealSequence.IsCompleted))
        {
            if (activeBossRevealSequence != null && !activeBossRevealSequence.IsCompleted &&
                !activeBossRevealSequence.isActiveAndEnabled)
                activeBossRevealSequence.SkipToCompletedState();
            yield return null;
        }

        activeBossSpawnPresentationRoutine = null;
        activeBossRevealSequence = null;
        FinalizeDeferredBossIntro();
    }

    private IEnumerator PlayBossSpawnPresentationAndNotify(BossSpawnPresentation presenter, Action onComplete)
    {
        if (presenter != null)
            yield return presenter.Play();
        onComplete?.Invoke();
    }

    private void PlayDeferredBossNameRevealOrFinalize()
    {
        // Fallback for boss encounters without a BossSpawnPresentation component.
        deferredBossIntroRoutine = null;

        AutoFindSharedRoomPresentationIfNeeded();
        if (sharedBackgroundController == null ||
            !sharedBackgroundController.PlayCurrentBossReveal())
        {
            FinalizeDeferredBossIntro();
            return;
        }

        IBattleRoomIntroSequence introSequence = sharedBackgroundController.BossIntroduceSceneSequence;
        if (introSequence == null || introSequence.IsCompleted)
        {
            FinalizeDeferredBossIntro();
            return;
        }

        battleRoomIntroLoadGate.Request(introSequence, FinalizeDeferredBossIntro);
    }

    private void CloseBossIntroduceUi()
    {
        var sequence = sharedBackgroundController != null
            ? sharedBackgroundController.BossIntroduceSceneSequence
            : null;
        Transform container = sequence != null ? sequence.transform.parent : null;
        if (container == null || container.name != "BossIntroduceUI") return;
        if (sequence.IsPlaying) sequence.StopSequence();
        container.gameObject.SetActive(false);
        sequence.gameObject.SetActive(false);
    }

    private void FinalizeDeferredBossIntro()
    {
        CloseBossIntroduceUi();
        BattleBossCinematicInputGate.SetIntro(false);
        deferredBossIntroRoutine = null;

        // 보스 연출의 마지막 카메라 위치와 관계없이 일반 전투방 시작 구도로 복귀합니다.
        if (pendingBattleRoomUsesBossIntro && BattleCameraController.Instance != null)
            BattleCameraController.Instance.ForceReturnSceneStartPositionImmediate();

        // The intro gate must not stay armed during boss phase transitions.
        preserveBossIntroCameraPoseOnFinalize = false;
        pendingBattleRoomUsesBossIntro = false;
        SetBattleRoomIntroPlaying(false);
    }

    private void HandleBattleRoomIntroCompletedAndLoad()
    {
        bool finishedBossIntro = pendingBattleRoomUsesBossIntro;

        // Reset the temporary boss-intro framing BEFORE the battle loader
        // starts any character-focus or default-return camera animations.
        if (finishedBossIntro && BattleCameraController.Instance != null)
            BattleCameraController.Instance.ForceReturnSceneStartPositionImmediate();

        LoadBattleRoomNow();
        pendingBattleRoomUsesBossIntro = false;
        SetBattleRoomIntroPlaying(false);
    }

    private static void SetBattleRoomIntroPlaying(bool isPlaying)
    {
        if (IsBattleRoomIntroPlaying == isPlaying)
            return;

        IsBattleRoomIntroPlaying = isPlaying;

        if (isPlaying)
            BattleRoomIntroStarted?.Invoke();
        else
            BattleRoomIntroCompleted?.Invoke();
    }

    private void LoadBattleRoomNow()
    {
        if (battleRoom == null || !battleRoom.activeInHierarchy)
            return;

        BattleRoomLoader loader = battleRoom.GetComponentInChildren<BattleRoomLoader>(true);

        if (loader == null)
        {
            Debug.LogWarning("[BattleSceneController] BattleRoomLoader is missing in BattleRoom.");
            return;
        }

        bool forceReload = forceNextBattleRoomLoad;
        forceNextBattleRoomLoad = false;
        loader.LoadBattleFromSceneController(
            forceReload,
            deferBattlePartyEntryUntilUncover,
            false);
    }

    private static bool HasMappedId(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               !string.Equals(value.Trim(), "0", System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTutorialEventNode(GeneratedMapNodeData node)
    {
        if (node == null || !string.Equals(node.Type, "Tutorial", System.StringComparison.OrdinalIgnoreCase))
            return false;

        DataManager data = DataManager.Instance;
        return data?.MapDatabase != null &&
               data.MapDatabase.TryGet(node.MapId, out MapData mapped) &&
               mapped != null && HasMappedId(mapped.EventId) && !HasMappedId(mapped.BattleMapId);
    }

    private static bool IsBattleNode(GeneratedMapNodeData node)
    {
        if (node == null)
            return false;

        if (!string.Equals(node.Type, "Tutorial", System.StringComparison.OrdinalIgnoreCase))
            return IsBattleNodeType(node.Type);

        DataManager data = DataManager.Instance;
        return data?.MapDatabase != null &&
               data.MapDatabase.TryGet(node.MapId, out MapData mapped) &&
               mapped != null && HasMappedId(mapped.BattleMapId);
    }

    private static bool IsBattleNodeType(string nodeType)
    {
        return nodeType == "Common" ||
               nodeType == "Elite" ||
               nodeType == "Boss";
    }

    private void CloseAllRooms()
    {
        CancelPendingBattleRoomIntro();
        SetBattleRoomIntroPlaying(false);
        CloseInventoryAndBagPanelsImmediate();

        HideRoomObjects();
    }

    private void HideRoomObjects()
    {
        if (restRoom != null)
            restRoom.GetComponentInChildren<RestRoomController>(true)?.ReleaseKeptSpawnRoot();
        SetCombatControlsVisible(false);
        // Direct room changes can bypass the normal covered transition callback.
        if (keepingBattleActors) CleanupCompletedBattleRoom();
        StopSectionEntrance();
        if (!keepRoomPanelsRaised)
        {
            if (restRoom != null) SetSectionY(restRoom.transform as RectTransform, HiddenPanelY);
            if (battleMapPanel != null) SetSectionY(battleMapPanel.transform as RectTransform, HiddenPanelY);
        }
        SetActiveIfNotNull(sharedRoomRoot, true);
        SetActiveIfNotNull(battleRoom, false);
        SetActiveIfNotNull(battleSection, false);
        if (battleSection != null)
            battleSection.GetComponentInParent<BattleCharacterPanelUI>(true)?.SetRewardBagVisible(false);
        SetActiveIfNotNull(hiddenBattleHud, true);
        hiddenBattleHud = null;
        SetActiveIfNotNull(shopSection, false);
        SetActiveIfNotNull(characterHud, false);
        SetActiveIfNotNull(eventRoom, false);
        SetActiveIfNotNull(restRoom, false);
    }

    private void UpdateRoomPanelAutoCloseState()
    {
        if (!closeInventoryAndBagOnRoomActiveChange)
            return;

        GameObject activeRoomObject = FindActiveRoomObject();
        bool anyRoomActive = activeRoomObject != null;

        if (!hasRoomPanelAutoCloseState)
        {
            hasRoomPanelAutoCloseState = true;
            lastAnyRoomActiveForPanelAutoClose = anyRoomActive;
            lastActiveRoomForPanelAutoClose = activeRoomObject;
            return;
        }

        bool roomStateChanged = anyRoomActive != lastAnyRoomActiveForPanelAutoClose ||
                                activeRoomObject != lastActiveRoomForPanelAutoClose;

        if (roomStateChanged)
            CloseInventoryAndBagPanelsImmediate();

        lastAnyRoomActiveForPanelAutoClose = anyRoomActive;
        lastActiveRoomForPanelAutoClose = activeRoomObject;
    }

    private void CloseInventoryAndBagPanelsImmediate()
    {
        if (!closeInventoryAndBagOnRoomActiveChange)
            return;

        InventoryPanelSelectionResetter.ResetAllSelectionsExcept(null);
        // 가방은 이제 BattleHUDCanvas의 bag 탭 안에 고정되어 있어, 예전 메뉴식 '닫힌 위치'로 옮기지 않습니다.
        // CloseBagPanelsImmediate();
    }

    private void CloseBagPanelsImmediate()
    {
        GameObject[] namedBagPanels = FindObjectsByNames(bagPanelObjectNames);

        for (int i = 0; i < namedBagPanels.Length; i++)
            CloseBagPanelImmediate(namedBagPanels[i]);

        BattleBagPanelUI[] bagPanels = Object.FindObjectsByType<BattleBagPanelUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < bagPanels.Length; i++)
        {
            if (bagPanels[i] == null)
                continue;

            CloseBagPanelImmediate(bagPanels[i].gameObject);
        }
    }

    private void CloseBagPanelImmediate(GameObject panelObject)
    {
        if (panelObject == null)
            return;

        ClearSelectedObjectIfChildOf(panelObject);

        if (!panelObject.activeSelf)
            panelObject.SetActive(true);

        RectTransform rect = panelObject.GetComponent<RectTransform>();
        if (rect != null)
            rect.anchoredPosition = new Vector2(bagClosedX, rect.anchoredPosition.y);
    }

    private void ClosePanelGameObjectImmediate(GameObject panelObject)
    {
        if (panelObject == null)
            return;

        ClearSelectedObjectIfChildOf(panelObject);
        UIPanelButton.ClearCurrentOpenedPanelIfPanel(panelObject);

        if (panelObject.activeSelf)
            panelObject.SetActive(false);
    }

    private GameObject[] FindObjectsByNames(string[] names)
    {
        if (names == null || names.Length == 0)
            return System.Array.Empty<GameObject>();

        GameObject[] objects = Object.FindObjectsByType<GameObject>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        System.Collections.Generic.List<GameObject> results = new();

        for (int i = 0; i < objects.Length; i++)
        {
            GameObject candidate = objects[i];

            if (candidate == null)
                continue;

            if (IsNameInList(candidate.name, names))
                results.Add(candidate);
        }

        return results.ToArray();
    }

    private bool IsNameInList(string objectName, string[] names)
    {
        if (string.IsNullOrWhiteSpace(objectName) || names == null)
            return false;

        string normalizedObjectName = NormalizeObjectName(objectName);

        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];

            if (string.IsNullOrWhiteSpace(name))
                continue;

            if (normalizedObjectName == NormalizeObjectName(name))
                return true;
        }

        return false;
    }

    private string NormalizeObjectName(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return string.Empty;

        return objectName.Replace("(Clone)", string.Empty).Trim();
    }

    private void ClearSelectedObjectIfChildOf(GameObject root)
    {
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem == null || eventSystem.currentSelectedGameObject == null || root == null)
            return;

        if (eventSystem.currentSelectedGameObject.transform.IsChildOf(root.transform))
            eventSystem.SetSelectedGameObject(null);
    }

    private void KeepExternalReturnRoomVisibleIfNeeded()
    {
        if (!isAutoReturningToMap)
            return;

        if (autoReturnRoomToKeepVisible != null && !autoReturnRoomToKeepVisible.activeSelf)
            RestoreRoomObjectImmediate(autoReturnRoomToKeepVisible);

        HideMapPanelImmediate();
    }

    private void RestoreRoomObjectImmediate(GameObject roomObject)
    {
        if (roomObject == null)
            return;

        if (roomObject.activeSelf)
            return;

        isRestoringExternallyDisabledRoom = true;
        roomObject.SetActive(true);
        isRestoringExternallyDisabledRoom = false;
    }

    private void UpdateLastActiveRoomState()
    {
        GameObject activeRoomObject = FindActiveRoomObject();
        if (activeRoomObject != null)
            lastActiveRoomLastFrame = activeRoomObject;

        wasAnyRoomActiveLastFrame = activeRoomObject != null;
    }

    private bool IsAnyRoomActive()
    {
        return FindActiveRoomObject() != null;
    }

    private GameObject FindActiveRoomObject()
    {
        if (IsActiveSelf(battleRoom))
            return battleRoom;
        if (IsActiveSelf(eventRoom))
            return eventRoom;

        if (IsActiveSelf(restRoom))
            return restRoom;

        return null;
    }

    private bool IsRoomObject(GameObject target)
    {
        if (target == null)
            return false;

        return target == battleRoom ||
               target == eventRoom ||
               target == restRoom;
    }

    private bool IsMapPanelActive()
    {
        return battleMapPanel != null && battleMapPanel.gameObject.activeSelf;
    }

    private bool IsActiveSelf(GameObject target)
    {
        return target != null && target.activeSelf;
    }

    private void SetActiveIfNotNull(GameObject target, bool active)
    {
        if (target != null)
            target.SetActive(active);
    }

    private void SetSharedPartyPresentationVisible(bool visible)
    {
        AutoFindSharedRoomPresentationIfNeeded();

        if (sharedPartyPresentationRoot == null)
            sharedRoomPresentationController?.SetAllyRootActive(visible);
        else if (sharedPartyPresentationRoot.activeSelf != visible)
            sharedPartyPresentationRoot.SetActive(visible);
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        if (root.name == targetName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null)
                return found;
        }

        return null;
    }
}

public sealed class BattleErosionSelectClickHandler : MonoBehaviour
{
    private Action onClick;
    private RectTransform hoverArea;
    private Image lineImage;
    private Color normalLineColor;
    private bool hasNormalLineColor;
    private bool hovering;

    public void Initialize(Action clickAction, RectTransform backRect)
    {
        onClick = clickAction;
        hoverArea = backRect != null ? backRect : transform as RectTransform;
        Transform line = transform.Find("Line");
        lineImage = line != null ? line.GetComponent<Image>() : null;
        if (lineImage != null && !hasNormalLineColor)
        {
            normalLineColor = lineImage.color;
            hasNormalLineColor = true;
        }
        SetHover(false);
    }

    private void Update()
    {
        if (hoverArea == null)
            return;

        Canvas canvas = hoverArea.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera : null;
        bool inside = RectTransformUtility.RectangleContainsScreenPoint(hoverArea, Input.mousePosition, eventCamera);
        SetHover(inside);
        if (inside && Input.GetMouseButtonDown(0))
            onClick?.Invoke();
    }

    private void OnDisable()
    {
        SetHover(false);
    }

    private void SetHover(bool value)
    {
        if (hovering == value) return;
        hovering = value;
        if (lineImage != null)
            lineImage.color = hovering ? Color.white : normalLineColor;
    }
}


// Independent of the battle execution flag: cinematics must suppress both hover and UI clicks.
public static class BattleBossCinematicInputGate
{
    private static bool introPlaying;
    private static bool phasePlaying;
    public static bool IsBlocked => introPlaying || phasePlaying;
    public static bool IsIntroPlaying => introPlaying;
    public static void SetIntro(bool active) { introPlaying = active; }
    public static void SetPhase(bool active) { phasePlaying = active; }
}

// Blocks battle controls and hides selected HUD panels during boss cinematics.
public sealed class BossCinematicUiRaycastBlocker : MonoBehaviour
{
    internal GameObject BattleLogRoot { private get; set; }

    private sealed class Entry
    {
        public CanvasGroup Group;
        public bool OriginallyEnabled;
        public bool OriginalBlocksRaycasts;
        public bool OriginalInteractable;
        public float OriginalAlpha;
        public bool HideDuringCinematic;
        public bool WasAdded;
    }
    private readonly System.Collections.Generic.List<Entry> entries = new System.Collections.Generic.List<Entry>();
    private bool active;

    private void LateUpdate()
    {
        bool blocked = BattleBossCinematicInputGate.IsBlocked;
        if (blocked && !active) { active = true; CaptureControls(); }
        else if (!blocked && active) { RestoreControls(); active = false; }
        if (blocked)
        {
            if (entries.Count == 0) CaptureControls();
            for (int i = 0; i < entries.Count; ++i)
            {
                Entry entry = entries[i];
                if (entry.Group == null) continue;
                entry.Group.blocksRaycasts = false;
                entry.Group.interactable = false;
                if (entry.HideDuringCinematic)
                {
                    entry.Group.enabled = true;
                    entry.Group.alpha = 0f;
                }
            }
        }
    }

    private void CaptureControls()
    {
        // Hide the whole log without changing the panel toggle or interrupting recording.
        if (BattleLogRoot != null) Add(BattleLogRoot, hideDuringCinematic: true);

        BattleCharacterPanelUI[] panels = Object.FindObjectsByType<BattleCharacterPanelUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleCharacterPanelUI panel in panels)
            if (panel != null) Add(panel.gameObject, hideDuringCinematic: false);

        // The controller is on BattleSlot, which also contains the timeline arrows.
        BattleTimelineController[] timelines = Object.FindObjectsByType<BattleTimelineController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleTimelineController timeline in timelines)
            if (timeline != null) Add(timeline.gameObject, hideDuringCinematic: true);

        BattleConsumablePanelUI[] consumables = Object.FindObjectsByType<BattleConsumablePanelUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleConsumablePanelUI consumable in consumables)
            if (consumable != null) Add(consumable.gameObject, hideDuringCinematic: true);
    }

    private void Add(GameObject target, bool hideDuringCinematic)
    {
        for (int i = 0; i < entries.Count; ++i) if (entries[i].Group != null && entries[i].Group.gameObject == target) return;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        bool added = group == null;
        if (added) group = target.AddComponent<CanvasGroup>();
        entries.Add(new Entry
        {
            Group = group,
            WasAdded = added,
            OriginallyEnabled = group.enabled,
            OriginalBlocksRaycasts = group.blocksRaycasts,
            OriginalInteractable = group.interactable,
            OriginalAlpha = group.alpha,
            HideDuringCinematic = hideDuringCinematic
        });
    }

    private void RestoreControls()
    {
        foreach (Entry entry in entries)
        {
            if (entry.Group == null) continue;
            entry.Group.blocksRaycasts = entry.OriginalBlocksRaycasts;
            entry.Group.interactable = entry.OriginalInteractable;
            if (entry.HideDuringCinematic)
            {
                entry.Group.alpha = entry.OriginalAlpha;
                entry.Group.enabled = entry.OriginallyEnabled;
            }
            if (entry.WasAdded) Destroy(entry.Group);
        }
        entries.Clear();
    }
    private void OnDisable() { RestoreControls(); active = false; BattleBossCinematicInputGate.SetIntro(false); }
    private void OnDestroy() { RestoreControls(); }
}
