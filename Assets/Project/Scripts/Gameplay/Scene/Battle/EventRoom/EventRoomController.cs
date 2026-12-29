using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Object = UnityEngine.Object;


public class EventRoomController : MonoBehaviour
{
    [Header("Chest")]
    [SerializeField] private ChestOpenButton chestOpenButton;

    [Header("Progression")]
    [SerializeField] private GameObject nextButtonRoot;

    [Header("Event Data")]
    [SerializeField] private GameObject dataEventRoot;
    [SerializeField] private TMP_Text eventNameText;
    [SerializeField] private TMP_Text eventTitleText;
    [SerializeField] private TMP_Text eventResultText;
    [SerializeField] private EventChoiceSlotUI[] choiceSlots;

    [Header("Event Choice Entrance")]
    [SerializeField] private RectTransform eventChoiceScrollView;
    // ??? ??? ??? ???? ?? ?? ??? ??(VisiblePanelY)? ????.
    private const float eventPanelStartY = BattleSceneController.VisiblePanelY;
    [SerializeField] private RectTransform eventChoiceGradation;
    [SerializeField] private float eventChoiceGradationStartY = -600f;
    [SerializeField] private float eventChoiceGradationEndY = -250f;
    [SerializeField, Min(0.01f)] private float eventChoiceScrollMoveDuration = 0.4f;
    [Tooltip("?? ??? ? ??? ???? ???? ???? ?? Y ??????. (0 = ???)")]
    [SerializeField] private float eventChoiceEnterOffsetY = -375f;
    [Header("Event Entrance Title Typing")]
    [Tooltip("? ?? ???? ??? ??? ??? ? ??? ???? ??(?)???.")]
    [SerializeField, Min(0.001f)] private float eventTitleCharacterInterval = 0.035f;

    [Header("Choice Click Feedback")]
    [Tooltip("??? ??? ?? ???? ??(UI ??).")]
    [SerializeField, Min(0f)] private float selectedChoiceMoveUpDistance = 12f;
    [Tooltip("??? ??? ?? ???? ??? ???? ??(UI ??).")]
    [SerializeField, Min(0f)] private float selectedChoiceMoveDownDistance = 28f;
    [SerializeField, Min(0.01f)] private float selectedChoiceMoveUpDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float selectedChoiceMoveDownDuration = 0.32f;
    [SerializeField, Min(0.01f)] private float selectedChoiceFadeDuration = 0.32f;
    [SerializeField, Min(0.01f)] private float otherChoiceFadeDuration = 0.2f;
    private Coroutine choiceClickFeedbackRoutine;
    private Coroutine chainedEventRevealRoutine;
    [Header("Chained Event Reveal")]
    [SerializeField, Min(0f)] private float chainedTitlePause = 0.08f;

    [Header("Terminal Choice Exit")]
    [SerializeField, Min(0.01f)] private float terminalChoiceFadeDuration = 0.25f;

    [Header("Event Rewards")]
    [SerializeField] private BattleRewardPanelUI rewardPanel;
    [SerializeField, Min(0f)] private float eventRewardPanelOpenDelay = 0.6f;
    [Tooltip("추가 대기: 기억 보상에서 이벤트 VFX가 끝난 뒤 눈이 감기기 시작할 때까지 더 기다리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float eventMemoryExtraDelay = 0f;
    [Tooltip("최대 대기: 기억 보상에서 이벤트 VFX를 기다리는 최대 시간(초)입니다. 추가 대기는 여기에 더해집니다.")]
    [SerializeField, Min(0f)] private float eventMemoryMaxWait = 4f;
    private string lastEventVisualObjectId;
    private string lastEventVisualActionId;
    private float lastEventVisualTime;

    [Header("Event Dustium Acquire")]
    [Tooltip("????? ?? ????? ??? ? ??? Dustium UI???.")]
    [SerializeField] private RectTransform dustiumAcquireRoot;
    [SerializeField] private TMP_Text dustiumAcquireValueText;
    [Tooltip("Dustium? ??? ??? GoldHud ?????.")]
    [SerializeField] private RectTransform goldHudTarget;
    [SerializeField] private Vector2 dustiumAppearOffset = new Vector2(90f, 190f);
    [SerializeField] private float dustiumAppearCurveHeight = 110f;
    [SerializeField, Min(0.01f)] private float dustiumAppearDuration = 0.25f;
    [Tooltip("??? ???? ?? ??? ?? ??? ? Dustium ?? ??? ?????? ???? ?????.")]
    [SerializeField, Min(0f)] private float dustiumVisualActionWaitDuration = 0.6f;
    [SerializeField, Min(0f)] private float dustiumValueHoldDuration = 0.45f;
    [SerializeField, Min(0.01f)] private float dustiumFlyDuration = 0.55f;
    [SerializeField] private float dustiumFlyCurveHeight = 180f;
    [SerializeField, Min(0f)] private float dustiumFlyEndScale = 0.2f;

    [Header("Shop")]
    [SerializeField] private RestRoomShopPanel shopPanel;
    [Tooltip("Event_06? ???? ??? ?? ??? ? ?? ??? ???? ???? ?????.")]
    [SerializeField, Min(0f)] private float event06ShopOpenDelay = 0.6f;
    [Tooltip("Event_06 ??? ??? ?? ? EventRoom? TITLE/??? UI? ????? ?????.")]
    [SerializeField, Min(0.01f)] private float event06EventUiFadeDuration = 0.25f;
    private bool waitingForEvent06ShopClose;
    private bool pendingEvent06ShopOpen;
    private Coroutine event06ShopOpenRoutine;
    private Coroutine event06ResultUiRoutine;
    private string event06CloseVisualObjectId;
    private string event06CloseVisualActionId;
    private string event06NextEventId;
    private string eventShopFailNextEventId;

    [Header("Event Relic Selection")]
    [SerializeField] private EventEquippedRelicSelectionPanelUI equippedRelicSelectionPanel;

    [Header("Event Skill Awaken Selection")]
    [SerializeField] private EventSkillAwakenSelectionPanelUI skillAwakenSelectionPanel;
    [SerializeField, Min(0.01f)] private float skillAwakenScrollFadeDuration = 0.25f;

    [Header("Event Dice Roll")]
    [SerializeField] private EventDiceRollPresenter diceRollPresenter;
    [SerializeField, Min(0.01f)] private float diceUiFadeDuration = 0.25f;

    [Header("Event_01 Result")]
    [Tooltip("??? ?? ??? ?? ? Event_01_A/B/C ?? Title? ?????? ???? ?????.")]
    [SerializeField, Min(0f)] private float event01StatResultDelay = 0.9f;

    [Header("Hover Info Panel")]
    [SerializeField] private GameObject relicHoverInfoPanel;
    [SerializeField] private TMP_Text relicHoverNameText;
    [SerializeField] private TMP_Text relicHoverDescText;

    [Header("Relic Acquire Animation")]
    [SerializeField] private RectTransform relicFlyRoot;
    [SerializeField] private Image relicFlyIconImage;
    [SerializeField] private GameObject relicFlyHighlight;
    [SerializeField] private RectTransform relicSettingButtonTarget;
    [SerializeField] private TMP_Text relicSettingGuideText;

    [SerializeField] private float relicScaleUpDuration = 0.18f;
    [SerializeField] private float relicHoldDuration = 0.15f;
    [SerializeField] private float relicFlyDuration = 0.45f;
    [SerializeField] private float relicStartScale = 1f;
    [SerializeField] private float relicBigScale = 1.35f;
    [SerializeField] private float relicEndScale = 0.25f;
    [SerializeField] private float relicCurveHeight = 180f;

    [Header("SFX")]
    [SerializeField] private bool playAcquireSfx = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string acquireSfxId = AudioIds.Sfx.RelicChoiceAcquire;

    [Header("Background Sorting")]
    [SerializeField] private Transform backgroundRoot;
    [SerializeField] private int backgroundSortingOrder = -100;

    private bool isChestOpened;
    private bool isRelicClaimed;
    private Button nextButton;
    private bool showingEventContinue;
    [SerializeField, Min(0f)] private float resultReadSeconds = 1.5f;
    [Tooltip("?? ?? ???? ? ?? ? ???? ??(?)???. ???? ??? ?? ?? ??? ?????.")]
    [SerializeField, Min(0f)] private float resultTitleFadeOutSeconds = 0.3f;
    private Coroutine autoReturnRoutine;
    private Coroutine relicAcquireRoutine;
    private bool hasRelicFlyRootOriginalState;
    private Vector2 relicFlyRootOriginalAnchoredPosition;
    private Vector3 relicFlyRootOriginalLocalScale;
    private string pendingEventId;
    private EventDefinition currentEventDefinition;
    private bool isDataEventActive;
    private bool isEventResolved;
    private bool isEventRewardPanelOpen;
    private Coroutine eventRewardPanelDelayRoutine;
    private Coroutine eventDirectRewardRoutine;
    private Coroutine dustiumAcquireRoutine;
    private int pendingDustiumAcquireAmount;
    private bool hasDustiumAcquireOriginalState;
    private Vector3 dustiumAcquireOriginalWorldPosition;
    private Vector3 dustiumAcquireOriginalLocalScale;
    private readonly List<BattleRewardData> pendingEventRewards = new();
    private readonly EventChoiceSessionState eventChoiceSessionState = new();
    private string pendingGenericRewardNextEventId;
    private string pendingGenericRewardResultMessage;
    [Header("Coin Flip")]
    [SerializeField] private EventCoinFlipPresenter coinFlipPresenter;
    private bool? forcedCoinHeads;
    private bool? predictedCoinHeads;

    [Header("Coin Result Visual Timing")]
    [Tooltip("?? ??/?? ?? ? ?? ??? ????? ?? ??? ??? ?????.")]
    [SerializeField, Min(0f)] private float coinResultVisualWaitDuration = 0.7f;
    private bool coinResultWaitingForVisual;
    private Coroutine coinResultVisualRoutine;

    private readonly List<EventData> persistentEventChoices = new();
    private readonly List<EventChoiceEquippedRelicCost> equippedRelicCostOptions = new();
    private readonly List<EventSkillAwakenSelectionPanelEntry> skillAwakenOptions = new();
    private EventData pendingEquippedRelicCostChoice;
    private bool isSelectingEquippedRelicCost;
    private EventData pendingSkillAwakenChoice;
    private bool isSelectingSkillAwaken;
    private Coroutine diceRollRoutine;
    private Coroutine diceTransitionRoutine;
    private Coroutine event01ResultContinuationRoutine;
    private Coroutine event02ResultContinuationRoutine;
    private Coroutine event04ResultContinuationRoutine;
    private Coroutine event01RewardTransitionRoutine;
    private EventData pendingDiceChoice;
    private int[] pendingDiceFaces = System.Array.Empty<int>();
    private Coroutine event02ChestTransitionRoutine;
    private Coroutine event04ChoiceTransitionRoutine;
    private Coroutine event04ResultTitleFadeRoutine;
    private string pendingEvent01ResultEventId;
    private string pendingEvent01ResultMessage;
    private string pendingEvent02ResultEventId;
    private string pendingEvent02ResultMessage;
    private string pendingEvent04ResultEventId;
    private string pendingEvent04ResultMessage;
    private EventData activeRewardChoice;
    private static MapRuntimeData EventMap => DataManager.Instance?.MapRuntimeStore?.Get();
    private CanvasGroup eventTitleCanvasGroup;
    private Coroutine eventChoiceScrollMoveRoutine;
    private Coroutine eventEntranceTitleRoutine;
    private Coroutine skillAwakenTransitionRoutine;
    private Coroutine skillAwakenResultRoutine;
    private bool hasPendingSkillAwakenResult;
    private EventData pendingSkillAwakenResultChoice;
    private EventChoiceExecutionResult pendingSkillAwakenExecutionResult;
    private EventChoiceSkillAwakenTarget pendingSkillAwakenResultTarget;
    private CanvasGroup eventChoiceScrollCanvasGroup;
    private CanvasGroup eventChoiceGradationCanvasGroup;
    private Coroutine terminalChoiceFadeRoutine;
    private bool waitForEventEntranceReveal;
    private bool pendingTutorialEventGuide;
    private string pendingTutorialEventGuideIndex;

    /// <summary>
    /// ?? ??? ???? ?? ??? UI? ?? ???? ??? ??? ?????.
    /// DataEventRoot? ????? ??? ????? ?? ??? ???? ??,
    /// ?? UI Raycast? ??? ??? ?? ???? Character Resources ??? ????.
    /// </summary>
    public bool IsCharacterResourceHoverBlocked(Vector2 screenPosition)
    {
        if (!isActiveAndEnabled || dataEventRoot == null || !dataEventRoot.activeInHierarchy)
            return false;

        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        PointerEventData pointerData = new PointerEventData(eventSystem)
        {
            position = screenPosition
        };

        List<RaycastResult> raycastResults = new List<RaycastResult>();
        eventSystem.RaycastAll(pointerData, raycastResults);

        Transform eventRootTransform = dataEventRoot.transform;
        for (int i = 0; i < raycastResults.Count; i++)
        {
            GameObject hitObject = raycastResults[i].gameObject;
            if (hitObject == null)
                continue;

            Transform hitTransform = hitObject.transform;
            if (hitTransform == eventRootTransform || hitTransform.IsChildOf(eventRootTransform))
                return true;
        }

        return false;
    }

    private void Awake()
    {
        EnsureReferences();
        ApplyBackgroundSorting();
        BindNextButton();
        CacheRelicFlyRootOriginalState();
        EnsureDustiumAcquireReferences();
        CacheDustiumAcquireOriginalState();
        ResetDustiumAcquireVisual();
        HideRelicHoverInfo();
        HideRelicFlyObjects();
    }

    internal Button GamepadContinueButton => showingEventContinue && isActiveAndEnabled && nextButton != null &&
        GamepadNavigationScope.IsUsable(nextButton.gameObject) ? nextButton : null;

    public bool GamepadChoicesAvailable => eventChoiceScrollMoveRoutine == null &&
        eventEntranceTitleRoutine == null && chainedEventRevealRoutine == null &&
        isDataEventActive && !isEventResolved && !waitForEventEntranceReveal &&
        !isEventRewardPanelOpen && !isSelectingEquippedRelicCost && !isSelectingSkillAwaken &&
        !waitingForEvent06ShopClose && !pendingEvent06ShopOpen;

    private void Update()
    {
        // Choice shortcuts only apply while the regular event choices are available.
        if (!GamepadChoicesAvailable)
            return;

        EnsureChoiceSlots();
        if (choiceSlots == null)
            return;

        int count = Mathf.Min(3, choiceSlots.Length);
        for (int index = 0; index < count; index++)
        {
            if (Input.GetKeyDown(BattleKeyboardShortcutBindings.GetEventChoiceKey(index)))
                choiceSlots[index]?.InvokeShortcut();
        }
    }

    public void SetEventId(string eventId)
    {
        string nextId = EventIdUtility.Normalize(eventId);
        if (!string.Equals(pendingEventId, nextId, System.StringComparison.OrdinalIgnoreCase))
        {
            // Clear the previous room's visible data before loading the new map event.
            SetDataEventRootVisible(false);
            ClearChoiceSlots();
            if (eventNameText != null) eventNameText.text = string.Empty;
            if (eventTitleText != null) eventTitleText.text = string.Empty;
            if (eventResultText != null) eventResultText.text = string.Empty;
            currentEventDefinition = null;
            isDataEventActive = false;
        }

        pendingEventId = nextId;
        if (isActiveAndEnabled)
            TryStartDataEventMode();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnEventLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnEventLocaleChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnEventLocaleChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnEventLocaleChanged;
        EnsureReferences();
        ApplyBackgroundSorting();
        BindNextButton();
        UnbindChestEvents();

        if (relicAcquireRoutine != null)
        {
            StopCoroutine(relicAcquireRoutine);
            relicAcquireRoutine = null;
        }

        HideDiceRollPresenterImmediate();
        StopEventRewardPanelDelay();
        if (eventDirectRewardRoutine != null)
        {
            StopCoroutine(eventDirectRewardRoutine);
            eventDirectRewardRoutine = null;
        }
        StopDustiumAcquireAnimation(true);
        pendingDustiumAcquireAmount = 0;
        StopEvent01RewardTransition();
        StopEvent02ChestTransition();
        StopEvent04ChoiceTransition();
        StopEvent04ResultTitleFade();
        ClearPendingEvent01ResultContinuation();
        ClearPendingEvent02ResultContinuation();
        ClearPendingEvent04ResultContinuation();
        CacheRelicFlyRootOriginalState();
        HideRelicHoverInfo();
        HideRelicFlyObjects();

        if (chestOpenButton != null)
            chestOpenButton.ResetForNewEventRoomEntry();

        isChestOpened = false;
        isRelicClaimed = false;
        isEventResolved = false;
        isEventRewardPanelOpen = false;
        pendingEventRewards.Clear();
        persistentEventChoices.Clear();
        ClearEquippedRelicCostSelection();
        ClearSkillAwakenSelection();
        eventChoiceSessionState.AwakenedSkillTargets.Clear();
        eventChoiceSessionState.SelectedPartySlot = 0;
        pendingGenericRewardNextEventId = null;
        pendingGenericRewardResultMessage = null;
        forcedCoinHeads = null;
        if (coinFlipPresenter != null) coinFlipPresenter.Hide();
        SetNextButtonVisible(false);
        waitForEventEntranceReveal = true;
        pendingTutorialEventGuide = false;
        pendingTutorialEventGuideIndex = null;
        ResetEventChoiceScrollViewPosition();
        HideEventChoicesUntilEntrance();
        ResetTerminalChoiceVisuals();

        if (TryStartDataEventMode())
        {
            return;
        }

        SetDataEventRootVisible(false);
        SetChestRootVisible(true);
        BindChestEvents();
    }

    private void OnDisable()
    {
        SetEventPanelY(eventPanelStartY);
        chainedEventRevealRoutine = null;
        CancelAutoReturn();
        showingEventContinue = false;
        LocalizationSettings.SelectedLocaleChanged -= OnEventLocaleChanged;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnEventLocaleChanged;
        if (coinResultVisualRoutine != null)
        {
            StopCoroutine(coinResultVisualRoutine);
            coinResultVisualRoutine = null;
        }
        coinResultWaitingForVisual = false;

        UnbindChestEvents();
        UnbindEvent06ShopClose();

        if (nextButton != null)
            nextButton.onClick.RemoveListener(OnNextButtonClicked);

        if (relicAcquireRoutine != null)
        {
            StopCoroutine(relicAcquireRoutine);
            relicAcquireRoutine = null;
        }

        HideDiceRollPresenterImmediate();
        StopEventRewardPanelDelay();
        StopDustiumAcquireAnimation(true);
        pendingDustiumAcquireAmount = 0;
        StopEvent01RewardTransition();
        StopEvent02ChestTransition();
        StopEvent04ChoiceTransition();
        StopEvent04ResultTitleFade();
        ClearPendingEvent01ResultContinuation();
        ClearPendingEvent02ResultContinuation();
        ClearPendingEvent04ResultContinuation();
        StopEventEntranceTitleRoutine();
        StopEventChoiceScrollViewAnimation();
        StopSkillAwakenResultRoutine();
        StopTerminalChoiceFade();
        HideRelicHoverInfo();
        HideRelicFlyObjects();
        ClearChoiceSlots();
        SetDataEventRootVisible(false);
        // The controller is reused by subsequent rooms; do not carry over its event ID.
        pendingEventId = string.Empty;
        currentEventDefinition = null;
        if (eventNameText != null) eventNameText.text = string.Empty;
        if (eventTitleText != null) eventTitleText.text = string.Empty;
        if (eventResultText != null) eventResultText.text = string.Empty;
        isDataEventActive = false;
        isEventRewardPanelOpen = false;
        pendingEventRewards.Clear();
        persistentEventChoices.Clear();
        ClearEquippedRelicCostSelection();
        ClearSkillAwakenSelection();
        eventChoiceSessionState.AwakenedSkillTargets.Clear();
        eventChoiceSessionState.SelectedPartySlot = 0;
        pendingGenericRewardNextEventId = null;
        pendingGenericRewardResultMessage = null;
        forcedCoinHeads = null;
        if (coinFlipPresenter != null) coinFlipPresenter.Hide();
        SetNextButtonVisible(false);
    }

    public void NotifyChestOpened()
    {
        if (isDataEventActive)
            return;

        isChestOpened = true;

        if (chestOpenButton == null || !chestOpenButton.IsAwaitingRewardSelection)
            SetNextButtonVisible(true);
    }

    public void OnNextButtonClicked()
    {
        if (!showingEventContinue || nextButton == null || !nextButton.interactable) return;
        FinishEvent();
    }

    private void FinishEvent()
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        if (isDataEventActive)
        {
            if (isEventRewardPanelOpen)
                return;

            if (isSelectingEquippedRelicCost)
            {
                CancelEquippedRelicCostSelection();
                return;
            }

            if (isSelectingSkillAwaken)
            {
                CancelSkillAwakenSelection();
                return;
            }

            // Event_06_A? ?? ?? ? ???? ?? ?? ?????.
            // ?? ?? ??? ??? ???? Next? ??? ?? ?? ??? ???? ??? ?????.
            if (IsEvent06TitleOnlyTerminal(currentEventDefinition?.EventId))
            {
                HideDiceRollPresenterImmediate();
                SetEventTitleVisible(false);
                CompleteCurrentNode();
                ReturnToMap(() => SetNextButtonVisible(false));
                return;
            }

            if (!isEventResolved)
            {
                if (!EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition))
                    return;

                isEventResolved = true;
            }

            HideDiceRollPresenterImmediate();

            if (IsEvent05CommitTerminal(currentEventDefinition?.EventId))
            {
                if (dustiumAcquireRoutine == null)
                {
                    BattleRewardPanelUI.LockNextButtonVisual(nextButton);
                    dustiumAcquireRoutine = StartCoroutine(CommitEvent05AccumulatedDustiumAndExit());
                }
                return;
            }

            if (pendingEventRewards.Count > 0 && TryOpenPendingEventRewardPanel(false))
                return;

            // ?? ?? ????? ??? ???? ?? ??? ??? ?? ????.
            SetEventTitleVisible(false);

            CompleteCurrentNode();

            ReturnToMap(() => SetNextButtonVisible(false));
            return;
        }

        if (!isChestOpened)
            return;

        if (chestOpenButton != null && chestOpenButton.IsAwaitingRewardSelection && !isRelicClaimed)
            return;

        CompleteCurrentNode();

        HideDiceRollPresenterImmediate();
        ReturnToMap(() => SetNextButtonVisible(false));
    }

    private bool TryContinueTutorialRoute(BattleSceneController sceneController, System.Action onCovered)
    {
        DataManager data = DataManager.Instance;
        if (data?.BattleRuntimeStore?.Get()?.IsTutorialBattle != true)
            return false;

        string currentMapId = data.MapRuntimeStore?.Get()?.CurrentMapId;
        if (TutorialMapRoute.IsLastRoom(currentMapId))
        {
            SetNextButtonVisible(false);
            sceneController.ShowExpeditionCompletion();
            return true;
        }

        if (!TutorialMapRoute.TryGetNext(currentMapId, out string nextMapId))
        {
            Debug.LogError($"[EventRoomController] Tutorial room is missing from the route: {currentMapId}", this);
            return true;
        }

        if (TutorialMapRoute.GetProfile(currentMapId) == TutorialRoomProfile.HazeEvent &&
            !TutorialBattleEntrySetup.TryPrepareSecondBattleParty(data))
        {
            Debug.LogError("[EventRoomController] Failed to prepare Haze after the tutorial event.", this);
            return true;
        }

        BattleRewardPanelUI.LockNextButtonVisual(nextButton);
        sceneController.OpenTutorialMapDirect(nextMapId, () =>
        {
            SetNextButtonVisible(false);
            onCovered?.Invoke();
        });
        return true;
    }

