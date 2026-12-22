using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleResultChecker : MonoBehaviour
{
    private const float DefeatRewardMultiplier = 0.5f;
    private const string NextStageLabelKey = "ui.battlerewardcanvas.text_tmp.20a196e6";
    private const string ReturnLabelKey = "ui.battlerewardcanvas.text_tmp.3c165545";
    private static readonly Color NextStageUnavailableColor = new Color32(0x77, 0x77, 0x77, 0xFF);

    public static BattleResultChecker Instance { get; private set; }
    public static event System.Action BattleFinished;
    public static event System.Action DefeatStarted;
    public static event System.Action BossVictoryStarted;

    public bool BattleEnded => battleEnded;

    [SerializeField] private BattleRewardResolver rewardResolver;
    [SerializeField] private BattleRewardPanelUI rewardPanel;
    [SerializeField] private ExplorationResultPanelUI explorationResultPanel;
    [SerializeField] private BattleDefeatPresentation defeatPresentation;
    [SerializeField] private GameObject nextButtonRoot;

    [Header("Reward Canvas Sorting")]
    [SerializeField] private int rewardCanvasSortingOrder = 500;

    [Header("Boss Clear Choice")]
    [SerializeField] private GameObject nextStageButtonRoot;
    [SerializeField] private GameObject returnButtonRoot;
    [SerializeField] private string nextStageUnavailableMessage = "아직 입장할 수 없는 구역입니다.";

    private Coroutine battleWinPresentationRoutine;
    private bool battleEnded;
    private Button nextButton;
    private Button nextStageButton;
    private Button returnButton;
    private ButtonAnimationCoroutine nextStageButtonAnimation;
    private System.Action pendingRewardFlowCompletedCallback;

    private void Awake()
    {
        Instance = this;
        EnsureRewardCanvasSorting();
        BindNextButton();
        BindBossClearButtons();
        BindBossClearButtonLocalization();
        SetNextButtonVisible(false);
        SetBossClearChoiceButtonsVisible(false);
    }


    private void EnsureRewardCanvasSorting()
    {
        // BattleRewardCanvas가 BattleHUDCanvas의 BattleSlot보다 항상 앞에 그려지도록
        // 이 패널이 속한 Canvas에 독립적인 정렬 순서를 부여합니다.
        Canvas rewardCanvas = GetComponentInParent<Canvas>(true);
        if (rewardCanvas == null)
            return;

        rewardCanvas.overrideSorting = true;
        rewardCanvas.sortingOrder = rewardCanvasSortingOrder;
    }

    private void OnDisable()
    {
        if (nextButton != null)
            nextButton.onClick.RemoveListener(OnBattleRewardContinueClicked);

        if (nextStageButton != null)
            nextStageButton.onClick.RemoveListener(OnNextStageButtonClicked);

        if (returnButton != null)
            returnButton.onClick.RemoveListener(OnReturnButtonClicked);
    }

    public void ResetBattle()
    {
        if (battleWinPresentationRoutine != null)
        {
            StopCoroutine(battleWinPresentationRoutine);
            battleWinPresentationRoutine = null;
        }
        battleEnded = false;
        pendingRewardFlowCompletedCallback = null;
        SetNextButtonVisible(false);
        SetBossClearChoiceButtonsVisible(false);

        if (BattleRewardCollector.Instance != null)
            BattleRewardCollector.Instance.Clear();
    }

    public void ForceDefeatFromErosion()
    {
        if (battleEnded)
            return;

        battleEnded = true;
        DefeatStarted?.Invoke();
        PrepareBattleFinishedPresentation();
        ResetBattleEffectOnFinish();
        BattleFinished?.Invoke();
        RelicTrace.Log("[BattleResultChecker] Exploration failed: Erosion reached 100.");
        StartCoroutine(ShowDefeatAfterCameraReturn(playPresentation: false));
    }

    public bool EndExplorationForDebug()
    {
        if (battleEnded)
            return false;

        battleEnded = true;
        PrepareBattleFinishedPresentation();
        ResetBattleEffectOnFinish();
        BattleFinished?.Invoke();
        Debug.Log("[BattleResultChecker] Exploration ended by F8 debug shortcut.");
        OpenExplorationResultPanel();
        return true;
    }

    private bool resolvingStandaloneArabellaTransition;

    private IEnumerator CompleteStandaloneArabellaTransition()
    {
        resolvingStandaloneArabellaTransition = true;
        yield return BossPhaseTransition.CompletePendingTransitionRoutine();
        resolvingStandaloneArabellaTransition = false;
        CheckBattleEnd();
    }

    public bool CheckBattleEnd()
    {
        if (battleEnded)
            return false;

        if (IsAllPlayersDead())
        {
            battleEnded = true;
            DefeatStarted?.Invoke();
            PrepareBattleFinishedPresentation();
            ResetBattleEffectOnFinish();
            BattleFinished?.Invoke();
            RelicTrace.Log("[BattleResultChecker] Battle Lose");
            StartCoroutine(ShowDefeatAfterCameraReturn(playPresentation: true));
            return true;
        }

        // Direct HP manipulation and damage routes not using the effect utility
        // must never bypass the phase-one transition.
        MonsterUnit[] unitsForPhaseCheck = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < unitsForPhaseCheck.Length; i++)
            BossPhaseTransition.TryQueueIfDefeated(unitsForPhaseCheck[i]);

        // Never award victory while a phase transition is waiting for the action to finish.
        if (BossPhaseTransition.HasPendingTransition)
        {
            BattleTurnExecutor executor = Object.FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
            if ((executor == null || !executor.IsExecuting) && !resolvingStandaloneArabellaTransition)
                StartCoroutine(CompleteStandaloneArabellaTransition());
            return false;
        }

        if (IsAllMonstersDead())
        {
            battleEnded = true;
            PrepareBattleFinishedPresentation(preserveQueuedChanges: true);
            RestoreIncapacitatedPartyIdleAfterVictory();
            ResetBattleEffectOnFinish();
            // Phase one queues a transition above; only the defeated phase-two boss
            // can trigger the dedicated victory music.
            bool arabellaPhaseTwoDefeated = IsCurrentNodeBoss() &&
                System.Array.Exists(unitsForPhaseCheck, unit =>
                    unit != null && unit.RuntimeData != null &&
                    (unit.RuntimeData.MonsterId == BossPhaseTransition.PhaseTwoMonsterId ||
                     unit.RuntimeData.MonsterId == BossPhaseTransition.LycanPhaseTwoMonsterId) &&
                    unit.RuntimeData.CurrentHP <= 0);
            if (arabellaPhaseTwoDefeated)
                BossVictoryStarted?.Invoke();
            BattleEquipmentEffectService.ApplyBattleEndHealToParty();
            BattleFinished?.Invoke();
            RelicTrace.Log("[BattleResultChecker] Battle Win");

            IReadOnlyList<MonsterRuntimeData> defeatedMonsters =
                BattleRewardCollector.Instance != null
                    ? BattleRewardCollector.Instance.CollectedMonsters
                    : null;

            TrialUnlockProgress.RecordDefeatedMonsters(defeatedMonsters);

            bool isBossNode = IsCurrentNodeBoss();
            if (isBossNode)
            {
                MapRuntimeData runtime = DataManager.Instance?.MapRuntimeStore?.Get();
                TrialUnlockProgress.RecordBossClear(runtime, TrialSelectionState.SelectedMask);
            }

            battleWinPresentationRoutine = StartCoroutine(ShowBattleEndThenReward(isBossNode));
            return true;
        }

        return false;
    }

    private IEnumerator ShowBattleEndThenReward(bool isBossNode)
    {
        // 카메라가 전투 기본 위치로 부드럽게 복귀한 다음 종료 텍스트를 표시합니다.
        yield return ReturnBattleEndCamera();

        // 전투 종료 문구가 시작되는 시점에 전용 SFX를 재생합니다.
        BattleMapIntroText.PlayBattleEndSfx();

        // Wait for the battle-end text to finish before opening the rewards.
        yield return BattleMapIntroText.ShowMessageAndWait(
            GameLocalization.Get("battle.intro.battle_end", "전투 종료"));
        yield return BattleDamageTextPopupUI.WaitForQueuedChanges();
        if (!battleEnded)
            yield break;
        BattleDamageTextPopupUI.ClearBattlePresentation();
        BattleCharacterHUDController.HideAllForBattleEnd();
        MonsterUnit.HideAllTemporaryHUDs();

        // The tutorial dialogue runs only once the reward slots are visible.
        MapRuntimeData tutorialMap = DataManager.Instance?.MapRuntimeStore?.Get();
        bool isFirstTutorialReward =
            (TutorialMapRoute.ShowTutorial || TutorialMapRoute.ShowTutorialGuide) &&
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            string.Equals(tutorialMap?.CurrentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.OpeningBattle), System.StringComparison.OrdinalIgnoreCase);
        if (isFirstTutorialReward && rewardPanel != null)
            rewardPanel.SetTutorialRewardIntroPending(true);

        battleWinPresentationRoutine = null;
        bool isLastTutorialBattle =
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            TutorialMapRoute.IsLastRoom(DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId);
        if (isLastTutorialBattle)
        {
            if (!OpenRewardPanel(CompleteTutorialBattle, requireContinueButton: true))
                CompleteTutorialBattle();
        }
        else if (isBossNode)
        {
            bool endsExpedition = ShouldEndAfterBossReward();
            System.Action complete = endsExpedition ? OpenLayeredExpeditionResult : ShowBossClearChoiceButtons;
            if (!OpenRewardPanel(complete, requireContinueButton: endsExpedition))
                complete();
        }
        else
        {
            OpenRewardPanel();
        }

        if (isFirstTutorialReward && rewardPanel != null && rewardPanel.isActiveAndEnabled)
        {
            // Let every RewardSlot finish its sequential spawn and reveal before dialogue.
            yield return rewardPanel.WaitForAllRewardSlotsRevealed();
            TutorialBattleSequence tutorial = Object.FindFirstObjectByType<TutorialBattleSequence>(FindObjectsInactive.Include);
            if (tutorial != null)
                yield return tutorial.PlayVictoryDialogueAndGuide(TutorialMapRoute.GetMapId(TutorialRoomProfile.OpeningBattle));
            else
                Debug.LogWarning("[BattleResultChecker] TutorialBattleSequence missing; victory dialogue skipped.", this);
            rewardPanel.SetTutorialRewardIntroPending(false);
        }
    }

    private IEnumerator ShowDefeatAfterCameraReturn(bool playPresentation)
    {
        yield return ReturnBattleEndCamera();
        if (!battleEnded)
            yield break;

        if (!playPresentation)
        {
            OpenDefeatExplorationResultPanel();
            yield break;
        }

        defeatPresentation ??= Object.FindFirstObjectByType<BattleDefeatPresentation>(
            FindObjectsInactive.Include);

        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        if (defeatPresentation == null ||
            !defeatPresentation.Play(characters, OpenDefeatExplorationResultPanel))
        {
            OpenDefeatExplorationResultPanel();
        }
    }

    private static IEnumerator ReturnBattleEndCamera()
    {
        BattleCameraController cameraController = BattleCameraController.Instance;
        if (cameraController != null && cameraController.isActiveAndEnabled)
            yield return cameraController.ReturnSceneStartSmooth();
    }

    private static void ResetBattleEffectOnFinish()
    {
        BattleEffectPlaneRotation[] rotations = Object.FindObjectsByType<BattleEffectPlaneRotation>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleEffectPlaneRotation rotation in rotations)
            if (rotation != null)
                rotation.StopHitEffect();

        BattleEffectPlaneSlideController[] slides = Object.FindObjectsByType<BattleEffectPlaneSlideController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BattleEffectPlaneSlideController slide in slides)
            if (slide != null)
                slide.ForceResetToReservePositionInstant();
    }

    // Only a successful battle returns incapacitated party members to an Idle presentation.
    // Do not change CurrentHP: combat incapacity and run statistics remain intact.
    private static void RestoreIncapacitatedPartyIdleAfterVictory()
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];
            if (character == null || !character.gameObject.activeInHierarchy ||
                character.RuntimeData?.IsDead != true)
                continue;

            BattleUnitAnimator animator = character.GetComponentInChildren<BattleUnitAnimator>(true);
            if (animator != null)
                animator.PlayIdle();
        }
    }

    private static void PrepareBattleFinishedPresentation(bool preserveQueuedChanges = false)
    {
        BattleDamageTextPopupUI.ClearBattlePresentation(preserveQueuedChanges);
        BattleCharacterHUDController.HideAllForBattleEnd();
        MonsterUnit.HideAllTemporaryHUDs();

        // 마지막 행동 애니메이션이 남아 있지 않도록 생존 유닛을 즉시 Idle로 복귀시킵니다.
        BattleHUDService hudService = new BattleHUDService();
        hudService.PlayAllAliveIdle();

        // 전투 실행 중 숨겨졌던 MenuRoot는 다음 플레이어 턴이 오지 않으면
        // 기존 복구 조건을 통과하지 못하므로 전투 종료 시 명시적으로 다시 표시합니다.
        BattleTurnExecutor[] executors = Object.FindObjectsByType<BattleTurnExecutor>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < executors.Length; i++)
            executors[i]?.RestoreBattleExecutionUiAfterRoomEnd();

        // 카메라 복귀는 결과 패널을 표시하기 전 코루틴에서 진행합니다.
        // 선택 캐릭터 상태는 변경하지 않습니다.
    }

    private void CompleteTutorialBattle()
    {
        MarkCurrentBattleNodeCleared();
        OpenExplorationResultPanel();
    }

    private void OpenExplorationResultPanel()
    {
        if (explorationResultPanel == null)
        {
            explorationResultPanel = Object.FindFirstObjectByType<ExplorationResultPanelUI>(
                FindObjectsInactive.Include);
        }

        if (explorationResultPanel == null)
        {
            Debug.LogError("[BattleResultChecker] ExplorationResultPanelUI is missing.");
            return;
        }

        if (BattleRewardCollector.Instance != null)
            BattleRewardCollector.Instance.Clear();

        explorationResultPanel.Open();
    }

    private void OpenDefeatExplorationResultPanel()
    {
        if (explorationResultPanel == null)
        {
            explorationResultPanel = Object.FindFirstObjectByType<ExplorationResultPanelUI>(
                FindObjectsInactive.Include);
        }

        if (explorationResultPanel == null)
        {
            Debug.LogError("[BattleResultChecker] ExplorationResultPanelUI is missing.");
            return;
        }

        if (BattleRewardCollector.Instance != null)
            BattleRewardCollector.Instance.Clear();

        explorationResultPanel.OpenDefeat(DefeatRewardMultiplier);
    }

    private static bool IsCurrentNodeBoss()
    {
        MapRuntimeData runtime = DataManager.Instance?.MapRuntimeStore?.Get();
        GeneratedMapNodeData node = MapRuntimeProgressUtility.FindCurrentNode(runtime);
        return node != null && string.Equals(node.Type, "Boss", System.StringComparison.OrdinalIgnoreCase);
    }

    private bool OpenRewardPanel(System.Action onRewardFlowCompleted = null, bool requireContinueButton = false)
    {
        if (rewardResolver == null || rewardPanel == null)
        {
            Debug.LogError("[BattleResultChecker] RewardResolver or RewardPanel is missing.");
            return false;
        }

        IReadOnlyList<MonsterRuntimeData> monsters =
            BattleRewardCollector.Instance != null
                ? BattleRewardCollector.Instance.CollectedMonsters
                : null;

        RelicTrace.Log($"[BattleResultChecker] RewardMonsterCount:{monsters?.Count ?? 0}");

        List<BattleRewardData> rewards = rewardResolver.Resolve(monsters) ?? new List<BattleRewardData>();

        RelicTrace.Log($"[BattleResultChecker] ResolvedRewardCount:{rewards.Count}");

        foreach (BattleRewardData reward in rewards)
            BattleRewardSkillPanelUI.PrepareBattleSkillReward(reward);

        ResumeData resume = CreateBattleRewardResume(rewards);
        SaveSystem.Instance?.SaveCheckpoint(resume);
        bool isFinalTutorialBattle =
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            TutorialMapRoute.IsLastRoom(DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId);
        rewardPanel.SetTutorialArrivalLabel(isFinalTutorialBattle);
        rewardPanel.SetContinueWithGainButton(requireContinueButton);
        SetNextButtonVisible(false);
        Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include)?.ShowBattleRewardBag();
        rewardPanel.Open(rewards, () => OnBattleRewardPanelCompleted(onRewardFlowCompleted), resume);
        return true;
    }


    private static ResumeData CreateBattleRewardResume(IReadOnlyList<BattleRewardData> rewards)
    {
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        var resume = new ResumeData
        {
            Phase = ResumePhase.BattleReward,
            NodeIndex = map != null ? map.CurrentNodeIndex : -1,
            MapId = map?.CurrentMapId
        };

        if (rewards == null)
            return resume;

        for (int i = 0; i < rewards.Count; i++)
        {
            BattleRewardData reward = rewards[i];
            if (reward == null)
                continue;

            resume.PendingRewards.Add(new BattleRewardSaveData
            {
                Type = reward.Type,
                RewardId = reward.RewardId,
                SourceKey = reward.SourceKey,
                Amount = reward.Amount
            });
        }

        return resume;
    }
    // Continue 복원 전용: 보상 수령 완료 뒤 정상 전투 종료와 같은 Next/보스 선택 UI를 재구성한다.
    public bool IsBossRewardNodeForPresentation() => IsCurrentNodeBoss() ||
        (DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
         TutorialMapRoute.IsLastRoom(DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId));

    public void RestoreBattleRewardCompletionPresentation()
    {
        if (DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            TutorialMapRoute.IsLastRoom(DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId))
        {
            OpenExplorationResultPanel();
            return;
        }

        if (IsCurrentNodeBoss())
        {
            if (ShouldEndAfterBossReward())
                OpenExplorationResultPanel();
            else
                ShowBossClearChoiceButtons();
            return;
        }

        pendingRewardFlowCompletedCallback = null;
        SetNextButtonVisible(false);
        CompletePendingBattleRewardFlow();
    }
    private void OnBattleRewardPanelCompleted(System.Action completedCallback)
    {
        pendingRewardFlowCompletedCallback = completedCallback;
        if (BattleRewardCollector.Instance != null)
            BattleRewardCollector.Instance.Clear();

        // The destination owns shared button dismissal, including in-place map return.
        CompletePendingBattleRewardFlow();
    }

    private void OnBattleRewardContinueClicked()
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        CompletePendingBattleRewardFlow();
    }

    private void CompletePendingBattleRewardFlow()
    {
        System.Action completedCallback = pendingRewardFlowCompletedCallback;
        pendingRewardFlowCompletedCallback = null;

        // 보스전 등 별도 완료 콜백 경로는 기존처럼 즉시 버튼을 숨깁니다.
        // 일반 전투는 지도 UI를 여는 시점에 공유 버튼을 숨깁니다.
        if (completedCallback != null)
            SetNextButtonVisible(false);

        CompleteBattleRewardFlow(completedCallback);
    }

    private void CompleteBattleRewardFlow(System.Action completedCallback)
    {
        DataManager dataManager = DataManager.Instance;
        BattlePartyRevivalService.ReviveIncapacitatedParty(
            dataManager?.PartyRuntimeStore,
            dataManager?.CharacterRuntimeStore);
        MarkCurrentBattleNodeCleared();

        if (completedCallback != null)
        {
            // 보스전은 보상 종료 후에도 BattleRoom 위에서 다음 구역 / 거점 귀환 선택 UI를 보여줍니다.
            // 이 시점에 BattleRoomCleaner를 실행하면 살아있는 캐릭터까지 제거되어 선택 화면에서 보이지 않으므로,
            // 실제 화면 전환이 시작되기 전까지 전투 유닛을 유지합니다.
            completedCallback.Invoke();
            return;
        }

        BattleSceneController sceneController =
            Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);

        if (sceneController != null)
        {
            if (TryContinueTutorialRoute(sceneController))
                return;

            // Keep the battle actors until the player picks the next node.
            sceneController.ReturnToMap(() => SetNextButtonVisible(false), fromBattleReward: true);
            return;
        }

        // SceneController가 없는 예외 상황에서는 기존처럼 즉시 정리합니다.
        BattleRoomCleaner fallbackCleaner =
            Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        fallbackCleaner?.PrepareForMapSelection();
        Debug.LogWarning("[BattleResultChecker] BattleSceneController is missing.");
    }


    private bool TryContinueTutorialRoute(BattleSceneController sceneController)
    {
        DataManager data = DataManager.Instance;
        if (sceneController == null || data?.BattleRuntimeStore?.Get()?.IsTutorialBattle != true)
            return false;

        string currentMapId = data.MapRuntimeStore?.Get()?.CurrentMapId;
        if (!TutorialMapRoute.TryGetNext(currentMapId, out string nextMapId))
        {
            if (TutorialMapRoute.IsLastRoom(currentMapId))
                CompleteTutorialBattle();
            else
                Debug.LogError($"[BattleResultChecker] Tutorial room is missing from the route: {currentMapId}", this);

            return true;
        }

        sceneController.OpenTutorialMapDirect(nextMapId, () => SetNextButtonVisible(false));
        return true;
    }

    private async void CompleteTutorialAndEnterLobby()
    {
        SetNextButtonVisible(false);

        DataManager dataManager = DataManager.Instance;

        // 전투 3까지 정상 완료한 시점에만 전체 튜토리얼을 1회 완료 처리합니다.
        // 중간 저장/종료에서는 이 값이 OFF되지 않으므로 다음 게임 시작 시 튜토리얼을 다시 시작할 수 있습니다.
        TutorialSettings.MarkTutorialSeen();

        // 인트로는 새 게임 시작 직후 Title 씬에서 이미 재생되었습니다.
        // 전투 3 종료 시에는 튜토리얼 탐사 중 장착한 유물/임시 전투 상태를 정리한 뒤
        // Title로 돌아가지 않고 바로 Lobby로 이동합니다.
        if (dataManager != null)
            BattleRunAbandonService.AbandonCurrentRun(dataManager);

        BattleRoomCleaner cleaner =
            Object.FindFirstObjectByType<BattleRoomCleaner>(FindObjectsInactive.Include);
        cleaner?.Clean();

        if (GameManager.Instance?.StateMachine == null)
        {
            Debug.LogError(
                "[BattleResultChecker] GameManager/StateMachine is missing. Cannot enter Lobby after tutorial.");
            return;
        }

        await GameManager.Instance.StateMachine.ChangeState(GameStateType.Lobby);
    }

    private static bool ShouldEndAfterBossReward()
    {
        var map = DataManager.Instance?.MapRuntimeStore?.Get();
        return MapRuntimeProgressUtility.IsExpeditionEnd(map) &&
               !MapRuntimeProgressUtility.IsPendingExpeditionRecovery(map);
    }

    private void OpenLayeredExpeditionResult()
    {
        MarkCurrentBattleNodeCleared();
        OpenExplorationResultPanel();
    }

    private void ShowBossClearChoiceButtons()
    {
        if (DataManager.Instance?.MapRuntimeStore?.Get()?.ExpeditionRoute != null)
            MarkCurrentBattleNodeCleared();

        SetNextButtonVisible(false);
        BindBossClearButtons();
        SetBossClearChoiceButtonsVisible(true);
    }

    private void OnNextStageButtonClicked()
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        GeneratedMapNodeData nextArea = FindNextExpeditionArea();
        BattleSceneController controller = Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
        if (nextArea == null || controller == null)
        {
            BattleWarningUI.ShowMessage(nextStageUnavailableMessage);
            return;
        }

        SetBossClearChoiceButtonsVisible(false);
        controller.OnMapNodeSelected(nextArea);
    }

    private static GeneratedMapNodeData FindNextExpeditionArea()
    {
        MapRuntimeData runtime = DataManager.Instance?.MapRuntimeStore?.Get();
        if (runtime?.ExpeditionRoute == null || MapRuntimeProgressUtility.IsPendingExpeditionRecovery(runtime))
            return null;

        foreach (GeneratedMapNodeData node in MapRuntimeProgressUtility.CollectSelectableNextNodes(runtime))
            if (node.Type == "Start" && !string.IsNullOrWhiteSpace(node.MapId))
                return node;

        return null;
    }

    private void OnReturnButtonClicked()
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        SetBossClearChoiceButtonsVisible(false);
        OpenExplorationResultPanel();
    }

    private void BindBossClearButtons()
    {
        EnsureBossClearButtonRoots();
        BindBossClearButtonLocalization();

        if (nextStageButton != null)
        {
            nextStageButton.interactable = true;
            nextStageButton.onClick.RemoveListener(OnNextStageButtonClicked);
            nextStageButton.onClick.AddListener(OnNextStageButtonClicked);
        }

        if (returnButton != null)
        {
            returnButton.onClick.RemoveListener(OnReturnButtonClicked);
            returnButton.onClick.AddListener(OnReturnButtonClicked);
        }

        bool nextAreaAvailable = FindNextExpeditionArea() != null;
        if (nextStageButtonAnimation != null)
            nextStageButtonAnimation.SetInteractionEnabled(nextAreaAvailable);
        if (!nextAreaAvailable)
            ApplyNextStageUnavailableVisual();
    }

    private void BindBossClearButtonLocalization()
    {
        ConfigureButtonTextLocalization(
            nextStageButtonRoot,
            NextStageLabelKey, "다음 구역");

        ConfigureButtonTextLocalization(
            returnButtonRoot,
            ReturnLabelKey, "복귀");
    }

    private static void ConfigureButtonTextLocalization(GameObject buttonRoot, string localizationKey, string koreanFallback)
    {
        if (buttonRoot == null || string.IsNullOrWhiteSpace(localizationKey))
            return;

        TMP_Text target = null;
        TMP_Text[] texts = buttonRoot.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text candidate = texts[i];
            if (candidate == null)
                continue;

            if (string.Equals(candidate.transform.name, "Text (TMP)", System.StringComparison.OrdinalIgnoreCase))
            {
                target = candidate;
                break;
            }

            if (target == null)
                target = candidate;
        }

        if (target == null)
            return;

        LocalizedTMPText localizer = target.GetComponent<LocalizedTMPText>();
        if (localizer == null)
            localizer = target.gameObject.AddComponent<LocalizedTMPText>();

        localizer.Configure(localizationKey, koreanFallback, false);
    }

    private void ApplyNextStageUnavailableVisual()
    {
        if (nextStageButtonRoot == null)
            return;

        Graphic[] graphics = nextStageButtonRoot.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            Graphic graphic = graphics[i];
            if (graphic == null)
                continue;

            // NextStageButton/ back 오브젝트는 비활성 상태에서도 원래 색을 유지합니다.
            // back (1), back (2), front, Text (TMP) 등 나머지 그래픽만 #777777로 표시합니다.
            if (string.Equals(graphic.transform.name, "back", System.StringComparison.OrdinalIgnoreCase))
                continue;

            Color color = graphic.color;
            color.r = NextStageUnavailableColor.r;
            color.g = NextStageUnavailableColor.g;
            color.b = NextStageUnavailableColor.b;
            graphic.color = color;
        }
    }

    private void EnsureBossClearButtonRoots()
    {
        if (nextStageButtonRoot == null)
        {
            Transform target = FindChildRecursive(transform, "NextStageButton");
            if (target != null)
                nextStageButtonRoot = target.gameObject;
        }

        if (returnButtonRoot == null)
        {
            Transform target = FindChildRecursive(transform, "ReturnButton");
            if (target != null)
                returnButtonRoot = target.gameObject;
        }

        if (nextStageButtonRoot != null)
        {
            if (nextStageButton == null || nextStageButton.gameObject != nextStageButtonRoot)
                nextStageButton = nextStageButtonRoot.GetComponent<Button>();

            if (nextStageButtonAnimation == null || nextStageButtonAnimation.gameObject != nextStageButtonRoot)
                nextStageButtonAnimation = nextStageButtonRoot.GetComponent<ButtonAnimationCoroutine>();
        }

        if (returnButtonRoot != null &&
            (returnButton == null || returnButton.gameObject != returnButtonRoot))
        {
            returnButton = returnButtonRoot.GetComponent<Button>();
        }
    }

    private void SetBossClearChoiceButtonsVisible(bool visible)
    {
        EnsureBossClearButtonRoots();

        if (nextStageButtonRoot != null)
            nextStageButtonRoot.SetActive(visible);

        if (returnButtonRoot != null)
            returnButtonRoot.SetActive(visible);
    }

    // The tutorial result report closes before showing the final arrival button.
    public bool ShowTutorialArrivalButton(System.Action onArrival)
    {
        return rewardPanel != null && rewardPanel.ShowArrivalAfterResult(onArrival);
    }

    // NextButton is now owned exclusively by BattleRewardPanelUI.
    // It replaces the old GainButton and must not receive the legacy continue listener.
    private void BindNextButton()
    {
    }

    private void EnsureNextButtonRoot()
    {
    }

    private void SetNextButtonVisible(bool visible)
    {
        // The shared button is shown by the reward panel when rewards are ready.
        // Hide it at transition coverage, or while initializing the next room.
        if (!visible && rewardPanel != null)
            rewardPanel.HideNextButtonAfterCover();
    }

    private static Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (child != null && child.name == childName)
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private static void MarkCurrentBattleNodeCleared()
    {
        if (DataManager.Instance == null || DataManager.Instance.MapRuntimeStore == null)
            return;

        MapRuntimeData runtime = DataManager.Instance.MapRuntimeStore.Get();
        if (!MapRuntimeProgressUtility.MarkCurrentNodeCleared(runtime))
            return;

        DataManager.Instance.MapRuntimeStore.Set(runtime);
        SaveSystem.Instance?.ClearBattleRoomResumeState();
        SaveSystem.Instance?.SaveCheckpoint();
    }

    private bool IsAllMonstersDead()
    {
        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        int aliveCount = 0;

        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit monster = monsters[i];

            if (monster == null || monster.RuntimeData == null)
                continue;

            if (!monster.RuntimeData.IsDead)
                aliveCount++;
        }

        return aliveCount <= 0;
    }

    private bool IsAllPlayersDead()
    {
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        if (characters.Length == 0)
            return false;

        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i] == null || characters[i].RuntimeData == null)
                continue;

            if (characters[i].RuntimeData.CurrentHP > 0)
                return false;
        }

        return true;
    }
}