    public void ShowRelicHoverInfo(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId))
            return;

        if (DataManager.Instance == null || DataManager.Instance.RelicDatabase == null)
        {
            Debug.LogWarning("[EventRoomController] DataManager or RelicDatabase is null.");
            return;
        }

        if (!DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relicData) || relicData == null)
            return;

        if (relicHoverNameText != null)
            relicHoverNameText.text = GameDataLocalization.RelicName(relicData);

        if (relicHoverDescText != null)
            RelicDescriptionPresenter.Set(relicHoverDescText, GameDataLocalization.RelicEffectDescription(relicData));

        if (relicHoverInfoPanel != null)
        {
            relicHoverInfoPanel.transform.SetAsLastSibling();
            relicHoverInfoPanel.SetActive(true);
        }
    }

    public void HideRelicHoverInfo()
    {
        if (relicHoverInfoPanel != null)
            relicHoverInfoPanel.SetActive(false);
    }

    private void OnRelicRewardClaimed(string relicId)
    {
        isRelicClaimed = true;
        HideRelicHoverInfo();
        PlayAcquireSfx();

        if (relicAcquireRoutine != null)
        {
            StopCoroutine(relicAcquireRoutine);
            relicAcquireRoutine = null;
        }

        HideRelicFlyObjects();
        SetNextButtonVisible(true);
    }

    private IEnumerator PlayRelicAcquireRoutine(string relicId)
    {
        Sprite relicSprite = GetRelicSprite(relicId);

        if (relicFlyIconImage != null)
        {
            relicFlyIconImage.sprite = relicSprite;
            relicFlyIconImage.enabled = relicSprite != null;
        }

        if (relicFlyRoot != null)
        {
            ResetRelicFlyRootTransform();
            relicFlyRoot.gameObject.SetActive(true);
            relicFlyRoot.localScale = Vector3.one * relicStartScale;
        }

        if (relicFlyHighlight != null)
            relicFlyHighlight.SetActive(true);

        yield return ScaleRelicRoutine(relicStartScale, relicBigScale, relicScaleUpDuration);
        yield return new WaitForSecondsRealtime(relicHoldDuration);

        if (relicFlyHighlight != null)
            relicFlyHighlight.SetActive(false);

        yield return FlyRelicToSettingButtonRoutine();

        HideRelicFlyObjects();

        if (relicSettingGuideText != null)
            relicSettingGuideText.gameObject.SetActive(true);

        SetNextButtonVisible(true);
        relicAcquireRoutine = null;
    }

    private static bool IsSameEventFamily(string mapEventId, string resumeEventId)
    {
        string mapId = EventIdUtility.Normalize(mapEventId);
        string resumeId = EventIdUtility.Normalize(resumeEventId);
        if (string.IsNullOrEmpty(mapId) || string.IsNullOrEmpty(resumeId)) return false;
        return string.Equals(mapId, resumeId, System.StringComparison.OrdinalIgnoreCase) ||
               resumeId.StartsWith(mapId + "_", System.StringComparison.OrdinalIgnoreCase);
    }

    private bool TryStartDataEventMode()
    {
        // ?? ??? ???? ?? ???? ?? ?? ??? ?? ??? ?? ??????.
        StopEvent01RewardTransition();
        StopEvent02ChestTransition();
        StopEvent04ChoiceTransition();
        StopEvent04ResultTitleFade();
        if (diceTransitionRoutine != null)
        {
            StopCoroutine(diceTransitionRoutine);
            diceTransitionRoutine = null;
        }
        HideDiceRollPresenterImmediate();
        StopEventRewardPanelDelay();
        ClearPendingEvent01ResultContinuation();
        ClearPendingEvent02ResultContinuation();
        ClearPendingEvent04ResultContinuation();
        isEventRewardPanelOpen = false;
        pendingEventRewards.Clear();

        StopEventEntranceTitleRoutine();
        waitForEventEntranceReveal = true;
        pendingTutorialEventGuide = false;
        pendingTutorialEventGuideIndex = null;
        ResetEventChoiceScrollViewPosition();
        ResetEventChoiceScrollViewVisualState();
        ResetTerminalChoiceVisuals();
        ClearChoiceSlots();
        persistentEventChoices.Clear();
        currentEventDefinition = null;
        isDataEventActive = false;
        isEventResolved = false;
        ClearEquippedRelicCostSelection();
        ClearSkillAwakenSelection();
        eventChoiceSessionState.AwakenedSkillTargets.Clear();
        eventChoiceSessionState.SelectedPartySlot = 0;
        pendingGenericRewardNextEventId = null;
        pendingGenericRewardResultMessage = null;
        forcedCoinHeads = null;
        if (coinFlipPresenter != null) coinFlipPresenter.Hide();

        // Choice ?? ? ?? Event? ???? ???? checkpoint? Map node? ?? EventId? ???
        // Resume? ??? ?? EventId? ???? definition? ?? ???? ??.
        if (SaveSystem.Instance != null &&
            SaveSystem.Instance.TryGetPendingResumeData(out ResumeData resume) &&
            resume != null &&
            (resume.Phase == ResumePhase.EventDice ||
             (resume.Phase == ResumePhase.EventChoice &&
              resume.Presentation == ResumePresentation.ChoiceList)) &&
            !string.IsNullOrWhiteSpace(resume.EventId))
        {
            string resumeId = EventIdUtility.Normalize(resume.EventId);
            // ?? ??? ?? ?? ???? ?? Map? ???? ???? ? ???.
            if (IsSameEventFamily(pendingEventId, resumeId))
                pendingEventId = resumeId;
            else
                Debug.LogWarning($"[EventRoomController] Ignored mismatched resume event: map={pendingEventId}, resume={resumeId}", this);
        }

        if (string.IsNullOrWhiteSpace(pendingEventId))
            return false;

        if (DataManager.Instance == null || DataManager.Instance.EventDatabase == null)
        {
            Debug.LogWarning("[EventRoomController] EventDatabase is not ready.");
            return false;
        }

        if (!DataManager.Instance.EventDatabase.TryGetEvent(pendingEventId, out EventDefinition definition) ||
            definition == null)
        {
            Debug.LogWarning($"[EventRoomController] Event data not found: {pendingEventId}");
            return false;
        }

        RelicTrace.Log($"[EventRoomController] Bound room event: {definition.EventId} (requested {pendingEventId}, map {DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId})", this);
        SetChestRootVisible(false);
        EnsureDataEventReferences();
        LoadEventDefinition(definition, string.Empty);
        if (TryRestorePendingEventResume())
            return true;

        if (!HasPendingEventResume())
            SaveEventResume(ResumePhase.EventEntry, null, default, null);
        return true;
    }

    private bool TryRestorePendingEventResume()
    {
        if (SaveSystem.Instance == null ||
            !SaveSystem.Instance.TryGetPendingResumeData(out ResumeData resume) ||
            resume == null ||
            !string.Equals(EventIdUtility.Normalize(resume.EventId),
                EventIdUtility.Normalize(currentEventDefinition?.EventId), System.StringComparison.Ordinal))
        {
            return false;
        }

        RelicTrace.Log($"[EventResume] Restore phase:{resume.Phase} event:{resume.EventId} current:{currentEventDefinition?.EventId} choice:{resume.SelectedChoiceId}", this);

        // EventEntry? LoadEventDefinition? ?? ?? ?? ??? ????.
        // ?? ? autosave? ??, ?? ???? ??/Dice checkpoint? ?? ???? ??.
        if (resume.Phase == ResumePhase.EventEntry)
        {
            SaveSystem.Instance.ClearPendingResumeData();
            SaveSystem.Instance.CompleteCheckpointAutosaveRestore();
            return true;
        }

        if (resume.Phase == ResumePhase.EventDice)
        {
            if (!int.TryParse(resume.SelectedChoiceId, out int order))
            {
                Debug.LogWarning($"[EventResume] Dice restore skipped: invalid ChoiceOrder '{resume.SelectedChoiceId}'.", this);
                return false;
            }

            EventData choice = FindChoiceByOrder(GetCurrentVisibleChoices(), order);
            if (choice == null || resume.DiceFaces == null || resume.DiceFaces.Length == 0)
            {
                Debug.LogWarning($"[EventResume] Dice restore skipped: choice:{choice != null}, faces:{resume.DiceFaces?.Length ?? 0}.", this);
                return false;
            }

            EnsureDiceRollPresenter();
            if (diceRollPresenter == null)
            {
                Debug.LogWarning("[EventResume] Dice restore skipped: presenter missing.", this);
                return false;
            }

            ResetEventResumeTransientPresentation();
            SetChoiceSlotsInteractable(false);
            SetNextButtonVisible(false);
            diceRollPresenter.ShowResolved(
                resume.DiceFaces,
                BuildDiceDetailText(choice, SumDiceFaces(resume.DiceFaces)),
                () => ExecuteEventChoice(choice, forcedDiceFaces: resume.DiceFaces));
            RelicTrace.Log($"[EventResume] Dice restored: presenterActive:{diceRollPresenter.gameObject.activeInHierarchy} faces:{string.Join(",", resume.DiceFaces)}.", this);
            SaveSystem.Instance.ClearPendingResumeData();
            // ?? ??? ???? ??, ?? ???? Roll/?? ??? ? checkpoint? ?? ? ??? ??.
            SaveSystem.Instance.CompleteCheckpointAutosaveRestore();
            return true;
        }

        if (resume.Phase == ResumePhase.EventChoice && resume.ChoiceResultApplied)
        {
            // ChoiceList? ?? ?? EventDefinition? LoadEventDefinition?? bind? ?? ????.
            // ?? presentation baseline? ???? choice scroll? ???? ?? ????.
            if (resume.Presentation == ResumePresentation.ChoiceList)
            {
                isEventResolved = false;
                BindChoiceSlots(ResolveSavedVisibleChoices(resume));
                SetChoiceSlotsInteractable(true);
                SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition));
                SaveSystem.Instance.ClearPendingResumeData();
                SaveSystem.Instance.CompleteCheckpointAutosaveRestore();
                return true;
            }

            ResetEventResumeTransientPresentation();

            if (resume.Presentation == ResumePresentation.Shop)
            {
                RestRoomShopPanel restoredShop = ResolveShopPanel();
                if (restoredShop == null || resume.ShopGoods == null || resume.ShopGoods.Count == 0)
                    return false;

                shopPanel = restoredShop;
                UnbindEvent06ShopClose();
                shopPanel.Closed += OnEvent06ShopClosed;
                waitingForEvent06ShopClose = true;
                event06NextEventId = EventIdUtility.Normalize(resume.NextEventId);
                eventShopFailNextEventId = string.Empty;
                if (currentEventDefinition?.Choices != null)
                {
                    foreach (EventData savedChoice in currentEventDefinition.Choices)
                    {
                        if (!IsShopEventChoice(savedChoice)) continue;
                        eventShopFailNextEventId = EventIdUtility.Normalize(savedChoice.FailNextEventId);
                        break;
                    }
                }
                // Skip the pending room entrance so it cannot reveal the title over restored stock.
                waitForEventEntranceReveal = false;
                StopEventEntranceTitleRoutine();
                SetEventTitleVisible(false);
                restoredShop.OpenSavedStock(resume.ShopGoods);
                SaveSystem.Instance.ClearPendingResumeData();
                SaveSystem.Instance.CompleteCheckpointAutosaveRestore();
                return true;
            }

            pendingEventRewards.Clear();
            if (resume.PendingRewards != null)
            {
                for (int i = 0; i < resume.PendingRewards.Count; i++)
                {
                    BattleRewardSaveData reward = resume.PendingRewards[i];
                    if (reward != null)
                    {
                        pendingEventRewards.Add(new BattleRewardData
                        {
                            Type = reward.Type,
                            RewardId = reward.RewardId,
                            SourceKey = reward.SourceKey,
                            Amount = reward.Amount
                        });
                    }
                }
            }

            string savedNext = EventIdUtility.Normalize(resume.NextEventId);
            if (IsEvent01TitleOnlyTerminal(savedNext))
            {
                pendingEvent01ResultEventId = savedNext;
                pendingEvent01ResultMessage = resume.ResultMessage ?? string.Empty;
            }
            else if (IsEvent02TitleOnlyTerminal(savedNext))
            {
                pendingEvent02ResultEventId = savedNext;
                pendingEvent02ResultMessage = resume.ResultMessage ?? string.Empty;
            }
            isEventResolved = true;
            SetChoiceSlotsInteractable(false);
            SetNextButtonVisible(false);
            HideEventChoicePresentation();
            if (pendingEventRewards.Count > 0)
                TryOpenPendingEventRewardPanel(false, false);
            else
            {
                if (eventResultText != null)
                    eventResultText.text = resume.ResultMessage ?? string.Empty;
                SetNextButtonVisible(true);
            }

            SaveSystem.Instance.ClearPendingResumeData();
            return true;
        }

        return false;
    }

    private void HideEventChoicePresentation()
    {
        ClearChoiceSlots();
        if (eventChoiceScrollView != null)
            eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(false);
    }

    private void ResetEventResumeTransientPresentation()
    {
        StopEventRewardPanelDelay();
        HideEventChoicePresentation();
        HideDiceRollPresenterImmediate();
        ClearEquippedRelicCostSelection();
        ClearSkillAwakenSelection();
        isEventRewardPanelOpen = false;
        SetNextButtonVisible(false);
        if (eventResultText != null)
            eventResultText.text = string.Empty;
    }

    private static bool HasPendingEventResume()
    {
        if (SaveSystem.Instance == null ||
            !SaveSystem.Instance.TryGetPendingResumeData(out ResumeData resume))
        {
            return false;
        }

        return resume.Phase == ResumePhase.EventEntry ||
               resume.Phase == ResumePhase.EventChoice ||
               resume.Phase == ResumePhase.EventDice;
    }

    private void LoadEventDefinition(EventDefinition definition, string resultMessage)
    {
        if (definition == null)
            return;

        EnsureDataEventReferences();
        bool isChainedEvent = currentEventDefinition != null &&
                              !waitForEventEntranceReveal && isDataEventActive;
        StopEventEntranceTitleRoutine();
        if (chainedEventRevealRoutine != null)
        {
            StopCoroutine(chainedEventRevealRoutine);
            chainedEventRevealRoutine = null;
        }
        HideDiceRollPresenterImmediate();

        currentEventDefinition = definition;
        pendingEventId = definition.EventId;
        isDataEventActive = true;
        isEventResolved = false;
        ClearEquippedRelicCostSelection();
        ClearSkillAwakenSelection();

        // Keep previous room content hidden until the current title and choices are bound.
        SetDataEventRootVisible(false);
        SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(definition));
        ResetTerminalChoiceVisuals();

        if (eventNameText != null)
            eventNameText.text = GameDataLocalization.EventName(definition);

        bool isResultOnly = definition.Choices == null || definition.Choices.Count == 0;
        if (eventTitleText != null)
        {
            RectTransform titleRect = eventTitleText.rectTransform;
            titleRect.anchoredPosition = new Vector2(titleRect.anchoredPosition.x, isResultOnly ? 30f : 155f);
            eventTitleText.text = ResolveEventTitle(definition);
        }

        if (eventResultText != null)
            eventResultText.text = resultMessage ?? string.Empty;

        if (isResultOnly)
        {
            // ?? Title? ???? ?? ?????.
            BindChoiceSlots(null);
            isEventResolved = true;
            SetNextButtonVisible(true);
            SetEventTitleVisible(true);
            if (IsEvent10Result(definition.EventId))
                ShowEvent10ResultPresentation();
            SetDataEventRootVisible(true);
            if (isChainedEvent)
                StartChainedEventReveal(false);
            return;
        }

        BindChoiceSlots(GetCurrentVisibleChoices());
        SetDataEventRootVisible(true);
        if (isChainedEvent)
            StartChainedEventReveal(true);
    }

    private static bool IsEvent10Result(string eventId)
    {
        string id = EventIdUtility.Normalize(eventId);
        return id == "Event_10_A" || id == "Event_10_B" ||
               id == "Event_10_C" || id == "Event_10_D";
    }

    // Event_10 result nodes are title-only, never a second coin-choice screen.
    private void ShowEvent10ResultPresentation()
    {
        StopEventChoiceScrollViewAnimation();
        if (diceTransitionRoutine != null)
        {
            StopCoroutine(diceTransitionRoutine);
            diceTransitionRoutine = null;
        }
        if (eventChoiceScrollView != null)
            eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(false);
        SetEventTitleVisible(true);
        SetNextButtonVisible(true);
    }

    private static bool IsEvent01TitleOnlyTerminal(string eventId)
    {
        return EventIdUtility.Normalize(eventId) == "Event_01_A";
    }

    private static bool IsEvent02TitleOnlyTerminal(string eventId)
    {
        string id = EventIdUtility.Normalize(eventId);
        return id == "Event_02_A" || id == "Event_02_B" || id == "Event_02_C" ||
               id == "Event_03_A" || id == "Event_03_B" || id == "Event_03_C";
    }

    private static bool IsEvent04TitleOnlyTerminal(string eventId)
    {
        string normalized = EventIdUtility.Normalize(eventId);
        return normalized == "Event_04_A" || normalized == "Event_04_B" ||
               normalized == "Event_04_C" || normalized == "Event_04_D";
    }

    private static bool IsEvent06TitleOnlyTerminal(string eventId)
    {
        return EventIdUtility.Normalize(eventId) == "Event_06_A";
    }

    private static bool IsEvent05TitleOnlyTerminal(string eventId)
    {
        string normalized = EventIdUtility.Normalize(eventId);
        return normalized == "Event_05_C" || normalized == "Event_05_D" || normalized == "Event_05_E";
    }

    private static bool IsEvent05CommitTerminal(string eventId)
    {
        string normalized = EventIdUtility.Normalize(eventId);
        return normalized == "Event_05_C" || normalized == "Event_05_E";
    }

    private int eventTitleLocaleVersion;

    private void OnEventLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled || !isDataEventActive || currentEventDefinition == null)
            return;

        // ??? ??? ?? UI ?? ??? ?? EventId? Detail ???? ?????.
        // ??? ??? ?? ??? ?? ?? ??? ??? ???? ????.
        if (eventNameText != null)
            eventNameText.text = GameDataLocalization.EventName(currentEventDefinition);
        if (eventTitleText != null)
        {
            // ???? ?? ?? TMP ?? ??? ???? ??? ??? ? ?? ??? ?????.
            int visibleCharacters = eventTitleText.maxVisibleCharacters;
            eventTitleLocaleVersion++;
            eventTitleText.text = ResolveEventTitle(currentEventDefinition);
            LocaleTMPFontGuard.Prepare(eventTitleText);
            eventTitleText.ForceMeshUpdate(true, true);
            eventTitleText.maxVisibleCharacters = visibleCharacters == int.MaxValue
                ? int.MaxValue
                : Mathf.Clamp(visibleCharacters, 0, eventTitleText.textInfo.characterCount);
        }
    }

    private static string ResolveEventTitle(EventDefinition definition)
    {
        if (definition == null)
            return string.Empty;

        // ChoiceName/ChoiceDesc? ???? EventId + ??? ????? ?????.
        // Detail? ?? ??? ? ?? ????? ??? ??? ?????.
        string sourceDetail = !string.IsNullOrWhiteSpace(definition.Detail)
            ? definition.Detail
            : definition.Title ?? string.Empty;
        return GameLocalization.GetData("event", definition.EventId, "detail", sourceDetail);
    }

    private void BindChoiceSlots(IReadOnlyList<EventData> choices)
    {
        EnsureChoiceSlots();
        ClearChoiceSlots();

        if (choiceSlots == null || choiceSlots.Length == 0 || choices == null)
            return;

        int slotIndex = 0;
        for (int i = 0; i < choices.Count && slotIndex < choiceSlots.Length; i++)
        {
            EventData choice = choices[i];
            if (choice == null)
                continue;

            if (EventIdUtility.Normalize(choice.EventId) == "Event_03" &&
                (choice.ChoiceOrder == 2 || choice.ChoiceOrder == 3) &&
                !string.Equals(choice.ResultType?.Trim(), choice.ChoiceOrder == 2 ? "ReduceErosion" : "Heal", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError($"[EventRoomController] Stale Event CSV data: Event_03 choice {choice.ChoiceOrder} has ResultType={choice.ResultType}, expected {(choice.ChoiceOrder == 2 ? "ReduceErosion" : "Heal")}. Reconvert latest GameData.xlsx into Unity CSV.", this);
            }

            EventChoiceSlotUI slot = choiceSlots[slotIndex];
            if (slot == null)
                continue;

            bool selectable = EventChoiceExecutionService.CanSelect(
                choice,
                CreateExecutionContext(),
                out string unavailableReason);
            EventData captured = choice;
            slot.Bind(
                choice,
                selectable,
                unavailableReason,
                () => OnEventChoiceClicked(captured, slot),
                EventIdUtility.Normalize(choice.EventId) == "Event_08_A"
                    ? eventChoiceSessionState.SelectedPartySlot : 0);
            CanvasGroup resetGroup = slot.GetComponent<CanvasGroup>();
            if (resetGroup != null) resetGroup.alpha = 1f;
            slotIndex++;
        }
    }

    private void OnEventChoiceClicked(EventData choice, EventChoiceSlotUI selectedSlot)
    {
        if (choice == null || choiceClickFeedbackRoutine != null)
            return;

        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        choiceClickFeedbackRoutine = StartCoroutine(AnimateChoiceClickThenExecute(choice, selectedSlot));
    }

    private IEnumerator AnimateChoiceClickThenExecute(EventData choice, EventChoiceSlotUI selectedSlot)
    {
        EnsureChoiceSlots();
        // Capture the hover scale before disabling interaction (which may fire PointerExit).
        Transform selectedScaleRoot = selectedSlot != null ? selectedSlot.transform : null;
        Vector3 clickedHoverScale = selectedScaleRoot != null ? selectedScaleRoot.localScale : Vector3.one;
        SetChoiceSlotsInteractable(false);
        if (selectedScaleRoot != null)
            selectedScaleRoot.localScale = clickedHoverScale;
        var otherGroups = new List<CanvasGroup>();
        var otherStartAlphas = new List<float>();
        CanvasGroup selectedGroup = null;
        if (choiceSlots != null)
        {
            foreach (EventChoiceSlotUI slot in choiceSlots)
            {
                if (slot == null || !slot.gameObject.activeInHierarchy)
                    continue;
                CanvasGroup group = slot.GetComponent<CanvasGroup>();
                if (group == null)
                    group = slot.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;
                if (slot == selectedSlot)
                    selectedGroup = group;
                else
                {
                    otherGroups.Add(group);
                    otherStartAlphas.Add(group.alpha);
                }
            }
        }

        // ??? ??? ?? ?? ?? ?, ??? ???? ?? ????????.
        // ?? ??? ??? ???? ???? ?? ??? ???? ??? ?? ????.
        RectTransform selectedRect = selectedSlot != null ? selectedSlot.transform as RectTransform : null;
        Transform selectedTransform = selectedSlot != null ? selectedSlot.transform : null;
        Vector2 originalAnchoredPosition = selectedRect != null ? selectedRect.anchoredPosition : Vector2.zero;
        Vector3 originalLocalPosition = selectedTransform != null ? selectedTransform.localPosition : Vector3.zero;
        float otherFadeElapsed = 0f;
        float otherFadeDuration = Mathf.Max(0.01f, otherChoiceFadeDuration);
        float upDuration = Mathf.Max(0.01f, selectedChoiceMoveUpDuration);
        float downDuration = Mathf.Max(0.01f, selectedChoiceMoveDownDuration);
        float selectedFadeDuration = Mathf.Max(0.01f, selectedChoiceFadeDuration);
        float selectedStartAlpha = selectedGroup != null ? selectedGroup.alpha : 1f;

        float elapsed = 0f;
        while (elapsed < upDuration)
        {
            float delta = Time.unscaledDeltaTime;
            elapsed += delta;
            otherFadeElapsed += delta;
            UpdateOtherChoiceAlphas(otherGroups, otherStartAlphas, otherFadeElapsed / otherFadeDuration);
            if (selectedScaleRoot != null) selectedScaleRoot.localScale = clickedHoverScale;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / upDuration));
            if (selectedRect != null)
                selectedRect.anchoredPosition = originalAnchoredPosition + Vector2.up * (selectedChoiceMoveUpDistance * t);
            else if (selectedTransform != null)
                selectedTransform.localPosition = originalLocalPosition + Vector3.up * (selectedChoiceMoveUpDistance * t);
            yield return null;
        }

        EnsureEventTitleCanvasGroup();
        float titleStartAlpha = eventTitleCanvasGroup != null ? eventTitleCanvasGroup.alpha : 1f;
        elapsed = 0f;
        while (elapsed < downDuration)
        {
            float delta = Time.unscaledDeltaTime;
            elapsed += delta;
            otherFadeElapsed += delta;
            UpdateOtherChoiceAlphas(otherGroups, otherStartAlphas, otherFadeElapsed / otherFadeDuration);
            if (selectedScaleRoot != null) selectedScaleRoot.localScale = clickedHoverScale;
            float moveT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / downDuration));
            float y = Mathf.Lerp(selectedChoiceMoveUpDistance, -selectedChoiceMoveDownDistance, moveT);
            if (selectedRect != null)
                selectedRect.anchoredPosition = originalAnchoredPosition + Vector2.up * y;
            else if (selectedTransform != null)
                selectedTransform.localPosition = originalLocalPosition + Vector3.up * y;

            float fadeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / selectedFadeDuration));
            if (selectedGroup != null)
                selectedGroup.alpha = Mathf.Lerp(selectedStartAlpha, 0f, fadeT);
            if (eventTitleCanvasGroup != null)
                eventTitleCanvasGroup.alpha = Mathf.Lerp(titleStartAlpha, 0f, fadeT);
            yield return null;
        }
        // ??? ??? ?? ???? ??? ??? ???? ?? ?? ???? ?????.
        while (elapsed < selectedFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            otherFadeElapsed += Time.unscaledDeltaTime;
            UpdateOtherChoiceAlphas(otherGroups, otherStartAlphas, otherFadeElapsed / otherFadeDuration);
            if (selectedScaleRoot != null) selectedScaleRoot.localScale = clickedHoverScale;
            float fadeT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / selectedFadeDuration));
            if (selectedGroup != null)
                selectedGroup.alpha = Mathf.Lerp(selectedStartAlpha, 0f, fadeT);
            if (eventTitleCanvasGroup != null)
                eventTitleCanvasGroup.alpha = Mathf.Lerp(titleStartAlpha, 0f, fadeT);
            yield return null;
        }

        if (selectedRect != null)
            selectedRect.anchoredPosition = originalAnchoredPosition;
        else if (selectedTransform != null)
            selectedTransform.localPosition = originalLocalPosition;
        UpdateOtherChoiceAlphas(otherGroups, otherStartAlphas, 1f);
        if (selectedGroup != null)
            selectedGroup.alpha = 0f;
        if (eventTitleCanvasGroup != null)
            eventTitleCanvasGroup.alpha = 0f;

        choiceClickFeedbackRoutine = null;
        if (choice != null && isActiveAndEnabled)
            ExecuteClickedChoice(choice);
    }

    private static void UpdateOtherChoiceAlphas(List<CanvasGroup> groups, List<float> starts, float progress)
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        for (int i = 0; i < groups.Count; i++)
            if (groups[i] != null)
                groups[i].alpha = Mathf.Lerp(starts[i], 0f, t);
    }

    private void ExecuteClickedChoice(EventData choice)
    {

        if (EventChoiceExecutionService.RequiresEquippedRelicCostSelection(choice))
        {
            BeginEquippedRelicCostSelectionWithTransition(choice);
            return;
        }

        if (EventChoiceExecutionService.RequiresSkillAwakenSelection(choice))
        {
            BeginSkillAwakenSelection(choice);
            return;
        }

        if (IsCoinChoice(choice))
        {
            TryBeginCoinFlipChoice(choice);
            return;
        }

        if (IsDiceChoice(choice) && TryBeginDiceRollChoice(choice))
            return;

        if (ShouldFadeEvent01RewardChoiceUi(choice))
        {
            BeginEvent01RewardChoiceWithTransition(choice);
            return;
        }

        if (ShouldTransitionEvent02ChestChoice(choice))
        {
            BeginEvent02ChestChoiceTransition(choice);
            return;
        }

        if (ShouldFadeEvent04ChoiceUi(choice))
        {
            BeginEvent04ChoiceWithTransition(choice);
            return;
        }

        ExecuteEventChoice(choice);
    }

    private static bool ShouldFadeEvent01RewardChoiceUi(EventData choice)
    {
        if (choice == null) return false;
        string id = EventIdUtility.Normalize(choice.EventId);
        return (id == "Event_01" || id == "Event_03") &&
               string.Equals(choice.ChoiceType?.Trim(), "Immediate", System.StringComparison.OrdinalIgnoreCase);
    }

    private void BeginEvent01RewardChoiceWithTransition(EventData choice)
    {
        if (choice == null || !isActiveAndEnabled)
            return;

        StopEvent01RewardTransition();
        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        event01RewardTransitionRoutine = StartCoroutine(FadeOutEventChoiceUiForEvent01Reward(choice));
    }

    private IEnumerator FadeOutEventChoiceUiForEvent01Reward(EventData choice)
    {
        yield return FadeOutEventChoiceUiForDice();

        event01RewardTransitionRoutine = null;
        if (choice != null && isActiveAndEnabled)
            ExecuteEventChoice(choice);
    }

    private void StopEvent01RewardTransition()
    {
        if (event01RewardTransitionRoutine == null)
            return;

        StopCoroutine(event01RewardTransitionRoutine);
        event01RewardTransitionRoutine = null;
    }

    private static bool ShouldFadeEvent04ChoiceUi(EventData choice)
    {
        if (choice == null)
            return false;

        return EventIdUtility.Normalize(choice.EventId) == "Event_04" && !IsDiceChoice(choice);
    }

    private void BeginEvent04ChoiceWithTransition(EventData choice)
    {
        if (choice == null || !isActiveAndEnabled)
            return;

        StopEvent04ChoiceTransition();
        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        event04ChoiceTransitionRoutine = StartCoroutine(FadeOutEvent04ChoiceUiThenExecute(choice));
    }

    private IEnumerator FadeOutEvent04ChoiceUiThenExecute(EventData choice)
    {
        yield return FadeOutEventChoiceUiForDice();

        event04ChoiceTransitionRoutine = null;
        if (choice != null && isActiveAndEnabled)
            ExecuteEventChoice(choice);
    }

    private void StopEvent04ChoiceTransition()
    {
        if (event04ChoiceTransitionRoutine == null)
            return;

        StopCoroutine(event04ChoiceTransitionRoutine);
        event04ChoiceTransitionRoutine = null;
    }

    private static bool ShouldTransitionEvent02ChestChoice(EventData choice)
    {
        if (choice == null)
            return false;

        return EventIdUtility.Normalize(choice.EventId) == "Event_02" &&
               choice.ChoiceOrder == 1 &&
               SameToken(choice.ResultType, "Gain") &&
               SameToken(choice.ResultTarget, "?? ????") &&
               EventIdUtility.Normalize(choice.NextEventId) == "Event_02_A";
    }

    private void BeginEvent02ChestChoiceTransition(EventData choice)
    {
        if (choice == null || !isActiveAndEnabled)
            return;

        StopEvent02ChestTransition();
        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        event02ChestTransitionRoutine = StartCoroutine(TransitionEvent02ChestChoice(choice));
    }

    private IEnumerator TransitionEvent02ChestChoice(EventData choice)
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        EnsureEventTitleCanvasGroup();

        if (eventChoiceScrollView != null && !eventChoiceScrollView.gameObject.activeSelf)
            eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null && !eventChoiceGradation.gameObject.activeSelf)
            eventChoiceGradation.gameObject.SetActive(true);
        if (eventTitleText != null && !eventTitleText.gameObject.activeSelf)
            eventTitleText.gameObject.SetActive(true);

        CanvasGroup scrollGroup = eventChoiceScrollCanvasGroup;
        CanvasGroup gradationGroup = eventChoiceGradationCanvasGroup;
        CanvasGroup titleGroup = eventTitleCanvasGroup;
        if (scrollGroup != null)
        {
            scrollGroup.interactable = false;
            scrollGroup.blocksRaycasts = false;
        }
        if (gradationGroup != null)
        {
            gradationGroup.interactable = false;
            gradationGroup.blocksRaycasts = false;
        }
        if (titleGroup != null)
        {
            titleGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
        }

        float duration = Mathf.Max(0.01f, diceUiFadeDuration);
        float elapsed = 0f;
        float scrollStart = scrollGroup != null ? scrollGroup.alpha : 1f;
        float gradationStart = gradationGroup != null ? gradationGroup.alpha : 1f;
        float titleStart = titleGroup != null ? titleGroup.alpha : 1f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (scrollGroup != null) scrollGroup.alpha = Mathf.Lerp(scrollStart, 0f, t);
            if (gradationGroup != null) gradationGroup.alpha = Mathf.Lerp(gradationStart, 0f, t);
            if (titleGroup != null) titleGroup.alpha = Mathf.Lerp(titleStart, 0f, t);
            yield return null;
        }

        if (scrollGroup != null) scrollGroup.alpha = 0f;
        if (gradationGroup != null) gradationGroup.alpha = 0f;
        if (titleGroup != null) titleGroup.alpha = 0f;
        if (eventChoiceScrollView != null) eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null) eventChoiceGradation.gameObject.SetActive(false);
        if (eventTitleText != null) eventTitleText.gameObject.SetActive(false);

        // ?? ??? ?? ???? ??? ???? Event_02_A ???
        // Dustium -> GoldHud ??? ?? ? ContinueAfterExecutedChoiceCore?? ??????.
        ExecuteEventChoice(choice);

        if (dustiumAcquireRoutine != null)
            yield return dustiumAcquireRoutine;

        if (!isActiveAndEnabled || !isDataEventActive ||
            currentEventDefinition == null ||
            EventIdUtility.Normalize(currentEventDefinition.EventId) != "Event_02_A")
        {
            event02ChestTransitionRoutine = null;
            yield break;
        }

        // Event_02_A? ?? ??? ???? NextButton? ??? ????.
        SetNextButtonVisible(false);

        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        EnsureEventTitleCanvasGroup();
        if (eventChoiceScrollView != null)
            eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(true);
        if (eventTitleText != null)
            eventTitleText.gameObject.SetActive(true);

        scrollGroup = eventChoiceScrollCanvasGroup;
        gradationGroup = eventChoiceGradationCanvasGroup;
        titleGroup = eventTitleCanvasGroup;
        if (scrollGroup != null) scrollGroup.alpha = 0f;
        if (gradationGroup != null) gradationGroup.alpha = 0f;
        if (titleGroup != null) titleGroup.alpha = 0f;

        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (scrollGroup != null) scrollGroup.alpha = t;
            if (gradationGroup != null) gradationGroup.alpha = t;
            if (titleGroup != null) titleGroup.alpha = t;
            yield return null;
        }

        if (scrollGroup != null)
        {
            scrollGroup.alpha = 1f;
            scrollGroup.interactable = true;
            scrollGroup.blocksRaycasts = true;
        }
        if (gradationGroup != null)
        {
            gradationGroup.alpha = 1f;
            gradationGroup.interactable = false;
            gradationGroup.blocksRaycasts = false;
        }
        if (titleGroup != null)
        {
            titleGroup.alpha = 1f;
            titleGroup.interactable = true;
            titleGroup.blocksRaycasts = true;
        }

        event02ChestTransitionRoutine = null;
    }

    private void StopEvent02ChestTransition()
    {
        if (event02ChestTransitionRoutine == null)
            return;

        StopCoroutine(event02ChestTransitionRoutine);
        event02ChestTransitionRoutine = null;
    }

    // One HP snapshot and presentation path for every data-driven event.
    private int eventSelectedSlotBefore = -1;
    [Header("Event HP Presentation")]
    [SerializeField, Min(0f)] private float eventHpRewardWaitDuration = 1.9f;

    private static bool IsPartyTarget(string target) =>
        SameToken(target, "PartyAll") || SameToken(target, "Party");

    private bool TryGetEventHpChange(EventData choice, EventChoiceExecutionResult result,
        out int amount, out bool singleTarget)
    {
        amount = 0;
        singleTarget = false;
        if (choice == null || !result.Accepted)
            return false;

        // The execution service applies these effects before the presentation starts.
        if (result.Succeeded)
        {
            if (SameToken(choice.ResultType, "Heal") &&
                TryParseSignedValue(choice.ResultValue, out int heal) && heal > 0)
            {
                amount = heal;
                singleTarget = SameToken(choice.ResultTarget, "SelectedCharacter");
                return singleTarget || IsPartyTarget(choice.ResultTarget);
            }
            if (SameToken(choice.ResultType, "Damage") &&
                TryParseSignedValue(choice.ResultValue, out int damage) && damage != 0)
            {
                amount = -Mathf.Abs(damage);
                singleTarget = SameToken(choice.ResultTarget, "SelectedCharacter");
                return singleTarget || IsPartyTarget(choice.ResultTarget);
            }
            if (SameToken(choice.CostType, "HP") &&
                TryParseSignedValue(choice.CostValue, out int hpCost) && hpCost > 0)
            {
                amount = -hpCost;
                singleTarget = SameToken(choice.CostTarget, "SelectedCharacter");
                return singleTarget || IsPartyTarget(choice.CostTarget);
            }
        }
        else if (SameToken(choice.FailResultType, "Damage") &&
                 TryParseSignedValue(choice.FailResultValue, out int failureDamage) && failureDamage != 0)
        {
            amount = -Mathf.Abs(failureDamage);
            singleTarget = SameToken(choice.FailResultTarget, "SelectedCharacter");
            return singleTarget || IsPartyTarget(choice.FailResultTarget);
        }
        return false;
    }

    private bool TryPlayEventHpPresentation(EventData choice, EventChoiceExecutionResult result)
    {
        if (!TryGetEventHpChange(choice, result, out int amount, out bool singleTarget))
            return false;

        int slot = singleTarget ? eventSelectedSlotBefore : 1;
        if (slot < 0 || slot >= 3)
            return false;

        Transform popupAnchor = FindActiveEventAllyPoint(slot);
        if (!singleTarget && popupAnchor == null)
            popupAnchor = FindEventAllyPoint1();
        Canvas popupCanvas = GetComponentInParent<Canvas>(true);
        if (popupCanvas == null || !popupCanvas.gameObject.activeInHierarchy)
            popupCanvas = GetComponentInChildren<Canvas>(true);
        if (popupAnchor != null)
        {
            if (amount > 0)
                BattleDamageTextPopupUI.ShowEventHealthRecovery(popupAnchor, amount, popupCanvas, eventStatPopupFontSize);
            else
                BattleDamageTextPopupUI.ShowEventHealthLoss(popupAnchor, -amount, popupCanvas, eventStatPopupFontSize);
        }

        return true;
    }

    private void ExecuteEventChoice(
        EventData choice,
        EventChoiceEquippedRelicCost selectedEquippedRelicCost = default,
        EventChoiceSkillAwakenTarget selectedSkillAwakenTarget = default,
        int[] forcedDiceFaces = null)
    {
        SetChoiceSlotsInteractable(false);

        lastEventVisualObjectId = null;
        lastEventVisualActionId = null;
        int accumulatedRemnantBeforeChoice = eventChoiceSessionState.AccumulatedRemnant;
        eventSelectedSlotBefore = eventChoiceSessionState.SelectedPartySlot - 1;

        EventChoiceExecutionResult result;
        activeRewardChoice = choice;
        try
        {
            result = EventChoiceExecutionService.Execute(
                choice,
                CreateExecutionContext(selectedEquippedRelicCost, selectedSkillAwakenTarget, forcedDiceFaces));
        }
        finally
        {
            activeRewardChoice = null;
        }

        if (!result.Accepted)
        {
            if (coinResultWaitingForVisual)
            {
                coinResultWaitingForVisual = false;
                coinFlipPresenter?.Hide();
            }
            if (eventResultText != null)
                eventResultText.text = result.ResultMessage;

            ClearEquippedRelicCostSelection();
            ClearSkillAwakenSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            if (forcedDiceFaces != null || ShouldFadeEvent01RewardChoiceUi(choice))
                RestoreEventChoiceUiAfterDice();
            return;
        }

        ClearEquippedRelicCostSelection();

        // A GainRandom/Relic choice must queue a real relic before proceeding.
        // Otherwise a failed reward roll silently advances straight to the result event.
        bool expectsDirectRelicReward =
            string.Equals(choice.ResultType?.Trim(), "GainRandom", System.StringComparison.OrdinalIgnoreCase) &&
            string.Equals(choice.ResultTarget?.Trim(), "Relic", System.StringComparison.OrdinalIgnoreCase);
        if (expectsDirectRelicReward &&
            EventIdUtility.Normalize(choice.EventId) == "Event_03" &&
            !pendingEventRewards.Exists(r =>
                r != null && r.Type == BattleRewardType.Relic && !string.IsNullOrWhiteSpace(r.RewardId)))
        {
            Debug.LogError($"[EventRoomController] Event relic reward was not queued: {choice.EventId}/{choice.ChoiceOrder}. " +
                $"ResultRarity={choice.ResultRarity}, ResultMessage={result.ResultMessage}. " +
                "Check RelicDatabase, eligible relic rarities, and already-owned relics.", this);
            if (eventResultText != null)
                eventResultText.text = result.ResultMessage;
            BindChoiceSlots(GetCurrentVisibleChoices());
            RestoreEventChoiceUiAfterDice();
            return;
        }

        // Persist the event result before starting its presentation.
        PersistEventRuntime();

        bool playSkillAwakenResult =
            selectedSkillAwakenTarget.IsValid &&
            EventChoiceExecutionService.RequiresSkillAwakenSelection(choice);

        if (playSkillAwakenResult)
        {
            hasPendingSkillAwakenResult = true;
            pendingSkillAwakenResultChoice = choice;
            pendingSkillAwakenExecutionResult = result;
            pendingSkillAwakenResultTarget = selectedSkillAwakenTarget;
            ClearSkillAwakenSelection();

            if (skillAwakenSelectionPanel == null || !skillAwakenSelectionPanel.IsOpen)
                StartPendingSkillAwakenResult();
            return;
        }

        ClearSkillAwakenSelection();

        ContinueAfterExecutedChoice(choice, result, forcedDiceFaces);
    }

    private void ContinueAfterExecutedChoice(
        EventData choice,
        EventChoiceExecutionResult result,
        int[] resolvedDiceFaces = null)
    {
        // ??? ?? ???? ??? ?? ?? UI?? ?? ?????.
        bool playedEvent06OpenVisual = false;
        if (IsShopEventChoice(choice) && result.Accepted)
        {
            // OpenPanel? EventChoiceExecutionService?? ?? ?????,
            // ?? ??? ??? ?? ???/??? ?? ??? ?? ??? ??? ??? ?????.
            event06NextEventId = EventIdUtility.Normalize(result.NextEventId);
            eventShopFailNextEventId = EventIdUtility.Normalize(choice.FailNextEventId);
            // ??? ?? ?? ??? failure ??? ?? ??,
            // ?? ??? success ????? ??? ??????.
            event06CloseVisualObjectId = NormalizeVisualId(choice.SuccessVisualObjectId);
            event06CloseVisualActionId = NormalizeVisualId(choice.SuccessVisualActionId);

            string visualObjectId = NormalizeVisualId(choice.SuccessVisualObjectId);
            string visualActionId = NormalizeVisualId(choice.SuccessVisualActionId);
            if (!string.IsNullOrEmpty(visualObjectId) && !string.IsNullOrEmpty(visualActionId))
            {
                PlayVisualActionById(visualObjectId, visualActionId);
                playedEvent06OpenVisual = true;
            }
        }

        if (!playedEvent06OpenVisual)
            PlayVisualAction(result);

        // ??? ??? ?? ?? ??? ??/??? ??, ?? HUD? ?? ?????.
        // ?? ?? ??? ???? Core ???? ???? ??? ??? ?????.
        TryShowEventStatResultPopup(choice, result, resolvedDiceFaces);

        if (pendingEvent06ShopOpen)
            StartEvent06ShopOpenAfterVisualAction(playedEvent06OpenVisual || result.HasVisualAction);

        // Legacy deferred coin flow; current coin choices close before executing.
        if (coinResultWaitingForVisual)
        {
            coinResultWaitingForVisual = false;
            if (coinResultVisualRoutine != null)
                StopCoroutine(coinResultVisualRoutine);
            coinResultVisualRoutine = StartCoroutine(FinishCoinResultAfterVisual(choice, result, resolvedDiceFaces));
            return;
        }

        ContinueAfterCoinResultVisual(choice, result, resolvedDiceFaces);
    }

    private IEnumerator FinishCoinResultAfterVisual(
        EventData choice, EventChoiceExecutionResult result, int[] resolvedDiceFaces)
    {
        if (coinResultVisualWaitDuration > 0f)
            yield return new WaitForSecondsRealtime(coinResultVisualWaitDuration);

        if (coinFlipPresenter != null && coinFlipPresenter.gameObject.activeInHierarchy)
            yield return coinFlipPresenter.FadeOutAndHide();

        coinResultVisualRoutine = null;
        if (isActiveAndEnabled)
            ContinueAfterCoinResultVisual(choice, result, resolvedDiceFaces);
    }

    private void ContinueAfterCoinResultVisual(
        EventData choice, EventChoiceExecutionResult result, int[] resolvedDiceFaces)
    {
        if (pendingDustiumAcquireAmount > 0)
        {
            int amount = pendingDustiumAcquireAmount;
            pendingDustiumAcquireAmount = 0;
            // Dustium ?? ?? ?? GoldHud? ?? ?? ??? ?? ?????.
            ApplyDustiumAmount(amount);
            ResetDustiumAcquireVisual();
        }

        ContinueAfterExecutedChoiceCore(choice, result, resolvedDiceFaces);
    }

    private static bool IsEventHpCostRewardChoice(EventData choice)
    {
        return choice != null && SameToken(choice.CostType, "HP") &&
               (IsPartyTarget(choice.CostTarget) || SameToken(choice.CostTarget, "SelectedCharacter"));
    }

    private void ContinueAfterExecutedChoiceCore(
        EventData choice,
        EventChoiceExecutionResult result,
        int[] resolvedDiceFaces = null)
    {
        // ??? HUD? ContinueAfterExecutedChoice?? ?? ??? ??? ??????.

        // Event_06 ??? ??? ?? ??? ??? ??? ?????.
        // Close ??? ??? Event_06_A ?? Title? ?????.
        if (waitingForEvent06ShopClose)
        {
            SetNextButtonVisible(false);
            SetChoiceSlotsInteractable(false);
            return;
        }

        // The tutorial chest has an explicitly selected fixed relic in the Event sheet.
        // Use the regular reward panel so it is actually granted and can be saved.
        if (result.Accepted &&
            DataManager.Instance?.BattleRuntimeStore?.Get()?.IsTutorialBattle == true &&
            string.Equals(DataManager.Instance.MapRuntimeStore?.Get()?.CurrentMapId,
                TutorialMapRoute.GetMapId(TutorialRoomProfile.KayaEvent), System.StringComparison.OrdinalIgnoreCase) &&
            string.Equals(choice.ResultType?.Trim(), "Gain", System.StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(choice.ResultTarget) &&
            choice.ResultTarget.StartsWith("Relic_", System.StringComparison.OrdinalIgnoreCase) &&
            !pendingEventRewards.Exists(r => r != null && r.Type == BattleRewardType.Relic &&
                string.Equals(r.RewardId, choice.ResultTarget, System.StringComparison.OrdinalIgnoreCase)))
        {
            if (DataManager.Instance.RelicDatabase != null &&
                DataManager.Instance.RelicDatabase.TryGet(choice.ResultTarget.Trim(), out RelicData fixedRelic) &&
                fixedRelic != null)
            {
                Sprite fixedIcon = null;
                DataManager.Instance.RelicIconDatabase?.TryGetIcon(fixedRelic.FragmentId, out fixedIcon);
                pendingEventRewards.Add(EventRoomRewardFlowUtility.CreateRelicReward(fixedRelic, fixedIcon));
            }
            else Debug.LogError("[EventRoomController] Tutorial chest relic not found: " + choice.ResultTarget, this);
        }

        // A queued reward must be claimed before any next event is loaded.
        // Legacy event-specific continuations above are retained for old scenes;
        // new data-driven events use this generic continuation.
        if (pendingEventRewards.Count > 0 && !string.IsNullOrWhiteSpace(result.NextEventId) &&
            !IsLegacyRewardContinuation(choice))
        {
            pendingGenericRewardNextEventId = EventIdUtility.Normalize(result.NextEventId);
            pendingGenericRewardResultMessage = result.ResultMessage ?? string.Empty;
            SetNextButtonVisible(false);
            SetChoiceSlotsInteractable(false);
            if (TryOpenPendingEventRewardPanel(true, true,
                IsEventHpCostRewardChoice(choice) ? eventHpRewardWaitDuration : -1f)) return;
        }

        if (TryQueueEvent01ResultContinuation(choice, result, resolvedDiceFaces))
            return;

        if (TryQueueEvent02ResultContinuation(choice, result, resolvedDiceFaces))
            return;

        if (TryQueueEvent04ResultContinuation(choice, result, resolvedDiceFaces))
            return;

        bool shouldCompleteAfterFailedChoice =
            EventRoomRewardFlowUtility.ShouldCompleteAfterFailedChoice(choice, result);
        bool hasContinuingEvent = false;

        if (!shouldCompleteAfterFailedChoice &&
            !string.IsNullOrWhiteSpace(result.NextEventId) &&
            DataManager.Instance != null &&
            DataManager.Instance.EventDatabase != null &&
            DataManager.Instance.EventDatabase.TryGetEvent(result.NextEventId, out EventDefinition nextDefinition) &&
            nextDefinition != null)
        {
            hasContinuingEvent = true;
            LoadEventDefinition(nextDefinition, result.ResultMessage);
            SaveEventResume(
                ResumePhase.EventChoice,
                choice,
                result,
                resolvedDiceFaces,
                nextDefinition.Choices == null || nextDefinition.Choices.Count == 0
                    ? ResumePresentation.ResultOnly : ResumePresentation.ChoiceList,
                nextDefinition.EventId,
                result.ResultMessage);

            // Both dice and coin choices hide the choice ScrollView before resolving.
            // Restore it when the next event is loaded, otherwise Event_07_A/B
            // has choices bound in data but remains invisible to the player.
            // LoadEventDefinition starts the new title typing and choice entrance.
            // Do not also start the old dice fade-in on top of that animation.

            return;
        }

        if (!shouldCompleteAfterFailedChoice && !string.IsNullOrWhiteSpace(result.NextEventId))
        {
            Debug.LogWarning(
                $"[EventRoomController] Next event '{result.NextEventId}' not found. Treating this choice as terminal.",
                this);
        }

        BeginTerminalChoiceExitVisuals();

        if (eventResultText != null)
            eventResultText.text = result.ResultMessage;

        isEventResolved = true;

        if (EventRoomRewardFlowUtility.ShouldOpenPendingRewards(result, pendingEventRewards.Count, hasContinuingEvent) &&
            TryOpenPendingEventRewardPanel(true))
        {
            return;
        }

        SetNextButtonVisible(true);
        SaveEventResume(
            ResumePhase.EventChoice,
            choice,
            result,
            resolvedDiceFaces,
            ResumePresentation.ResultOnly,
            null,
            result.ResultMessage);
    }

    private bool TryQueueEvent01ResultContinuation(
        EventData choice,
        EventChoiceExecutionResult result,
        IReadOnlyList<int> resolvedDiceFaces)
    {
        string nextEventId = EventIdUtility.Normalize(result.NextEventId);
        if (nextEventId != "Event_01_A")
            return false;

        pendingEvent01ResultEventId = nextEventId;
        pendingEvent01ResultMessage = result.ResultMessage ?? string.Empty;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        // 1? ???? ?? RewardPanel? ?? ? ?? Title? ?????.
        if (pendingEventRewards.Count > 0 && TryOpenPendingEventRewardPanel(true))
            return true;

        // 2/3? ???? BattleDamageTextPopupUI ??? ?? ? B/C Title? ?????.
        float delay = resolvedDiceFaces != null ? Mathf.Max(0f, event01StatResultDelay) : 0f;
        QueueEvent01ResultContinuation(delay);
        return true;
    }

    private void QueueEvent01ResultContinuation(float delay)
    {
        if (event01ResultContinuationRoutine != null)
            StopCoroutine(event01ResultContinuationRoutine);

        event01ResultContinuationRoutine = StartCoroutine(CompletePendingEvent01ResultContinuationAfterDelay(delay));
    }

    private IEnumerator CompletePendingEvent01ResultContinuationAfterDelay(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        event01ResultContinuationRoutine = null;
        CompletePendingEvent01ResultContinuation();
    }

    private bool CompletePendingEvent01ResultContinuation()
    {
        string nextEventId = pendingEvent01ResultEventId;
        string resultMessage = pendingEvent01ResultMessage;
        pendingEvent01ResultEventId = string.Empty;
        pendingEvent01ResultMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(nextEventId) ||
            DataManager.Instance == null ||
            DataManager.Instance.EventDatabase == null ||
            !DataManager.Instance.EventDatabase.TryGetEvent(nextEventId, out EventDefinition nextDefinition) ||
            nextDefinition == null)
        {
            return false;
        }

        LoadEventDefinition(nextDefinition, resultMessage);
        return true;
    }

    private void ClearPendingEvent01ResultContinuation()
    {
        if (event01ResultContinuationRoutine != null)
        {
            StopCoroutine(event01ResultContinuationRoutine);
            event01ResultContinuationRoutine = null;
        }

        pendingEvent01ResultEventId = string.Empty;
        pendingEvent01ResultMessage = string.Empty;
    }

    private bool TryQueueEvent02ResultContinuation(
        EventData choice,
        EventChoiceExecutionResult result,
        IReadOnlyList<int> resolvedDiceFaces)
    {
        string nextEventId = EventIdUtility.Normalize(result.NextEventId);
        if (!IsEvent02TitleOnlyTerminal(nextEventId))
            return false;

        pendingEvent02ResultEventId = nextEventId;
        pendingEvent02ResultMessage = result.ResultMessage ?? string.Empty;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        // ?? ??? RewardPanel? ??? ?? ? ?? Title? ?????.
        if (pendingEventRewards.Count > 0 && TryOpenPendingEventRewardPanel(true))
            return true;

        // ?? ??/??? BattleDamageTextPopupUI ?? ? B/D ?? C/E Title? ?????.
        float delay = result.HasVisualAction ? Mathf.Max(0f, event01StatResultDelay) : 0f;
        QueueEvent02ResultContinuation(delay);
        return true;
    }

    private void QueueEvent02ResultContinuation(float delay)
    {
        if (event02ResultContinuationRoutine != null)
            StopCoroutine(event02ResultContinuationRoutine);

        event02ResultContinuationRoutine = StartCoroutine(CompletePendingEvent02ResultContinuationAfterDelay(delay));
    }

    private IEnumerator CompletePendingEvent02ResultContinuationAfterDelay(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        event02ResultContinuationRoutine = null;
        CompletePendingEvent02ResultContinuation();
    }

    private bool CompletePendingEvent02ResultContinuation()
    {
        string nextEventId = pendingEvent02ResultEventId;
        string resultMessage = pendingEvent02ResultMessage;
        pendingEvent02ResultEventId = string.Empty;
        pendingEvent02ResultMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(nextEventId) ||
            DataManager.Instance == null ||
            DataManager.Instance.EventDatabase == null ||
            !DataManager.Instance.EventDatabase.TryGetEvent(nextEventId, out EventDefinition nextDefinition) ||
            nextDefinition == null)
        {
            return false;
        }

        LoadEventDefinition(nextDefinition, resultMessage);
        return true;
    }

    private void ClearPendingEvent02ResultContinuation()
    {
        if (event02ResultContinuationRoutine != null)
        {
            StopCoroutine(event02ResultContinuationRoutine);
            event02ResultContinuationRoutine = null;
        }

        pendingEvent02ResultEventId = string.Empty;
        pendingEvent02ResultMessage = string.Empty;
    }

    private bool TryQueueEvent04ResultContinuation(
        EventData choice,
        EventChoiceExecutionResult result,
        IReadOnlyList<int> resolvedDiceFaces)
    {
        string nextEventId = EventIdUtility.Normalize(result.NextEventId);
        if (!IsEvent04TitleOnlyTerminal(nextEventId))
            return false;

        pendingEvent04ResultEventId = nextEventId;
        pendingEvent04ResultMessage = result.ResultMessage ?? string.Empty;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        // ?? ??/??? RewardPanel? ?? ? A/B/C ?? Title? ?????.
        if (pendingEventRewards.Count > 0 && TryOpenPendingEventRewardPanel(true))
            return true;

        // ??? ??? ??? ?? ??? ?? ? D ?? Title? ?????.
        float delay = resolvedDiceFaces != null ? Mathf.Max(0f, event01StatResultDelay) : 0f;
        QueueEvent04ResultContinuation(delay);
        return true;
    }

    private void QueueEvent04ResultContinuation(float delay)
    {
        if (event04ResultContinuationRoutine != null)
            StopCoroutine(event04ResultContinuationRoutine);

        event04ResultContinuationRoutine = StartCoroutine(CompletePendingEvent04ResultContinuationAfterDelay(delay));
    }

    private IEnumerator CompletePendingEvent04ResultContinuationAfterDelay(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        event04ResultContinuationRoutine = null;
        CompletePendingEvent04ResultContinuation();
    }

    private bool CompletePendingEvent04ResultContinuation()
    {
        string nextEventId = pendingEvent04ResultEventId;
        string resultMessage = pendingEvent04ResultMessage;
        pendingEvent04ResultEventId = string.Empty;
        pendingEvent04ResultMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(nextEventId) ||
            DataManager.Instance == null ||
            DataManager.Instance.EventDatabase == null ||
            !DataManager.Instance.EventDatabase.TryGetEvent(nextEventId, out EventDefinition nextDefinition) ||
            nextDefinition == null)
        {
            return false;
        }

        LoadEventDefinition(nextDefinition, resultMessage);
        StartEvent04ResultTitleFade();
        return true;
    }

    private void StartEvent04ResultTitleFade()
    {
        StopEvent04ResultTitleFade();
        if (isActiveAndEnabled)
            event04ResultTitleFadeRoutine = StartCoroutine(FadeInEvent04ResultTitle());
    }

    private IEnumerator FadeInEvent04ResultTitle()
    {
        EnsureEventTitleCanvasGroup();
        if (eventTitleText == null)
        {
            event04ResultTitleFadeRoutine = null;
            yield break;
        }

        eventTitleText.gameObject.SetActive(true);
        CanvasGroup titleGroup = eventTitleCanvasGroup;
        if (titleGroup == null)
        {
            event04ResultTitleFadeRoutine = null;
            yield break;
        }

        titleGroup.alpha = 0f;
        titleGroup.interactable = false;
        titleGroup.blocksRaycasts = false;

        float duration = Mathf.Max(0.01f, diceUiFadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            titleGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        titleGroup.alpha = 1f;
        titleGroup.interactable = true;
        titleGroup.blocksRaycasts = true;
        event04ResultTitleFadeRoutine = null;
    }

    private void StopEvent04ResultTitleFade()
    {
        if (event04ResultTitleFadeRoutine == null)
            return;

        StopCoroutine(event04ResultTitleFadeRoutine);
        event04ResultTitleFadeRoutine = null;
    }

    private void ClearPendingEvent04ResultContinuation()
    {
        if (event04ResultContinuationRoutine != null)
        {
            StopCoroutine(event04ResultContinuationRoutine);
            event04ResultContinuationRoutine = null;
        }

        pendingEvent04ResultEventId = string.Empty;
        pendingEvent04ResultMessage = string.Empty;
    }

    [Header("Event Stat Popup")]
    [SerializeField, Min(1f)] private float eventStatPopupFontSize = 48f;

    private void TryShowEventStatResultPopup(
        EventData choice,
        EventChoiceExecutionResult result,
        IReadOnlyList<int> resolvedDiceFaces)
    {
        TryShowEvent07StatGainPopup(choice);

        // Event_09 grants a party-wide maximum stat increase, but displays
        // a single world popup over the center character without opening HP HUDs.
        if (choice != null && result.Accepted && result.Succeeded &&
            EventIdUtility.Normalize(choice.EventId) == "Event_09" &&
            SameToken(choice.ResultTarget, "PartyAll") &&
            TryParseSignedValue(choice.ResultValue, out int event09Gain) && event09Gain > 0)
        {
            bool maxHp = SameToken(choice.ResultType, "IncreaseMaxHP");
            bool maxMana = SameToken(choice.ResultType, "IncreaseMaxMana");
            if (maxHp || maxMana)
            {
                Transform center = FindActiveEventAllyPoint(1);
                if (center == null)
                    center = FindEventAllyPoint1();

                Canvas popupCanvas = GetComponentInParent<Canvas>(true);
                if (popupCanvas == null || !popupCanvas.gameObject.activeInHierarchy)
                    popupCanvas = GetComponentInChildren<Canvas>(true);

                if (center != null)
                {
                    if (maxHp)
                        BattleDamageTextPopupUI.ShowEventMaxHealthGain(center, event09Gain, popupCanvas, eventStatPopupFontSize);
                    else
                        BattleDamageTextPopupUI.ShowEventMaxManaGain(center, event09Gain, popupCanvas, eventStatPopupFontSize);
                }
                else
                {
                    Debug.LogWarning("[EventRoomController] Event_09 center popup anchor not found.", this);
                }
            }
        }

        // Shared HP presentation for party-wide and selected-character effects.
        // Do not also emit the legacy dice HP popup for the same effect.
        if (TryPlayEventHpPresentation(choice, result))
            return;

        if (choice == null || resolvedDiceFaces == null || !IsDiceChoice(choice))
            return;

        Transform centerPoint = FindEventAllyPoint1();
        if (centerPoint == null)
            return;

        Canvas eventCanvas = GetComponentInParent<Canvas>(true);
        if (eventCanvas == null || !eventCanvas.gameObject.activeInHierarchy)
            eventCanvas = GetComponentInChildren<Canvas>(true);

        int diceRoll = SumDiceFaces(resolvedDiceFaces);

        if (result.Succeeded)
        {
            if (SameToken(choice.ResultType, "RollTable"))
            {
                string tableId = choice.ResultValue?.Trim();
                if (SameToken(tableId, "RT001"))
                {
                    int amount = diceRoll <= 8 ? 3 : diceRoll <= 15 ? 5 : 10;
                    BattleDamageTextPopupUI.ShowEventHealthRecovery(centerPoint, amount, eventCanvas, eventStatPopupFontSize);
                    return;
                }

                if (SameToken(tableId, "RT002"))
                {
                    int amount = diceRoll <= 8 ? 2 : diceRoll <= 15 ? 4 : 8;
                    BattleDamageTextPopupUI.ShowEventMaxHealthGain(centerPoint, amount, eventCanvas, eventStatPopupFontSize);
                    return;
                }
            }

            if (SameToken(choice.ResultType, "Modify") &&
                (Contains(choice.ResultTarget, "??? ???") || Contains(choice.ResultTarget, "?? ???")) &&
                TryParseSignedValue(choice.ResultValue, out int manaRegenAmount) && manaRegenAmount > 0)
            {
                BattleDamageTextPopupUI.ShowEventManaRegenGain(centerPoint, manaRegenAmount, eventCanvas, eventStatPopupFontSize);
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(choice.FailResult)) return;

        Match healthLossMatch = Regex.Match(
            choice.FailResult,
            @"\uD604\uC7AC\s*\uCCB4\uB825\s*([+-]?\d+)",
            RegexOptions.CultureInvariant);

        if (healthLossMatch.Success &&
            int.TryParse(healthLossMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int healthLoss))
        {
            healthLoss = Mathf.Abs(healthLoss);
            if (healthLoss > 0)
                BattleDamageTextPopupUI.ShowEventHealthLoss(centerPoint, healthLoss, eventCanvas, eventStatPopupFontSize);
        }
    }

    private void TryShowEvent07StatGainPopup(EventData choice)
    {
        if (choice == null || EventIdUtility.Normalize(choice.EventId) != "Event_07")
            return;

        if (!TryParseSignedValue(choice.ResultValue, out int amount) || amount <= 0)
            return;

        Transform centerPoint = FindEventAllyPoint1();
        if (centerPoint == null)
        {
            Debug.LogWarning("[EventRoomController] Event_07 ?? ?? EventAllyPoint1? ?? ?????.", this);
            return;
        }

        Canvas eventCanvas = GetComponentInParent<Canvas>(true);
        if (eventCanvas == null || !eventCanvas.gameObject.activeInHierarchy)
            eventCanvas = GetComponentInChildren<Canvas>(true);

        if (Contains(choice.ResultTarget, "?? ??") || Contains(choice.ResultTarget, "?? ???"))
        {
            BattleDamageTextPopupUI.ShowEventMaxHealthGain(centerPoint, amount, eventCanvas, eventStatPopupFontSize);
            return;
        }

        if (Contains(choice.ResultTarget, "?? ???") || Contains(choice.ResultTarget, "?? ??"))
            BattleDamageTextPopupUI.ShowEventMaxManaGain(centerPoint, amount, eventCanvas, eventStatPopupFontSize);
    }

    private Transform FindActiveEventAllyPoint(int index)
    {
        string pointName = $"EventAllyPoint{index}";
        Transform point = FindChildRecursive(transform, pointName);
        if (point != null && point.gameObject.activeInHierarchy)
            return point;

        Transform[] scenePoints = FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scenePoints.Length; i++)
        {
            Transform candidate = scenePoints[i];
            if (candidate != null && candidate.name == pointName &&
                candidate.gameObject.activeInHierarchy && candidate.gameObject.scene == gameObject.scene)
                return candidate;
        }
        return null;
    }

    private Transform FindEventAllyPoint1()
    {
        Transform point = FindChildRecursive(transform, "EventAllyPoint1");
        if (point != null && point.gameObject.activeInHierarchy)
            return point;

        Transform[] transforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < transforms.Length; i++)
        {
            Transform candidate = transforms[i];
            if (candidate != null &&
                candidate.gameObject.activeInHierarchy &&
                candidate.name == "EventAllyPoint1")
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsCoinChoice(EventData choice) =>
        choice != null && SameToken(choice.ChoiceType, "Coin");

    private bool TryBeginCoinFlipChoice(EventData choice)
    {
        if (coinFlipPresenter == null)
        {
            Debug.LogError("[EventRoomController] Coin Flip Presenter must be assigned in Inspector.", this);
            return false;
        }
        if (!isActiveAndEnabled) return false;
        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        StartCoroutine(ShowCoinFlipChoiceAfterFade(choice));
        return true;
    }

    private IEnumerator ShowCoinFlipChoiceAfterFade(EventData choice)
    {
        yield return FadeOutEventChoiceUiForDice();
        if (choice == null || coinFlipPresenter == null) yield break;
        bool heads = EventNodeRandomState.Heads(EventMap);
        if (SameToken(choice.SuccessCondition, "PlayerChoice"))
        {
            coinFlipPresenter.ShowPrediction(heads, (actualHeads, selectedHeads) =>
            {
                // Close the coin UI before starting world VFX, HUD, and status popups.
                StartCoroutine(CloseCoinPanelThenExecute(choice, actualHeads, selectedHeads));
            });
        }
        else
        {
            coinFlipPresenter.Show(heads, () =>
            {
                StartCoroutine(CloseCoinPanelThenExecute(choice, heads, null));
            });
        }
    }

    private IEnumerator CloseCoinPanelThenExecute(EventData choice, bool actualHeads, bool? selectedHeads)
    {
        // Delay is handled by the coin result itself. No extra wait after closing.
        if (coinFlipPresenter != null && coinFlipPresenter.gameObject.activeInHierarchy)
            yield return coinFlipPresenter.FadeOutAndHide();

        if (!isActiveAndEnabled || choice == null)
            yield break;

        forcedCoinHeads = actualHeads;
        predictedCoinHeads = selectedHeads;
        try
        {
            ExecuteEventChoice(choice);
        }
        finally
        {
            forcedCoinHeads = null;
            predictedCoinHeads = null;
        }
    }

    private bool TryBeginDiceRollChoice(EventData choice)
    {
        EnsureDiceRollPresenter();
        if (diceRollPresenter == null || !isActiveAndEnabled)
            return false;

        if (diceTransitionRoutine != null)
            StopCoroutine(diceTransitionRoutine);

        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        pendingDiceChoice = choice;
        pendingDiceFaces = RollThreeSixSidedDiceFaces();
        diceTransitionRoutine = StartCoroutine(OpenDiceRollPresenterWithTransition(choice));
        return true;
    }

    private IEnumerator OpenDiceRollPresenterWithTransition(EventData choice)
    {
        yield return FadeOutEventChoiceUiForDice();

        if (choice == null || diceRollPresenter == null)
        {
            diceTransitionRoutine = null;
            RestoreEventChoiceUiAfterDice();
            yield break;
        }

        diceRollPresenter.PrepareForInteractiveUse();
        if (!diceRollPresenter.IsReady)
        {
            Debug.LogWarning("[EventRoomController] EventDiceRollPresenter? ??? ??? ?? RollButton ??? ???? ?????.", this);
            diceRollPresenter.HideImmediate();
            diceTransitionRoutine = null;
            RestoreEventChoiceUiAfterDice();
            yield break;
        }

        int[] diceFaces = pendingDiceFaces;
        int diceRoll = SumDiceFaces(diceFaces);
        string detailText = BuildDiceDetailText(choice, diceRoll);
        diceRollPresenter.ShowInteractive(
            diceFaces,
            detailText,
            () =>
            {
                diceTransitionRoutine = null;
                pendingDiceChoice = null;
                pendingDiceFaces = System.Array.Empty<int>();
                ExecuteEventChoice(choice, forcedDiceFaces: diceFaces);
            },
            () => SaveEventResume(ResumePhase.EventDice, choice, default, diceFaces, diceRollResolved: true));

        diceTransitionRoutine = null;
    }

    private IEnumerator FadeOutEventChoiceUiForDice()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        EnsureEventTitleCanvasGroup();

        CanvasGroup scrollGroup = eventChoiceScrollCanvasGroup;
        CanvasGroup gradationGroup = eventChoiceGradationCanvasGroup;
        CanvasGroup titleGroup = eventTitleCanvasGroup;

        if (eventChoiceScrollView != null && !eventChoiceScrollView.gameObject.activeSelf)
            eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null && !eventChoiceGradation.gameObject.activeSelf)
            eventChoiceGradation.gameObject.SetActive(true);
        if (eventTitleText != null && !eventTitleText.gameObject.activeSelf)
            eventTitleText.gameObject.SetActive(true);

        if (scrollGroup != null)
        {
            scrollGroup.interactable = false;
            scrollGroup.blocksRaycasts = false;
        }
        if (gradationGroup != null)
        {
            gradationGroup.interactable = false;
            gradationGroup.blocksRaycasts = false;
        }
        if (titleGroup != null)
        {
            titleGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
        }

        float duration = Mathf.Max(0.01f, diceUiFadeDuration);
        float elapsed = 0f;
        float scrollStart = scrollGroup != null ? scrollGroup.alpha : 1f;
        float gradationStart = gradationGroup != null ? gradationGroup.alpha : 1f;
        float titleStart = titleGroup != null ? titleGroup.alpha : 1f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (scrollGroup != null) scrollGroup.alpha = Mathf.Lerp(scrollStart, 0f, t);
            if (gradationGroup != null) gradationGroup.alpha = Mathf.Lerp(gradationStart, 0f, t);
            if (titleGroup != null) titleGroup.alpha = Mathf.Lerp(titleStart, 0f, t);
            yield return null;
        }

        if (scrollGroup != null) scrollGroup.alpha = 0f;
        if (gradationGroup != null) gradationGroup.alpha = 0f;
        if (titleGroup != null) titleGroup.alpha = 0f;
        if (eventChoiceScrollView != null) eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null) eventChoiceGradation.gameObject.SetActive(false);
        if (eventTitleText != null) eventTitleText.gameObject.SetActive(false);
    }

    private void RestoreEventChoiceUiAfterDice()
    {
        if (!isActiveAndEnabled || !isDataEventActive || isEventResolved)
            return;

        if (diceTransitionRoutine != null)
            StopCoroutine(diceTransitionRoutine);

        diceTransitionRoutine = StartCoroutine(FadeInEventChoiceUiAfterDice());
    }

    private IEnumerator FadeInEventChoiceUiAfterDice()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        EnsureEventTitleCanvasGroup();

        // Update every choice while the scroll view is still hidden.
        BindChoiceSlots(GetCurrentVisibleChoices());

        if (eventChoiceScrollView != null)
            eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(true);
        if (eventTitleText != null)
            eventTitleText.gameObject.SetActive(true);

        CanvasGroup scrollGroup = eventChoiceScrollCanvasGroup;
        CanvasGroup gradationGroup = eventChoiceGradationCanvasGroup;
        CanvasGroup titleGroup = eventTitleCanvasGroup;
        if (scrollGroup != null) scrollGroup.alpha = 0f;
        if (gradationGroup != null) gradationGroup.alpha = 0f;
        if (titleGroup != null) titleGroup.alpha = 0f;

        float duration = Mathf.Max(0.01f, diceUiFadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (scrollGroup != null) scrollGroup.alpha = t;
            if (gradationGroup != null) gradationGroup.alpha = t;
            if (titleGroup != null) titleGroup.alpha = t;
            yield return null;
        }

        if (scrollGroup != null)
        {
            scrollGroup.alpha = 1f;
            scrollGroup.interactable = true;
            scrollGroup.blocksRaycasts = true;
        }
        if (gradationGroup != null)
        {
            gradationGroup.alpha = 1f;
            gradationGroup.interactable = false;
            gradationGroup.blocksRaycasts = false;
        }
        if (titleGroup != null)
        {
            titleGroup.alpha = 1f;
            titleGroup.interactable = true;
            titleGroup.blocksRaycasts = true;
        }

        diceTransitionRoutine = null;
    }

    private void EnsureEventTitleCanvasGroup()
    {
        if (eventTitleText == null)
            return;

        if (eventTitleCanvasGroup == null || eventTitleCanvasGroup.gameObject != eventTitleText.gameObject)
        {
            eventTitleCanvasGroup = eventTitleText.GetComponent<CanvasGroup>();
            if (eventTitleCanvasGroup == null)
                eventTitleCanvasGroup = eventTitleText.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private string BuildDiceDetailText(EventData choice, int diceRoll)
    {
        if (choice == null)
            return string.Empty;

        if (!string.IsNullOrWhiteSpace(choice.SuccessCondition))
            return EventChoiceExecutionService.IsDiceSuccessWithDifficulty(diceRoll, choice.SuccessCondition)
                ? GameLocalization.Get("event.dice.success")
                : GameLocalization.Get("event.dice.failure");

        if (!SameToken(choice.ResultType, "RollTable"))
            return BuildResultSummary(choice);

        string tableId = choice.ResultValue?.Trim();
        if (SameToken(tableId, "RT001"))
        {
            int amount = diceRoll <= 8 ? 3 : diceRoll <= 15 ? 5 : 10;
            return GameLocalization.Format("event.result.hp_recovery_amount", amount);
        }

        if (SameToken(tableId, "RT002"))
        {
            int amount = diceRoll <= 8 ? 2 : diceRoll <= 15 ? 4 : 8;
            return GameLocalization.Format("event.result.max_hp_increase_amount", amount);
        }

        return BuildResultSummary(choice);
    }

    private static int SumDiceFaces(IReadOnlyList<int> diceFaces)
    {
        if (diceFaces == null)
            return 0;

        int total = 0;
        for (int i = 0; i < diceFaces.Count; i++)
            total += Mathf.Clamp(diceFaces[i], 1, 6);
        return total;
    }

    private void StopDiceRollRoutine()
    {
        if (diceRollRoutine == null)
            return;

        StopCoroutine(diceRollRoutine);
        diceRollRoutine = null;
    }

    private void HideDiceRollPresenterImmediate()
    {
        StopDiceRollRoutine();
        HideDiceRollPresenterOnly();
    }

    private void HideDiceRollPresenterOnly()
    {
        diceRollPresenter?.HideImmediate();
    }

    private void BeginEquippedRelicCostSelectionWithTransition(EventData choice)
    {
        if (choice == null || !isActiveAndEnabled)
            return;

        StopEvent04ChoiceTransition();
        SetChoiceSlotsInteractable(false);
        SetNextButtonVisible(false);
        event04ChoiceTransitionRoutine = StartCoroutine(FadeOutEventChoiceUiThenOpenEquippedRelicSelection(choice));
    }

    private IEnumerator FadeOutEventChoiceUiThenOpenEquippedRelicSelection(EventData choice)
    {
        yield return FadeOutEventChoiceUiForDice();

        event04ChoiceTransitionRoutine = null;
        if (choice != null && isActiveAndEnabled)
            BeginEquippedRelicCostSelection(choice);
    }

    private void RestoreEventChoiceUiAfterRelicSelection()
    {
        if (!isActiveAndEnabled || !isDataEventActive || isEventResolved)
            return;

        StopEvent04ChoiceTransition();
        event04ChoiceTransitionRoutine = StartCoroutine(FadeInEventChoiceUiAfterRelicSelection());
    }

    private IEnumerator FadeInEventChoiceUiAfterRelicSelection()
    {
        yield return FadeInEventChoiceUiAfterDice();
        event04ChoiceTransitionRoutine = null;
    }

    private void BeginEquippedRelicCostSelection(EventData choice)
    {
        RefreshEquippedRelicCostOptions();

        if (equippedRelicCostOptions.Count == 0)
        {
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.relic.none_equipped");

            ClearEquippedRelicCostSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            RestoreEventChoiceUiAfterRelicSelection();
            return;
        }

        EnsureEquippedRelicSelectionPanel();
        if (equippedRelicSelectionPanel == null)
        {
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.relic.selection_panel_unavailable");

            ClearEquippedRelicCostSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            RestoreEventChoiceUiAfterRelicSelection();
            return;
        }

        pendingEquippedRelicCostChoice = choice;
        isSelectingEquippedRelicCost = true;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        if (eventResultText != null)
            eventResultText.text = GameLocalization.Get("event.relic.select_remove");

        bool openedSelectionPanel = equippedRelicSelectionPanel.Open(
            equippedRelicCostOptions,
            CreateEquippedRelicSelectionEntry,
            OnEquippedRelicCostSelected,
            CancelEquippedRelicCostSelection);
        if (!openedSelectionPanel)
        {
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.relic.selection_panel_invalid");

            ClearEquippedRelicCostSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition));
            RestoreEventChoiceUiAfterRelicSelection();
        }
    }

    private void CancelEquippedRelicCostSelection()
    {
        ClearEquippedRelicCostSelection();
        BindChoiceSlots(GetCurrentVisibleChoices());
        SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition));

        if (eventResultText != null)
            eventResultText.text = string.Empty;

        RestoreEventChoiceUiAfterRelicSelection();
    }

    private bool OnEquippedRelicCostSelected(EventChoiceEquippedRelicCost cost)
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return false;

        if (!isSelectingEquippedRelicCost || pendingEquippedRelicCostChoice == null)
            return false;

        ExecuteEventChoice(pendingEquippedRelicCostChoice, cost);
        return true;
    }

    private void RefreshEquippedRelicCostOptions()
    {
        equippedRelicCostOptions.Clear();

        foreach (CharacterRuntimeData character in EnumeratePartyCharacters())
        {
            if (character == null || string.IsNullOrWhiteSpace(character.CharacterId))
                continue;

            RelicEquipService.EnsureRelicSlots(character);

            for (int slotIndex = 0; slotIndex < character.EquippedRelicIds.Length; slotIndex++)
            {
                // ??? ??? ?? ?? ?? ??? ????.
                if (slotIndex == ActiveRelicRuntimeUtility.ActiveRelicSlotIndex)
                    continue;

                string relicId = character.EquippedRelicIds[slotIndex]?.Trim();
                if (string.IsNullOrWhiteSpace(relicId))
                    continue;

                equippedRelicCostOptions.Add(new EventChoiceEquippedRelicCost(
                    character.CharacterId,
                    slotIndex,
                    relicId));
            }
        }
    }

    private void ClearEquippedRelicCostSelection()
    {
        isSelectingEquippedRelicCost = false;
        pendingEquippedRelicCostChoice = null;
        equippedRelicCostOptions.Clear();

        if (equippedRelicSelectionPanel != null)
            equippedRelicSelectionPanel.Close();
    }

    private EventEquippedRelicSelectionPanelEntry CreateEquippedRelicSelectionEntry(
        EventChoiceEquippedRelicCost cost)
    {
        return new EventEquippedRelicSelectionPanelEntry(
            cost,
            GetCharacterDisplayName(cost.CharacterId),
            GetRelicSlotDisplayName(cost.RelicSlotIndex),
            GetRelicDisplayName(cost.RelicId),
            GetRelicSprite(cost.RelicId));
    }

    private void BeginSkillAwakenSelection(EventData choice)
    {
        RefreshSkillAwakenOptions();

        if (skillAwakenOptions.Count == 0)
        {
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.memory.none_upgradable");

            ClearSkillAwakenSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            return;
        }

        EnsureSkillAwakenSelectionPanel();
        if (skillAwakenSelectionPanel == null)
        {
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.memory.selection_panel_missing");

            ClearSkillAwakenSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            return;
        }

        pendingSkillAwakenChoice = choice;
        isSelectingSkillAwaken = true;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        if (eventResultText != null)
            eventResultText.text = GameLocalization.Get("event.memory.select_upgrade");

        if (skillAwakenTransitionRoutine != null)
            StopCoroutine(skillAwakenTransitionRoutine);

        skillAwakenTransitionRoutine = StartCoroutine(OpenSkillAwakenPanelWithTransition());
    }


    private IEnumerator OpenSkillAwakenPanelWithTransition()
    {
        yield return FadeOutEventChoiceScrollForSkillAwaken();

        if (!isSelectingSkillAwaken || pendingSkillAwakenChoice == null || skillAwakenSelectionPanel == null)
        {
            skillAwakenTransitionRoutine = null;
            yield break;
        }

        // ?? ?? ?? ??? ??? ???? ?? ??? ??? ????.
        SetEventTitleVisible(false);

        bool openedSelectionPanel = skillAwakenSelectionPanel.Open(
            skillAwakenOptions,
            OnSkillAwakenSelected,
            CancelSkillAwakenSelection,
            OnSkillAwakenPanelClosed);

        if (!openedSelectionPanel)
        {
            SetEventTitleVisible(true);
            if (eventResultText != null)
                eventResultText.text = GameLocalization.Get("event.memory.selection_panel_invalid");

            ClearSkillAwakenSelection();
            BindChoiceSlots(GetCurrentVisibleChoices());
            SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition));
            RestoreEventChoiceScrollAfterSkillAwaken();
        }

        skillAwakenTransitionRoutine = null;
    }

    private IEnumerator FadeOutEventChoiceScrollForSkillAwaken()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();

        if (eventChoiceScrollView == null || eventChoiceScrollCanvasGroup == null)
            yield break;

        if (!eventChoiceScrollView.gameObject.activeSelf)
            eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null && !eventChoiceGradation.gameObject.activeSelf)
            eventChoiceGradation.gameObject.SetActive(true);

        eventChoiceScrollCanvasGroup.interactable = false;
        eventChoiceScrollCanvasGroup.blocksRaycasts = false;

        float scrollStart = eventChoiceScrollCanvasGroup.alpha;
        float gradationStart = eventChoiceGradationCanvasGroup != null ? eventChoiceGradationCanvasGroup.alpha : 0f;
        yield return FadeEventChoiceScrollAndGradation(
            scrollStart, 0f,
            gradationStart, 0f,
            skillAwakenScrollFadeDuration);

        eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(false);
    }

    private void OnSkillAwakenPanelClosed()
    {
        if (hasPendingSkillAwakenResult)
        {
            // ??/?? ?? ??? ??? ?? ???? ??? ??? ??? ?? ??? ?????.
            StartPendingSkillAwakenResult();
            return;
        }

        // ?? ?? ? ?? ?? ?? ??? ?? ???? ?? ??? ??? ?? ?????.
        SetEventTitleVisible(true);
        RestoreEventChoiceScrollAfterSkillAwaken();
    }

    private void SetEventTitleVisible(bool visible)
    {
        if (!visible)
        {
            if (eventTitleText != null)
                eventTitleText.gameObject.SetActive(false);
            return;
        }

        ShowEventTitleImmediate();
    }

    private void ShowEventTitleImmediate()
    {
        if (eventTitleText == null)
            return;

        eventTitleText.gameObject.SetActive(true);
        EnsureEventTitleCanvasGroup();
        if (eventTitleCanvasGroup != null)
        {
            eventTitleCanvasGroup.alpha = 1f;
            eventTitleCanvasGroup.interactable = true;
            eventTitleCanvasGroup.blocksRaycasts = true;
        }
    }

    private void StartPendingSkillAwakenResult()
    {
        if (!hasPendingSkillAwakenResult || !isActiveAndEnabled)
            return;

        if (skillAwakenResultRoutine != null)
        {
            StopCoroutine(skillAwakenResultRoutine);
            skillAwakenResultRoutine = null;
        }

        skillAwakenResultRoutine = StartCoroutine(PlayPendingSkillAwakenResultRoutine());
    }

    private IEnumerator PlayPendingSkillAwakenResultRoutine()
    {
        EventData choice = pendingSkillAwakenResultChoice;
        EventChoiceExecutionResult result = pendingSkillAwakenExecutionResult;
        EventChoiceSkillAwakenTarget target = pendingSkillAwakenResultTarget;

        if (skillAwakenSelectionPanel != null)
            yield return skillAwakenSelectionPanel.PlayResultSkill(target, result.Succeeded);

        hasPendingSkillAwakenResult = false;
        pendingSkillAwakenResultChoice = null;
        pendingSkillAwakenExecutionResult = default;
        pendingSkillAwakenResultTarget = default;
        skillAwakenResultRoutine = null;

        ContinueAfterExecutedChoice(choice, result);

        if (!isEventResolved && isDataEventActive)
            RestoreEventChoiceScrollAfterSkillAwaken();
    }

    private void StopSkillAwakenResultRoutine()
    {
        if (skillAwakenResultRoutine != null)
        {
            StopCoroutine(skillAwakenResultRoutine);
            skillAwakenResultRoutine = null;
        }

        hasPendingSkillAwakenResult = false;
        pendingSkillAwakenResultChoice = null;
        pendingSkillAwakenExecutionResult = default;
        pendingSkillAwakenResultTarget = default;
    }

    private void RestoreEventChoiceScrollAfterSkillAwaken()
    {
        if (!isActiveAndEnabled || !isDataEventActive || isEventResolved)
            return;

        if (skillAwakenTransitionRoutine != null)
            StopCoroutine(skillAwakenTransitionRoutine);

        skillAwakenTransitionRoutine = StartCoroutine(FadeInEventChoiceScrollAfterSkillAwaken());
    }

    private IEnumerator FadeInEventChoiceScrollAfterSkillAwaken()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();

        if (eventChoiceScrollView == null || eventChoiceScrollCanvasGroup == null)
        {
            skillAwakenTransitionRoutine = null;
            yield break;
        }

        eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(true);

        eventChoiceScrollCanvasGroup.alpha = 0f;
        eventChoiceScrollCanvasGroup.interactable = false;
        eventChoiceScrollCanvasGroup.blocksRaycasts = false;
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = 0f;

        yield return FadeEventChoiceScrollAndGradation(
            0f, 1f,
            0f, 1f,
            skillAwakenScrollFadeDuration);

        eventChoiceScrollCanvasGroup.interactable = true;
        eventChoiceScrollCanvasGroup.blocksRaycasts = true;
        skillAwakenTransitionRoutine = null;
    }

    private void EnsureEventChoiceScrollCanvasGroup()
    {
        EnsureEventChoiceScrollViewReference();
        if (eventChoiceScrollView == null)
            return;

        if (eventChoiceScrollCanvasGroup == null || eventChoiceScrollCanvasGroup.gameObject != eventChoiceScrollView.gameObject)
        {
            eventChoiceScrollCanvasGroup = eventChoiceScrollView.GetComponent<CanvasGroup>();
            if (eventChoiceScrollCanvasGroup == null)
                eventChoiceScrollCanvasGroup = eventChoiceScrollView.gameObject.AddComponent<CanvasGroup>();
        }
    }

    private void EnsureEventChoiceGradationCanvasGroup()
    {
        EnsureEventChoiceGradationReference();
        if (eventChoiceGradation == null)
            return;

        if (eventChoiceGradationCanvasGroup == null || eventChoiceGradationCanvasGroup.gameObject != eventChoiceGradation.gameObject)
        {
            eventChoiceGradationCanvasGroup = eventChoiceGradation.GetComponent<CanvasGroup>();
            if (eventChoiceGradationCanvasGroup == null)
                eventChoiceGradationCanvasGroup = eventChoiceGradation.gameObject.AddComponent<CanvasGroup>();
        }

        eventChoiceGradationCanvasGroup.interactable = false;
        eventChoiceGradationCanvasGroup.blocksRaycasts = false;
    }

    private IEnumerator FadeEventChoiceScrollAndGradation(
        float scrollFrom, float scrollTo,
        float gradationFrom, float gradationTo,
        float duration)
    {
        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;

        if (eventChoiceScrollCanvasGroup != null)
            eventChoiceScrollCanvasGroup.alpha = scrollFrom;
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = gradationFrom;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));

            if (eventChoiceScrollCanvasGroup != null)
                eventChoiceScrollCanvasGroup.alpha = Mathf.Lerp(scrollFrom, scrollTo, t);
            if (eventChoiceGradationCanvasGroup != null)
                eventChoiceGradationCanvasGroup.alpha = Mathf.Lerp(gradationFrom, gradationTo, t);

            yield return null;
        }

        if (eventChoiceScrollCanvasGroup != null)
            eventChoiceScrollCanvasGroup.alpha = scrollTo;
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = gradationTo;
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null)
            yield break;

        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        group.alpha = from;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        group.alpha = to;
    }

    private void CancelSkillAwakenSelection()
    {
        ClearSkillAwakenSelection();
        BindChoiceSlots(GetCurrentVisibleChoices());
        SetNextButtonVisible(EventRoomRewardFlowUtility.CanSkipUnresolvedEvent(currentEventDefinition));

        if (eventResultText != null)
            eventResultText.text = string.Empty;
    }

    private bool OnSkillAwakenSelected(EventChoiceSkillAwakenTarget target)
    {
        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return false;

        if (!isSelectingSkillAwaken || pendingSkillAwakenChoice == null)
            return false;

        ExecuteEventChoice(
            pendingSkillAwakenChoice,
            default,
            target);
        return true;
    }

    private void RefreshSkillAwakenOptions()
    {
        skillAwakenOptions.Clear();

        foreach (CharacterRuntimeData character in EnumeratePartyCharacters())
        {
            if (character == null || string.IsNullOrWhiteSpace(character.CharacterId))
                continue;

            SkillInventoryEquipService.EnsureEquippedSkillArray(character);
            AddSkillAwakenOption(
                character,
                EventChoiceSkillSlotKind.Passive,
                -1,
                character.PassiveSkillId);
            AddSkillAwakenOption(
                character,
                EventChoiceSkillSlotKind.Unique,
                0,
                character.UniqueSkillId);
            AddSkillAwakenOption(
                character,
                EventChoiceSkillSlotKind.Ability,
                1,
                character.AbilitySkillId);

            if (character.EquippedSkillIds == null)
                continue;

            for (int slotIndex = 2; slotIndex < character.EquippedSkillIds.Length; slotIndex++)
            {
                AddSkillAwakenOption(
                    character,
                    EventChoiceSkillSlotKind.Equipped,
                    slotIndex,
                    character.EquippedSkillIds[slotIndex]);
            }
        }
    }

    private void AddSkillAwakenOption(
        CharacterRuntimeData character,
        EventChoiceSkillSlotKind slotKind,
        int slotIndex,
        string skillId)
    {
        if (character == null || string.IsNullOrWhiteSpace(character.CharacterId) || string.IsNullOrWhiteSpace(skillId))
            return;

        if (!TryGetUpgradeableSkill(skillId, out string normalizedSkillId, out string upgradeSkillId))
            return;

        EventChoiceSkillAwakenTarget target = new(
            character.CharacterId,
            slotKind,
            slotIndex,
            normalizedSkillId,
            upgradeSkillId);
        DataManager.Instance.SkillDatabase.TryGet(normalizedSkillId, out SkillMasterData currentSkill);

        skillAwakenOptions.Add(new EventSkillAwakenSelectionPanelEntry(
            target,
            GetCharacterDisplayName(character.CharacterId),
            GetSkillSlotDisplayName(slotKind, slotIndex),
            GetSkillDisplayName(normalizedSkillId),
            GetSkillDisplayName(upgradeSkillId),
            GetSkillSprite(normalizedSkillId, currentSkill)));
    }

    private void ClearSkillAwakenSelection()
    {
        isSelectingSkillAwaken = false;
        pendingSkillAwakenChoice = null;
        skillAwakenOptions.Clear();

        if (skillAwakenSelectionPanel != null)
            skillAwakenSelectionPanel.Close();
    }

    private bool HasAnyUpgradeableEquippedSkill()
    {
        foreach (CharacterRuntimeData character in EnumeratePartyCharacters())
        {
            if (character == null)
                continue;

            SkillInventoryEquipService.EnsureEquippedSkillArray(character);

            if (TryGetUpgradeableSkill(character.PassiveSkillId, out _, out _) ||
                TryGetUpgradeableSkill(character.UniqueSkillId, out _, out _) ||
                TryGetUpgradeableSkill(character.AbilitySkillId, out _, out _))
            {
                return true;
            }

            if (character.EquippedSkillIds == null)
                continue;

            for (int slotIndex = 2; slotIndex < character.EquippedSkillIds.Length; slotIndex++)
            {
                if (TryGetUpgradeableSkill(character.EquippedSkillIds[slotIndex], out _, out _))
                    return true;
            }
        }

        return false;
    }

    private bool TryUpgradeSelectedSkill(
        EventChoiceSkillAwakenTarget target,
        out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!target.IsValid)
        {
            resultMessage = GameLocalization.Get("event.memory.select_upgrade_required");
            return false;
        }

        CharacterRuntimeStore characterStore = DataManager.Instance?.CharacterRuntimeStore;
        if (characterStore == null ||
            !characterStore.TryGet(target.CharacterId, out CharacterRuntimeData character) ||
            character == null)
        {
            resultMessage = "??? ???? ?? ? ????.";
            return false;
        }

        SkillInventoryEquipService.EnsureEquippedSkillArray(character);

        if (!TryReadSkillFromAwakenTarget(character, target, out string currentSkillId) ||
            !string.Equals(currentSkillId?.Trim(), target.SkillId, System.StringComparison.Ordinal))
        {
            resultMessage = "??? ?? ?? ??? ???????.";
            return false;
        }

        if (!TryGetUpgradeableSkill(currentSkillId, out _, out string upgradeSkillId) ||
            !string.Equals(upgradeSkillId, target.UpgradeSkillId, System.StringComparison.Ordinal))
        {
            resultMessage = "??? ??? ??? ? ????.";
            return false;
        }

        if (!TryApplySelectedSkillUpgrade(character, target, upgradeSkillId))
        {
            resultMessage = "??? ??? ???? ?????.";
            return false;
        }

        characterStore.AddOrUpdate(character);
        EquippedSkillPanelUI.RefreshAll();
        SkillInventoryPanelUI.RefreshAll();

        resultMessage = $"?? ??: {GetSkillDisplayName(upgradeSkillId)}";
        return true;
    }


    private bool TryRemoveFailedSelectedSkill(
        EventChoiceSkillAwakenTarget target,
        out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!target.IsValid)
        {
            resultMessage = "???? ??? ?? ?????.";
            return false;
        }

        CharacterRuntimeStore characterStore = DataManager.Instance?.CharacterRuntimeStore;
        if (characterStore == null ||
            !characterStore.TryGet(target.CharacterId, out CharacterRuntimeData character) ||
            character == null)
        {
            resultMessage = "??? ???? ?? ? ????.";
            return false;
        }

        SkillInventoryEquipService.EnsureEquippedSkillArray(character);
        if (!TryRemoveCurrentSkill(character, target))
        {
            resultMessage = GameLocalization.Get("event.memory.remove_failed");
            return false;
        }

        characterStore.AddOrUpdate(character);
        EquippedSkillPanelUI.RefreshAll();
        SkillInventoryPanelUI.RefreshAll();
        resultMessage = $"??? ??? ??????: {GetSkillDisplayName(target.SkillId)}";
        return true;
    }

    private static bool TryRemoveCurrentSkill(
        CharacterRuntimeData character,
        EventChoiceSkillAwakenTarget target)
    {
        if (character == null || !target.IsValid)
            return false;

        switch (target.SlotKind)
        {
            case EventChoiceSkillSlotKind.Passive:
                if (!IsSameId(character.PassiveSkillId, target.SkillId))
                    return false;

                character.PassiveSkillId = string.Empty;
                return true;

            case EventChoiceSkillSlotKind.Unique:
                return ClearCurrentSpecialSkill(
                    character,
                    target.SkillId,
                    ref character.UniqueSkillId,
                    0);

            case EventChoiceSkillSlotKind.Ability:
                return ClearCurrentSpecialSkill(
                    character,
                    target.SkillId,
                    ref character.AbilitySkillId,
                    1);

            case EventChoiceSkillSlotKind.Equipped:
                if (character.EquippedSkillIds == null ||
                    target.SlotIndex < 0 ||
                    target.SlotIndex >= character.EquippedSkillIds.Length ||
                    !IsSameId(character.EquippedSkillIds[target.SlotIndex], target.SkillId))
                {
                    return false;
                }

                character.EquippedSkillIds[target.SlotIndex] = string.Empty;
                return true;

            default:
                return false;
        }
    }

    private static bool ClearCurrentSpecialSkill(
        CharacterRuntimeData character,
        string skillId,
        ref string specialSkillId,
        int mirroredSlotIndex)
    {
        bool removed = false;

        if (IsSameId(specialSkillId, skillId))
        {
            specialSkillId = string.Empty;
            removed = true;
        }

        if (character.EquippedSkillIds != null &&
            mirroredSlotIndex >= 0 &&
            mirroredSlotIndex < character.EquippedSkillIds.Length &&
            IsSameId(character.EquippedSkillIds[mirroredSlotIndex], skillId))
        {
            character.EquippedSkillIds[mirroredSlotIndex] = string.Empty;
            removed = true;
        }

        return removed;
    }

    private bool TryRollbackAwakenedSkills(
        IReadOnlyList<EventChoiceSkillAwakenTarget> targets,
        out string resultMessage)
    {
        resultMessage = string.Empty;

        if (targets == null || targets.Count == 0)
            return true;

        CharacterRuntimeStore characterStore = DataManager.Instance?.CharacterRuntimeStore;
        if (characterStore == null)
        {
            resultMessage = GameLocalization.Get("event.memory.remove_acquired_failed");
            return false;
        }

        int removedCount = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            EventChoiceSkillAwakenTarget target = targets[i];
            if (!target.IsValid ||
                !characterStore.TryGet(target.CharacterId, out CharacterRuntimeData character) ||
                character == null)
            {
                continue;
            }

            SkillInventoryEquipService.EnsureEquippedSkillArray(character);
            if (!TryRemoveAwakenedSkill(character, target))
                continue;

            removedCount++;
            characterStore.AddOrUpdate(character);
        }

        if (removedCount > 0)
        {
            EquippedSkillPanelUI.RefreshAll();
            SkillInventoryPanelUI.RefreshAll();
            resultMessage = $"?? ???? ?? ?? {removedCount}?? ?????.";
        }

        return true;
    }

    private static bool TryRemoveAwakenedSkill(
        CharacterRuntimeData character,
        EventChoiceSkillAwakenTarget target)
    {
        if (character == null || !target.IsValid)
            return false;

        switch (target.SlotKind)
        {
            case EventChoiceSkillSlotKind.Passive:
                if (!IsSameId(character.PassiveSkillId, target.UpgradeSkillId))
                    return false;

                character.PassiveSkillId = string.Empty;
                return true;

            case EventChoiceSkillSlotKind.Unique:
                return ClearSpecialAwakenedSkill(
                    character,
                    target,
                    ref character.UniqueSkillId,
                    0);

            case EventChoiceSkillSlotKind.Ability:
                return ClearSpecialAwakenedSkill(
                    character,
                    target,
                    ref character.AbilitySkillId,
                    1);

            case EventChoiceSkillSlotKind.Equipped:
                if (character.EquippedSkillIds == null ||
                    target.SlotIndex < 0 ||
                    target.SlotIndex >= character.EquippedSkillIds.Length ||
                    !IsSameId(character.EquippedSkillIds[target.SlotIndex], target.UpgradeSkillId))
                {
                    return false;
                }

                character.EquippedSkillIds[target.SlotIndex] = string.Empty;
                return true;

            default:
                return false;
        }
    }

    private static bool ClearSpecialAwakenedSkill(
        CharacterRuntimeData character,
        EventChoiceSkillAwakenTarget target,
        ref string specialSkillId,
        int mirroredSlotIndex)
    {
        bool removed = false;

        if (IsSameId(specialSkillId, target.UpgradeSkillId))
        {
            specialSkillId = string.Empty;
            removed = true;
        }

        if (character.EquippedSkillIds != null &&
            mirroredSlotIndex >= 0 &&
            mirroredSlotIndex < character.EquippedSkillIds.Length &&
            IsSameId(character.EquippedSkillIds[mirroredSlotIndex], target.UpgradeSkillId))
        {
            character.EquippedSkillIds[mirroredSlotIndex] = string.Empty;
            removed = true;
        }

        return removed;
    }

    private bool TryApplySelectedSkillUpgrade(
        CharacterRuntimeData character,
        EventChoiceSkillAwakenTarget target,
        string upgradeSkillId)
    {
        switch (target.SlotKind)
        {
            case EventChoiceSkillSlotKind.Passive:
                if (!IsSameId(character.PassiveSkillId, target.SkillId))
                    return false;

                character.PassiveSkillId = upgradeSkillId;
                return true;

            case EventChoiceSkillSlotKind.Unique:
                if (!IsSameId(character.UniqueSkillId, target.SkillId))
                    return false;

                character.UniqueSkillId = upgradeSkillId;
                ReplaceMirroredEquippedSkill(character, 0, target.SkillId, upgradeSkillId);
                return true;

            case EventChoiceSkillSlotKind.Ability:
                if (!IsSameId(character.AbilitySkillId, target.SkillId))
                    return false;

                character.AbilitySkillId = upgradeSkillId;
                ReplaceMirroredEquippedSkill(character, 1, target.SkillId, upgradeSkillId);
                return true;

            case EventChoiceSkillSlotKind.Equipped:
                if (character.EquippedSkillIds == null ||
                    target.SlotIndex < 0 ||
                    target.SlotIndex >= character.EquippedSkillIds.Length ||
                    !IsSameId(character.EquippedSkillIds[target.SlotIndex], target.SkillId))
                {
                    return false;
                }

                character.EquippedSkillIds[target.SlotIndex] = upgradeSkillId;
                return true;

            default:
                return false;
        }
    }

    private static void ReplaceMirroredEquippedSkill(
        CharacterRuntimeData character,
        int slotIndex,
        string currentSkillId,
        string upgradeSkillId)
    {
        if (character?.EquippedSkillIds == null ||
            slotIndex < 0 ||
            slotIndex >= character.EquippedSkillIds.Length ||
            !IsSameId(character.EquippedSkillIds[slotIndex], currentSkillId))
        {
            return;
        }

        character.EquippedSkillIds[slotIndex] = upgradeSkillId;
    }

    private static bool TryReadSkillFromAwakenTarget(
        CharacterRuntimeData character,
        EventChoiceSkillAwakenTarget target,
        out string skillId)
    {
        skillId = string.Empty;

        if (character == null)
            return false;

        switch (target.SlotKind)
        {
            case EventChoiceSkillSlotKind.Passive:
                skillId = character.PassiveSkillId;
                return true;

            case EventChoiceSkillSlotKind.Unique:
                skillId = character.UniqueSkillId;
                return true;

            case EventChoiceSkillSlotKind.Ability:
                skillId = character.AbilitySkillId;
                return true;

            case EventChoiceSkillSlotKind.Equipped:
                if (character.EquippedSkillIds == null ||
                    target.SlotIndex < 0 ||
                    target.SlotIndex >= character.EquippedSkillIds.Length)
                {
                    return false;
                }

                skillId = character.EquippedSkillIds[target.SlotIndex];
                return true;

            default:
                return false;
        }
    }

    private bool TryGetUpgradeableSkill(
        string skillId,
        out string normalizedSkillId,
        out string upgradeSkillId)
    {
        normalizedSkillId = string.IsNullOrWhiteSpace(skillId) ? string.Empty : skillId.Trim();
        upgradeSkillId = string.Empty;

        if (string.IsNullOrWhiteSpace(normalizedSkillId) ||
            SkillRarityUtility.IsUpgradeSkillVariant(normalizedSkillId) ||
            DataManager.Instance == null ||
            DataManager.Instance.SkillDatabase == null ||
            !DataManager.Instance.SkillDatabase.TryGet(normalizedSkillId, out SkillMasterData skill) ||
            !SkillRarityUtility.CanUpgrade(skill) ||
            !SkillRarityUtility.TryGetPairedVariantId(normalizedSkillId, out upgradeSkillId) ||
            string.IsNullOrWhiteSpace(upgradeSkillId) ||
            !DataManager.Instance.SkillDatabase.TryGet(upgradeSkillId, out _))
        {
            normalizedSkillId = string.Empty;
            upgradeSkillId = string.Empty;
            return false;
        }

        upgradeSkillId = upgradeSkillId.Trim();
        return true;
    }

    private IReadOnlyList<EventData> GetCurrentVisibleChoices()
    {
        if (currentEventDefinition == null)
            return null;

        // Event rows are authoritative. Older Event_02 and Event_05 special-case
        // choice injection is incompatible with the current GameData event layout.
        return EventChoiceSequenceUtility.MergeChoices(
            currentEventDefinition.Choices, persistentEventChoices);
    }

    private static EventData FindChoiceByOrder(IReadOnlyList<EventData> choices, int choiceOrder)
    {
        if (choices == null)
            return null;

        for (int i = 0; i < choices.Count; i++)
        {
            EventData choice = choices[i];
            if (choice != null && choice.ChoiceOrder == choiceOrder)
                return choice;
        }

        return null;
    }

    private string GetCharacterDisplayName(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return GameLocalization.Get("common.character");

        string normalizedId = characterId.Trim();
        if (DataManager.Instance?.CharacterDatabase != null &&
            DataManager.Instance.CharacterDatabase.TryGet(normalizedId, out CharacterMasterData character) &&
            character != null)
        {
            string displayName = GameDataLocalization.CharacterName(character);
            if (!string.IsNullOrWhiteSpace(displayName))
                return displayName;
        }

        return normalizedId;
    }

    private string GetRelicDisplayName(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId))
            return GameLocalization.Get("common.relic");

        string normalizedId = relicId.Trim();
        if (DataManager.Instance?.RelicDatabase != null &&
            DataManager.Instance.RelicDatabase.TryGet(normalizedId, out RelicData relic) &&
            relic != null)
        {
            string displayName = GameDataLocalization.RelicName(relic);
            if (!string.IsNullOrWhiteSpace(displayName))
                return displayName;
        }

        return normalizedId;
    }

    private string GetSkillDisplayName(string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId))
            return GameLocalization.Get("common.memory");

        string normalizedId = skillId.Trim();
        if (DataManager.Instance?.SkillDatabase != null &&
            DataManager.Instance.SkillDatabase.TryGet(normalizedId, out SkillMasterData skill) &&
            skill != null)
        {
            string displayName = GameDataLocalization.SkillName(skill);
            if (!string.IsNullOrWhiteSpace(displayName))
                return displayName;
        }

        return normalizedId;
    }

    private static string GetRelicSlotDisplayName(int slotIndex)
    {
        return slotIndex == ActiveRelicRuntimeUtility.ActiveRelicSlotIndex
            ? "??? ?? ??"
            : $"?? ?? {slotIndex + 1}";
    }

    private static string GetSkillSlotDisplayName(EventChoiceSkillSlotKind slotKind, int slotIndex)
    {
        return slotKind switch
        {
            EventChoiceSkillSlotKind.Passive => "?? ??",
            EventChoiceSkillSlotKind.Unique => "?? ??",
            EventChoiceSkillSlotKind.Ability => "?? ??",
            EventChoiceSkillSlotKind.Equipped => $"?? ?? {slotIndex + 1}",
            _ => "?? ??"
        };
    }

    private static string GetSkillTypeRewardDisplayName(SkillType skillType)
    {
        return skillType switch
        {
            SkillType.Attack => "??",
            SkillType.Buff => "??",
            SkillType.Debuff => "???",
            _ => GameLocalization.Get("common.memory")
        };
    }

    private void PlayVisualAction(EventChoiceExecutionResult result)
    {
        if (!result.HasVisualAction)
            return;

        PlayVisualActionById(result.VisualObjectId, result.VisualActionId);
    }

    private void PlayVisualActionById(string visualObjectId, string visualActionId)
    {
        visualObjectId = NormalizeVisualId(visualObjectId);
        visualActionId = NormalizeVisualId(visualActionId);
        if (string.IsNullOrEmpty(visualObjectId) || string.IsNullOrEmpty(visualActionId))
            return;

        lastEventVisualObjectId = visualObjectId;
        lastEventVisualActionId = visualActionId;
        lastEventVisualTime = Time.time;

        BattleSceneController sceneController =
            Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
        if (sceneController != null)
        {
            if (!sceneController.TryPlaySharedMapVisualAction(visualObjectId, visualActionId))
            {
                Debug.LogWarning(
                    $"[EventRoomController] Visual action not found: {visualObjectId}/{visualActionId}",
                    this);
            }

            return;
        }

        MapVisualController visualController = GetComponent<MapVisualController>();
        if (visualController == null)
            visualController = GetComponentInParent<MapVisualController>();
        if (visualController == null)
            visualController = GetComponentInChildren<MapVisualController>(true);

        if (visualController == null)
        {
            Debug.LogWarning(
                $"[EventRoomController] MapVisualController not found for visual action: {visualObjectId}/{visualActionId}",
                this);
            return;
        }

        if (!visualController.TryPlayAction(visualObjectId, visualActionId))
        {
            Debug.LogWarning(
                $"[EventRoomController] Visual action not found: {visualObjectId}/{visualActionId}",
                this);
        }
    }

    private void ReverseVisualActionById(string visualObjectId, string visualActionId)
    {
        visualObjectId = NormalizeVisualId(visualObjectId);
        visualActionId = NormalizeVisualId(visualActionId);
        if (string.IsNullOrEmpty(visualObjectId) || string.IsNullOrEmpty(visualActionId))
            return;

        BattleSceneController sceneController =
            Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
        if (sceneController != null)
        {
            if (!sceneController.TryReverseSharedMapVisualAction(visualObjectId, visualActionId))
            {
                Debug.LogWarning(
                    $"[EventRoomController] Visual action could not be reversed: {visualObjectId}/{visualActionId}",
                    this);
            }

            return;
        }

        MapVisualController visualController = GetComponent<MapVisualController>();
        if (visualController == null)
            visualController = GetComponentInParent<MapVisualController>();
        if (visualController == null)
            visualController = GetComponentInChildren<MapVisualController>(true);

        if (visualController == null || !visualController.TryReverseAction(visualObjectId, visualActionId))
        {
            Debug.LogWarning(
                $"[EventRoomController] Visual action could not be reversed: {visualObjectId}/{visualActionId}",
                this);
        }
    }

    private string ResolveChoice(EventData choice, out string nextEventId)
    {
        nextEventId = string.Empty;

        int diceRoll = 0;
        bool success = true;
        List<string> messages = new();

        if (SameToken(choice.ChoiceType, "Dice"))
        {
            diceRoll = RollThreeSixSidedDice();
            messages.Add($"??? ??: {diceRoll}");

            if (!string.IsNullOrWhiteSpace(choice.SuccessCondition))
                success = EventChoiceExecutionService.IsDiceSuccessWithDifficulty(diceRoll, choice.SuccessCondition);
        }
        else if (SameToken(choice.ChoiceType, "Chance"))
        {
            success = RollChance(choice.SuccessRate);
            messages.Add(success
                ? GameLocalization.Get("event.dice.judgement_success")
                : GameLocalization.Get("event.dice.judgement_failure"));
        }

        if (!success)
        {
            string failure = ApplyFailureResult(choice.FailResult);
            if (!string.IsNullOrWhiteSpace(failure))
                messages.Add(failure);

            return string.Join("\n", messages);
        }

        string result = ApplySuccessResult(choice, diceRoll);
        if (!string.IsNullOrWhiteSpace(result))
            messages.Add(result);

        nextEventId = EventIdUtility.Normalize(choice.NextEventId);
        return string.Join("\n", messages);
    }

    private string ApplySuccessResult(EventData choice, int diceRoll)
    {
        string resultType = choice.ResultType?.Trim();

        if (string.IsNullOrWhiteSpace(resultType))
            return BuildResultSummary(choice);

        if (SameToken(resultType, "RollTable"))
            return ApplyRollTable(choice, diceRoll);

        if (SameToken(resultType, "GainRandom"))
        {
            if (Contains(choice.ResultTarget, "??"))
                return GrantRandomRelic();

            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "GainMultiple"))
        {
            if (Contains(choice.ResultTarget, "??"))
                return $"{BuildResultSummary(choice)}\n{GrantRandomRelic()}";

            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "Modify"))
        {
            if (TryParseSignedValue(choice.ResultValue, out int amount))
            {
                if (Contains(choice.ResultTarget, "?? ??") || Contains(choice.ResultTarget, "?? ???"))
                {
                    int count = ModifyPartyMaxHp(amount);
                    return GameLocalization.Format("event.result.party_max_hp_modified", amount, count);
                }

                if (Contains(choice.ResultTarget, "??? ??") || Contains(choice.ResultTarget, "?? ??"))
                {
                    int count = ModifyPartyCostRecovery(amount);
                    return GameLocalization.Format("event.result.party_mana_recovery_modified", amount, count);
                }

                if (Contains(choice.ResultTarget, "?? ???") || Contains(choice.ResultTarget, "?? ??"))
                {
                    int count = ModifyPartyMaxCost(amount);
                    return GameLocalization.Format("event.result.party_max_mana_modified", amount, count);
                }
            }

            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "Heal"))
        {
            if (TryParseSignedValue(choice.ResultValue, out int amount))
            {
                int count = ModifyPartyCurrentHp(Mathf.Max(0, amount));
                return GameLocalization.Format("event.result.party_hp_restored", amount, count);
            }

            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "Accumulate"))
        {
            eventChoiceSessionState.AccumulatedRemnant += EventChoiceExecutionService.SmallRemnantAmount;
            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "CommitAccumulated"))
        {
            bool hadReward = eventChoiceSessionState.AccumulatedRemnant > 0;
            eventChoiceSessionState.AccumulatedRemnant = 0;
            return hadReward ? BuildResultSummary(choice) : GameLocalization.Get("event.reward.none_to_confirm");
        }

        if (SameToken(resultType, "OpenPanel"))
        {
            if ((Contains(choice.ResultTarget, "??") || SameToken(choice.ResultTarget, "Shop")) && TryOpenShopPanel())
            {
                CacheEvent06CloseVisualAction(choice);
                return GameLocalization.Get("event.result.shop_opened");
            }

            return BuildResultSummary(choice);
        }

        if (SameToken(resultType, "EndEvent"))
            return GameLocalization.Get("event.result.end");

        return BuildResultSummary(choice);
    }

    private string ApplyRollTable(EventData choice, int diceRoll)
    {
        string tableId = choice.ResultValue?.Trim();

        if (SameToken(tableId, "RT001"))
        {
            int amount = diceRoll <= 8 ? 3 : diceRoll <= 15 ? 5 : 10;
            int count = ModifyPartyCurrentHp(amount);
            return GameLocalization.Format("event.result.party_hp_restored", amount, count);
        }

        if (SameToken(tableId, "RT002"))
        {
            int amount = diceRoll <= 8 ? 2 : diceRoll <= 15 ? 4 : 8;
            int count = ModifyPartyMaxHp(amount);
            return GameLocalization.Format("event.result.party_max_hp_increased", amount, count);
        }

        if (SameToken(tableId, "RT003"))
            return BuildResultSummary(choice);

        return BuildResultSummary(choice);
    }

    private string ApplyFailureResult(string failResult)
    {
        if (string.IsNullOrWhiteSpace(failResult))
            return GameLocalization.Get("event.result.failed");

        if (Contains(failResult, "?? ??") && TryParseSignedValue(failResult, out int hpAmount))
            ModifyPartyCurrentHp(hpAmount);

        if (Contains(failResult, "?? ???") && TryParseSignedValue(failResult, out int maxCostAmount))
            ModifyPartyMaxCost(maxCostAmount);

        if (Contains(failResult, "??") && Contains(failResult, "??"))
            eventChoiceSessionState.AccumulatedRemnant = 0;

        return failResult.Trim();
    }

    private string GrantRandomRelic()
    {
        if (!ChestRelicRewardService.TryRollReward(DataManager.Instance, out ChestRelicReward reward) ||
            !ChestRelicRewardService.GrantReward(DataManager.Instance, reward))
        {
            return GameLocalization.Get("event.relic.none_available");
        }

        string relicName = reward.Relic != null
            ? GameDataLocalization.RelicName(reward.Relic)
            : reward.RelicId;

        return GameLocalization.Format(
            "event.result.relic_acquired_format",
            relicName);
    }

    private int ModifyPartyCurrentHp(int amount)
        => EventPartyStatService.Execute(EnumeratePartyCharacters(), new EventPartyStatCommand(EventPartyStat.Health, amount)).Count;

    private int ModifyPartyMaxHp(int amount)
        => EventPartyStatService.Execute(EnumeratePartyCharacters(), new EventPartyStatCommand(EventPartyStat.MaxHealth, amount)).Count;

    private int ModifyPartyMaxCost(int amount)
        => EventPartyStatService.Execute(EnumeratePartyCharacters(), new EventPartyStatCommand(EventPartyStat.MaxCost, amount)).Count;

    private int ModifyPartyCostRecovery(int amount)
        => EventPartyStatService.Execute(EnumeratePartyCharacters(), new EventPartyStatCommand(EventPartyStat.CostRecovery, amount)).Count;

    private IEnumerable<CharacterRuntimeData> EnumeratePartyCharacters()
    {
        if (DataManager.Instance == null || DataManager.Instance.CharacterRuntimeStore == null)
            yield break;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        CharacterRuntimeStore characterStore = DataManager.Instance.CharacterRuntimeStore;
        HashSet<string> yielded = new();

        if (partyStore != null)
        {
            for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
            {
                string characterId = partyStore.GetCharacterId(i);
                if (string.IsNullOrWhiteSpace(characterId))
                    continue;

                characterId = characterId.Trim();
                if (!yielded.Add(characterId))
                    continue;

                if (characterStore.TryGet(characterId, out CharacterRuntimeData character) && character != null)
                    yield return character;
            }
        }

        if (yielded.Count > 0)
            yield break;

        IReadOnlyDictionary<string, CharacterRuntimeData> allCharacters = characterStore.GetAll();
        if (allCharacters == null)
            yield break;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in allCharacters)
        {
            if (pair.Value != null)
                yield return pair.Value;
        }
    }

    private bool TryOpenShopPanel()
    {
        RestRoomShopPanel targetShopPanel = ResolveShopPanel();

        if (targetShopPanel == null)
            return false;

        if (EventIdUtility.Normalize(currentEventDefinition?.EventId) == "Event_02" ||
            EventIdUtility.Normalize(currentEventDefinition?.EventId) == "Event_06")
        {
            UnbindEvent06ShopClose();
            shopPanel = targetShopPanel;
            shopPanel.Closed += OnEvent06ShopClosed;
            waitingForEvent06ShopClose = true;
            pendingEvent06ShopOpen = true;
            SetNextButtonVisible(false);
            SetChoiceSlotsInteractable(false);
            return true;
        }

        targetShopPanel.Open();
        return true;
    }

    private void StartEvent06ShopOpenAfterVisualAction(bool hasVisualAction)
    {
        if (!pendingEvent06ShopOpen || shopPanel == null)
            return;

        if (event06ShopOpenRoutine != null)
            StopCoroutine(event06ShopOpenRoutine);

        event06ShopOpenRoutine = StartCoroutine(
            OpenEvent06ShopAfterVisualAction(hasVisualAction ? event06ShopOpenDelay : 0f));
    }

    private IEnumerator OpenEvent06ShopAfterVisualAction(float delay)
    {
        pendingEvent06ShopOpen = false;

        if (delay > 0f)
            yield return new WaitForSecondsRealtime(delay);

        if (waitingForEvent06ShopClose && shopPanel != null)
        {
            // The previous dice presenter must release its input scope before the shop takes focus.
            HideDiceRollPresenterImmediate();
            // ?? ??? ??? ?? ??? ?? EventRoom TITLE/??? UI? ???? ????.
            shopPanel.Open();
            SaveEventResume(ResumePhase.EventChoice, null, default, null, ResumePresentation.Shop);
            yield return FadeOutEvent06EventUi();
        }

        event06ShopOpenRoutine = null;
    }

    private IEnumerator FadeOutEvent06EventUi()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        EnsureEventTitleCanvasGroup();

        CanvasGroup scrollGroup = eventChoiceScrollCanvasGroup;
        CanvasGroup gradationGroup = eventChoiceGradationCanvasGroup;
        CanvasGroup titleGroup = eventTitleCanvasGroup;

        if (scrollGroup != null)
        {
            scrollGroup.interactable = false;
            scrollGroup.blocksRaycasts = false;
        }

        if (titleGroup != null)
        {
            titleGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
        }

        float duration = Mathf.Max(0.01f, event06EventUiFadeDuration);
        float elapsed = 0f;
        float scrollStart = scrollGroup != null ? scrollGroup.alpha : 1f;
        float gradationStart = gradationGroup != null ? gradationGroup.alpha : 1f;
        float titleStart = titleGroup != null ? titleGroup.alpha : 1f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (scrollGroup != null) scrollGroup.alpha = Mathf.Lerp(scrollStart, 0f, t);
            if (gradationGroup != null) gradationGroup.alpha = Mathf.Lerp(gradationStart, 0f, t);
            if (titleGroup != null) titleGroup.alpha = Mathf.Lerp(titleStart, 0f, t);
            yield return null;
        }

        if (scrollGroup != null) scrollGroup.alpha = 0f;
        if (gradationGroup != null) gradationGroup.alpha = 0f;
        if (titleGroup != null) titleGroup.alpha = 0f;
        if (eventChoiceScrollView != null) eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null) eventChoiceGradation.gameObject.SetActive(false);
        if (eventTitleText != null) eventTitleText.gameObject.SetActive(false);
    }

    private static bool IsShopEventChoice(EventData choice)
    {
        return choice != null &&
               (EventIdUtility.Normalize(choice.EventId) == "Event_02" ||
                EventIdUtility.Normalize(choice.EventId) == "Event_06") &&
               string.Equals(choice.ResultType?.Trim(), "OpenPanel", System.StringComparison.OrdinalIgnoreCase);
    }

    private void CacheEvent06CloseVisualAction(EventData choice)
    {
        if (!IsShopEventChoice(choice))
            return;

        event06CloseVisualObjectId = NormalizeVisualId(choice.SuccessVisualObjectId);
        event06CloseVisualActionId = NormalizeVisualId(choice.SuccessVisualActionId);
        event06NextEventId = EventIdUtility.Normalize(choice.NextEventId);
        eventShopFailNextEventId = EventIdUtility.Normalize(choice.FailNextEventId);
    }

    private static string NormalizeVisualId(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
    }

    private void OnEvent06ShopClosed()
    {
        if (!waitingForEvent06ShopClose)
            return;

        string nextEventId = shopPanel != null && shopPanel.PurchasesThisVisit == 0 &&
            !string.IsNullOrWhiteSpace(eventShopFailNextEventId)
            ? eventShopFailNextEventId : event06NextEventId;
        string closeVisualObjectId = event06CloseVisualObjectId;
        string closeVisualActionId = event06CloseVisualActionId;
        UnbindEvent06ShopClose();

        if (event06ResultUiRoutine != null)
            StopCoroutine(event06ResultUiRoutine);

        event06ResultUiRoutine = StartCoroutine(ShowEvent06ResultAfterShopClose(
            nextEventId, closeVisualObjectId, closeVisualActionId));
    }

    private IEnumerator ShowEvent06ResultAfterShopClose(
        string nextEventId,
        string closeVisualObjectId,
        string closeVisualActionId)
    {
        if (string.IsNullOrWhiteSpace(nextEventId) ||
            DataManager.Instance == null ||
            DataManager.Instance.EventDatabase == null ||
            !DataManager.Instance.EventDatabase.TryGetEvent(nextEventId, out EventDefinition resultDefinition) ||
            resultDefinition == null)
        {
            Debug.LogWarning(
                $"[EventRoomController] Event_06 shop result event '{nextEventId}' was not found.",
                this);
            event06ResultUiRoutine = null;
            yield break;
        }

        // GameData? NextEventId? ??? ?? ?? TITLE/NextButton ??? ?????.
        LoadEventDefinition(resultDefinition, string.Empty);

        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceGradationReference();
        EnsureEventTitleCanvasGroup();

        if (eventChoiceScrollView != null)
            eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(false);

        if (eventTitleText != null)
            eventTitleText.gameObject.SetActive(true);

        CanvasGroup titleGroup = eventTitleCanvasGroup;
        if (titleGroup != null)
        {
            titleGroup.alpha = 0f;
            titleGroup.interactable = false;
            titleGroup.blocksRaycasts = false;
        }

        // ?? TITLE/NextButton? ???? ??? ??? ? ? ????
        // ??? NPC ?????? ??? ???? ??????.
        ReverseVisualActionById(closeVisualObjectId, closeVisualActionId);
        PlayVisualActionById(closeVisualObjectId, nextEventId);
        SetNextButtonVisible(true);

        float duration = Mathf.Max(0.01f, event06EventUiFadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (titleGroup != null) titleGroup.alpha = t;
            yield return null;
        }

        if (titleGroup != null)
        {
            titleGroup.alpha = 1f;
            titleGroup.interactable = true;
            titleGroup.blocksRaycasts = true;
        }

        event06ResultUiRoutine = null;
    }

    private void UnbindEvent06ShopClose()
    {
        waitingForEvent06ShopClose = false;
        pendingEvent06ShopOpen = false;

        if (event06ShopOpenRoutine != null)
        {
            StopCoroutine(event06ShopOpenRoutine);
            event06ShopOpenRoutine = null;
        }

        if (event06ResultUiRoutine != null)
        {
            StopCoroutine(event06ResultUiRoutine);
            event06ResultUiRoutine = null;
        }

        if (shopPanel != null)
            shopPanel.Closed -= OnEvent06ShopClosed;

        event06CloseVisualObjectId = string.Empty;
        event06CloseVisualActionId = string.Empty;
        event06NextEventId = string.Empty;
        eventShopFailNextEventId = string.Empty;
    }

    private RestRoomShopPanel ResolveShopPanel()
    {
        if (shopPanel != null)
            return shopPanel;

        shopPanel = GetComponentInChildren<RestRoomShopPanel>(true);

        if (shopPanel != null)
            return shopPanel;

        if (dataEventRoot != null)
            shopPanel = dataEventRoot.GetComponentInChildren<RestRoomShopPanel>(true);

        if (shopPanel != null)
            return shopPanel;

        shopPanel = Object.FindFirstObjectByType<RestRoomShopPanel>(FindObjectsInactive.Include);
        return shopPanel;
    }

    private EventChoiceExecutionContext CreateExecutionContext(
        EventChoiceEquippedRelicCost selectedEquippedRelicCost = default,
        EventChoiceSkillAwakenTarget selectedSkillAwakenTarget = default,
        int[] forcedDiceFaces = null)
    {
        BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();

        return new EventChoiceExecutionContext
        {
            BattleRuntime = battleRuntime,
            PartyCharacters = CollectPartyCharacters(),
            SessionState = eventChoiceSessionState,
            MapRuntime = EventMap,
            RollDiceFaces = forcedDiceFaces != null ? () => forcedDiceFaces : null,
            FixedCoinHeads = forcedCoinHeads,
            PredictedCoinHeads = predictedCoinHeads,
            GrantRandomRelic = TryQueueRandomRelicReward,
            GrantRandomSkill = TryQueueRandomSkillReward,
            OfferPartyCoreRewards = TryQueuePartyCoreRewards,
            CanOfferPartyCoreRewards = CanOfferPartyCoreRewards,
            UpgradeRandomSkill = TryUpgradeRandomSkill,
            GrantRemnant = TryQueueRemnantReward,
            RevokeRemnant = RevokeQueuedRemnantReward,
            SelectedEquippedRelicCost = selectedEquippedRelicCost,
            RevokeEquippedRelic = TryRevokeEquippedRelicCost,
            SelectedSkillAwakenTarget = selectedSkillAwakenTarget,
            UpgradeSelectedSkill = TryUpgradeSelectedSkill,
            RollbackAwakenedSkills = TryRollbackAwakenedSkills,
            RemoveFailedSelectedSkill = TryRemoveFailedSelectedSkill,
            OfferFilteredSkillRewards = TryQueueFilteredSkillRewards,
            HasUpgradeableEquippedSkill = HasAnyUpgradeableEquippedSkill,
            OpenShop = TryOpenShopPanel,
            RefreshRemnantHud = BattleGoldHudUI.RefreshAll,
            SuppressRewardResultMessages = true
        };
    }

    private void SaveEventResume(
        ResumePhase phase,
        EventData choice,
        EventChoiceExecutionResult result,
        int[] diceFaces,
        ResumePresentation presentation = ResumePresentation.None,
        string eventIdOverride = null,
        string resultMessage = null,
        bool diceRollResolved = false)
    {
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        var resume = new ResumeData
        {
            Phase = phase,
            NodeIndex = map != null ? map.CurrentNodeIndex : -1,
            MapId = map?.CurrentMapId,
            EventId = EventIdUtility.Normalize(eventIdOverride ?? currentEventDefinition?.EventId ?? pendingEventId),
            SelectedChoiceId = choice != null ? choice.ChoiceOrder.ToString() : string.Empty,
            ChoiceResultApplied = phase == ResumePhase.EventChoice,
            NextEventId = !string.IsNullOrWhiteSpace(result.NextEventId) ? result.NextEventId : event06NextEventId,
            Presentation = presentation != ResumePresentation.None
                ? presentation
                : phase == ResumePhase.EventEntry ? ResumePresentation.ChoiceList
                : phase == ResumePhase.EventDice ? ResumePresentation.DiceResolved
                : ResumePresentation.ResultOnly,
            ResultMessage = resultMessage ?? result.ResultMessage,
            ChanceSucceeded = result.Succeeded,
            DiceFaces = diceFaces ?? System.Array.Empty<int>(),
            DiceRollResolved = diceRollResolved
        };

        for (int i = 0; i < pendingEventRewards.Count; i++)
        {
            BattleRewardData reward = pendingEventRewards[i];
            if (reward == null) continue;
            resume.PendingRewards.Add(new BattleRewardSaveData { Type = reward.Type, RewardId = reward.RewardId, SourceKey = reward.SourceKey, Amount = reward.Amount });
        }

        if (resume.Presentation == ResumePresentation.ChoiceList)
        {
            IReadOnlyList<EventData> visibleChoices = GetCurrentVisibleChoices();
            if (visibleChoices != null)
            {
                for (int i = 0; i < visibleChoices.Count; i++)
                {
                    EventData visibleChoice = visibleChoices[i];
                    if (visibleChoice == null) continue;
                    resume.VisibleChoices.Add(new EventChoiceReferenceSaveData
                    {
                        EventId = EventIdUtility.Normalize(visibleChoice.EventId),
                        ChoiceOrder = visibleChoice.ChoiceOrder
                    });
                }
            }
        }

        if (presentation == ResumePresentation.Shop && shopPanel != null)
            resume.ShopGoods.AddRange(shopPanel.CaptureResumeStock());

        SaveSystem.Instance?.SaveCheckpoint(resume);
    }

    private IReadOnlyList<EventData> ResolveSavedVisibleChoices(ResumeData resume)
    {
        if (resume?.VisibleChoices == null || resume.VisibleChoices.Count == 0 ||
            DataManager.Instance?.EventDatabase == null)
        {
            return GetCurrentVisibleChoices();
        }

        var choices = new List<EventData>();
        for (int i = 0; i < resume.VisibleChoices.Count; i++)
        {
            EventChoiceReferenceSaveData reference = resume.VisibleChoices[i];
            if (reference == null || string.IsNullOrWhiteSpace(reference.EventId)) continue;
            if (!DataManager.Instance.EventDatabase.TryGetEvent(reference.EventId, out EventDefinition definition) ||
                definition?.Choices == null) continue;

            EventData choice = FindChoiceByOrder(definition.Choices, reference.ChoiceOrder);
            if (choice != null)
                choices.Add(choice);
        }

        return choices.Count > 0 ? choices : GetCurrentVisibleChoices();
    }

    private void PersistEventRuntime()
    {
        if (DataManager.Instance == null)
            return;

        BattleRuntimeData battleRuntime = DataManager.Instance.BattleRuntimeStore?.GetOrCreate();
        if (battleRuntime != null)
            DataManager.Instance.BattleRuntimeStore.Set(battleRuntime);

        BattleGoldHudUI.RefreshAll();
        SkillInventoryPanelUI.RefreshAll();
        EquippedSkillPanelUI.RefreshAll();
        RelicEquipPanelUI.RefreshAll();
    }

    private List<CharacterRuntimeData> CollectPartyCharacters()
    {
        List<CharacterRuntimeData> characters = new();

        foreach (CharacterRuntimeData character in EnumeratePartyCharacters())
        {
            if (character != null)
                characters.Add(character);
        }

        return characters;
    }

    private bool TryQueueRemnantReward(int amount, out string resultMessage)
    {
        int safeAmount = Mathf.Max(0, amount);

        if (safeAmount <= 0)
        {
            resultMessage = "?? ??? ?? ????? ????.";
            return false;
        }

        // ?? ????? RewardPanel? ?? ?? Dustium -> GoldHud ?? ??? ?????.
        pendingDustiumAcquireAmount += safeAmount;
        resultMessage = GameLocalization.Format(
            "event.result.red_dustium_acquired_format",
            safeAmount);
        return true;
    }

    private void RevokeQueuedRemnantReward(int amount)
    {
        int safeAmount = Mathf.Max(0, amount);
        if (safeAmount <= 0)
            return;

        pendingDustiumAcquireAmount = Mathf.Max(0, pendingDustiumAcquireAmount - safeAmount);
    }

    private IEnumerator PlayPendingDustiumAcquireThenContinue(
        EventData choice,
        EventChoiceExecutionResult result,
        int[] resolvedDiceFaces)
    {
        int amount = Mathf.Max(0, pendingDustiumAcquireAmount);
        pendingDustiumAcquireAmount = 0;

        // ?? ?? ?? SuccessVisualAction? ?? ???? ??? ? Dustium ??? ?????.
        if (result.HasVisualAction && dustiumVisualActionWaitDuration > 0f)
            yield return new WaitForSecondsRealtime(dustiumVisualActionWaitDuration);

        if (amount > 0)
            yield return PlayDustiumAcquireAnimation(amount);

        ApplyDustiumAmount(amount);
        dustiumAcquireRoutine = null;

        if (isActiveAndEnabled)
            ContinueAfterExecutedChoiceCore(choice, result, resolvedDiceFaces);
    }

    private IEnumerator ShowOrUpdateEvent05AccumulatedDustium(int total)
    {
        if (dustiumAcquireRoot == null)
            yield break;

        bool wasVisible = dustiumAcquireRoot.gameObject.activeSelf;
        ResetDustiumAcquireTransform();
        dustiumAcquireRoot.localScale = dustiumAcquireOriginalLocalScale;
        dustiumAcquireRoot.gameObject.SetActive(true);

        if (dustiumAcquireValueText != null)
        {
            dustiumAcquireValueText.gameObject.SetActive(true);
            dustiumAcquireValueText.text = Mathf.Max(0, total).ToString(CultureInfo.InvariantCulture);
        }

        if (!wasVisible)
        {
            Vector3 endPosition = dustiumAcquireOriginalWorldPosition;
            Vector3 startPosition = endPosition + new Vector3(dustiumAppearOffset.x, dustiumAppearOffset.y, 0f);
            dustiumAcquireRoot.position = startPosition;

            float duration = Mathf.Max(0.01f, dustiumAppearDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = Mathf.SmoothStep(0f, 1f, t);
                Vector3 position = Vector3.Lerp(startPosition, endPosition, eased);
                position += Vector3.up * (4f * dustiumAppearCurveHeight * t * (1f - t));
                dustiumAcquireRoot.position = position;
                yield return null;
            }

            dustiumAcquireRoot.position = endPosition;
        }
        else
        {
            Vector3 baseScale = dustiumAcquireOriginalLocalScale;
            Vector3 peakScale = baseScale * 1.12f;
            float duration = Mathf.Max(0.08f, dustiumAppearDuration * 0.6f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);
                dustiumAcquireRoot.localScale = Vector3.Lerp(baseScale, peakScale, pulse);
                yield return null;
            }
            dustiumAcquireRoot.localScale = baseScale;
        }
    }

    private IEnumerator LoseEvent05AccumulatedDustium()
    {
        if (dustiumAcquireRoot == null)
            yield break;

        ResetDustiumAcquireTransform();
        dustiumAcquireRoot.localScale = dustiumAcquireOriginalLocalScale;
        dustiumAcquireRoot.gameObject.SetActive(true);

        if (dustiumAcquireValueText != null)
        {
            dustiumAcquireValueText.gameObject.SetActive(true);
            dustiumAcquireValueText.text = "0";
        }

        if (dustiumValueHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(dustiumValueHoldDuration);

        ResetDustiumAcquireVisual();
    }

    private IEnumerator CommitEvent05AccumulatedDustiumAndExit()
    {
        int amount = Mathf.Max(0, eventChoiceSessionState.AccumulatedRemnant);
        SetNextButtonVisible(false);

        eventChoiceSessionState.AccumulatedRemnant = 0;
        ResetDustiumAcquireVisual();
        if (amount > 0)
        {
            // ??? ?? ??? ?? ?? ?? GoldHud? ?? ?????.
            ApplyDustiumAmount(amount);
            PersistEventRuntime();
        }

        dustiumAcquireRoutine = null;
        if (!isActiveAndEnabled)
            yield break;

        SetEventTitleVisible(false);
        CompleteCurrentNode();
        ReturnToMap();
    }

    private IEnumerator PlayDustiumAcquireAnimation(int amount)
    {
        EnsureDustiumAcquireReferences();
        CacheDustiumAcquireOriginalState();

        if (dustiumAcquireRoot == null || goldHudTarget == null)
            yield break;

        ResetDustiumAcquireTransform();

        Vector3 appearEndPosition = dustiumAcquireOriginalWorldPosition;
        Vector3 appearStartPosition = appearEndPosition + new Vector3(dustiumAppearOffset.x, dustiumAppearOffset.y, 0f);
        dustiumAcquireRoot.position = appearStartPosition;
        dustiumAcquireRoot.localScale = dustiumAcquireOriginalLocalScale;
        dustiumAcquireRoot.gameObject.SetActive(true);

        if (dustiumAcquireValueText != null)
        {
            dustiumAcquireValueText.gameObject.SetActive(true);
            dustiumAcquireValueText.text = $"+{Mathf.Max(0, amount)}";
        }

        float appearDuration = Mathf.Max(0.01f, dustiumAppearDuration);
        float appearElapsed = 0f;
        while (appearElapsed < appearDuration)
        {
            appearElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(appearElapsed / appearDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            Vector3 position = Vector3.Lerp(appearStartPosition, dustiumAcquireOriginalWorldPosition, eased);
            position += Vector3.up * (4f * dustiumAppearCurveHeight * t * (1f - t));
            dustiumAcquireRoot.position = position;
            yield return null;
        }

        dustiumAcquireRoot.position = appearEndPosition;

        if (dustiumValueHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(dustiumValueHoldDuration);

        if (dustiumAcquireValueText != null)
            dustiumAcquireValueText.gameObject.SetActive(false);

        Vector3 startPosition = dustiumAcquireRoot.position;
        Vector3 endPosition = goldHudTarget.position;
        Vector3 startScale = dustiumAcquireRoot.localScale;
        Vector3 endScale = startScale * Mathf.Max(0f, dustiumFlyEndScale);
        float duration = Mathf.Max(0.01f, dustiumFlyDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);

            Vector3 position = Vector3.Lerp(startPosition, endPosition, eased);
            position += Vector3.up * (4f * dustiumFlyCurveHeight * t * (1f - t));
            dustiumAcquireRoot.position = position;
            dustiumAcquireRoot.localScale = Vector3.Lerp(startScale, endScale, eased);

            yield return null;
        }

        dustiumAcquireRoot.position = endPosition;
        dustiumAcquireRoot.localScale = endScale;
        dustiumAcquireRoot.gameObject.SetActive(false);
        ResetDustiumAcquireTransform();
    }

    private void ApplyDustiumAmount(int amount)
    {
        if (amount <= 0 || DataManager.Instance == null || DataManager.Instance.BattleRuntimeStore == null)
            return;

        BattleRuntimeData battleRuntime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();
        if (battleRuntime == null)
            return;

        battleRuntime.Remnant = Mathf.Max(0, battleRuntime.Remnant + amount);
        DataManager.Instance.BattleRuntimeStore.Set(battleRuntime);

        // BattleGoldHudUI? ?? ????? ? ????? ?? ?? ?????? ?????.
        BattleGoldHudUI.RefreshAll();
    }

    private void StopDustiumAcquireAnimation(bool resetVisual)
    {
        if (dustiumAcquireRoutine != null)
        {
            StopCoroutine(dustiumAcquireRoutine);
            dustiumAcquireRoutine = null;
        }

        if (resetVisual)
            ResetDustiumAcquireVisual();
    }

    private void ResetDustiumAcquireVisual()
    {
        EnsureDustiumAcquireReferences();
        ResetDustiumAcquireTransform();

        if (dustiumAcquireValueText != null)
            dustiumAcquireValueText.gameObject.SetActive(false);

        if (dustiumAcquireRoot != null)
            dustiumAcquireRoot.gameObject.SetActive(false);
    }

    private void ResetDustiumAcquireTransform()
    {
        if (dustiumAcquireRoot == null || !hasDustiumAcquireOriginalState)
            return;

        dustiumAcquireRoot.position = dustiumAcquireOriginalWorldPosition;
        dustiumAcquireRoot.localScale = dustiumAcquireOriginalLocalScale;
    }

    private void CacheDustiumAcquireOriginalState()
    {
        if (hasDustiumAcquireOriginalState || dustiumAcquireRoot == null)
            return;

        dustiumAcquireOriginalWorldPosition = dustiumAcquireRoot.position;
        dustiumAcquireOriginalLocalScale = dustiumAcquireRoot.localScale;
        hasDustiumAcquireOriginalState = true;
    }

    private bool TryRevokeEquippedRelicCost(
        EventChoiceEquippedRelicCost cost,
        out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!cost.IsValid)
        {
            resultMessage = "??? ?? ??? ???? ???.";
            return false;
        }

        CharacterRuntimeStore characterStore = DataManager.Instance?.CharacterRuntimeStore;
        if (characterStore == null ||
            !characterStore.TryGet(cost.CharacterId, out CharacterRuntimeData character) ||
            character == null)
        {
            resultMessage = "??? ???? ?? ? ????.";
            return false;
        }

        RelicEquipService.EnsureRelicSlots(character);

        if (character.EquippedRelicIds == null ||
            cost.RelicSlotIndex < 0 ||
            cost.RelicSlotIndex >= character.EquippedRelicIds.Length)
        {
            resultMessage = "??? ?? ??? ?? ? ????.";
            return false;
        }

        string currentRelicId = character.EquippedRelicIds[cost.RelicSlotIndex]?.Trim();
        if (!string.Equals(currentRelicId, cost.RelicId, System.StringComparison.Ordinal))
        {
            resultMessage = "??? ?? ??? ?? ???????.";
            return false;
        }

        character.EquippedRelicIds[cost.RelicSlotIndex] = null;
        RemoveActiveRelicUseEntries(character, cost.RelicId);

        resultMessage = $"?? {GetRelicDisplayName(cost.RelicId)} ??";
        return true;
    }

    private static void RemoveActiveRelicUseEntries(CharacterRuntimeData character, string relicId)
    {
        if (character?.ActiveRelicUses == null)
            return;

        string targetRelicId = relicId?.Trim();
        for (int i = character.ActiveRelicUses.Count - 1; i >= 0; i--)
        {
            ActiveRelicUseRuntimeData entry = character.ActiveRelicUses[i];
            if (entry == null ||
                string.Equals(entry.RelicId?.Trim(), targetRelicId, System.StringComparison.Ordinal))
            {
                character.ActiveRelicUses.RemoveAt(i);
            }
        }
    }


    private static bool ContainsAnyToken(string value, params string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(value) || tokens == null)
            return false;

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (!string.IsNullOrWhiteSpace(token) &&
                value.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<SkillRarity, int> ParseCoreRarityWeights(string input)
    {
        Dictionary<SkillRarity, int> weights = new();
        if (string.IsNullOrWhiteSpace(input)) return weights;
        foreach (string entry in input.Split(','))
        {
            string[] pair = entry.Split(':');
            if (pair.Length != 2 || !System.Enum.TryParse(pair[0].Trim(), true, out SkillRarity rarity) ||
                !int.TryParse(pair[1].Trim(), out int weight) || weight < 0) continue;
            weights[rarity] = weight;
        }
        return weights;
    }

    private static bool IsRandomCoreTarget(string target) =>
        string.Equals(target, "PartyRandom:Core", System.StringComparison.OrdinalIgnoreCase);

    private static List<string> EligibleCoreOwners(List<SkillMasterData> candidates, int count)
    {
        var owners = new List<string>();
        foreach (string id in SkillOwnershipPolicy.GetPartyCharacterIds(DataManager.Instance.PartyRuntimeStore))
            if (candidates.FindAll(skill => SkillOwnershipPolicy.CanEquip(skill, id)).Count >= count)
                owners.Add(id);
        return owners;
    }

    private bool TryGetCoreRewardTargetSlot(string target, out int slot)
    {
        slot = 0;
        if (IsRandomCoreTarget(target) || string.Equals(target, "PartyAll:Core", System.StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(target, "SelectedCharacter:Core", System.StringComparison.OrdinalIgnoreCase))
        {
            slot = eventChoiceSessionState.SelectedPartySlot;
            return slot >= 1 && slot <= 3;
        }
        Match match = Regex.Match(target ?? string.Empty, @"^PartySlot([123]):Core$", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out slot);
    }

    // Event memory rewards use the SkillMaster Core catalogue, not the
    // optional general skill reward pool. Ownership is still respected.
    private List<SkillMasterData> CollectAvailableEventCoreCandidates()
    {
        List<SkillMasterData> candidates = new();
        if (DataManager.Instance?.SkillDatabase == null)
            return candidates;

        List<SkillMasterData> allSkills = DataManager.Instance.SkillDatabase.GetAll();
        if (allSkills == null)
            return candidates;

        HashSet<string> unavailableIds = CollectUnavailableSkillIds();
        IReadOnlyList<string> partyIds = SkillOwnershipPolicy.GetPartyCharacterIds(
            DataManager.Instance.PartyRuntimeStore);
        foreach (SkillMasterData skill in allSkills)
        {
            if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId) ||
                skill.Category != Category.Core ||
                !SkillRarityUtility.IsCoreDropRarity(skill.Rarity) ||
                !SkillRarityUtility.IsBaseSkillVariant(skill.SkillId) ||
                unavailableIds.Contains(skill.SkillId.Trim()) ||
                !SkillOwnershipPolicy.CanRewardToParty(skill, partyIds))
                continue;
            candidates.Add(skill);
        }
        return candidates;
    }

    private bool CanOfferPartyCoreRewards(EventData choice)
    {
        if (choice == null || DataManager.Instance?.PartyRuntimeStore == null) return false;
        string target = choice.ResultTarget?.Trim() ?? string.Empty;
        if (!TryGetCoreRewardTargetSlot(target, out int slot)) return false;
        string characterId = slot > 0 ? DataManager.Instance.PartyRuntimeStore.GetCharacterId(slot - 1) : string.Empty;
        if (slot > 0 && string.IsNullOrWhiteSpace(characterId)) return false;
        int count = choice.OfferCount > 0 ? choice.OfferCount : 3;
        if (count < 1 || count > 3) return false;
        Dictionary<SkillRarity, int> weights = ParseCoreRarityWeights(choice.ResultRarity);
        if (weights.Count == 0) return false;
        List<SkillMasterData> candidates = CollectAvailableEventCoreCandidates();
        if (IsRandomCoreTarget(target))
        {
            candidates.RemoveAll(skill => !weights.TryGetValue(skill.Rarity, out int weight) || weight <= 0);
            return EligibleCoreOwners(candidates, count).Count > 0;
        }
        // A character can still receive a memory when fewer than OfferCount
        // distinct, unowned skills remain. Present only the available offers.
        return candidates.Exists(skill => skill != null &&
            (slot == 0 || string.Equals(skill.CharacterId?.Trim(), characterId.Trim(), System.StringComparison.OrdinalIgnoreCase)) &&
            weights.TryGetValue(skill.Rarity, out int value) && value > 0);
    }

    private bool TryQueuePartyCoreRewards(EventData choice, out string resultMessage)
    {
        resultMessage = string.Empty;
        if (choice == null || DataManager.Instance?.PartyRuntimeStore == null) return false;
        string target = choice.ResultTarget?.Trim() ?? string.Empty;
        if (!TryGetCoreRewardTargetSlot(target, out int slot)) return false;
        string characterId = slot > 0 ? DataManager.Instance.PartyRuntimeStore.GetCharacterId(slot - 1) : string.Empty;
        if (slot > 0 && string.IsNullOrWhiteSpace(characterId)) return false;
        int count = choice.OfferCount > 0 ? choice.OfferCount : 3;
        if (count > 3 || count < 1) return false;
        List<SkillMasterData> candidates = CollectAvailableEventCoreCandidates();
        candidates.RemoveAll(skill => skill == null ||
            (slot > 0 && !string.Equals(skill.CharacterId?.Trim(), characterId.Trim(), System.StringComparison.OrdinalIgnoreCase)));
        Dictionary<SkillRarity, int> weights = ParseCoreRarityWeights(choice.ResultRarity);
        if (weights.Count == 0) return false;
        candidates.RemoveAll(skill => !weights.TryGetValue(skill.Rarity, out int weight) || weight <= 0);
        if (candidates.Count == 0) return false;
        if (IsRandomCoreTarget(target))
        {
            var owners = EligibleCoreOwners(candidates, count);
            if (owners.Count == 0) return false;
            characterId = owners[EventNodeRandomState.RewardIndex(EventMap, owners.Count)];
            candidates.RemoveAll(skill => !SkillOwnershipPolicy.CanEquip(skill, characterId));
        }
        count = Mathf.Min(count, candidates.Count);
        List<SkillMasterData> chosen = new();
        for (int i = 0; i < count; i++)
        {
            List<SkillMasterData> eligible = candidates.FindAll(skill => weights.TryGetValue(skill.Rarity, out int weight) && weight > 0);
            if (eligible.Count == 0) return false;
            int total = 0;
            foreach (KeyValuePair<SkillRarity, int> weight in weights)
                if (eligible.Exists(skill => skill.Rarity == weight.Key)) total += weight.Value;
            if (total <= 0) return false;
            int roll = EventNodeRandomState.RewardIndex(EventMap, total);
            SkillRarity selectedRarity = SkillRarity.None;
            foreach (KeyValuePair<SkillRarity, int> entry in weights)
            {
                if (!eligible.Exists(skill => skill.Rarity == entry.Key)) continue;
                roll -= entry.Value;
                if (roll < 0) { selectedRarity = entry.Key; break; }
            }
            List<SkillMasterData> rarityCandidates = eligible.FindAll(skill => skill.Rarity == selectedRarity);
            if (rarityCandidates.Count == 0) return false;
            SkillMasterData selected = rarityCandidates[EventNodeRandomState.RewardIndex(EventMap, rarityCandidates.Count)];
            chosen.Add(selected);
            candidates.Remove(selected);
        }
        BattleRewardData reward = EventRoomRewardFlowUtility.CreateSkillReward(chosen[0],
            GetSkillSprite(chosen[0].SkillId, chosen[0]));
        if (IsRandomCoreTarget(target)) reward.SourceKey += "|BattleOwner=" + characterId;
        reward.SourceKey += "|EventOffers=" + string.Join(",", chosen.ConvertAll(skill => skill.SkillId)) + "|";
        QueueEventReward(reward);
        return true;
    }

    private static Dictionary<RelicRarity, int> ParseRelicRarityWeights(string input)
    {
        Dictionary<RelicRarity, int> weights = new();
        if (string.IsNullOrWhiteSpace(input)) return weights;
        foreach (string entry in input.Split(','))
        {
            string[] pair = entry.Split(':');
            if (pair.Length != 2 ||
                !RelicRarityUtility.TryParseChestRarity(pair[0].Trim(), out RelicRarity rarity) ||
                !int.TryParse(pair[1].Trim(), out int weight) || weight <= 0)
                continue;
            weights[rarity] = weight;
        }
        return weights;
    }

    private bool TryQueueRandomRelicReward(out string resultMessage)
    {
        resultMessage = string.Empty;

        bool requireEpic = activeRewardChoice != null &&
            ContainsAnyToken(activeRewardChoice.ResultTarget, "??", "Epic");

        ChestRelicReward reward = default;
        bool chosen = false;
        Dictionary<RelicRarity, int> configured = ParseRelicRarityWeights(activeRewardChoice?.ResultRarity);
        if (configured.Count > 0)
        {
            // Choose rarity first, then select one available relic from that rarity.
            // Empty rarities are excluded and remaining weights are renormalized.
            List<(RelicRarity rarity, int weight)> choices = new();
            foreach (KeyValuePair<RelicRarity, int> pair in configured)
            {
                if (TryPickRandomAvailableRelic(out _, pair.Key)) choices.Add((pair.Key, pair.Value));
            }
            int total = 0;
            foreach (var item in choices) total += item.weight;
            if (total > 0)
            {
                int roll = EventNodeRandomState.RewardIndex(EventMap, total);
                foreach (var item in choices)
                {
                    roll -= item.weight;
                    if (roll < 0) { chosen = TryPickRandomAvailableRelic(out reward, item.rarity); break; }
                }
            }
        }
        else
        {
            chosen = TryPickRandomAvailableRelic(out reward, requireEpic ? RelicRarity.Epic : (RelicRarity?)null);
        }
        if (!chosen)
        {
            // ?? ??? ?? ?? ?? ?????. ?? ?? ?? ???? ?? ??? ???? ????.
            var relicDb = DataManager.Instance?.RelicDatabase;
            var all = relicDb?.GetAll();
            var excluded = CollectUnavailableRelicIds();
            int total = all?.Count ?? 0;
            int recognized = 0;
            int matchingRarity = 0;
            int matchingUnowned = 0;
            int ownedMatching = 0;
            if (all != null)
            {
                foreach (RelicData relic in all)
                {
                    if (relic == null || string.IsNullOrWhiteSpace(relic.FragmentId) ||
                        !RelicRarityUtility.TryParseChestRarity(relic.Rarity, out RelicRarity rarity))
                        continue;
                    recognized++;
                    bool configuredMatch = configured.Count == 0;
                    foreach (KeyValuePair<RelicRarity, int> entry in configured)
                    {
                        if (entry.Key == rarity)
                        {
                            configuredMatch = true;
                            break;
                        }
                    }
                    if (!configuredMatch) continue;
                    matchingRarity++;
                    if (excluded.Contains(relic.FragmentId.Trim())) ownedMatching++;
                    else matchingUnowned++;
                }
            }
            Debug.LogError($"[EventRoomController] Relic reward candidates unavailable: Event={activeRewardChoice?.EventId}/{activeRewardChoice?.ChoiceOrder}, " +
                $"DBTotal={total}, RecognizedRarity={recognized}, MatchingRarity={matchingRarity}, " +
                $"AlreadyOwnedOrReserved={ownedMatching}, EligibleUnowned={matchingUnowned}, " +
                $"ExcludedIds={excluded.Count}, Requested={activeRewardChoice?.ResultRarity}. " +
                "DBTotal=0?? Relic CSV ???, EligibleUnowned=0?? ?? ?? ? ??? ?????.", this);
            resultMessage = requireEpic ? "?? ??? ?? ??? ????." : GameLocalization.Get("event.relic.none_available");
            return false;
        }

        string relicName = reward.Relic != null
            ? GameDataLocalization.RelicName(reward.Relic)
            : reward.RelicId;

        QueueEventReward(EventRoomRewardFlowUtility.CreateRelicReward(
            reward.Relic,
            GetRelicSprite(reward.RelicId)));

        resultMessage = GameLocalization.Format(
            "event.result.relic_acquired_format",
            relicName);
        return true;
    }

    private bool TryQueueRandomSkillReward(out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!TryPickRandomAvailableSkill(out SkillMasterData skill) ||
            skill == null ||
            string.IsNullOrWhiteSpace(skill.SkillId))
        {
            resultMessage = "?? ??? ??? ????.";
            return false;
        }

        string skillId = skill.SkillId.Trim();
        BattleRewardData memoryReward = EventRoomRewardFlowUtility.CreateSkillReward(
            skill, GetSkillSprite(skillId, skill));
        memoryReward.SourceKey += "|AnyRarity|";
        QueueEventReward(memoryReward);

        resultMessage = GameLocalization.Format(
            "event.result.memory_acquired_format",
            GameDataLocalization.SkillName(skill));
        return true;
    }

    private bool TryQueueFilteredSkillRewards(
        EventChoiceSkillRewardFilter filter,
        int count,
        out string resultMessage)
    {
        resultMessage = string.Empty;
        int rewardCount = Mathf.Max(0, count);

        if (rewardCount <= 0)
        {
            resultMessage = "??? ?? ??? ???? ????.";
            return false;
        }

        List<SkillMasterData> candidates = CollectAvailableSkillRewardCandidates(filter);
        if (candidates.Count < rewardCount)
        {
            resultMessage = $"?? ??? {GetSkillRewardFilterDisplayName(filter)} ??? ?????.";
            return false;
        }

        for (int i = 0; i < rewardCount; i++)
        {
            int selectedIndex = EventNodeRandomState.RewardIndex(EventMap, candidates.Count);
            SkillMasterData skill = candidates[selectedIndex];
            candidates.RemoveAt(selectedIndex);

            if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId))
                continue;

            string skillId = skill.SkillId.Trim();
            BattleRewardData memoryReward = EventRoomRewardFlowUtility.CreateSkillReward(
                skill, GetSkillSprite(skillId, skill));
            memoryReward.SourceKey += "|" + filter.ToString() + "|";
            QueueEventReward(memoryReward);
        }

        resultMessage = $"{GetSkillRewardFilterDisplayName(filter)} ?? {rewardCount}? ??";
        return true;
    }

    private static string GetSkillRewardFilterDisplayName(EventChoiceSkillRewardFilter filter)
    {
        return filter switch
        {
            EventChoiceSkillRewardFilter.Attack => "??",
            EventChoiceSkillRewardFilter.Buff => "??",
            EventChoiceSkillRewardFilter.Debuff => "???",
            EventChoiceSkillRewardFilter.CommonToRare => "??~??",
            EventChoiceSkillRewardFilter.Epic => "??",
            _ => ""
        };
    }

    private bool TryGrantRandomRelic(out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!ChestRelicRewardService.TryRollReward(DataManager.Instance, out ChestRelicReward reward) ||
            !ChestRelicRewardService.GrantReward(DataManager.Instance, reward))
        {
            resultMessage = GameLocalization.Get("event.relic.none_available");
            return false;
        }

        string relicName = reward.Relic != null
            ? GameDataLocalization.RelicName(reward.Relic)
            : reward.RelicId;

        resultMessage = GameLocalization.Format(
            "event.result.relic_acquired_format",
            relicName);
        return true;
    }

    private bool TryGrantRandomSkill(out string resultMessage)
    {
        resultMessage = string.Empty;

        if (!TryPickRandomAvailableSkill(out SkillMasterData skill) ||
            skill == null ||
            string.IsNullOrWhiteSpace(skill.SkillId))
        {
            resultMessage = "?? ??? ??? ????.";
            return false;
        }

        BattleRuntimeData runtime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();
        if (runtime == null)
        {
            resultMessage = "?? ??? ???? ????.";
            return false;
        }

        runtime.SkillInventoryIds ??= new List<string>();
        runtime.AcquiredSkillIds ??= new List<string>();

        string skillId = skill.SkillId.Trim();
        runtime.SkillInventoryIds.Add(skillId);

        if (!ContainsId(runtime.AcquiredSkillIds, skillId))
            runtime.AcquiredSkillIds.Add(skillId);

        RecordDiscoveryService.RegisterSkill(DataManager.Instance, skillId);
        DataManager.Instance.BattleRuntimeStore.Set(runtime);
        resultMessage = GameLocalization.Format(
            "event.result.memory_acquired_format",
            GameDataLocalization.SkillName(skill));
        return true;
    }

    private bool TryUpgradeRandomSkill(out string resultMessage)
    {
        resultMessage = string.Empty;
        List<OwnedSkillReference> candidates = CollectUpgradeableSkillReferences();

        if (candidates.Count == 0)
        {
            resultMessage = "?? ??? ??? ????.";
            return false;
        }

        OwnedSkillReference selected = candidates[EventNodeRandomState.RewardIndex(EventMap, candidates.Count)];

        if (!SkillRarityUtility.TryGetPairedVariantId(selected.SkillId, out string upgradeId) ||
            string.IsNullOrWhiteSpace(upgradeId))
        {
            resultMessage = "?? ??? ??? ????.";
            return false;
        }

        ApplySkillUpgrade(selected, upgradeId);

        SkillMasterData upgradedSkill = DataManager.Instance.SkillDatabase.Get(upgradeId);
        resultMessage = $"?? ??: {GameDataLocalization.SkillName(upgradedSkill)}";
        return true;
    }

    private bool TryPickRandomAvailableRelic(
        out ChestRelicReward reward,
        RelicRarity? requiredRarity = null)
    {
        reward = default;

        if (DataManager.Instance == null || DataManager.Instance.RelicDatabase == null)
            return false;

        IReadOnlyList<RelicData> allRelics = DataManager.Instance.RelicDatabase.GetAll();
        List<RelicData> candidates = ChestRelicRewardService.GetChestRewardCandidates(
            allRelics,
            CollectUnavailableRelicIds());

        if (requiredRarity.HasValue)
        {
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                RelicData candidate = candidates[i];
                if (candidate == null ||
                    !RelicRarityUtility.TryParseChestRarity(candidate.Rarity, out RelicRarity rarity) ||
                    rarity != requiredRarity.Value)
                {
                    candidates.RemoveAt(i);
                }
            }
        }

        if (candidates.Count == 0)
            return false;

        RelicData selected = candidates[EventNodeRandomState.RewardIndex(EventMap, candidates.Count)];
        if (selected == null || !RelicRarityUtility.TryParseChestRarity(selected.Rarity, out RelicRarity selectedRarity))
            return false;

        reward = new ChestRelicReward(selected, selectedRarity);
        return reward.IsValid;
    }

    private bool TryPickRandomAvailableSkill(out SkillMasterData selectedSkill)
    {
        selectedSkill = null;

        List<SkillMasterData> candidates = CollectAvailableSkillRewardCandidates();
        if (candidates.Count == 0)
            return false;

        selectedSkill = candidates[EventNodeRandomState.RewardIndex(EventMap, candidates.Count)];
        return selectedSkill != null;
    }

    private List<SkillMasterData> CollectAvailableSkillRewardCandidates(
        EventChoiceSkillRewardFilter filter)
    {
        List<SkillMasterData> candidates = CollectAvailableSkillRewardCandidates();

        for (int i = candidates.Count - 1; i >= 0; i--)
        {
            SkillMasterData skill = candidates[i];
            if (skill == null || !MatchesSkillRewardFilter(skill, filter))
                candidates.RemoveAt(i);
        }

        return candidates;
    }

    private static bool MatchesSkillRewardFilter(
        SkillMasterData skill,
        EventChoiceSkillRewardFilter filter)
    {
        if (skill == null || !SkillRarityUtility.IsCoreDropRarity(skill.Rarity))
            return false;

        return filter switch
        {
            EventChoiceSkillRewardFilter.Attack => skill.SkillType == SkillType.Attack,
            EventChoiceSkillRewardFilter.Buff => skill.SkillType == SkillType.Buff,
            EventChoiceSkillRewardFilter.Debuff => skill.SkillType == SkillType.Debuff,
            EventChoiceSkillRewardFilter.CommonToRare =>
                skill.Rarity == SkillRarity.Common || skill.Rarity == SkillRarity.Rare,
            EventChoiceSkillRewardFilter.Epic => skill.Rarity == SkillRarity.Epic,
            _ => false
        };
    }

    private List<SkillMasterData> CollectAvailableSkillRewardCandidates(
        SkillType? requiredSkillType = null)
    {
        List<SkillMasterData> candidates = new();

        if (DataManager.Instance == null || DataManager.Instance.SkillDatabase == null)
            return candidates;

        List<SkillMasterData> allSkills = DataManager.Instance.SkillDatabase.GetAll();
        if (allSkills == null || allSkills.Count == 0)
            return candidates;

        HashSet<string> unavailableIds = CollectUnavailableSkillIds();

        for (int i = 0; i < allSkills.Count; i++)
        {
            SkillMasterData skill = allSkills[i];

            if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId))
                continue;

            string skillId = skill.SkillId.Trim();

            if (skill.Category != Category.Core)
                continue;

            if (requiredSkillType.HasValue && skill.SkillType != requiredSkillType.Value)
                continue;

            if (!SkillRarityUtility.IsBaseSkillVariant(skillId))
                continue;

            if (unavailableIds.Contains(skillId))
                continue;

            if (!SkillOwnershipPolicy.CanRewardToParty(
                    skill,
                    SkillOwnershipPolicy.GetPartyCharacterIds(DataManager.Instance.PartyRuntimeStore)))
                continue;

            candidates.Add(skill);
        }

        return SkillRewardPoolPolicy.FilterCandidates(
            candidates,
            DataManager.Instance.SkillRewardPoolDatabase);
    }

    private HashSet<string> CollectUnavailableSkillIds()
    {
        HashSet<string> ids = new();
        BattleRuntimeData runtime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();

        if (runtime?.SkillInventoryIds != null)
        {
            for (int i = 0; i < runtime.SkillInventoryIds.Count; i++)
                AddSkillAndPair(ids, runtime.SkillInventoryIds[i]);
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance?.CharacterRuntimeStore?.GetAll();

        if (characters != null)
        {
            foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
            {
                CharacterRuntimeData character = pair.Value;

                if (character == null)
                    continue;

                AddSkillAndPair(ids, character.MoveSkillId);
                AddSkillAndPair(ids, character.PassiveSkillId);
                AddSkillAndPair(ids, character.UniqueSkillId);
                AddSkillAndPair(ids, character.AbilitySkillId);

                if (character.EquippedSkillIds == null)
                    continue;

                for (int i = 0; i < character.EquippedSkillIds.Length; i++)
                    AddSkillAndPair(ids, character.EquippedSkillIds[i]);
            }
        }

        for (int i = 0; i < pendingEventRewards.Count; i++)
        {
            BattleRewardData reward = pendingEventRewards[i];
            if (reward != null && reward.Type == BattleRewardType.Skill)
                AddSkillAndPair(ids, reward.RewardId);
        }

        return ids;
    }

    private HashSet<string> CollectUnavailableRelicIds()
    {
        HashSet<string> ids = new();
        BattleRuntimeData runtime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();

        if (runtime?.OwnedRelicIds != null)
        {
            for (int i = 0; i < runtime.OwnedRelicIds.Count; i++)
                AddRelicId(ids, runtime.OwnedRelicIds[i]);
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance?.CharacterRuntimeStore?.GetAll();

        if (characters != null)
        {
            foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
            {
                CharacterRuntimeData character = pair.Value;

                if (character?.EquippedRelicIds == null)
                    continue;

                for (int i = 0; i < character.EquippedRelicIds.Length; i++)
                    AddRelicId(ids, character.EquippedRelicIds[i]);
            }
        }

        for (int i = 0; i < pendingEventRewards.Count; i++)
        {
            BattleRewardData reward = pendingEventRewards[i];
            if (reward != null && reward.Type == BattleRewardType.Relic)
                AddRelicId(ids, reward.RewardId);
        }

        return ids;
    }

    private List<OwnedSkillReference> CollectUpgradeableSkillReferences()
    {
        List<OwnedSkillReference> candidates = new();

        if (DataManager.Instance == null || DataManager.Instance.SkillDatabase == null)
            return candidates;

        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore?.GetOrCreate();

        if (runtime?.SkillInventoryIds != null)
        {
            for (int i = 0; i < runtime.SkillInventoryIds.Count; i++)
                AddUpgradeableReference(candidates, runtime.SkillInventoryIds[i], null, -1, i);
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance.CharacterRuntimeStore?.GetAll();

        if (characters != null)
        {
            foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
            {
                CharacterRuntimeData character = pair.Value;

                if (character?.EquippedSkillIds == null)
                    continue;

                for (int i = 0; i < character.EquippedSkillIds.Length; i++)
                    AddUpgradeableReference(candidates, character.EquippedSkillIds[i], character, i, -1);
            }
        }

        return candidates;
    }

    private void AddUpgradeableReference(
        List<OwnedSkillReference> candidates,
        string skillId,
        CharacterRuntimeData character,
        int equippedIndex,
        int inventoryIndex)
    {
        if (candidates == null || string.IsNullOrWhiteSpace(skillId))
            return;

        string normalizedSkillId = skillId.Trim();

        if (SkillRarityUtility.IsUpgradeSkillVariant(normalizedSkillId))
            return;

        if (!DataManager.Instance.SkillDatabase.TryGet(normalizedSkillId, out SkillMasterData skill) ||
            !SkillRarityUtility.CanUpgrade(skill))
        {
            return;
        }

        if (!SkillRarityUtility.TryGetPairedVariantId(normalizedSkillId, out string upgradeId) ||
            !DataManager.Instance.SkillDatabase.TryGet(upgradeId, out _))
        {
            return;
        }

        candidates.Add(new OwnedSkillReference(normalizedSkillId, character, equippedIndex, inventoryIndex));
    }

    private void ApplySkillUpgrade(OwnedSkillReference selected, string upgradeId)
    {
        if (string.IsNullOrWhiteSpace(upgradeId))
            return;

        BattleRuntimeData runtime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();

        if (selected.InventoryIndex >= 0 &&
            runtime?.SkillInventoryIds != null &&
            selected.InventoryIndex < runtime.SkillInventoryIds.Count)
        {
            runtime.SkillInventoryIds[selected.InventoryIndex] = upgradeId;
            DataManager.Instance.BattleRuntimeStore.Set(runtime);
            return;
        }

        CharacterRuntimeData character = selected.Character;
        if (character == null)
            return;

        SkillInventoryEquipService.EnsureEquippedSkillArray(character);

        if (selected.EquippedIndex >= 0 &&
            selected.EquippedIndex < character.EquippedSkillIds.Length)
        {
            character.EquippedSkillIds[selected.EquippedIndex] = upgradeId;
        }

        if (string.Equals(character.AbilitySkillId?.Trim(), selected.SkillId, System.StringComparison.Ordinal))
            character.AbilitySkillId = upgradeId;

        if (string.Equals(character.UniqueSkillId?.Trim(), selected.SkillId, System.StringComparison.Ordinal))
            character.UniqueSkillId = upgradeId;
    }

    private void QueueEventReward(BattleRewardData reward)
    {
        if (reward == null)
            return;

        if (reward.Type == BattleRewardType.Remnant)
        {
            BattleRewardData existing = pendingEventRewards.Find(x => x != null && x.Type == BattleRewardType.Remnant);
            if (existing != null)
            {
                existing.Amount += Mathf.Max(0, reward.Amount);
                return;
            }
        }

        SkillRewardRoller.PrepareEventOffers(reward, EventMap);
        pendingEventRewards.Add(reward);
    }

    private bool TryOpenPendingEventRewardPanel(bool delayOpening = false, bool saveCheckpoint = true, float delayOverride = -1f)
    {
        if (pendingEventRewards.Count <= 0)
            return false;

        // Event rewards are handled directly; the battle reward slot panel is not used.

        isEventRewardPanelOpen = true;
        SetNextButtonVisible(false);
        SetChoiceSlotsInteractable(false);

        List<BattleRewardData> rewards = new(pendingEventRewards);
        if (saveCheckpoint)
        {
            string pendingNext = !string.IsNullOrWhiteSpace(pendingEvent01ResultEventId)
                ? pendingEvent01ResultEventId : pendingEvent02ResultEventId;
            SaveEventResume(
                ResumePhase.EventChoice,
                activeRewardChoice,
                new EventChoiceExecutionResult(true, string.Empty, pendingNext),
                null,
                ResumePresentation.RewardPanel);
        }
        pendingEventRewards.Clear();

        float openDelay = delayOverride >= 0f ? delayOverride : eventRewardPanelOpenDelay;
        // 기억 보상은 이벤트 VFX가 끝난 뒤에 패널을 엽니다. 눈 감는 연출은 패널이 열릴 때 시작됩니다.
        if (delayOpening && isActiveAndEnabled && IsFirstEquipmentRewardSkill(rewards))
        {
            StopEventRewardPanelDelay();
            eventRewardPanelDelayRoutine =
                StartCoroutine(OpenMemoryRewardPanelAfterVisual(rewards, GetMemoryRewardWait(openDelay)));
            return true;
        }

        if (delayOpening && openDelay > 0f && isActiveAndEnabled)
        {
            StopEventRewardPanelDelay();
            eventRewardPanelDelayRoutine =
                StartCoroutine(OpenPendingEventRewardPanelAfterDelay(rewards, openDelay));
            return true;
        }

        OpenPendingEventRewardPanelNow(rewards);
        return true;
    }

    // 이벤트 VFX가 끝날 때까지 남은 시간입니다. VFX가 없으면 기본 대기(eventRewardPanelOpenDelay)를 씁니다.
    private float GetMemoryRewardWait(float minimumDelay)
    {
        float duration = EventVisualDuration.Estimate(lastEventVisualObjectId, lastEventVisualActionId);
        float remaining = duration > 0f ? duration - (Time.time - lastEventVisualTime) : 0f;
        float wait = Mathf.Min(Mathf.Max(minimumDelay, remaining), eventMemoryMaxWait);
        return wait + eventMemoryExtraDelay;
    }

    // VFX와 같은 게임 시간으로 기다려, 일시정지하면 대기도 함께 멈춥니다.
    private IEnumerator OpenMemoryRewardPanelAfterVisual(List<BattleRewardData> rewards, float wait)
    {
        for (float t = 0f; t < wait; t += Time.deltaTime)
            yield return null;

        eventRewardPanelDelayRoutine = null;
        OpenPendingEventRewardPanelNow(rewards);
    }

    private static bool IsFirstEquipmentRewardSkill(List<BattleRewardData> rewards)
    {
        if (rewards == null) return false;
        foreach (BattleRewardData reward in rewards)
        {
            if (reward == null) continue;
            if (reward.Type == BattleRewardType.Skill) return true;
            if (reward.Type == BattleRewardType.Relic) return false;
        }
        return false;
    }

    private IEnumerator OpenPendingEventRewardPanelAfterDelay(List<BattleRewardData> rewards, float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delay));

        eventRewardPanelDelayRoutine = null;
        OpenPendingEventRewardPanelNow(rewards);
    }

    private void OpenPendingEventRewardPanelNow(List<BattleRewardData> rewards)
    {
        eventRewardPanelDelayRoutine = null;
        if (eventDirectRewardRoutine != null)
            StopCoroutine(eventDirectRewardRoutine);
        eventDirectRewardRoutine = StartCoroutine(GrantEventRewardsDirectly(rewards));
    }

    private IEnumerator GrantEventRewardsDirectly(List<BattleRewardData> rewards)
    {
        foreach (BattleRewardData reward in rewards)
        {
            if (reward == null)
                continue;

            if (reward.Type == BattleRewardType.Relic || reward.Type == BattleRewardType.Skill)
            {
                bool resolved = false;
                RelicTrace.Log($"[EventRoomController] Opening event equipment panel: {reward.Type} / {reward.RewardId}", this);
                bool opened = reward.Type == BattleRewardType.Relic
                    ? BattleRewardRelicPanelUI.TryOpenRelicReward(reward.RewardId, () => resolved = true)
                    : BattleRewardSkillPanelUI.TryOpenSkillReward(reward, () => resolved = true);

                if (!opened)
                {
                    EyeBlinkEffect failedBlink = EyeBlinkEffect.FindDefault();
                    if (failedBlink != null) failedBlink.ReleaseHold();
                    Debug.LogError($"[EventRoomController] Cannot open event equipment reward: {reward.Type} / {reward.RewardId}");
                    eventDirectRewardRoutine = null;
                    yield break; // Keep event progression blocked rather than silently losing the reward.
                }

                while (!resolved)
                    yield return null;
                continue;
            }

            DataManager manager = DataManager.Instance;
            if (manager == null || manager.BattleRuntimeStore == null)
            {
                Debug.LogError("[EventRoomController] Runtime data unavailable for event reward.");
                eventDirectRewardRoutine = null;
                yield break;
            }

            BattleRuntimeData runtime = manager.BattleRuntimeStore.GetOrCreate();
            if (reward.Type == BattleRewardType.Remnant)
            {
                runtime.Remnant += Mathf.Max(0, reward.Amount);
                manager.BattleRuntimeStore.Set(runtime);
                BattleGoldHudUI.RefreshAll();
            }
            else if (reward.Type == BattleRewardType.Item)
            {
                runtime.BagItemIds ??= new List<string>();
                string itemId = reward.RewardId?.Trim();
                int amount = Mathf.Max(1, reward.Amount);
                if (string.IsNullOrWhiteSpace(itemId) ||
                    !BagItemStackUtility.CanAddItem(runtime.BagItemIds, itemId, 8))
                {
                    BattleWarningUI.ShowMessage(GameLocalization.Get("battle.bag_full_unique_item_limit"));
                    Debug.LogWarning($"[EventRoomController] Cannot grant event item: {itemId}");
                    eventDirectRewardRoutine = null;
                    yield break;
                }
                for (int i = 0; i < amount; i++)
                    runtime.BagItemIds.Add(itemId);
                RecordDiscoveryService.RegisterItem(manager, itemId);
                manager.BattleRuntimeStore.Set(runtime);
                BattleBagPanelUI.RefreshAll();
            }
        }

        eventDirectRewardRoutine = null;
        OnEventRewardPanelCompleted();
    }

    private void StopEventRewardPanelDelay()
    {
        if (eventRewardPanelDelayRoutine == null)
            return;

        StopCoroutine(eventRewardPanelDelayRoutine);
        eventRewardPanelDelayRoutine = null;
    }

    private static bool IsLegacyRewardContinuation(EventData choice)
    {
        if (choice == null) return false;
        string id = EventIdUtility.Normalize(choice.EventId);
        return id == "Event_01" || id == "Event_02" || id == "Event_04";
    }

    private void OnEventRewardPanelCompleted()
    {
        StopEventRewardPanelDelay();
        isEventRewardPanelOpen = false;
        pendingEventRewards.Clear();
        PersistEventRuntime();
        HideDiceRollPresenterImmediate();

        if (!string.IsNullOrWhiteSpace(pendingGenericRewardNextEventId))
        {
            string id = pendingGenericRewardNextEventId;
            string message = pendingGenericRewardResultMessage;
            pendingGenericRewardNextEventId = null;
            pendingGenericRewardResultMessage = null;
            if (DataManager.Instance?.EventDatabase != null &&
                DataManager.Instance.EventDatabase.TryGetEvent(id, out EventDefinition next) && next != null)
            {
                LoadEventDefinition(next, message);
                SaveEventResume(ResumePhase.EventChoice, null, default, null,
                    next.Choices == null || next.Choices.Count == 0
                        ? ResumePresentation.ResultOnly : ResumePresentation.ChoiceList,
                    id, message);
                return;
            }
            Debug.LogError($"[EventRoomController] Reward continuation missing event: {id}", this);
        }

        if (CompletePendingEvent01ResultContinuation())
            return;

        if (CompletePendingEvent02ResultContinuation())
            return;

        if (CompletePendingEvent04ResultContinuation())
            return;

        SetNextButtonVisible(true);
    }

    private void EnsureRewardPanelReference()
    {
        if (rewardPanel != null)
            return;

        rewardPanel = GetComponentInChildren<BattleRewardPanelUI>(true);

        if (rewardPanel == null)
            rewardPanel = Object.FindFirstObjectByType<BattleRewardPanelUI>(FindObjectsInactive.Include);
    }

    private Sprite GetSkillSprite(string skillId, SkillMasterData skill)
    {
        if (skill != null && skill.Icon != null)
            return skill.Icon;

        if (string.IsNullOrWhiteSpace(skillId) ||
            DataManager.Instance == null ||
            DataManager.Instance.SkillIconDatabase == null)
        {
            return null;
        }

        return DataManager.Instance.SkillIconDatabase.TryGetIcon(skillId.Trim(), out Sprite icon)
            ? icon
            : null;
    }

    private static void AddSkillAndPair(HashSet<string> ids, string skillId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(skillId))
            return;

        string normalizedSkillId = skillId.Trim();
        ids.Add(normalizedSkillId);

        if (SkillRarityUtility.TryGetPairedVariantId(normalizedSkillId, out string pairedSkillId))
            ids.Add(pairedSkillId);
    }

    private static void AddRelicId(HashSet<string> ids, string relicId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(relicId))
            return;

        ids.Add(relicId.Trim());
    }

    private static bool ContainsId(IReadOnlyList<string> ids, string targetId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(targetId))
            return false;

        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i]?.Trim(), targetId.Trim(), System.StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsSameId(string value, string targetId)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               !string.IsNullOrWhiteSpace(targetId) &&
               string.Equals(value.Trim(), targetId.Trim(), System.StringComparison.Ordinal);
    }

    private readonly struct OwnedSkillReference
    {
        public OwnedSkillReference(
            string skillId,
            CharacterRuntimeData character,
            int equippedIndex,
            int inventoryIndex)
        {
            SkillId = skillId;
            Character = character;
            EquippedIndex = equippedIndex;
            InventoryIndex = inventoryIndex;
        }

        public string SkillId { get; }
        public CharacterRuntimeData Character { get; }
        public int EquippedIndex { get; }
        public int InventoryIndex { get; }
    }

    private bool CanSelectChoice(EventData choice)
    {
        if (choice == null || string.IsNullOrWhiteSpace(choice.SelectCondition))
            return true;

        string condition = choice.SelectCondition;

        if (Contains(condition, "??") && Contains(condition, "??"))
            return eventChoiceSessionState.AccumulatedRemnant > 0;

        if (Contains(condition, "??") && Contains(condition, "??"))
            return HasAnyOwnedRelic();

        return true;
    }

    private bool HasAnyOwnedRelic()
    {
        BattleRuntimeData battleRuntime = DataManager.Instance?.BattleRuntimeStore?.GetOrCreate();
        if (battleRuntime?.OwnedRelicIds != null && battleRuntime.OwnedRelicIds.Count > 0)
            return true;

        foreach (CharacterRuntimeData character in EnumeratePartyCharacters())
        {
            if (character?.EquippedRelicIds == null)
                continue;

            for (int i = 0; i < character.EquippedRelicIds.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(character.EquippedRelicIds[i]))
                    return true;
            }
        }

        return false;
    }

    private int RollThreeSixSidedDice()
    {
        return EventNodeRandomState.Die(EventMap) +
               EventNodeRandomState.Die(EventMap) +
               EventNodeRandomState.Die(EventMap);
    }

    private int[] RollThreeSixSidedDiceFaces()
    {
        return new[]
        {
            EventNodeRandomState.Die(EventMap),
            EventNodeRandomState.Die(EventMap),
            EventNodeRandomState.Die(EventMap)
        };
    }

    private bool RollChance(string successRate)
    {
        if (!TryParsePercentage(successRate, out float rate))
            rate = 1f;

        int roll = EventMap?.GetEventRandom()?.Chance.Range(0, 10000) ?? BattleRandom.Range(0, 10000);
        return roll < Mathf.RoundToInt(rate * 10000f);
    }

    private bool IsDiceSuccess(int diceRoll, string condition)
    {
        if (string.IsNullOrWhiteSpace(condition))
            return true;

        string[] ranges = condition.Split(new[] { ',', '/' }, System.StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < ranges.Length; i++)
        {
            if (TryParseRange(ranges[i], out int min, out int max) &&
                diceRoll >= min &&
                diceRoll <= max)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryParseRange(string text, out int min, out int max)
    {
        min = 0;
        max = 0;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Trim().Replace("~", "-");
        string[] parts = normalized.Split(new[] { '-' }, System.StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 1 && int.TryParse(parts[0].Trim(), out int single))
        {
            min = single;
            max = single;
            return true;
        }

        if (parts.Length != 2)
            return false;

        if (!int.TryParse(parts[0].Trim(), out min) ||
            !int.TryParse(parts[1].Trim(), out max))
        {
            return false;
        }

        if (min > max)
            (min, max) = (max, min);

        return true;
    }

    private bool TryParsePercentage(string value, out float rate)
    {
        rate = 0f;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        string normalized = value.Trim().Replace("%", string.Empty);

        if (!float.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out float parsed))
            return false;

        rate = Mathf.Clamp01(parsed > 1f ? parsed / 100f : parsed);
        return true;
    }

    private static bool TryParseSignedValue(string value, out int amount)
    {
        amount = 0;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        MatchCollection matches = Regex.Matches(value, @"[+-]?\d+");
        if (matches.Count == 0)
            return false;

        return int.TryParse(matches[matches.Count - 1].Value, out amount);
    }

    private static bool SameToken(string left, string right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDiceChoice(EventData choice)
    {
        return choice != null && SameToken(choice.ChoiceType, "Dice");
    }

    private static bool Contains(string source, string value)
    {
        return !string.IsNullOrWhiteSpace(source) &&
               !string.IsNullOrWhiteSpace(value) &&
               source.IndexOf(value, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string BuildResultSummary(EventData choice)
    {
        if (choice == null)
            return string.Empty;

        List<string> parts = new();

        if (!string.IsNullOrWhiteSpace(choice.ResultType))
            parts.Add(choice.ResultType.Trim());

        if (!string.IsNullOrWhiteSpace(choice.ResultTarget))
            parts.Add(choice.ResultTarget.Trim());

        if (!string.IsNullOrWhiteSpace(choice.ResultValue))
            parts.Add(choice.ResultValue.Trim());

        return parts.Count > 0 ? string.Join(" / ", parts) : string.Empty;
    }

    private static string BuildChoiceLabel(EventData choice)
    {
        if (choice == null)
            return string.Empty;

        string name = choice.ChoiceName ?? string.Empty;

        if (string.IsNullOrWhiteSpace(choice.ChoiceDesc))
            return name;

        return $"{name}\n{choice.ChoiceDesc}";
    }

    private void EnsureDataEventReferences()
    {
        if (dataEventRoot == null)
        {
            Transform dataRoot = FindChildRecursive(transform, "DataEventRoot");
            if (dataRoot != null)
                dataEventRoot = dataRoot.gameObject;
        }

        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;

        if (eventNameText == null)
            eventNameText = FindText(searchRoot, "EventNameText");

        if (eventTitleText == null)
            eventTitleText = FindText(searchRoot, "EventTitleText");

        if (eventResultText == null)
            eventResultText = FindText(searchRoot, "EventResultText");

        // Dynamic event labels must not be overwritten by prefab localization writers.
        DisableStaticLocalizedText(eventNameText);
        DisableStaticLocalizedText(eventTitleText);
        DisableStaticLocalizedText(eventResultText);

        EnsureChoiceSlots();
        EnsureEquippedRelicSelectionPanel();
        EnsureSkillAwakenSelectionPanel();
        EnsureDiceRollPresenter();
        if (coinFlipPresenter == null) coinFlipPresenter = searchRoot.GetComponentInChildren<EventCoinFlipPresenter>(true);
        EnsureDustiumAcquireReferences();
    }


    private static void DisableStaticLocalizedText(TMP_Text target)
    {
        if (target == null)
            return;

        // Presenter-owned, data-driven text must not be rebound by the runtime
        // TMP auto-localizer when its visible string changes (including during typing).
        // LocalizationIgnore blocks static binding; this marker also blocks
        // automatic DynamicLocalizedTMPText attachment.
        if (target.GetComponent<LocalizationAutoBindingIgnore>() == null)
            target.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText.ProtectDynamicOwnership(target);
        DynamicLocalizedTMPText dynamicWriter = target.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    private void EnsureEquippedRelicSelectionPanel()
    {
        if (equippedRelicSelectionPanel != null)
            return;

        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;
        equippedRelicSelectionPanel =
            searchRoot.GetComponentInChildren<EventEquippedRelicSelectionPanelUI>(true);
    }

    private void EnsureSkillAwakenSelectionPanel()
    {
        if (skillAwakenSelectionPanel != null)
            return;

        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;
        skillAwakenSelectionPanel =
            searchRoot.GetComponentInChildren<EventSkillAwakenSelectionPanelUI>(true);
    }

    private void EnsureDiceRollPresenter()
    {
        if (diceRollPresenter != null)
            return;

        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;
        diceRollPresenter = searchRoot.GetComponentInChildren<EventDiceRollPresenter>(true);

        if (diceRollPresenter != null)
            diceRollPresenter.transform.SetAsLastSibling();
    }

    private void EnsureDustiumAcquireReferences()
    {
        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;

        if (dustiumAcquireRoot == null)
        {
            Transform dustium = FindChildRecursive(searchRoot, "Dustium");
            if (dustium != null)
                dustiumAcquireRoot = dustium as RectTransform;
        }

        if (dustiumAcquireRoot != null && dustiumAcquireValueText == null)
        {
            Transform value = FindChildRecursive(dustiumAcquireRoot, "Value");
            if (value != null)
                dustiumAcquireValueText = value.GetComponent<TMP_Text>();
        }

        if (goldHudTarget == null)
        {
            Transform target = FindChildRecursive(null, "GoldHud");
            if (target == null)
                target = FindChildRecursive(null, "GoldHub");
            if (target != null)
                goldHudTarget = target as RectTransform;
        }
    }

    private void BeginTerminalChoiceExitVisuals()
    {
        StopTerminalChoiceFade();
        SetChoiceSlotsInteractable(false);

        if (eventTitleText != null)
            eventTitleText.gameObject.SetActive(false);

        terminalChoiceFadeRoutine = StartCoroutine(FadeOutTerminalChoiceSlots());
    }

    private IEnumerator FadeOutTerminalChoiceSlots()
    {
        EnsureChoiceSlots();

        List<CanvasGroup> groups = new();
        if (choiceSlots != null)
        {
            for (int i = 0; i < choiceSlots.Length; i++)
            {
                EventChoiceSlotUI slot = choiceSlots[i];
                if (slot == null || !slot.gameObject.activeInHierarchy)
                    continue;

                CanvasGroup group = slot.GetComponent<CanvasGroup>();
                if (group == null)
                    group = slot.gameObject.AddComponent<CanvasGroup>();

                group.interactable = false;
                group.blocksRaycasts = false;
                groups.Add(group);
            }
        }

        if (groups.Count == 0)
        {
            terminalChoiceFadeRoutine = null;
            yield break;
        }

        float duration = Mathf.Max(0.01f, terminalChoiceFadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = 1f - t;

            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] != null)
                    groups[i].alpha = alpha;
            }

            yield return null;
        }

        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i] != null)
                groups[i].alpha = 0f;
        }

        terminalChoiceFadeRoutine = null;
    }

    private void ResetTerminalChoiceVisuals()
    {
        StopTerminalChoiceFade();
        EnsureChoiceSlots();

        if (eventTitleText != null)
            eventTitleText.gameObject.SetActive(!waitForEventEntranceReveal);

        if (choiceSlots == null)
            return;

        for (int i = 0; i < choiceSlots.Length; i++)
        {
            EventChoiceSlotUI slot = choiceSlots[i];
            if (slot == null)
                continue;

            CanvasGroup group = slot.GetComponent<CanvasGroup>();
            if (group == null)
                continue;

            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
    }

    private void StopTerminalChoiceFade()
    {
        if (terminalChoiceFadeRoutine == null)
            return;

        StopCoroutine(terminalChoiceFadeRoutine);
        terminalChoiceFadeRoutine = null;
    }

    private void EnsureChoiceSlots()
    {
        if (choiceSlots != null && choiceSlots.Length > 0)
            return;

        Transform searchRoot = dataEventRoot != null ? dataEventRoot.transform : transform;
        choiceSlots = searchRoot.GetComponentsInChildren<EventChoiceSlotUI>(true);
        SortChoiceSlotsByName(choiceSlots);
    }

    private static void SortChoiceSlotsByName(EventChoiceSlotUI[] slots)
    {
        if (slots == null || slots.Length <= 1)
            return;

        System.Array.Sort(slots, (left, right) =>
        {
            string leftName = left != null ? left.name : string.Empty;
            string rightName = right != null ? right.name : string.Empty;
            return string.CompareOrdinal(leftName, rightName);
        });
    }

    private TMP_Text FindText(Transform root, string targetName)
    {
        Transform target = FindChildRecursive(root, targetName);
        return target != null ? target.GetComponent<TMP_Text>() : null;
    }

    private void SetChoiceSlotsInteractable(bool interactable)
    {
        EnsureChoiceSlots();

        if (choiceSlots == null)
            return;

        for (int i = 0; i < choiceSlots.Length; i++)
            choiceSlots[i]?.SetInteractable(interactable);
    }

    private void ClearChoiceSlots()
    {
        EnsureChoiceSlots();

        if (choiceSlots == null)
            return;

        for (int i = 0; i < choiceSlots.Length; i++)
            choiceSlots[i]?.Clear();
    }

    private void EnsureReferences()
    {
        if (chestOpenButton == null)
            chestOpenButton = GetComponentInChildren<ChestOpenButton>(true);

        EnsureEventChoiceScrollViewReference();

        if (relicHoverInfoPanel == null)
        {
            Transform hoverPanel = FindChildRecursive(transform, "RelicHoverInfoPanel");
            if (hoverPanel != null)
                relicHoverInfoPanel = hoverPanel.gameObject;
        }

        if (relicHoverInfoPanel != null)
        {
            TMP_Text[] texts = relicHoverInfoPanel.GetComponentsInChildren<TMP_Text>(true);
            if (relicHoverNameText == null && texts.Length > 0)
                relicHoverNameText = texts[0];
            if (relicHoverDescText == null && texts.Length > 1)
                relicHoverDescText = texts[1];
        }

        if (relicFlyRoot == null)
        {
            Transform flyRoot = FindChildRecursive(transform, "RelicFlyRoot");
            if (flyRoot != null)
                relicFlyRoot = flyRoot as RectTransform;
        }

        if (relicFlyRoot != null && relicFlyIconImage == null)
            relicFlyIconImage = relicFlyRoot.GetComponentInChildren<Image>(true);

        if (relicSettingButtonTarget == null)
        {
            Transform settingTarget = FindChildRecursive(null, "RelicSettingButton");
            if (settingTarget != null)
                relicSettingButtonTarget = settingTarget as RectTransform;
        }

        if (backgroundRoot == null)
        {
            Transform backgroundTransform = FindChildRecursive(transform, "background");

            if (backgroundTransform != null)
                backgroundRoot = backgroundTransform;
        }

        EnsureRewardPanelReference();
        EnsureNextButtonRoot();
        EnsureDustiumAcquireReferences();
        CacheDustiumAcquireOriginalState();
    }

    private void EnsureEventChoiceScrollViewReference()
    {
        if (eventChoiceScrollView != null)
            return;

        Transform scrollViewTransform = FindChildRecursive(transform, "Scroll View");
        if (scrollViewTransform != null)
            eventChoiceScrollView = scrollViewTransform as RectTransform;
    }

    private void EnsureEventChoiceGradationReference()
    {
        if (eventChoiceGradation != null)
            return;

        Transform gradationTransform = FindChildRecursive(transform, "Gradation");
        if (gradationTransform != null)
            eventChoiceGradation = gradationTransform as RectTransform;
    }

    private static void SetLocalY(RectTransform target, float y)
    {
        if (target == null) return;
        Vector2 position = target.anchoredPosition;
        position.y = y;
        target.anchoredPosition = position;
    }

    private void SetEventPanelY(float y)
    {
        SetLocalY(transform as RectTransform, y);
    }

    private void ResetEventChoiceScrollViewPosition()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceGradationReference();
        StopEventChoiceScrollViewAnimation();

        SetEventPanelY(eventPanelStartY);
        SetLocalY(eventChoiceScrollView, 0f);

        if (eventChoiceGradation != null)
        {
            Vector2 gradationPosition = eventChoiceGradation.anchoredPosition;
            gradationPosition.y = eventChoiceGradationStartY;
            eventChoiceGradation.anchoredPosition = gradationPosition;
        }
    }

    // ?? ?? ?? ?? ??? ???? ??? ??? ???/?????? ????.
    private void HideEventChoicesUntilEntrance()
    {
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        if (eventChoiceScrollCanvasGroup != null)
        {
            eventChoiceScrollCanvasGroup.alpha = 0f;
            eventChoiceScrollCanvasGroup.interactable = false;
            eventChoiceScrollCanvasGroup.blocksRaycasts = false;
        }
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = 0f;
    }

    private void ResetEventChoiceScrollViewVisualState()
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();

        if (eventChoiceScrollView == null)
            return;

        eventChoiceScrollView.gameObject.SetActive(true);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(true);

        if (eventChoiceScrollCanvasGroup == null)
            return;

        // ?? ??? ???? ???? ???? ?? ???.
        // (??? ?? ??? ????, ??? ??? ?? ?? ??? ?? 0?? ???? ??? ????.)
        bool hideUntilEntrance = waitForEventEntranceReveal;
        eventChoiceScrollCanvasGroup.alpha = hideUntilEntrance ? 0f : 1f;
        eventChoiceScrollCanvasGroup.interactable = !hideUntilEntrance;
        eventChoiceScrollCanvasGroup.blocksRaycasts = !hideUntilEntrance;

        if (eventChoiceGradationCanvasGroup != null)
        {
            eventChoiceGradationCanvasGroup.alpha = hideUntilEntrance ? 0f : 1f;
            eventChoiceGradationCanvasGroup.interactable = false;
            eventChoiceGradationCanvasGroup.blocksRaycasts = false;
        }

        EnsureEventTitleCanvasGroup();
        if (eventTitleCanvasGroup != null)
        {
            eventTitleCanvasGroup.alpha = 1f;
            eventTitleCanvasGroup.interactable = true;
            eventTitleCanvasGroup.blocksRaycasts = true;
        }
    }

    public void PlayEventChoiceEntranceAnimation()
    {
        if (!isActiveAndEnabled || !isDataEventActive || !waitForEventEntranceReveal)
            return;

        waitForEventEntranceReveal = false;
        StopEventEntranceTitleRoutine();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        if (eventChoiceScrollCanvasGroup != null)
        {
            eventChoiceScrollCanvasGroup.alpha = 0f;
            eventChoiceScrollCanvasGroup.blocksRaycasts = false;
            eventChoiceScrollCanvasGroup.interactable = false;
        }
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = 0f;
        SetChoiceSlotsInteractable(false);
        eventEntranceTitleRoutine = StartCoroutine(PlayEventEntranceTitleRoutine());
        StartEventChoiceScrollViewAnimation(enteringRoom: true);
    }

    private void StartChainedEventReveal(bool hasChoices)
    {
        if (!isActiveAndEnabled) return;
        chainedEventRevealRoutine = StartCoroutine(RevealChainedEventRoutine(hasChoices));
    }

    private IEnumerator RevealChainedEventRoutine(bool hasChoices)
    {
        EnsureEventTitleCanvasGroup();
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();
        if (eventChoiceScrollCanvasGroup != null)
        {
            eventChoiceScrollCanvasGroup.alpha = 0f;
            eventChoiceScrollCanvasGroup.blocksRaycasts = false;
            eventChoiceScrollCanvasGroup.interactable = false;
        }
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = 0f;
        SetChoiceSlotsInteractable(false);
        if (eventChoiceScrollView != null) eventChoiceScrollView.gameObject.SetActive(false);
        if (eventChoiceGradation != null) eventChoiceGradation.gameObject.SetActive(false);
        if (eventTitleText != null)
        {
            eventTitleText.gameObject.SetActive(true);
            if (eventTitleCanvasGroup != null) eventTitleCanvasGroup.alpha = 1f;
            eventTitleText.maxVisibleCharacters = 0;
            if (chainedTitlePause > 0f) yield return new WaitForSecondsRealtime(chainedTitlePause);
            yield return RevealTitle(eventTitleText, eventTitleCharacterInterval);
        }
        chainedEventRevealRoutine = null;
        if (hasChoices && isActiveAndEnabled && isDataEventActive && !isEventResolved)
            StartEventChoiceScrollViewAnimation();
    }

    // Use elapsed time so a slow frame does not add a full frame per character.
    internal static IEnumerator RevealTitle(TMP_Text title, float interval)
    {
        if (title == null) yield break;
        int first = Mathf.Max(1, title.maxVisibleCharacters);
        double seconds = Mathf.Max(0.001f, interval);
        double start = Time.realtimeSinceStartupAsDouble;
        string measured = null;
        int count = 0;
        while (title != null && title.gameObject.activeInHierarchy)
        {
            if (measured != title.text)
            {
                LocaleTMPFontGuard.Prepare(title);
                title.ForceMeshUpdate();
                measured = title.text;
                count = title.textInfo.characterCount;
            }

            double visible = first + Math.Floor((Time.realtimeSinceStartupAsDouble - start) / seconds);
            if (visible >= count)
            {
                title.maxVisibleCharacters = int.MaxValue;
                yield break;
            }
            title.maxVisibleCharacters = (int)visible;
            yield return null;
        }
    }

    private IEnumerator PlayEventEntranceTitleRoutine()
    {
        if (eventTitleText != null)
        {
            eventTitleText.gameObject.SetActive(true);
            eventTitleText.maxVisibleCharacters = 0;
            yield return RevealTitle(eventTitleText, eventTitleCharacterInterval);
        }

        // ???? ? ?? ???? ?? ??? ?? ?? ? ?????.
        while (BattleMapIntroText.IsAnyPlayingOrVisible())
            yield return null;

        // MapRuntimeStore.CurrentMapId can lag behind an event room restored from a save.
        // The event definition is already bound here, so recognize the tutorial chest by
        // its EventId as well as the map ID, for both normal entry and resumed entry.
        string currentMapId = DataManager.Instance?.MapRuntimeStore?.Get()?.CurrentMapId;
        string currentEventId = EventIdUtility.Normalize(currentEventDefinition?.EventId ?? pendingEventId);
        bool isFirstTutorialEvent =
            string.Equals(currentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.KayaEvent),
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentEventId, "Event_T_01", StringComparison.OrdinalIgnoreCase);
        bool isSecondTutorialEvent =
            string.Equals(currentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.HazeEvent),
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(currentEventId, "Event_T_02", StringComparison.OrdinalIgnoreCase);
        if ((isFirstTutorialEvent || isSecondTutorialEvent) && isActiveAndEnabled && isDataEventActive && !isEventResolved)
        {
            bool isHazeEvent = isSecondTutorialEvent && !isFirstTutorialEvent;
            if (TutorialMapRoute.ShowTutorial)
            {
                TutorialBattleSequence sequence = FindFirstObjectByType<TutorialBattleSequence>(FindObjectsInactive.Include);
                if (sequence == null)
                {
                    BattleSceneController scene = FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
                    if (scene != null)
                        sequence = scene.gameObject.AddComponent<TutorialBattleSequence>();
                }

                if (sequence != null)
                {
                    if (isHazeEvent)
                        yield return sequence.PlaySecondEventEntranceDialogue();
                    else
                        yield return sequence.PlayFirstEventEntranceDialogue();
                }
                else
                    Debug.LogError($"[EventRoomController] Tutorial dialogue controller missing for {currentEventId}.", this);
            }

            pendingTutorialEventGuide = TutorialMapRoute.ShowTutorialGuide &&
                isActiveAndEnabled && isDataEventActive && !isEventResolved;
            pendingTutorialEventGuideIndex = pendingTutorialEventGuide
                ? (isHazeEvent ? "Index05" : "Index03")
                : null;
        }

        eventEntranceTitleRoutine = null;
    }

    private void StopEventEntranceTitleRoutine()
    {
        if (eventEntranceTitleRoutine != null)
        {
            StopCoroutine(eventEntranceTitleRoutine);
            eventEntranceTitleRoutine = null;
        }
        if (eventTitleText != null)
            eventTitleText.maxVisibleCharacters = int.MaxValue;
    }

    private void StartEventChoiceScrollViewAnimation(bool enteringRoom = false)
    {
        EnsureEventChoiceScrollViewReference();
        EnsureEventChoiceGradationReference();
        StopEventChoiceScrollViewAnimation();

        if (eventChoiceScrollView == null || !isActiveAndEnabled)
            return;

        eventChoiceScrollMoveRoutine = StartCoroutine(MoveEventChoiceScrollViewRoutine(enteringRoom));
    }

    private void StopEventChoiceScrollViewAnimation()
    {
        if (eventChoiceScrollMoveRoutine == null)
            return;

        StopCoroutine(eventChoiceScrollMoveRoutine);
        eventChoiceScrollMoveRoutine = null;
    }

    private IEnumerator MoveEventChoiceScrollViewRoutine(bool enteringRoom)
    {
        EnsureEventChoiceScrollCanvasGroup();
        EnsureEventChoiceGradationCanvasGroup();

        bool showChoices = !isEventResolved && !isEventRewardPanelOpen && !waitingForEvent06ShopClose;
        eventChoiceScrollView.gameObject.SetActive(showChoices);
        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(showChoices);

        if (eventChoiceScrollCanvasGroup != null)
        {
            eventChoiceScrollCanvasGroup.alpha = 0f;
            eventChoiceScrollCanvasGroup.interactable = false;
            eventChoiceScrollCanvasGroup.blocksRaycasts = false;
        }

        if (eventChoiceGradationCanvasGroup != null)
        {
            eventChoiceGradationCanvasGroup.alpha = 0f;
            eventChoiceGradationCanvasGroup.interactable = false;
            eventChoiceGradationCanvasGroup.blocksRaycasts = false;
        }

        // ?? ??? ?? ???? ???? ?????.
        SetLocalY(eventChoiceScrollView, enteringRoom ? eventChoiceEnterOffsetY : 0f);

        if (eventChoiceGradation != null)
        {
            Vector2 gradationPosition = eventChoiceGradation.anchoredPosition;
            gradationPosition.y = eventChoiceGradationStartY;
            eventChoiceGradation.anchoredPosition = gradationPosition;
        }

        yield return null;

        float duration = Mathf.Max(0.01f, eventChoiceScrollMoveDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = Mathf.SmoothStep(0f, 1f, t);

            if (enteringRoom)
            {
                SetEventPanelY(Mathf.Lerp(eventPanelStartY, BattleSceneController.VisiblePanelY, easedT));
                SetLocalY(eventChoiceScrollView, Mathf.Lerp(eventChoiceEnterOffsetY, 0f, easedT));
            }

            if (eventChoiceGradation != null)
            {
                Vector2 gradationPosition = eventChoiceGradation.anchoredPosition;
                gradationPosition.y = Mathf.Lerp(eventChoiceGradationStartY, eventChoiceGradationEndY, easedT);
                eventChoiceGradation.anchoredPosition = gradationPosition;
            }

            if (eventChoiceScrollCanvasGroup != null)
                eventChoiceScrollCanvasGroup.alpha = easedT;
            if (eventChoiceGradationCanvasGroup != null)
                eventChoiceGradationCanvasGroup.alpha = easedT;

            yield return null;
        }

        if (enteringRoom)
        {
            SetEventPanelY(BattleSceneController.VisiblePanelY);
            SetLocalY(eventChoiceScrollView, 0f);
        }

        if (eventChoiceGradation != null)
        {
            Vector2 gradationPosition = eventChoiceGradation.anchoredPosition;
            gradationPosition.y = eventChoiceGradationEndY;
            eventChoiceGradation.anchoredPosition = gradationPosition;
        }

        if (eventChoiceScrollCanvasGroup != null)
            eventChoiceScrollCanvasGroup.alpha = 1f;
        if (eventChoiceGradationCanvasGroup != null)
            eventChoiceGradationCanvasGroup.alpha = 1f;

        // The title, room intro and tutorial dialogue can outlast the panel movement.
        while (enteringRoom && eventEntranceTitleRoutine != null)
            yield return null;

        if (!showChoices)
        {
            eventChoiceScrollMoveRoutine = null;
            yield break;
        }

        // Show the tutorial guide only after the choices have finished sliding up.
        // Keep the choices non-interactable until the modal guide closes.
        if (pendingTutorialEventGuide)
        {
            pendingTutorialEventGuide = false;
            string guideIndex = pendingTutorialEventGuideIndex;
            pendingTutorialEventGuideIndex = null;
            BattleSceneController scene = FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
            if (scene != null && !string.IsNullOrEmpty(guideIndex))
            {
                scene.SpawnTutorialGuideAfterDialogue(guideIndex);
                yield return null;
                while (TutorialGuideController.IsModalOpen && isActiveAndEnabled && !isEventResolved)
                    yield return null;
            }
            else
                Debug.LogError($"[EventRoomController] BattleSceneController missing or tutorial guide not selected: {guideIndex}.", this);
        }

        if (isActiveAndEnabled && isDataEventActive && !isEventResolved)
        {
            if (eventChoiceScrollCanvasGroup != null)
            {
                eventChoiceScrollCanvasGroup.interactable = true;
                eventChoiceScrollCanvasGroup.blocksRaycasts = true;
            }
            SetChoiceSlotsInteractable(true);
        }
        eventChoiceScrollMoveRoutine = null;
    }

    private void EnsureNextButtonRoot()
    {
        // Use the single shared button currently assigned to BattleRewardPanelUI.
        EnsureRewardPanelReference();
        Button sharedButton = rewardPanel != null ? rewardPanel.SharedNextButton : null;
        if (sharedButton != null)
        {
            nextButtonRoot = sharedButton.gameObject;
            nextButton = sharedButton;
            return;
        }

        // Fallback for scene variants where the reward panel is not present.
        if (nextButtonRoot == null)
        {
            Transform nextButtonTransform = FindChildRecursive(transform, "NextButton");
            if (nextButtonTransform != null)
                nextButtonRoot = nextButtonTransform.gameObject;
        }

        if (nextButtonRoot != null && (nextButton == null || nextButton.gameObject != nextButtonRoot))
            nextButton = nextButtonRoot.GetComponent<Button>();
    }

    private void BindChestEvents()
    {
        if (chestOpenButton == null)
            return;

        chestOpenButton.Opened -= NotifyChestOpened;
        chestOpenButton.RewardPointerEntered -= ShowRelicHoverInfo;
        chestOpenButton.RewardPointerExited -= HideRelicHoverInfo;
        chestOpenButton.RewardClaimed -= OnRelicRewardClaimed;

        chestOpenButton.Opened += NotifyChestOpened;
        chestOpenButton.RewardPointerEntered += ShowRelicHoverInfo;
        chestOpenButton.RewardPointerExited += HideRelicHoverInfo;
        chestOpenButton.RewardClaimed += OnRelicRewardClaimed;
    }

    private void UnbindChestEvents()
    {
        if (chestOpenButton == null)
            return;

        chestOpenButton.Opened -= NotifyChestOpened;
        chestOpenButton.RewardPointerEntered -= ShowRelicHoverInfo;
        chestOpenButton.RewardPointerExited -= HideRelicHoverInfo;
        chestOpenButton.RewardClaimed -= OnRelicRewardClaimed;
    }

    private void BindNextButton()
    {
        EnsureNextButtonRoot();

        if (nextButton == null)
            return;

        nextButton.onClick.RemoveListener(OnNextButtonClicked);
        nextButton.onClick.AddListener(OnNextButtonClicked);
    }

    private void CancelAutoReturn()
    {
        if (autoReturnRoutine != null)
            StopCoroutine(autoReturnRoutine);
        autoReturnRoutine = null;
    }

    private bool carryResultTitle;

    internal void PrepareResultTitleOnMap(BattleMapPanel map)
    {
        if (carryResultTitle && eventTitleText != null)
            map.PrepareResultTitle(eventTitleText, eventTitleCharacterInterval, resultReadSeconds);
    }

    private IEnumerator ReturnAfterResult()
    {
        // LoadEventDefinition schedules the title reveal after binding the result.
        yield return null;
        BattleSceneController scene = Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
        float elapsed = 0f;
        while (isDataEventActive && isEventResolved)
        {
            if (isEventRewardPanelOpen || waitingForEvent06ShopClose || pendingEvent06ShopOpen ||
                isSelectingEquippedRelicCost || isSelectingSkillAwaken || waitForEventEntranceReveal ||
                eventEntranceTitleRoutine != null || chainedEventRevealRoutine != null ||
                terminalChoiceFadeRoutine != null || event04ResultTitleFadeRoutine != null ||
                event06ResultUiRoutine != null || coinResultWaitingForVisual ||
                TutorialGuideController.IsModalOpen ||
                (scene != null && (scene.IsRoomChangePending || scene.IsRoomTransitionCoverPlaying)))
            {
                elapsed = 0f;
            }
            else if ((elapsed += Time.unscaledDeltaTime) >= resultReadSeconds)
            {
                // ?? ?? ???? ? ???? ??? ?? ?? ??? ?????.
                yield return FadeOutResultTitleBeforeReturn();
                autoReturnRoutine = null;
                carryResultTitle = false;
                FinishEvent();
                yield break;
            }
            yield return null;
        }
        autoReturnRoutine = null;
    }

    private IEnumerator FadeOutResultTitleBeforeReturn()
    {
        EnsureEventTitleCanvasGroup();
        if (eventTitleCanvasGroup == null || resultTitleFadeOutSeconds <= 0f)
            yield break;

        float startAlpha = eventTitleCanvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < resultTitleFadeOutSeconds && eventTitleCanvasGroup != null)
        {
            elapsed += Time.unscaledDeltaTime;
            eventTitleCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(elapsed / resultTitleFadeOutSeconds));
            yield return null;
        }

        if (eventTitleCanvasGroup != null)
            eventTitleCanvasGroup.alpha = 0f;
    }

    private void SetNextButtonVisible(bool visible)
    {
        CancelAutoReturn();
        if (isDataEventActive)
        {
            showingEventContinue = false;
            if (nextButton != null)
                nextButton.onClick.RemoveListener(OnNextButtonClicked);
            if (nextButtonRoot != null && !isEventRewardPanelOpen)
                nextButtonRoot.SetActive(false);
            if (visible && isEventResolved && isActiveAndEnabled)
            {
                HideEventChoiceGradationImmediate();
                autoReturnRoutine = StartCoroutine(ReturnAfterResult());
            }
            return;
        }

        EnsureNextButtonRoot();
        showingEventContinue = visible;

        if (nextButtonRoot != null)
        {
            if (visible && nextButton != null)
            {
                // The shared NextButton is also used by the battle reward screen.
                // Find its actual caption, not an arbitrary TMP component in the button.
                Transform captionTransform = FindChildRecursive(nextButton.transform, "Text (TMP)");
                TMP_Text label = captionTransform != null
                    ? captionTransform.GetComponent<TMP_Text>()
                    : nextButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    // The caption is controlled by the active screen. A static localizer
                    // must not restore the reward label after the event sets 'Continue'.
                    DisableStaticLocalizedText(label);
                    label.text = GameLocalization.Get("common.proceed", "진행");
                }
                BattleRewardPanelUI.UnlockNextButtonVisual(nextButton);
                nextButton.interactable = true;
                BindNextButton();
            }
            nextButtonRoot.SetActive(visible);
        }

        // NextButton? ???? ???? ??? ?? ?????? ?? ??? ?????.
        if (visible)
            HideEventChoiceGradationImmediate();
    }

    private void HideEventChoiceGradationImmediate()
    {
        EnsureEventChoiceGradationCanvasGroup();

        if (eventChoiceGradationCanvasGroup != null)
        {
            eventChoiceGradationCanvasGroup.alpha = 0f;
            eventChoiceGradationCanvasGroup.interactable = false;
            eventChoiceGradationCanvasGroup.blocksRaycasts = false;
        }

        if (eventChoiceGradation != null)
            eventChoiceGradation.gameObject.SetActive(false);
    }

    private void SetChestRootVisible(bool visible)
    {
        if (chestOpenButton != null)
            chestOpenButton.gameObject.SetActive(visible);
    }

    private void SetDataEventRootVisible(bool visible)
    {
        // Rotation/Event now hosts the controller as well as the UI.
        if (dataEventRoot != null && dataEventRoot != gameObject)
            dataEventRoot.SetActive(visible);
    }

    private void ReturnToMap()
    {
        ReturnToMap(null);
    }

    private void ReturnToMap(System.Action onCovered)
    {
        BattleSceneController sceneController =
            Object.FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);

        if (sceneController != null)
        {
            if (TryContinueTutorialRoute(sceneController, onCovered))
                return;

            BattleRewardPanelUI.LockNextButtonVisual(nextButton);
            sceneController.ReturnToMap(onCovered);
        }
        else
            Debug.LogWarning("[EventRoomController] BattleSceneController not found");
    }

    private void DestroyGeneratedObject(GameObject target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private void HideRelicFlyObjects()
    {
        ResetRelicFlyRootTransform();

        if (relicFlyRoot != null)
            relicFlyRoot.gameObject.SetActive(false);

        if (relicFlyHighlight != null)
            relicFlyHighlight.SetActive(false);

        if (relicSettingGuideText != null)
            relicSettingGuideText.gameObject.SetActive(false);
    }


    private void CacheRelicFlyRootOriginalState()
    {
        if (relicFlyRoot == null || hasRelicFlyRootOriginalState)
            return;

        relicFlyRootOriginalAnchoredPosition = relicFlyRoot.anchoredPosition;
        relicFlyRootOriginalLocalScale = relicFlyRoot.localScale;
        hasRelicFlyRootOriginalState = true;
    }

    private void ResetRelicFlyRootTransform()
    {
        if (relicFlyRoot == null)
            return;

        CacheRelicFlyRootOriginalState();

        if (!hasRelicFlyRootOriginalState)
            return;

        relicFlyRoot.anchoredPosition = relicFlyRootOriginalAnchoredPosition;
        relicFlyRoot.localScale = relicFlyRootOriginalLocalScale;
    }

    private Sprite GetRelicSprite(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId))
            return null;

        if (DataManager.Instance == null || DataManager.Instance.RelicIconDatabase == null)
            return null;

        if (!DataManager.Instance.RelicIconDatabase.TryGetIcon(relicId, out Sprite icon))
            return null;

        return icon;
    }

    private void PlayAcquireSfx()
    {
        if (!playAcquireSfx || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(acquireSfxId);
    }

    private IEnumerator ScaleRelicRoutine(float from, float to, float duration)
    {
        if (relicFlyRoot == null)
            yield break;

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float scale = Mathf.Lerp(from, to, EaseOutCubic(t));
            relicFlyRoot.localScale = Vector3.one * scale;
            yield return null;
        }

        relicFlyRoot.localScale = Vector3.one * to;
    }

    private IEnumerator FlyRelicToSettingButtonRoutine()
    {
        if (relicFlyRoot == null || relicSettingButtonTarget == null)
            yield break;

        Vector2 start = relicFlyRoot.anchoredPosition;
        Vector2 end = GetTargetLocalPosition(relicFlyRoot, relicSettingButtonTarget);
        Vector2 control = (start + end) * 0.5f + Vector2.up * relicCurveHeight;

        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, relicFlyDuration);

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = EaseInOutCubic(t);

            Vector2 p1 = Vector2.Lerp(start, control, eased);
            Vector2 p2 = Vector2.Lerp(control, end, eased);

            relicFlyRoot.anchoredPosition = Vector2.Lerp(p1, p2, eased);
            relicFlyRoot.localScale = Vector3.one * Mathf.Lerp(relicBigScale, relicEndScale, eased);

            yield return null;
        }

        relicFlyRoot.anchoredPosition = end;
        relicFlyRoot.localScale = Vector3.one * relicEndScale;
    }

    private Vector2 GetTargetLocalPosition(RectTransform movingRect, RectTransform targetRect)
    {
        RectTransform parentRect = movingRect.parent as RectTransform;

        if (parentRect == null || targetRect == null)
            return movingRect.anchoredPosition;

        Canvas canvas = movingRect.GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        Vector3[] corners = new Vector3[4];
        targetRect.GetWorldCorners(corners);

        Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, worldCenter);

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            screenPoint,
            uiCamera,
            out Vector2 localPoint))
        {
            return localPoint;
        }

        return movingRect.anchoredPosition;
    }

    private void ApplyBackgroundSorting()
    {
        if (backgroundRoot == null)
            return;

        Renderer[] renderers = backgroundRoot.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].sortingOrder = backgroundSortingOrder;
        }
    }

    private Transform FindChildRecursive(Transform root, string targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
            return null;

        if (root == null)
        {
            Transform[] allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                if (allTransforms[i] != null && string.Equals(allTransforms[i].name, targetName, System.StringComparison.Ordinal))
                    return allTransforms[i];
            }

            return null;
        }

        if (string.Equals(root.name, targetName, System.StringComparison.Ordinal))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform result = FindChildRecursive(root.GetChild(i), targetName);

            if (result != null)
                return result;
        }

        return null;
    }

    private void CompleteCurrentNode()
    {
        if (DataManager.Instance == null)
            return;

        MapRuntimeData runtime = DataManager.Instance.MapRuntimeStore.Get();

        if (runtime == null)
            return;

        string nodeKey = runtime.CurrentNodeIndex.ToString();

        if (!runtime.ClearedMapIds.Contains(nodeKey))
            runtime.ClearedMapIds.Add(nodeKey);

        if (!runtime.VisitedMapIds.Contains(nodeKey))
            runtime.VisitedMapIds.Add(nodeKey);

        DataManager.Instance.MapRuntimeStore.Set(runtime);
        SaveSystem.Instance?.ClearBattleRoomResumeState();
        SaveSystem.Instance?.SaveCheckpoint();

        RelicTrace.Log(
            $"[EventRoomController] Complete Node / Node:{runtime.CurrentNodeIndex} / Map:{runtime.CurrentMapId}"
        );
    }

    private float EaseOutCubic(float t)
    {
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    private float EaseInOutCubic(float t)
    {
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}
