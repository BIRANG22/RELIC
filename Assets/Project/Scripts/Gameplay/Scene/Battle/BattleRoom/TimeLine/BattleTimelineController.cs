using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum PlayerReservationHistoryAction
{
    Undo,
    Redo
}

public class BattleTimelineController : MonoBehaviour
{
    [Header("Selection Cancel Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string selectionCancelSfxId = AudioIds.Sfx.BattleSkillResetCancel;
    [Header("Character Change Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string characterChangeSfxId = AudioIds.Sfx.NormalButtonClick;
    private const int MaxMonsterCommandsPerSlot = 2;
    public static event System.Action<CharacterRuntimeData> CharacterSelectionChanged;

    [Header("Timeline")]
    [Tooltip("전투 구조 호환용 TimelineBar입니다. 비어 있으면 TimelineBar1을 사용합니다.")]
    [SerializeField] private BattleTimelineBarUI timelineBarUI;
    [Tooltip("홀수 턴의 예약 표시를 담당하는 TimelineBar입니다.")]
    [SerializeField] private BattleTimelineBarUI timelineBarUI1;
    [Tooltip("짝수 턴의 예약 표시를 담당하는 TimelineBar입니다.")]
    [SerializeField] private BattleTimelineBarUI timelineBarUI2;
    [SerializeField] private ReserveTurnSlotUI[] reserveSlots;

    [Header("Flip Timeline Icon")]
    [Tooltip("Flip 행동을 타임라인에 표시할 때 사용하는 전용 이미지입니다.")]
    [SerializeField] private Sprite flipTimelineIcon;

    [Header("Reservation Preview")]
    [SerializeField] private PlayerSkillReservationController playerSkillReservationController;

    [Header("MoveGhostPreview")]
    [SerializeField] private MoveGhostPreview moveGhostPreview;
    private readonly HashSet<string> stationaryFlipPreviewCharacters = new HashSet<string>();

    [Header("Grid")]
    [SerializeField] private GridManager gridManager;

    [Header("Selected Slot Text")]
    [SerializeField] private TMP_Text selectedSlotValueText;
    [SerializeField] private string emptySelectedSlotText = "-";
    [SerializeField] private bool autoFindSelectedSlotValueText = true;

    [Header("Selected Slot Effect")]
    [SerializeField] private Transform selectedSlotEffect;
    [SerializeField] private bool autoFindSelectedSlotEffect = true;
    [SerializeField] private string selectedSlotEffectObjectName = "Effect";
    [SerializeField] private float selectedSlotEffectRotateStepZ = -60f;
    [SerializeField] private float selectedSlotEffectDuration = 0.08f;
    [SerializeField] private bool useUnscaledTimeForSelectedSlotEffect = true;

    [Header("Selected Slot Gear Effects")]
    [SerializeField] private Transform selectedSlotLargeGearEffect;
    [SerializeField] private bool autoFindSelectedSlotLargeGearEffect = false;
    [SerializeField] private string selectedSlotLargeGearEffectObjectName = "LargeGear";
    [SerializeField] private float selectedSlotLargeGearRotateStepZ = 30f;
    [SerializeField] private Transform selectedSlotSmallGearEffect;
    [SerializeField] private bool autoFindSelectedSlotSmallGearEffect = false;
    [SerializeField] private string selectedSlotSmallGearEffectObjectName = "SmallGear";
    [SerializeField] private float selectedSlotSmallGearRotateStepZ = -90f;

    [Header("Selected Slot Effect SFX")]
    [SerializeField] private bool playSelectedSlotEffectSfx = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string selectedSlotEffectSfxId = AudioIds.Sfx.BattleTimelineSlotRotate;
    [SerializeField, Range(0f, 1f)] private float selectedSlotEffectSfxVolume = 1f;

    [Header("Slot Selection Lock")]
    [SerializeField] private bool showWarningWhenSlotSelectionLocked = false;

    [Header("Auto Slot Selection")]
    [SerializeField] private bool autoSelectFirstSlotWhenInputReady = true;
    [SerializeField] private int defaultSlotIndex = 0;

    [Header("Character Selection Camera Focus")]
    [SerializeField] private bool focusCameraOnCharacterSelect = true;
    [SerializeField] private bool focusCameraOnlyWhenInputReady = true;
    [SerializeField] private bool refocusSameCharacter = false;

    [Header("Keyboard Input")]
    [SerializeField] private bool enableKeyboardSlotMoveInput = true;
    [SerializeField] private Button previousTimelineSlotButton;
    [SerializeField] private Button nextTimelineSlotButton;
    [SerializeField] private BattleTurnExecutor turnExecutor;

    [Header("Timeline Bar Slide")]
    [SerializeField] private bool playTimelineSlotSlide = true;
    [Tooltip("전투 구조 호환용 이동 대상입니다. 비어 있으면 TimelineBar1 이동 대상을 사용합니다.")]
    [SerializeField] private RectTransform timelineBarSlideTarget;
    [Tooltip("홀수 턴에 사용하는 TimelineBar1 이동 대상입니다.")]
    [SerializeField] private RectTransform timelineBarSlideTarget1;
    [Tooltip("짝수 턴에 사용하는 TimelineBar2 이동 대상입니다.")]
    [SerializeField] private RectTransform timelineBarSlideTarget2;
    [Tooltip("대기 중인 TimelineBar를 현재 TimelineBar 오른쪽에 배치할 X 거리입니다.")]
    [SerializeField] private float standbyTimelineBarOffsetX = 1420f;
    [Tooltip("5개 슬롯이 모두 진행된 뒤 현재 TimelineBar가 도착하는 절대 X 위치입니다.")]
    [SerializeField] private float completedTurnTimelineBarPositionX = -1870f;
    [SerializeField] private float timelineSlotSlideDuration = 0.18f;
    [Tooltip("TurnMark와 Use_skill의 프레임 가림 애니메이션이 보이도록 가림 연출과 함께 이동할 때 사용하는 최소 시간입니다.")]
    [SerializeField] private float grindTimelineSlideDuration = 0.32f;
    [SerializeField] private bool useUnscaledTimeForTimelineSlotSlide = false;

    [Header("Timeline Bar Gear Rotation")]
    [SerializeField] private Transform leftLargeGear;
    [SerializeField] private float leftLargeGearRotateStepZ = 10f;
    [SerializeField] private Transform leftMediumGear;
    [SerializeField] private float leftMediumGearRotateStepZ = 15f;
    [SerializeField] private Transform leftSmallGear;
    [SerializeField] private float leftSmallGearRotateStepZ = -20f;
    [SerializeField] private Transform rightLargeGear1;
    [SerializeField] private float rightLargeGear1RotateStepZ = 10f;
    [SerializeField] private Transform rightLargeGear2;
    [SerializeField] private float rightLargeGear2RotateStepZ = -10f;
    [SerializeField] private Transform rightMediumGear;
    [SerializeField] private float rightMediumGearRotateStepZ = 15f;
    [SerializeField] private Transform rightSmallGear;
    [SerializeField] private float rightSmallGearRotateStepZ = -20f;

    [Header("Timeline Gear Tick SFX")]
    [SerializeField] private bool playTimelineGearTickSfx = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string timelineGearTickSfxId = "";
    [SerializeField, Range(0f, 1f)] private float timelineGearTickSfxVolume = 1f;

    [Header("Timeline Sprite Grind Animation")]
    [SerializeField] private BattleTimelineSpriteAnimationController timelineSpriteAnimationController;
    [SerializeField] private bool autoFindTimelineSpriteAnimationController = true;

    [Header("Timeline Grind Positions")]
    [Tooltip("슬롯별 TurnMark / Order01~05 갈림 위치는 현재 타임라인 디자인의 절대 X 좌표를 사용합니다.")]
    [SerializeField] private float timelineBarStartPositionX = -240f;

    private static readonly float[][] OrderGrindPositions =
    {
        new[] { -380f, -430f, -480f, -530f, -580f },
        new[] { -710f, -760f, -810f, -860f, -910f },
        new[] { -1030f, -1080f, -1130f, -1180f, -1230f },
        new[] { -1350f, -1400f, -1450f, -1500f, -1500f },
        new[] { -1670f, -1720f, -1770f, -1820f, -1870f }
    };

    [Header("Timeline Grind VFX")]
    [SerializeField] private GameObject timelineGrindVfxPrefab;
    [Tooltip("VFX를 마지막 자식으로 생성할 UI 캔버스 루트입니다. 비어 있으면 상위 BattleHUDCanvas를 자동으로 찾습니다.")]
    [SerializeField] private RectTransform timelineGrindVfxCanvasRoot;
    [Tooltip("BattleHUDCanvas 기준의 VFX UI 좌표입니다 (RectTransform anchoredPosition).")]
    [SerializeField] private Vector2 timelineGrindVfxAnchoredPosition = Vector2.zero;
    [SerializeField] private float timelineGrindVfxLifeTime = 2f;

    [Header("End Button Hover Rotation")]
    [SerializeField] private bool playEndButtonHoverRotation = true;
    [SerializeField] private bool autoBindEndButtonHoverRotationTarget = true;
    [SerializeField] private RectTransform endButtonHoverRotationTarget;
    [SerializeField] private string endButtonHoverRotationTargetName = "EndButton";
    [SerializeField] private float endButtonHoverRotationOffsetZ = -45f;
    [SerializeField] private float endButtonHoverRotationDuration = 0.12f;
    [SerializeField] private bool useUnscaledTimeForEndButtonHoverRotation = true;
    [SerializeField] private bool keepHoverUntilMouseLeavesEndGearBounds = true;
    [SerializeField] private float endButtonHoverBoundsPadding = 8f;

    [Header("End Button Hover SFX")]
    [SerializeField] private bool playEndButtonHoverSfx = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string endButtonHoverSfxId = AudioIds.Sfx.BattleEndButtonHover;
    [SerializeField, Range(0f, 1f)] private float endButtonHoverSfxVolume = 1f;

    [Header("Timeline Slot Slide SFX")]
    [SerializeField] private bool playTimelineSlotSlideSfx = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string timelineSlotSlideSfxId = AudioIds.Sfx.BattleTimelineSlotSlide;
    [SerializeField, Range(0f, 1f)] private float timelineSlotSlideSfxVolume = 1f;

    [Header("Total Used Cost Text")]
    [SerializeField] private TMP_Text totalUsedCostText;
    [SerializeField] private bool autoFindTotalUsedCostText = true;
    [SerializeField] private string totalUsedCostTextObjectName = "useCOST";
    [SerializeField] private string totalUsedCostFormat = "{0}";

    private int activeSlotIndex = -1;
    private int pendingPlayerInsertionSlotIndex = -1;
    private int pendingPlayerInsertionIndex = -1;
    private CharacterRuntimeData selectedCharacter;
    private CharacterRuntimeData lastSelectedCharacter;
    private SkillMasterData selectedSkill;
    private int reservationVersion;
    private Coroutine selectedSlotEffectRoutine;
    private Coroutine timelineSlotSlideRoutine;
    private Coroutine timelineSlideGearRotationRoutine;
    private Coroutine endButtonHoverRotationRoutine;
    private bool isSlotSelectionLocked;
    internal bool OwnerIconsSuppressed => isSlotSelectionLocked;
    private int playerLockedSlotIndex = -1;
    private bool isEndButtonHovering;
    private float endButtonRotationBeforeHoverZ;
    private Vector2 timelineBar1OriginalAnchoredPosition;
    private Vector2 timelineBar2OriginalAnchoredPosition;
    private bool timelineBarOriginalPositionCaptured;
    private float resolvedStandbyTimelineBarOffsetX = 1420f;
    private bool completedTimelineBarPositionApplied;
    private int timelineSlotSlideStepIndex;
    private int activeTimelineBarIndex;
    private string lastCameraFocusedCharacterId;

    private readonly List<MonsterReservedCommand>[] monsterCommandsBySlot =
        new List<MonsterReservedCommand>[5];

    private readonly List<PlayerReservationHistoryEntry> playerReservationHistory = new();
    private readonly List<PlayerReservationHistoryEntry> playerReservationRedoHistory = new();
    private readonly HashSet<int> networkViewedSlotIndices = new();

    public event System.Action PlayerReservationHistoryChanged;
    public event System.Action<PlayerReservationHistoryAction> PlayerReservationHistoryPerformed;
    // 예약 결과를 알립니다. (캐릭터, 스킬, 방향 전환 여부, 등록 성공 여부)
    internal event System.Action<CharacterRuntimeData, SkillMasterData, bool, bool> PlayerReservationResolved;

    public int SlotCount => reserveSlots != null ? reserveSlots.Length : 0;
    public int ActiveSlotIndex => activeSlotIndex;
    internal BattleTimelineGroupUI GetActiveSlotGroupForGamepad() =>
        GetActiveTimelineBarUI()?.GetCurrentSlotGroup(activeSlotIndex);
    public int ReservationVersion => reservationVersion;
    public CharacterRuntimeData SelectedCharacter => selectedCharacter;
    public int PlayerLockedSlotIndex => playerLockedSlotIndex;
    public bool HasPlayerLockedSlot => playerLockedSlotIndex >= 0;
    public bool CanUndoPlayerReservation
    {
        get
        {
            if (SteamBattleStateSynchronizer.TryGetPlayerReservationHistoryAvailability(
                    this,
                    PlayerReservationHistoryAction.Undo,
                    out bool networkAvailable))
            {
                return networkAvailable;
            }

            PruneInvalidPlayerReservationHistory();
            return playerReservationHistory.Count > 0;
        }
    }
    public bool CanRedoPlayerReservation
    {
        get
        {
            if (SteamBattleStateSynchronizer.TryGetPlayerReservationHistoryAvailability(
                    this,
                    PlayerReservationHistoryAction.Redo,
                    out bool networkAvailable))
            {
                return networkAvailable;
            }

            return playerReservationRedoHistory.Count > 0;
        }
    }


    private void OnValidate()
    {
        // Unity 스크립트 기본값이 바뀌어도 이미 프리팹에 저장된 Inspector 값을 유지합니다.
        // 이전 수정본의 1335 / -1440 값을 현재 구조의 기준값인 1420 / -1420으로 자동 보정합니다.
        if (Mathf.Approximately(standbyTimelineBarOffsetX, 1335f) || standbyTimelineBarOffsetX <= 0f)
            standbyTimelineBarOffsetX = 1420f;

        // 현재 TimelineBar의 마지막 위치는 5슬롯 Order05의 절대 X = -1870입니다.
        // 이전 버전에서 저장된 완료 위치 값은 새 구조에 맞게 자동 보정합니다.
        if (!Mathf.Approximately(completedTurnTimelineBarPositionX, -1870f))
            completedTurnTimelineBarPositionX = -1870f;

        if (!Mathf.Approximately(timelineBarStartPositionX, -240f))
            timelineBarStartPositionX = -240f;

        if (timelineGrindVfxLifeTime < 0f)
            timelineGrindVfxLifeTime = 0f;

        resolvedStandbyTimelineBarOffsetX = Mathf.Abs(standbyTimelineBarOffsetX);
        if (Application.isPlaying)
            BattleTimelinePreviewEntry.FlipTimelineIcon = flipTimelineIcon;
    }

    private void Awake()
    {
        BattleTimelinePreviewEntry.FlipTimelineIcon = flipTimelineIcon;
        previousTimelineSlotButton?.onClick.AddListener(SelectPreviousTimelineSlot);
        nextTimelineSlotButton?.onClick.AddListener(SelectNextTimelineSlot);
        previousTimelineSlotButton?.GetComponent<DBAudioSource>()?.SetClickSoundEnabled(false);
        nextTimelineSlotButton?.GetComponent<DBAudioSource>()?.SetClickSoundEnabled(false);
        InitializeMonsterCommandSlots();
        AutoFindSelectedSlotValueTextIfNeeded();
        AutoFindSelectedSlotEffectIfNeeded();
        AutoFindSelectedSlotGearEffectsIfNeeded();
        AutoFindTimelineBarsIfNeeded();
        AutoBindTimelineSlotSlideTargetsIfNeeded();
        CaptureTimelineSlotOriginalPositionsIfNeeded();
        PrepareTimelineBarsForActiveTurn(false);
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        AutoBindEndButtonHoverRotationTargetIfNeeded();
        AutoFindTotalUsedCostTextIfNeeded();
        BindEndButtonHoverRotationEventsIfNeeded();

        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

        RefreshSelectedSlotValueText();
        RefreshTotalUsedCostText();

        InitTimelineBars();
        AutoBindReserveSlotsFromTimelineBarIfNeeded();

        if (reserveSlots != null)
        {
            for (int i = 0; i < reserveSlots.Length; i++)
            {
                if (reserveSlots[i] != null)
                    reserveSlots[i].Init(this, i);
            }
        }

        RefreshTimeline();
        RefreshPlayerHUDs();
    }

    private void Update()
    {
        HandleKeyboardSlotMoveInput();
        HandleKeyboardUndoReservationInput();
        HandleEndButtonHoverOutsidePolling();
        HandleReservationCancelInput();
        HandleCharacterSelectionOutsideGridClick();
    }

    private void HandleReservationCancelInput()
    {
        bool rightClick = Input.GetMouseButtonDown(1);
        KeyCode cancel = BattleKeyboardShortcutBindings.Get(BattleShortcutAction.CancelReservation);
        bool cancelPressed = cancel != KeyCode.None && Input.GetKeyDown(cancel);
        if ((!rightClick && !cancelPressed) || UIPanelButton.IsMenuPanelOpen ||
            TutorialBattleSequence.IsPresentationRunning || TutorialGuideController.IsModalOpen ||
            IsTypingInputFieldSelected() || UIManager.WasModalPanelClosedByBackInputThisFrame ||
            UIManager.Instance?.IsOptionPanelOpen == true || UIManager.Instance?.IsRecordPanelOpen == true ||
            UIManager.Instance?.IsConfirmDialogOpen == true || !IsPlayerReservationInputActive)
            return;

        if (rightClick && BattleMonsterInfoCanvasUI.TryHandleRightClickIfOpen()) return;
        // The primary binding already dispatches through the HUD, including duplicate bindings.
        if (Input.GetKeyDown(BattleKeyboardShortcutBindings.Undo)) return;
        if (CancelPendingActionSelection()) return;
        if (cancelPressed) CancelLatestPlayerReservation();
    }

    public bool CanCancelLatestPlayerReservation => TryFindLatestPlayerReservation(out _, out _);

    private bool TryFindLatestPlayerReservation(out int slotIndex, out int commandIndex)
    {
        slotIndex = commandIndex = -1;
        if (reserveSlots == null) return false;
        // Addition order is independent of subsequent slot moves and deletions.
        for (int h = playerReservationHistory.Count - 1; h >= 0; h--)
        {
            var entry = playerReservationHistory[h];
            if (entry == null || entry.Operation != PlayerReservationHistoryOperation.Add || entry.Command == null ||
                !SteamBattleStateSynchronizer.CanLocalPlayerControlCharacter(entry.Command.CharacterId)) continue;
            for (int slot = 0; slot < reserveSlots.Length; slot++)
            {
                int index = GetPlayerCommandIndex(entry.Command, slot);
                if (index < 0) continue;
                slotIndex = slot;
                commandIndex = index;
                return true;
            }
        }
        return false;
    }

    public bool CancelLatestPlayerReservation()
    {
        if (!IsPlayerReservationInputActive || isSlotSelectionLocked || UIPanelButton.IsMenuPanelOpen ||
            TutorialBattleSequence.IsPresentationRunning || TutorialGuideController.IsModalOpen ||
            !TryFindLatestPlayerReservation(out int slot, out int index)) return false;
        CancelPendingActionSelection();
        if (SteamBattleStateSynchronizer.TryHandleRemoveCommand(this, slot, index, out bool accepted))
            return accepted;
        return RemoveCommandFromPlayerAction(slot, index);
    }

    private static bool ShouldReturnCameraForSelectedCharacter(
        bool isSkillSelectionActive,
        bool hasSelectedCharacter)
    {
        return !isSkillSelectionActive && hasSelectedCharacter;
    }

    private void HandleCharacterSelectionOutsideGridClick()
    {
        bool hasCharacterSelection = selectedCharacter != null;
        bool hasMonsterSelection = Relic.Gameplay.Monster.MonsterUnit.CurrentInfoSelectedMonster != null;

        if (!hasCharacterSelection && !hasMonsterSelection)
            return;

        if (!Input.GetMouseButtonDown(0))
            return;

        // 공격/이동/카메라 연출 중에는 클릭으로 캐릭터 및 몬스터 선택을 해제하지 않습니다.
        // ClearCharacterSelection은 카메라 복귀와 선택 이벤트까지 발생시키므로 반드시 차단합니다.
        if (!IsPlayerReservationInputActive)
            return;

        if (UIPanelButton.IsMenuPanelOpen)
            return;

        if (ShouldKeepInfoSelectionDuringReservation())
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (IsPointerInsideBattleGrid(Input.mousePosition))
            return;

        if (IsPointerOverBattleWorldTarget(Input.mousePosition))
            return;

        if (hasCharacterSelection)
            ClearCharacterSelection();

        if (hasMonsterSelection)
            Relic.Gameplay.Monster.MonsterUnit.ClearMonsterInfoSelection();
    }

    private bool ShouldKeepInfoSelectionDuringReservation()
    {
        return IsPlayerReservationInputActive;
    }

    public bool IsPlayerReservationInputActive
    {
        get
        {
            if (BattleBossCinematicInputGate.IsBlocked) return false;
            if (turnExecutor == null)
            {
                turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(
                    FindObjectsInactive.Include);
            }

            return ShouldKeepInfoSelectionDuringReservation(
                turnExecutor != null && turnExecutor.CanAcceptPlayerInput);
        }
    }

    private static bool ShouldKeepInfoSelectionDuringReservation(
        bool canAcceptPlayerInput)
    {
        return canAcceptPlayerInput;
    }

    private bool IsPointerOverBattleWorldTarget(Vector2 screenPosition)
    {
        Camera camera = Camera.main;
        if (camera == null)
            return false;

        Ray ray = camera.ScreenPointToRay(screenPosition);
        float maxDistance = camera.farClipPlane;

        RaycastHit[] hits3D = Physics.RaycastAll(ray, maxDistance);
        for (int i = 0; i < hits3D.Length; i++)
        {
            Transform hitTransform = hits3D[i].transform;
            if (IsSelectionPreservingWorldTarget(hitTransform))
                return true;
        }

        RaycastHit2D[] hits2D = Physics2D.GetRayIntersectionAll(ray, maxDistance);
        for (int i = 0; i < hits2D.Length; i++)
        {
            Transform hitTransform = hits2D[i].transform;
            if (IsSelectionPreservingWorldTarget(hitTransform))
                return true;
        }

        return false;
    }

    private static bool IsSelectionPreservingWorldTarget(Transform target)
    {
        if (target == null)
            return false;

        if (target.GetComponentInParent<BattleCharacter>() != null)
            return true;

        if (target.GetComponentInParent<MonsterUnit>() != null)
            return true;

        if (target.GetComponentInParent<GridCell>() != null)
            return true;

        return false;
    }

    private bool IsPointerInsideBattleGrid(Vector2 screenPosition)
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>(FindObjectsInactive.Include);

        return gridManager != null && gridManager.GetCellAtScreenPosition(screenPosition) != null;
    }

    private void OnDestroy()
    {
        previousTimelineSlotButton?.onClick.RemoveListener(SelectPreviousTimelineSlot);
        nextTimelineSlotButton?.onClick.RemoveListener(SelectNextTimelineSlot);
    }

    private void HandleKeyboardSlotMoveInput()
    {
        if (!enableKeyboardSlotMoveInput || IsTypingInputFieldSelected())
            return;

        KeyCode leftKey = BattleKeyboardShortcutBindings.TimelineLeft;
        KeyCode rightKey = BattleKeyboardShortcutBindings.TimelineRight;
        if (Input.GetKeyDown(leftKey))
            TryMoveTimelineSlot(-1, leftKey, previousTimelineSlotButton);
        else if (Input.GetKeyDown(rightKey))
            TryMoveTimelineSlot(1, rightKey, nextTimelineSlotButton);
    }

    internal void MoveTimelineSlotWithGamepad(int direction)
    {
        bool previous = direction < 0;
        TryMoveTimelineSlot(direction, previous ? BattleKeyboardShortcutBindings.TimelineLeft : BattleKeyboardShortcutBindings.TimelineRight,
            previous ? previousTimelineSlotButton : nextTimelineSlotButton);
    }

    private void SelectPreviousTimelineSlot() => TryMoveTimelineSlot(-1, BattleKeyboardShortcutBindings.TimelineLeft);

    private void SelectNextTimelineSlot() => TryMoveTimelineSlot(1, BattleKeyboardShortcutBindings.TimelineRight);

    private void TryMoveTimelineSlot(int direction, KeyCode actionKey, Button shortcutButton = null)
    {
        if (!isActiveAndEnabled || TutorialGuideController.IsModalOpen || UIPanelButton.IsMenuPanelOpen ||
            UIManager.Instance?.IsConfirmDialogOpen == true ||
            !TutorialBattleSequence.IsBattleKeyboardInputAllowed(actionKey))
            return;

        if (shortcutButton != null)
        {
            if (!shortcutButton.isActiveAndEnabled || !shortcutButton.IsInteractable())
                return;

            shortcutButton.GetComponent<ButtonAnimationCoroutine>()?.PlayClickFeedback();
        }

        MoveSelectedTimelineSlot(direction, respectTutorialSlot: true);
    }

    private void HandleKeyboardUndoReservationInput()
    {
        if (TutorialGuideController.IsModalOpen) return;
        if (!TutorialBattleSequence.IsPresentationRunning ||
            !TutorialFocusGuideRunner.AllowsTutorial05HistoryButton(PlayerReservationHistoryAction.Undo)) return;
        if (!isActiveAndEnabled)
            return;

        if (UIPanelButton.IsMenuPanelOpen)
            return;

        if (IsTypingInputFieldSelected() || UIManager.Instance?.IsConfirmDialogOpen == true)
            return;

        if (BattleKeyboardShortcutBindings.Undo != KeyCode.None &&
            Input.GetKeyDown(BattleKeyboardShortcutBindings.Undo) &&
            TutorialBattleSequence.IsShortcutAllowed(BattleKeyboardShortcutBindings.Undo))
        {
            UndoLastPlayerReservation();
        }
    }

    public bool UndoLastPlayerReservation()
    {
        if (SteamBattleStateSynchronizer.TryHandlePlayerReservationHistory(
                this,
                PlayerReservationHistoryAction.Undo,
                out bool networkAccepted))
        {
            return networkAccepted;
        }

        return UndoLastPlayerReservationFromNetwork();
    }

    public bool UndoLastPlayerReservationFromNetwork()
    {
        if (isSlotSelectionLocked)
            return false;

        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return false;

        PruneInvalidPlayerReservationHistory();

        if (playerReservationHistory.Count <= 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.NoReservationToUndo));
            return false;
        }

        PlayerReservationHistoryEntry entry = playerReservationHistory[playerReservationHistory.Count - 1];

        if (entry.Operation == PlayerReservationHistoryOperation.Delete)
        {
            if (!TryRestoreDeletedPlayerReservation(entry))
                return false;

            playerReservationHistory.RemoveAt(playerReservationHistory.Count - 1);
            playerReservationRedoHistory.Add(entry);
            NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Undo);
            return true;
        }

        if (entry.Operation == PlayerReservationHistoryOperation.Move)
        {
            if (TryApplyPlayerReservationMoveHistory(entry, true))
            {
                playerReservationHistory.RemoveAt(playerReservationHistory.Count - 1);
                RestoreMissingAddHistoryAfterMoveUndo(entry);
                playerReservationRedoHistory.Add(entry);
                NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Undo);
                return true;
            }

            return false;
        }

        if (RemovePlayerReservationEntry(entry, true, out int removedOrderIndex))
        {
            playerReservationRedoHistory.Add(new PlayerReservationHistoryEntry(
                entry.SlotIndex,
                entry.Command,
                removedOrderIndex));
            NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Undo);
            return true;
        }

        return false;
    }

    public bool RedoLastPlayerReservation()
    {
        if (SteamBattleStateSynchronizer.TryHandlePlayerReservationHistory(
                this,
                PlayerReservationHistoryAction.Redo,
                out bool networkAccepted))
        {
            return networkAccepted;
        }

        return RedoLastPlayerReservationFromNetwork();
    }

    public bool RedoLastPlayerReservationFromNetwork()
    {
        if (isSlotSelectionLocked)
            return false;

        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return false;

        if (playerReservationRedoHistory.Count <= 0)
            return false;

        PlayerReservationHistoryEntry entry =
            playerReservationRedoHistory[playerReservationRedoHistory.Count - 1];

        if (entry != null && entry.Operation == PlayerReservationHistoryOperation.Delete)
        {
            int currentOrderIndex = GetPlayerCommandIndex(entry.Command, entry.SlotIndex);
            if (currentOrderIndex < 0 ||
                !RemoveCommandInternal(entry.SlotIndex, currentOrderIndex, true, true))
            {
                return false;
            }

            playerReservationRedoHistory.RemoveAt(playerReservationRedoHistory.Count - 1);
            playerReservationHistory.Add(entry);
            NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Redo);
            return true;
        }

        if (entry != null && entry.Operation == PlayerReservationHistoryOperation.Move)
        {
            if (!TryApplyPlayerReservationMoveHistory(entry, false))
                return false;

            playerReservationRedoHistory.RemoveAt(playerReservationRedoHistory.Count - 1);
            playerReservationHistory.Add(entry);
            NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Redo);
            return true;
        }

        if (entry == null || entry.Command == null || reserveSlots == null ||
            entry.SlotIndex < 0 || entry.SlotIndex >= reserveSlots.Length ||
            IsPlayerSlotLocked(entry.SlotIndex))
        {
            return false;
        }

        ReserveTurnSlotUI slot = reserveSlots[entry.SlotIndex];
        if (slot == null || slot.Commands == null ||
            slot.IndexOfCommand(entry.Command) >= 0)
        {
            return false;
        }

        string equipmentBlockReason = GetEquipmentReservationBlockReason(
            entry.Command,
            entry.SlotIndex);
        if (!string.IsNullOrEmpty(equipmentBlockReason))
            return false;

        if (!CanAddPlayerCommandToSlot(entry.SlotIndex, entry.Command.TimelineEntryCost))
            return false;

        if (!slot.InsertCommand(entry.OrderIndex, entry.Command))
            return false;

        RecalculateAllReservedCosts();
        if (!AreAllReservedCommandTotalsAffordable())
        {
            int insertedIndex = slot.IndexOfCommand(entry.Command);
            if (insertedIndex >= 0)
                slot.RemoveCommandAt(insertedIndex, out _);

            entry.Command.UserRuntime?.ClearReservedCosts();
            RecalculateAllReservedCosts();
            return false;
        }

        BattleEquipmentEffectService.TryApplyAndConsumeSpiderWebMoveCostPenalty(entry.Command);
        playerReservationRedoHistory.RemoveAt(playerReservationRedoHistory.Count - 1);
        RecordPlayerReservation(entry.SlotIndex, entry.Command, true);

        RefreshReservationSimulation();
        RefreshTimeline();
        GetActiveTimelineBarUI()?.PlayPlayerReservationFeedback(entry.SlotIndex, entry.Command);
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();

        RelicTrace.Log($"[BattleTimelineController] 마지막 예약 다시 실행 / Slot:{entry.SlotIndex} / Order:{entry.OrderIndex}");
        NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction.Redo);
        return true;
    }

    public void MoveSelectedTimelineSlot(int direction) => MoveSelectedTimelineSlot(direction, respectTutorialSlot: false);

    private void MoveSelectedTimelineSlot(int direction, bool respectTutorialSlot)
    {
        if (direction == 0)
            return;

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return;

        if (isSlotSelectionLocked)
            return;

        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return;

        int slotCount = reserveSlots.Length;
        int currentIndex = activeSlotIndex >= 0
            ? activeSlotIndex
            : Mathf.Clamp(defaultSlotIndex, 0, slotCount - 1);

        int nextIndex = currentIndex + direction;

        while (nextIndex < 0)
            nextIndex += slotCount;

        while (nextIndex >= slotCount)
            nextIndex -= slotCount;

        int safety = 0;
        while (safety < slotCount && !CanMoveToTimelineSlot(nextIndex, respectTutorialSlot))
        {
            nextIndex += direction;

            while (nextIndex < 0)
                nextIndex += slotCount;

            while (nextIndex >= slotCount)
                nextIndex -= slotCount;

            safety++;
        }

        if (!CanMoveToTimelineSlot(nextIndex, respectTutorialSlot))
            return;

        OnTimelineSlotClicked(nextIndex);
    }

    private bool CanMoveToTimelineSlot(int index, bool respectTutorialSlot) =>
        IsTimelineSlotSelectable(index) && (!respectTutorialSlot || TutorialFocusGuideRunner.AllowsSlot(index));

    private bool IsTypingInputFieldSelected()
    {
        if (EventSystem.current == null)
            return false;

        GameObject selectedObject = EventSystem.current.currentSelectedGameObject;

        if (selectedObject == null)
            return false;

        if (selectedObject.GetComponent<TMPro.TMP_InputField>() != null)
            return true;

        if (selectedObject.GetComponent<InputField>() != null)
            return true;

        return false;
    }

    public void PreserveCurrentSlotForNextCharacterSelection()
    {
    }

    // 전투 보상 중 등 캐릭터 선택을 막아야 할 때 켭니다. (선택 해제는 허용)
    public static bool CharacterSelectionLocked { get; set; }

    public void SelectCharacter(CharacterRuntimeData runtimeData, bool playSound = true)
    {
        if (runtimeData != null && CharacterSelectionLocked)
            return;
        if (runtimeData != null &&
            !TutorialBattleSequence.CanSelectTutorialCharacter(runtimeData.CharacterId))
            return;
        // 몬스터를 보다가 돌아오면 이전 캐릭터가 비어 있으므로, 선택을 풀기 전에 따로 기억합니다.
        bool returningFromMonster = runtimeData != null &&
            Relic.Gameplay.Monster.MonsterUnit.CurrentInfoSelectedMonster != null;
        if (runtimeData != null)
            Relic.Gameplay.Monster.MonsterUnit.ClearMonsterInfoSelection();

        string previousCharacterId = selectedCharacter?.CharacterId;
        bool selectionChanged =
            selectedCharacter != runtimeData ||
            (selectedCharacter != null && runtimeData != null &&
             selectedCharacter.CharacterId != runtimeData.CharacterId);
        if (runtimeData != null)

            selectedCharacter = runtimeData;

        if (runtimeData != null && !runtimeData.IsDead)
            lastSelectedCharacter = runtimeData;

        ApplySelectedCharacterScaleFeedback(runtimeData);
        TryFocusCameraOnSelectedCharacter(runtimeData);

        if (selectionChanged)
            CharacterSelectionChanged?.Invoke(selectedCharacter);

        if (playSound &&
            (returningFromMonster ||
             ShouldPlayCharacterChangeSound(previousCharacterId, selectedCharacter?.CharacterId)))
            AudioManager.Instance?.PlaySfx(characterChangeSfxId);
    }

    // 몬스터를 선택할 때도 캐릭터 변경과 같은 소리 설정을 사용합니다.
    public static void PlaySelectionChangeSound()
    {
        BattleTimelineController controller = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
        if (controller != null)
            AudioManager.Instance?.PlaySfx(controller.characterChangeSfxId);
    }

    public static bool ShouldPlayCharacterChangeSound(string previousCharacterId, string nextCharacterId)
    {
        return !string.IsNullOrWhiteSpace(previousCharacterId) &&
               !string.IsNullOrWhiteSpace(nextCharacterId) &&
               !string.Equals(
                   previousCharacterId,
                   nextCharacterId,
                   System.StringComparison.OrdinalIgnoreCase);
    }

    public void ClearCharacterSelectionFromSkillList(CharacterRuntimeData runtimeData)
    {
        if (runtimeData != null &&
            selectedCharacter != null &&
            selectedCharacter != runtimeData &&
            selectedCharacter.CharacterId != runtimeData.CharacterId)
        {
            return;
        }

        ClearCharacterSelection();
    }

    public void ClearCharacterSelection()
    {
        if (selectedCharacter == null && selectedSkill == null)
            return;

        CharacterRuntimeData previousCharacter = selectedCharacter;

        if (previousCharacter != null)
        {
            CancelSkillReservationPreviewFromSkillList(previousCharacter);
        }

        selectedCharacter = null;
        selectedSkill = null;
        lastCameraFocusedCharacterId = null;
        ApplySelectedCharacterScaleFeedbackById(null);

        BattleCameraController cameraController = BattleCameraController.Instance;
        if (cameraController != null)
            cameraController.StartReturnDefault();

        CharacterSelectionChanged?.Invoke(null);
    }

    public static void ClearCurrentCharacterSelection()
    {
        BattleTimelineController controller = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
        controller?.ClearCharacterSelection();
    }

    private void ApplySelectedCharacterScaleFeedback(CharacterRuntimeData runtimeData)
    {
        string selectedCharacterId = runtimeData != null ? runtimeData.CharacterId : null;

        ApplySelectedCharacterScaleFeedbackById(selectedCharacterId);
    }

    public void SetSelectedCharacterScaleFeedbackActive(bool active)
    {
        if (!active || selectedCharacter == null)
        {
            ApplySelectedCharacterScaleFeedbackById(null);
            return;
        }

        ApplySelectedCharacterScaleFeedbackById(selectedCharacter.CharacterId);
    }

    private void ApplySelectedCharacterScaleFeedbackById(string selectedCharacterId)
    {
        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null)
                continue;

            bool selected = !string.IsNullOrWhiteSpace(selectedCharacterId) &&
                            character.CharacterId == selectedCharacterId;

            character.SetSelectionScaleFeedback(selected);
        }
    }

    private void TryFocusCameraOnSelectedCharacter(CharacterRuntimeData runtimeData)
    {
        TryFocusCameraOnSelectedCharacter(runtimeData, false, false);
    }

    public void RefocusCurrentSelectedCharacterWhenInputReady()
    {
        TryFocusCameraOnSelectedCharacter(selectedCharacter, true, false);
    }

    public void RefocusCurrentSelectedCharacterForPanelRaise()
    {
        TryFocusCameraOnSelectedCharacter(selectedCharacter, true, true);
    }

    private void TryFocusCameraOnSelectedCharacter(
        CharacterRuntimeData runtimeData,
        bool forceRefocus,
        bool ignoreInputReady)
    {
        if (!focusCameraOnCharacterSelect)
            return;

        if (runtimeData == null || string.IsNullOrWhiteSpace(runtimeData.CharacterId))
        {
            lastCameraFocusedCharacterId = null;
            return;
        }

        if (!forceRefocus && !refocusSameCharacter && lastCameraFocusedCharacterId == runtimeData.CharacterId)
            return;

        if (focusCameraOnlyWhenInputReady && !ignoreInputReady)
        {
            if (turnExecutor == null)
                turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

            if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
                return;
        }

        BattleCameraController cameraController = BattleCameraController.Instance;

        if (cameraController == null)
            return;

        BattleCharacter focusCharacter = FindBattleCharacter(runtimeData.CharacterId);

        if (focusCharacter == null)
            return;

        cameraController.FocusOnCharacterSelection(focusCharacter.transform, focusCharacter.CurrentGridIndex);
        lastCameraFocusedCharacterId = runtimeData.CharacterId;
    }

    private BattleCharacter FindBattleCharacter(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return null;

        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null)
                continue;

            if (character.CharacterId != characterId)
                continue;

            return character;
        }

        return null;
    }

    public void SelectSkill(SkillMasterData skillData) => SelectSkill(skillData, 0f);

    internal void SelectSkill(SkillMasterData skillData, float previewSeconds)
    {
        selectedSkill = skillData;
        TryStartSkillReservation(previewSeconds);
    }

    public void SetPendingPlayerInsertion(int slotIndex, int playerIndex)
    {
        pendingPlayerInsertionSlotIndex = slotIndex;
        pendingPlayerInsertionIndex = Mathf.Max(0, playerIndex);
    }

    public bool HasPendingPlayerInsertion =>
        pendingPlayerInsertionSlotIndex >= 0 && pendingPlayerInsertionIndex >= 0;

    public int GetPendingPlayerInsertionIndex(int slotIndex)
    {
        return pendingPlayerInsertionSlotIndex == slotIndex
            ? pendingPlayerInsertionIndex
            : -1;
    }

    public void ClearPendingPlayerInsertion()
    {
        pendingPlayerInsertionSlotIndex = -1;
        pendingPlayerInsertionIndex = -1;
    }

    public bool HandleTimelineReservationDrop(
        TimelineReservationDragContext context,
        int slotIndex,
        int playerInsertionIndex)
    {
        if (context == null)
            return false;

        if (context.IsExistingReservation)
            return TryMovePlayerReservation(context.Command, slotIndex, playerInsertionIndex);

        if (context.Runtime == null || context.Skill == null)
            return false;

        if (!SelectTimelineSlotFromNetwork(slotIndex, false, false))
            return false;

        if (context.IsFacingFlip)
        {
            CancelSkillReservationPreviewFromSkillList(context.Runtime);
            SelectCharacter(context.Runtime);
            SetPendingPlayerInsertion(slotIndex, playerInsertionIndex);
            bool reserved = TryReserveFacingFlip(context.Runtime, context.Skill);
            PlayerReservationResolved?.Invoke(context.Runtime, context.Skill, true, reserved);
            ClearPendingPlayerInsertion();
            return reserved;
        }

        SetPendingPlayerInsertion(slotIndex, playerInsertionIndex);
        SelectCharacter(context.Runtime);
        SelectSkill(context.Skill);
        return true;
    }

    public bool ToggleMoveSkillSelection(
        CharacterRuntimeData runtimeData,
        SkillMasterData moveSkillData,
        bool allowDeselect = true)
    {
        if (runtimeData == null || moveSkillData == null)
            return false;

        bool isSameCharacter =
            selectedCharacter != null &&
            selectedCharacter.CharacterId == runtimeData.CharacterId;
        bool isSameSkill =
            selectedSkill != null &&
            selectedSkill.SkillId == moveSkillData.SkillId;

        if (isSameCharacter && isSameSkill)
        {
            if (!allowDeselect)
                return true;

            CancelSkillReservationPreviewFromSkillList(runtimeData);
            return false;
        }

        SelectCharacter(runtimeData);
        SelectSkill(moveSkillData);
        return true;
    }

    /// <summary>
    /// 이동 선택 상태에서 현재 칸을 클릭했을 때와 동일하게,
    /// 현재 타임라인 슬롯에 제자리 방향 전환 명령을 예약합니다.
    /// </summary>
    public bool TryReserveFacingFlip(
        CharacterRuntimeData runtimeData,
        SkillMasterData moveSkillData)
    {
        if (runtimeData == null || moveSkillData == null || runtimeData.IsDead)
            return false;

        if (activeSlotIndex < 0 || reserveSlots == null || activeSlotIndex >= reserveSlots.Length)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectTimelineSlotFirst));
            return false;
        }

        ReserveTurnSlotUI activeSlot = reserveSlots[activeSlotIndex];

        // 마지막 행동이 Flip이면 같은 버튼을 다시 누를 때 예약을 취소합니다.
        // 후속 행동이 없는 상태에서 Flip 명령을 연속으로 쌓지 않습니다.
        if (activeSlot != null && activeSlot.Commands != null && activeSlot.Commands.Count > 0)
        {
            int lastIndex = activeSlot.Commands.Count - 1;
            PlayerReservedCommand lastCommand = activeSlot.Commands[lastIndex];
            if (lastCommand != null && lastCommand.IsFacingFlipCommand &&
                lastCommand.UserRuntime != null &&
                lastCommand.UserRuntime.CharacterId == runtimeData.CharacterId)
            {
                return RemoveCommandFromNetwork(activeSlotIndex, lastIndex);
            }
        }

        // Flip은 이동 예약 여부와 관계없이 독립된 타임라인 행동으로 등록합니다.
        // 그래야 같은 슬롯에서 Flip 전/후에 등록한 행동이 서로 다른 방향을 유지할 수 있습니다.
        int insertionIndex = GetPendingPlayerInsertionIndex(activeSlotIndex);
        int previewGridIndex = insertionIndex >= 0
            ? GetPreviewGridIndexBeforeCommand(runtimeData, activeSlotIndex, insertionIndex)
            : GetPreviewGridIndexAtSlotEnd(runtimeData, activeSlotIndex);
        if (previewGridIndex < 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterPositionMissing));
            return false;
        }

        BattleDirection currentDirection = insertionIndex >= 0
            ? GetPreviewDirectionBeforeCommand(runtimeData, activeSlotIndex, insertionIndex)
            : GetPreviewDirection(runtimeData, activeSlotIndex);
        BattleDirection flippedDirection = currentDirection == BattleDirection.Right
            ? BattleDirection.Left
            : BattleDirection.Right;

        PlayerReservedCommand command = new PlayerReservedCommand(runtimeData, moveSkillData);
        command.SetSelectionResult(
            flippedDirection,
            previewGridIndex,
            new List<int> { previewGridIndex },
            Vector2Int.zero);
        command.SetFacingFlipCommand();
        command.SetMoveReservationCost(0, 1);
        command.SetVisualMoveResult(
            previewGridIndex,
            Vector2Int.zero,
            new List<Vector2Int> { Vector2Int.zero });

        bool confirmed = ConfirmPlayerCommand(activeSlotIndex, command);
        if (confirmed)
        {
            selectedCharacter = runtimeData;
            lastSelectedCharacter = runtimeData;
            selectedSkill = null;
            ApplySelectedCharacterScaleFeedback(runtimeData);
        }

        return confirmed;
    }


    public void ClearMonsterCommands()
    {
        if (monsterCommandsBySlot == null)
            return;

        for (int i = 0; i < monsterCommandsBySlot.Length; i++)
        {
            if (monsterCommandsBySlot[i] != null)
                monsterCommandsBySlot[i].Clear();
        }

        RefreshTimeline();
    }

    public int RemoveMonsterCommandsByRuntimeIdAfterSlot(
        string monsterRuntimeId,
        int completedTimelineSlotIndex)
    {
        InitializeMonsterCommandSlots();

        if (string.IsNullOrWhiteSpace(monsterRuntimeId))
            return 0;

        int removed = 0;
        int firstSlotIndex = Mathf.Max(0, completedTimelineSlotIndex + 1);
        for (int i = firstSlotIndex; i < monsterCommandsBySlot.Length; i++)
        {
            List<MonsterReservedCommand> commands = monsterCommandsBySlot[i];
            if (commands == null)
                continue;

            removed += commands.RemoveAll(command =>
                command != null && command.RuntimeId == monsterRuntimeId);
        }

        if (removed > 0)
        {
            reservationVersion++;
            RefreshTimeline();
        }

        return removed;
    }

    public bool OnTimelineSlotClicked(int slotIndex)
    {
        if (BattleBossCinematicInputGate.IsBlocked) return false;
        if (!TutorialFocusGuideRunner.AllowsSlot(slotIndex)) return false;
        if (isSlotSelectionLocked)
        {
            if (showWarningWhenSlotSelectionLocked)
                ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Battle.TimelineSelectionLocked));

            return false;
        }

        if (IsPlayerSlotLocked(slotIndex))
        {
            ShowPlayerLockedSlotWarning();
            return false;
        }

        // 사용자가 직접 고른 슬롯은 바로 다음 캐릭터 선택에서 자동 슬롯 선택보다 우선합니다.

        int previousSlotIndex = activeSlotIndex;
        bool handledByNetwork = SteamBattleStateSynchronizer.TryHandleTimelineSlotClicked(this, slotIndex);
        if (!handledByNetwork && !SetActiveTimelineSlot(slotIndex, true))
            return false;

        if (activeSlotIndex == slotIndex && activeSlotIndex != previousSlotIndex)
        {
            string selectionSfxId = GetActiveTimelineBarUI()?.GetSlotSelectionSfxId(slotIndex)
                ?? AudioIds.Sfx.BattleTimelineMarkerClick;
            AudioManager.Instance?.PlaySfx(selectionSfxId);
        }

        if (!handledByNetwork)
            TryRestoreLastSelectedCharacterForTimelineSlot();

        return true;
    }

    /// <summary>
    /// 몬스터 정보 패널을 닫은 뒤, 몬스터를 보기 직전에 마지막으로 선택했던
    /// 플레이어 캐릭터를 다시 선택합니다. 튜토리얼 포커스가 패널 상승보다
    /// 먼저 시작되지 않도록 외부에서 복원 완료를 기다릴 수 있습니다.
    /// </summary>
    public bool RestoreLastSelectedCharacterAfterMonsterInfo()
    {
        if (Relic.Gameplay.Monster.MonsterUnit.CurrentInfoSelectedMonster != null)
            return false;

        if (selectedCharacter != null && !selectedCharacter.IsDead)
            return true;

        // A tutorial may open monster info before any character has been selected.
        // In that case there is no saved selection to restore; select the first
        // available party member instead of leaving the character HUD empty.
        CharacterRuntimeData target = lastSelectedCharacter;
        if (target == null || target.IsDead)
        {
            target = null;
            BattleCharacter[] party = FindObjectsByType<BattleCharacter>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // Prefer the first party member (Char_01), independently of scene order.
            foreach (BattleCharacter member in party)
            {
                if (member == null || member.RuntimeData == null || member.RuntimeData.IsDead)
                    continue;
                if (!TutorialBattleSequence.CanSelectTutorialCharacter(member.CharacterId))
                    continue;
                if (target == null ||
                    System.String.Equals(member.CharacterId, "Char_01", System.StringComparison.OrdinalIgnoreCase))
                    target = member.RuntimeData;
            }
        }

        if (target == null || target.IsDead ||
            !TutorialBattleSequence.CanSelectTutorialCharacter(target.CharacterId))
            return false;

        SelectCharacter(target);
        return selectedCharacter != null && !selectedCharacter.IsDead;
    }

    private void TryRestoreLastSelectedCharacterForTimelineSlot()
    {
        if (selectedCharacter != null)
            return;

        // 몬스터 정보를 보고 있는 동안에는 TurnMark 클릭이 캐릭터 정보로 강제 전환되지 않게 합니다.
        if (Relic.Gameplay.Monster.MonsterUnit.CurrentInfoSelectedMonster != null)
            return;

        if (lastSelectedCharacter == null || lastSelectedCharacter.IsDead)
            return;

        SelectCharacter(lastSelectedCharacter);
    }

    public bool SelectTimelineSlotFromNetwork(int slotIndex, bool tryStartReservation)
    {
        return SelectTimelineSlotFromNetwork(slotIndex, tryStartReservation, true);
    }

    public bool SelectTimelineSlotFromNetwork(
        int slotIndex,
        bool tryStartReservation,
        bool playSelectionEffect)
    {
        return SetActiveTimelineSlot(slotIndex, tryStartReservation, playSelectionEffect);
    }

    private bool SetActiveTimelineSlot(int slotIndex, bool tryStartReservation)
    {
        return SetActiveTimelineSlot(slotIndex, tryStartReservation, true);
    }

    private bool SetActiveTimelineSlot(
        int slotIndex,
        bool tryStartReservation,
        bool playSelectionEffect)
    {
        if (reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return false;

        if (IsPlayerSlotLocked(slotIndex))
            return false;

        if (reserveSlots[slotIndex] == null)
            return false;

        int previousSlotIndex = activeSlotIndex;
        // 슬롯을 실제로 변경할 때만 현재 진행 중인 타겟 선택을 취소합니다.
        // 이미 등록된 행동에는 영향을 주지 않습니다.
        if (previousSlotIndex != slotIndex)
        {
            CancelPendingActionSelection(false);
        }

        activeSlotIndex = slotIndex;

        SetActiveTimelineSlotVisual(activeSlotIndex);

        RefreshSelectedSlotValueText();

        if (playSelectionEffect)
            PlaySelectedSlotEffect(previousSlotIndex, activeSlotIndex);

        if (tryStartReservation)
            TryStartSkillReservation();

        return true;
    }

    public void ClearSelectedSlotSelection()
    {
        activeSlotIndex = -1;
        selectedSkill = null;

        if (playerSkillReservationController == null)
        {
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(
                FindObjectsInactive.Include);
        }

        if (playerSkillReservationController != null)
            playerSkillReservationController.ClearPreview();

        SetActiveTimelineSlotVisual(activeSlotIndex);

        RefreshSelectedSlotValueText();
    }

    public void StopTimelineMotionEffects()
    {
        if (selectedSlotEffectRoutine != null)
        {
            StopCoroutine(selectedSlotEffectRoutine);
            selectedSlotEffectRoutine = null;
        }

        if (timelineSlotSlideRoutine != null)
        {
            StopCoroutine(timelineSlotSlideRoutine);
            timelineSlotSlideRoutine = null;
        }

        if (timelineSlideGearRotationRoutine != null)
        {
            StopCoroutine(timelineSlideGearRotationRoutine);
            timelineSlideGearRotationRoutine = null;
        }

        if (endButtonHoverRotationRoutine != null)
        {
            StopCoroutine(endButtonHoverRotationRoutine);
            endButtonHoverRotationRoutine = null;
        }

        isEndButtonHovering = false;
    }

    public void SetSlotSelectionLocked(bool locked)
    {
        isSlotSelectionLocked = locked;

        if (locked)
            CancelEndButtonHoverRotationIfNeeded();
    }

    public void SetPlayerLockedSlot(int slotIndex)
    {
        int normalizedSlotIndex = IsValidReserveSlotIndex(slotIndex) ? slotIndex : -1;

        if (playerLockedSlotIndex == normalizedSlotIndex)
        {
            RefreshPlayerLockedSlotVisuals();
            return;
        }

        playerLockedSlotIndex = normalizedSlotIndex;

        if (IsPlayerSlotLocked(activeSlotIndex))
        {
            activeSlotIndex = FindFirstSelectableTimelineSlot(activeSlotIndex);
            selectedSkill = null;

            if (playerSkillReservationController != null)
                playerSkillReservationController.ClearPreview();

            SetActiveTimelineSlotVisual(activeSlotIndex);
            RefreshSelectedSlotValueText();
        }

        RefreshPlayerLockedSlotVisuals();
    }

    public void ClearPlayerLockedSlot()
    {
        SetPlayerLockedSlot(-1);
    }

    public bool IsPlayerSlotLocked(int slotIndex)
    {
        return IsPlayerSlotLocked(slotIndex, false);
    }

    private bool IsPlayerSlotLocked(int slotIndex, bool ignoreNetworkViewedSlotLock)
    {
        return playerLockedSlotIndex >= 0 && slotIndex == playerLockedSlotIndex;
    }

    public void SetNetworkViewedSlots(IReadOnlyList<int> slotIndices)
    {
        networkViewedSlotIndices.Clear();

        if (slotIndices != null)
        {
            for (int i = 0; i < slotIndices.Count; i++)
            {
                if (IsValidReserveSlotIndex(slotIndices[i]))
                    networkViewedSlotIndices.Add(slotIndices[i]);
            }
        }

        RefreshPlayerLockedSlotVisuals();
    }

    private bool IsValidReserveSlotIndex(int slotIndex)
    {
        return reserveSlots != null && slotIndex >= 0 && slotIndex < reserveSlots.Length;
    }

    private bool IsTimelineSlotSelectable(int slotIndex)
    {
        return IsValidReserveSlotIndex(slotIndex) &&
               reserveSlots[slotIndex] != null &&
               !IsPlayerSlotLocked(slotIndex);
    }

    private int FindFirstSelectableTimelineSlot(int preferredSlotIndex)
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return -1;

        int startIndex = preferredSlotIndex >= 0 && preferredSlotIndex < reserveSlots.Length
            ? preferredSlotIndex
            : Mathf.Clamp(defaultSlotIndex, 0, reserveSlots.Length - 1);

        for (int offset = 0; offset < reserveSlots.Length; offset++)
        {
            int slotIndex = (startIndex + offset) % reserveSlots.Length;

            if (IsTimelineSlotSelectable(slotIndex))
                return slotIndex;
        }

        return -1;
    }

    private void RefreshPlayerLockedSlotVisuals()
    {
        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        BattleTimelineBarUI standbyBar = GetStandbyTimelineBarUI();
        int visualLockedSlotIndex = playerLockedSlotIndex;

        if (activeBar != null)
            activeBar.SetPlayerLockedSlot(visualLockedSlotIndex);

        if (standbyBar != null && standbyBar != activeBar)
            standbyBar.SetPlayerLockedSlot(-1);
    }

    private void ShowPlayerLockedSlotWarning()
    {
        ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotUnavailable));
    }
    public void SelectDefaultSlotWhenInputReady(bool playSelectionEffect = true)
    {
        if (!autoSelectFirstSlotWhenInputReady)
            return;

        if (isSlotSelectionLocked)
            return;

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return;

        int slotIndex = FindFirstSelectableTimelineSlot(
            Mathf.Clamp(defaultSlotIndex, 0, reserveSlots.Length - 1));

        if (slotIndex < 0)
            return;

        int previousSlotIndex = activeSlotIndex;
        activeSlotIndex = slotIndex;
        selectedSkill = null;

        SetActiveTimelineSlotVisual(activeSlotIndex);

        RefreshSelectedSlotValueText();

        if (playSelectionEffect)
            PlaySelectedSlotEffect(previousSlotIndex, activeSlotIndex);
    }

    public IEnumerator SlideTimelineSlotsLeftOneStepRoutine()
    {
        yield return SlideTimelineSlotsLeftOneStepRoutine(timelineSlotSlideStepIndex);
    }

    public IEnumerator SlideTimelineSlotsLeftOneStepRoutine(int completedSlotIndex)
    {
        yield return SlideTimelineSlotsLeftThroughSlotRoutine(completedSlotIndex);
    }

    public IEnumerator SlideTimelineSlotsLeftThroughSlotRoutine(int lastSlotIndexInclusive)
    {
        if (!playTimelineSlotSlide)
            yield break;

        AutoFindTimelineBarsIfNeeded();
        AutoBindTimelineSlotSlideTargetsIfNeeded();
        CaptureTimelineSlotOriginalPositionsIfNeeded();
        AutoFindTimelineSpriteAnimationControllerIfNeeded();

        if (!HasTimelineSlotSlideTargets())
            yield break;

        BattleTimelineBarUI activeBarForSlide = GetActiveTimelineBarUI();
        BattleTimelineBarUI standbyBarForSlide = GetStandbyTimelineBarUI();

        if (activeBarForSlide != null)
            activeBarForSlide.SetEmptyUseSkillSlotsVisible(false);

        if (standbyBarForSlide != null && standbyBarForSlide != activeBarForSlide)
            standbyBarForSlide.SetEmptyUseSkillSlotsVisible(false);

        int slideSlotCount = GetTimelineSlideSlotCount();
        int startSlotIndex = Mathf.Clamp(timelineSlotSlideStepIndex, 0, slideSlotCount);
        int endSlotIndex = Mathf.Clamp(lastSlotIndexInclusive, -1, slideSlotCount - 1);

        if (endSlotIndex < startSlotIndex)
            yield break;

        for (int completedSlotIndex = startSlotIndex; completedSlotIndex <= endSlotIndex; completedSlotIndex++)
        {
            PlayTimelineSlotSlideSfx();

            bool isEmptySlot = IsTimelineSlotEmpty(completedSlotIndex);
            yield return PlayTimelineTurnMarkAnimationAndLineSlideRoutine(completedSlotIndex, isEmptySlot);
        }

        timelineSlotSlideStepIndex = Mathf.Clamp(endSlotIndex + 1, 0, slideSlotCount);

        // 5번 슬롯의 TurnMark가 가려진 뒤 라인을 바로 완료 위치로 보내면
        // 5번 슬롯에 등록된 Use_skill들이 개별적으로 가려지기 전에 한 번에 이동해 보입니다.
        // 완료 위치 보정은 BattleTurnExecutor가 모든 슬롯과 연출 처리를 끝낸 뒤 호출합니다.
    }

    public IEnumerator PlayTimelineTurnMarkAnimationRoutine(int slotIndex)
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();

        if (timelineSpriteAnimationController == null)
            yield break;

        // TurnMark 프레임만 재생합니다. 실제 라인 이동은 PlayTimelineTurnMarkAnimationAndLineSlideRoutine에서 함께 처리합니다.
        // A standalone marker fade does not move the bar; do not start the grind VFX early.
        yield return timelineSpriteAnimationController.PlayTurnMarkRoutine(slotIndex);
    }

    private IEnumerator PlayTimelineTurnMarkAnimationAndLineSlideRoutine(int slotIndex, bool isEmptySlot)
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();

        float animationDuration = GetTurnMarkGrindDuration();

        // 행동이 없는 슬롯은 TurnMark / 빈 Order를 전부 건너뛰고 해당 슬롯의 Order05까지 한 번에 이동합니다.
        // 행동이 있는 슬롯은 먼저 해당 슬롯의 TurnMark 위치까지 이동한 뒤 TurnMark 갈림 연출을 보여줍니다.
        float targetX = isEmptySlot
            ? GetOrderGrindPositionX(slotIndex, 4)
            : GetTurnMarkGrindPositionX(slotIndex);

        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        if (activeBar != null &&
            BattleTimelineGroupUI.ShouldHideOwnerIconsWhenTurnMarkPasses(isEmptySlot))
            activeBar.HideOwnerIconsForSlot(slotIndex);

        Coroutine turnMarkAnimation = null;

        if (timelineSpriteAnimationController != null)
        {
            turnMarkAnimation = StartCoroutine(
                timelineSpriteAnimationController.PlayTurnMarkRoutine(slotIndex)
            );
        }

        yield return MoveTimelineSlotToGrindPositionRoutine(
            slotIndex,
            targetX,
            animationDuration
        );

        if (turnMarkAnimation != null)
            yield return turnMarkAnimation;
    }

    public IEnumerator MoveTimelineBarsToCompletedTurnPositionRoutine()
    {
        if (completedTimelineBarPositionApplied)
            yield break;

        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();

        if (activeTarget == null)
            yield break;

        float completedX = completedTurnTimelineBarPositionX;
        float offsetX = completedX - activeTarget.anchoredPosition.x;

        // 완료 위치까지도 활성 TimelineBar만 이동합니다.
        // Standby TimelineBar는 다음 턴 전환 시점까지 화면 밖의 대기 위치를 유지합니다.
        bool alreadyAtOrPastCompletedPosition = activeTarget.anchoredPosition.x <= completedX + 0.01f;

        if (!alreadyAtOrPastCompletedPosition && !Mathf.Approximately(offsetX, 0f))
            yield return MoveAllTimelineSlotSlideTargetsByOffsetRoutine(offsetX, timelineSlotSlideDuration, true);

        activeTarget.anchoredPosition = new Vector2(completedX, activeTarget.anchoredPosition.y);

        completedTimelineBarPositionApplied = true;
    }

    private int GetTimelineSlideSlotCount()
    {
        if (reserveSlots != null && reserveSlots.Length > 0)
            return reserveSlots.Length;

        return 5;
    }

    private bool IsTimelineSlotEmpty(int slotIndex)
    {
        if (slotIndex < 0)
            return true;

        IReadOnlyList<PlayerReservedCommand> playerCommands = GetPlayerCommands(slotIndex);
        if (playerCommands != null)
        {
            for (int i = 0; i < playerCommands.Count; i++)
            {
                PlayerReservedCommand command = playerCommands[i];
                if (command != null && IsTimelineCommandOwnerAlive(command.UserRuntime))
                    return false;
            }
        }

        IReadOnlyList<MonsterReservedCommand> monsterCommands = GetMonsterCommands(slotIndex);
        if (monsterCommands != null)
        {
            for (int i = 0; i < monsterCommands.Count; i++)
            {
                MonsterReservedCommand command = monsterCommands[i];
                if (command != null && IsTimelineCommandOwnerAlive(command.UserRuntime))
                    return false;
            }
        }

        return true;
    }

    private static bool IsTimelineCommandOwnerAlive(CharacterRuntimeData runtimeData)
    {
        return runtimeData != null && !runtimeData.IsDead;
    }

    private static bool IsTimelineCommandOwnerAlive(MonsterRuntimeData runtimeData)
    {
        return runtimeData != null && !runtimeData.IsDead;
    }

    // Stop at the original fixed X coordinate of the command's starting order.
    // Entry only determines the next occupied order; it never changes this position.
    [Header("Same Character Follow-up Order")]
    [SerializeField, Min(0.01f)] private float sameCharacterFollowUpSlideDuration = 0.10f;

    // Fast follow-up moves shorten only the timeline travel, not the skill animation.
    public IEnumerator MoveTimelineToOrderBeforeActionRoutine(int slotIndex, int orderIndex, bool fastFollowUp = false)
    {
        if (slotIndex < 0 || slotIndex >= OrderGrindPositions.Length ||
            orderIndex < 0 || orderIndex >= OrderGrindPositions[slotIndex].Length)
            yield break;

        float stopX = GetActionOrderStopPositionX(slotIndex, orderIndex);
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();
        // The marker is already behind the playhead when an order begins.
        if (orderIndex == 0 && timelineSpriteAnimationController != null)
            timelineSpriteAnimationController.BeginPassedTurnMarkFade(slotIndex);
        yield return MoveTimelineSlotToGrindPositionRoutine(
            slotIndex, stopX, fastFollowUp
                ? Mathf.Max(0.01f, sameCharacterFollowUpSlideDuration)
                : GetUseSkillGrindDuration());
        if (orderIndex == 0 && timelineSpriteAnimationController != null)
            timelineSpriteAnimationController.CompletePassedTurnMarkFade(slotIndex);
    }

    // Play the icon animation after the action resolves, not before it.
    public IEnumerator PlayTimelineIconsAfterActionRoutine(int slotIndex, IReadOnlyList<int> orderIndices, IReadOnlyList<int> orderSpans = null)
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();

        if (orderIndices == null)
            yield break;

        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        Coroutine ownerIconAnimation = activeBar != null
            ? StartCoroutine(activeBar.PlayOwnerIconsAfterActionRoutine(slotIndex, orderIndices))
            : null;

        for (int i = 0; i < orderIndices.Count; i++)
        {
            int orderIndex = orderIndices[i];
            if (orderIndex < 0 || orderIndex >= 5)
                continue;

            // The bar pauses before the action. Once its icon starts fading, grind
            // through ALL occupied cells while the TimelineBar gears rotate.
            int span = orderSpans != null && i < orderSpans.Count
                ? Mathf.Clamp(orderSpans[i], 1, 5 - orderIndex)
                : 1;
            float endX = GetOrderGrindPositionX(slotIndex, orderIndex + span - 1);
            Coroutine barAdvance = null;
            System.Action beginBarAdvance = () =>
            {
                barAdvance = StartCoroutine(MoveTimelineSlotToGrindPositionRoutine(
                    slotIndex, endX, timelineSpriteAnimationController.GetUseSkillFadeOutDuration()));
            };
            PlayTimelineGearTickSfx();
            if (timelineSpriteAnimationController != null)
            {
                yield return timelineSpriteAnimationController.PlayUseSkillRoutine(
                    slotIndex, orderIndex, beginBarAdvance);
            }
            else
            {
                yield return MoveTimelineSlotToGrindPositionRoutine(slotIndex, endX, GetUseSkillGrindDuration());
            }
            if (barAdvance != null)
                yield return barAdvance;
            else if (timelineSpriteAnimationController != null)
                yield return MoveTimelineSlotToGrindPositionRoutine(slotIndex, endX, GetUseSkillGrindDuration());
        }

        if (ownerIconAnimation != null)
            yield return ownerIconAnimation;
    }

    // Move through unused orders after the last action in a slot has finished.
    public IEnumerator MoveTimelineToOrderAfterActionRoutine(int slotIndex, int orderIndex)
    {
        // After the final action, traverse the remaining empty cells too.
        yield return MoveTimelineSlotToGrindPositionRoutine(
            slotIndex,
            GetOrderGrindPositionX(slotIndex, orderIndex),
            GetUseSkillGrindDuration());
    }

    public IEnumerator PlayTimelineActionAnimationsForOrdersRoutine(
        int slotIndex,
        IReadOnlyList<int> orderIndices,
        bool fillRemainingUseSkillLine = false)
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();

        if (orderIndices == null || orderIndices.Count <= 0)
            yield break;

        int lastAnimatedOrderIndex = -1;

        for (int i = 0; i < orderIndices.Count; i++)
        {
            int orderIndex = orderIndices[i];

            if (orderIndex < 0 || orderIndex >= 5)
                continue;

            float animationDuration = GetUseSkillGrindDuration();
            float targetX = GetActionOrderStopPositionX(slotIndex, orderIndex);

            // 사망한 예약 행동의 Order 위치에는 멈추지 않고,
            // 실제 실행되는 다음 Order 위치까지 한 번에 이동합니다.
            yield return MoveTimelineSlotToGrindPositionRoutine(
                slotIndex,
                targetX,
                animationDuration
            );

            // 실제 캐릭터/몬스터 예약 오더 위치에 도착해 타임라인이 멈춘 순간에만 1회 재생합니다.
            PlayTimelineGearTickSfx();

            if (timelineSpriteAnimationController != null)
            {
                yield return timelineSpriteAnimationController.PlayUseSkillRoutine(slotIndex, orderIndex);
            }

            lastAnimatedOrderIndex = orderIndex;
        }

        if (fillRemainingUseSkillLine && lastAnimatedOrderIndex >= 0 && lastAnimatedOrderIndex < 4)
        {
            yield return MoveTimelineSlotToGrindPositionRoutine(
                slotIndex,
                GetOrderGrindPositionX(slotIndex, 4),
                GetUseSkillGrindDuration()
            );
        }
    }

    public IEnumerator PlayTimelineActionAnimationsRoutine(int slotIndex, int startOrderIndex, int count, bool fillRemainingUseSkillLine = false)
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        ConfigureTimelineSpriteAnimationRootForActiveBar();

        int safeStartOrderIndex = Mathf.Clamp(startOrderIndex, 0, 5);
        int safeCount = Mathf.Max(0, count);

        for (int i = 0; i < safeCount; i++)
        {
            int orderIndex = safeStartOrderIndex + i;

            if (orderIndex < 0 || orderIndex >= 5)
                yield break;

            float animationDuration = GetUseSkillGrindDuration();
            float targetX = GetActionOrderStopPositionX(slotIndex, orderIndex);

            // 각 Order가 지정된 X 위치에 도달한 뒤 Use_skill 갈림 연출을 재생합니다.
            yield return MoveTimelineSlotToGrindPositionRoutine(
                slotIndex,
                targetX,
                animationDuration
            );

            // 실제 캐릭터/몬스터 예약 오더 위치에 도착해 타임라인이 멈춘 순간에만 1회 재생합니다.
            PlayTimelineGearTickSfx();

            if (timelineSpriteAnimationController != null)
            {
                yield return timelineSpriteAnimationController.PlayUseSkillRoutine(slotIndex, orderIndex);
            }

            // 마지막 실제 행동 뒤에 빈 Order가 남아 있으면 중간 정지 지점을 건너뛰고
            // 슬롯 완료 위치인 Order05(-580)까지 한 번에 이동합니다.
            if (fillRemainingUseSkillLine && i == safeCount - 1 && orderIndex < 4)
            {
                yield return MoveTimelineSlotToGrindPositionRoutine(
                    slotIndex,
                    GetOrderGrindPositionX(slotIndex, 4),
                    animationDuration
                );
            }
        }
    }

    private static float GetTurnMarkGrindPositionX(int slotIndex)
    {
        switch (Mathf.Clamp(slotIndex, 0, 4))
        {
            case 0: return -330f;
            case 1: return -650f;
            case 2: return -980f;
            case 3: return -1300f;
            case 4: return -1620f;
            default: return -1620f;
        }
    }

    // Stop just before the registered icon: order 1 uses TurnMark, subsequent
    // orders use the preceding order's fixed grind position.
    private static float GetActionOrderStopPositionX(int slotIndex, int orderIndex)
    {
        int safeOrderIndex = Mathf.Clamp(orderIndex, 0, 4);
        return safeOrderIndex == 0
            ? GetTurnMarkGrindPositionX(slotIndex)
            : GetOrderGrindPositionX(slotIndex, safeOrderIndex - 1);
    }

    private static float GetOrderGrindPositionX(int slotIndex, int orderIndex)
    {
        int safeSlotIndex = Mathf.Clamp(slotIndex, 0, OrderGrindPositions.Length - 1);
        int safeOrderIndex = Mathf.Clamp(orderIndex, 0, 4);
        return OrderGrindPositions[safeSlotIndex][safeOrderIndex];
    }

    private IEnumerator MoveTimelineSlotToGrindPositionRoutine(
        int slotIndex,
        float targetBarX,
        float duration)
    {
        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();

        if (activeTarget == null)
            yield break;

        // 갈림 위치는 TimelineBar 자체의 절대 anchoredPosition X를 사용합니다.
        // 슬롯별 좌표를 간격 계산으로 추정하지 않고 지정된 위치표를 그대로 적용합니다.
        float offsetX = targetBarX - activeTarget.anchoredPosition.x;

        // 갈림 연출 중 TimelineBar가 오른쪽으로 되돌아가는 상황은 허용하지 않습니다.
        if (offsetX >= -0.01f)
            yield break;

        // Spawn the grind effect only when the timeline actually starts travelling.
        // Gear rotation and bar movement begin in the same frame as the VFX.
        SpawnTimelineGrindVfx();
        PlayTimelineSlideGearRotation(1, duration);
        yield return MoveAllTimelineSlotSlideTargetsByOffsetRoutine(offsetX, duration);
    }

    private float GetTurnMarkGrindDuration()
    {
        float frameDuration = timelineSpriteAnimationController != null
            ? timelineSpriteAnimationController.GetTurnMarkAnimationDuration()
            : 0f;

        return GetGrindTimelineSlideDuration(frameDuration);
    }

    private float GetUseSkillGrindDuration()
    {
        float frameDuration = timelineSpriteAnimationController != null
            ? timelineSpriteAnimationController.GetUseSkillAnimationDuration()
            : 0f;

        return GetGrindTimelineSlideDuration(frameDuration);
    }

    private float GetGrindTimelineSlideDuration(float frameAnimationDuration)
    {
        return Mathf.Max(0.01f, timelineSlotSlideDuration, grindTimelineSlideDuration, frameAnimationDuration);
    }

    private GameObject SpawnTimelineGrindVfx()
    {
        if (timelineGrindVfxPrefab == null)
            return null;

        RectTransform canvasRoot = ResolveTimelineGrindVfxCanvasRoot();
        if (canvasRoot == null)
        {
            Debug.LogWarning("[BattleTimelineController] Timeline Grind VFX: BattleHUDCanvas를 찾을 수 없어 생성하지 않습니다.", this);
            return null;
        }

        // 월드에 생성하지 않고 BattleHUDCanvas의 마지막 자식(UI 최상단)에 생성합니다.
        GameObject vfx = Instantiate(timelineGrindVfxPrefab, canvasRoot, false);
        RectTransform vfxRect = vfx.GetComponent<RectTransform>();
        if (vfxRect != null)
        {
            vfxRect.anchoredPosition = timelineGrindVfxAnchoredPosition;
            vfxRect.localRotation = Quaternion.identity;
        }
        else
        {
            // Transform 프리팹도 캔버스 아래 로컬 좌표에 배치합니다.
            vfx.transform.localPosition = new Vector3(
                timelineGrindVfxAnchoredPosition.x,
                timelineGrindVfxAnchoredPosition.y,
                0f);
            vfx.transform.localRotation = Quaternion.identity;
        }

        vfx.transform.SetAsLastSibling();

        if (timelineGrindVfxLifeTime > 0f)
            Destroy(vfx, timelineGrindVfxLifeTime);

        return vfx;
    }

    private RectTransform ResolveTimelineGrindVfxCanvasRoot()
    {
        if (timelineGrindVfxCanvasRoot != null)
            return timelineGrindVfxCanvasRoot;

        // BattleSlot -> HUD_Root -> Resolution Viewport -> BattleHUDCanvas
        for (Transform current = transform; current != null; current = current.parent)
        {
            if (current.name == "BattleHUDCanvas" && current is RectTransform rect)
            {
                timelineGrindVfxCanvasRoot = rect;
                return rect;
            }
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            timelineGrindVfxCanvasRoot = canvas.GetComponent<RectTransform>();

        return timelineGrindVfxCanvasRoot;
    }

    public IEnumerator ResetTimelineSlotsToOriginalPositionRoutine()
    {
        AutoFindTimelineBarsIfNeeded();
        AutoBindTimelineSlotSlideTargetsIfNeeded();
        CaptureTimelineSlotOriginalPositionsIfNeeded();

        if (!HasTimelineSlotSlideTargets())
            yield break;

        yield return MoveTimelineSlotSlideTargetsToOriginalOneByOneRoutine();
        timelineSlotSlideStepIndex = 0;

        AutoFindTimelineSpriteAnimationControllerIfNeeded();
        if (timelineSpriteAnimationController != null)
        {
            RectTransform bar1 = timelineBarSlideTarget1;
            RectTransform bar2 = timelineBarSlideTarget2;

            if (bar1 != null)
            {
                timelineSpriteAnimationController.SetAnimationRoot(bar1);
                timelineSpriteAnimationController.ResetTurnMarksForNextTurn();
            }

            if (bar2 != null && bar2 != bar1)
            {
                timelineSpriteAnimationController.SetAnimationRoot(bar2);
                timelineSpriteAnimationController.ResetTurnMarksForNextTurn();
            }

            ConfigureTimelineSpriteAnimationRootForActiveBar();
        }
    }

    private void AutoBindEndButtonHoverRotationTargetIfNeeded()
    {
        if (!autoBindEndButtonHoverRotationTarget)
            return;

        if (endButtonHoverRotationTarget != null)
            return;

        endButtonHoverRotationTarget = FindRectTransformByName(transform, endButtonHoverRotationTargetName);

        if (endButtonHoverRotationTarget != null)
            return;

        Transform searchRoot = GetTimelineSearchRoot();
        endButtonHoverRotationTarget = FindRectTransformByName(searchRoot, endButtonHoverRotationTargetName);

        if (endButtonHoverRotationTarget != null)
            return;

        BattleTimelineBarUI foundTimelineBar = FindFirstObjectByType<BattleTimelineBarUI>(FindObjectsInactive.Include);

        if (foundTimelineBar != null)
            endButtonHoverRotationTarget = FindRectTransformByName(foundTimelineBar.transform, endButtonHoverRotationTargetName);
    }

    private RectTransform FindRectTransformByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName))
            return null;

        Transform found = FindChildRecursive(root, targetName);

        if (found == null)
            return null;

        return found.GetComponent<RectTransform>();
    }

    private void BindEndButtonHoverRotationEventsIfNeeded()
    {
        if (!playEndButtonHoverRotation)
            return;

        AutoBindEndButtonHoverRotationTargetIfNeeded();

        if (endButtonHoverRotationTarget == null)
            return;

        EndButtonHoverRotationRelay relay = endButtonHoverRotationTarget.GetComponent<EndButtonHoverRotationRelay>();

        if (relay == null)
            relay = endButtonHoverRotationTarget.gameObject.AddComponent<EndButtonHoverRotationRelay>();

        relay.Initialize(this);
    }

    private bool IsEndButtonHoverRotationAllowed()
    {
        if (!playEndButtonHoverRotation)
            return false;

        if (!isActiveAndEnabled)
            return false;

        if (isSlotSelectionLocked)
            return false;

        if (turnExecutor == null)
            turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);

        if (turnExecutor != null && !turnExecutor.CanAcceptPlayerInput)
            return false;

        return true;
    }

    private void CancelEndButtonHoverRotationIfNeeded()
    {
        if (!isEndButtonHovering)
            return;

        isEndButtonHovering = false;

        if (endButtonHoverRotationRoutine != null)
        {
            StopCoroutine(endButtonHoverRotationRoutine);
            endButtonHoverRotationRoutine = null;
        }

        PlayEndButtonHoverRotationTo(endButtonRotationBeforeHoverZ);
    }

    private void OnEndButtonHoverEnter()
    {
        if (!IsEndButtonHoverRotationAllowed())
            return;

        AutoBindEndButtonHoverRotationTargetIfNeeded();

        if (endButtonHoverRotationTarget == null)
            return;

        if (isEndButtonHovering)
            return;

        isEndButtonHovering = true;
        endButtonRotationBeforeHoverZ = GetTransformRotationZ(endButtonHoverRotationTarget);

        float targetRotationZ = endButtonRotationBeforeHoverZ + endButtonHoverRotationOffsetZ;

        PlayEndButtonHoverSfx();
        PlayEndButtonHoverRotationTo(targetRotationZ);
    }

    private void OnEndButtonHoverExit()
    {
        if (!playEndButtonHoverRotation)
            return;

        AutoBindEndButtonHoverRotationTargetIfNeeded();

        if (endButtonHoverRotationTarget == null)
            return;

        if (!isEndButtonHovering)
            return;

        if (keepHoverUntilMouseLeavesEndGearBounds && IsPointerInsideEndButtonHoverBounds())
            return;

        EndEndButtonHoverRotation();
    }

    private void HandleEndButtonHoverOutsidePolling()
    {
        if (!isEndButtonHovering)
            return;

        if (!keepHoverUntilMouseLeavesEndGearBounds)
            return;

        if (IsPointerInsideEndButtonHoverBounds())
            return;

        EndEndButtonHoverRotation();
    }

    private void EndEndButtonHoverRotation()
    {
        if (!isEndButtonHovering)
            return;

        isEndButtonHovering = false;
        PlayEndButtonHoverRotationTo(endButtonRotationBeforeHoverZ);
    }

    private bool IsPointerInsideEndButtonHoverBounds()
    {
        Vector2 screenPosition = GamepadNavigationRouter.HoverScreenPosition;

        return IsScreenPositionInsideRectTransformBounds(endButtonHoverRotationTarget, screenPosition);
    }

    private bool IsScreenPositionInsideRectTransformBounds(RectTransform rectTransform, Vector2 screenPosition)
    {
        if (rectTransform == null)
            return false;

        Vector3[] worldCorners = new Vector3[4];
        rectTransform.GetWorldCorners(worldCorners);

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;

        Camera canvasCamera = GetCanvasCamera(rectTransform);
        for (int i = 0; i < worldCorners.Length; i++)
        {
            Vector2 cornerScreenPosition = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldCorners[i]);
            minX = Mathf.Min(minX, cornerScreenPosition.x);
            minY = Mathf.Min(minY, cornerScreenPosition.y);
            maxX = Mathf.Max(maxX, cornerScreenPosition.x);
            maxY = Mathf.Max(maxY, cornerScreenPosition.y);
        }

        float padding = Mathf.Max(0f, endButtonHoverBoundsPadding);
        return screenPosition.x >= minX - padding &&
               screenPosition.x <= maxX + padding &&
               screenPosition.y >= minY - padding &&
               screenPosition.y <= maxY + padding;
    }

    private Camera GetCanvasCamera(RectTransform rectTransform)
    {
        Canvas canvas = rectTransform.GetComponentInParent<Canvas>();
        if (canvas == null)
            return null;

        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return canvas.worldCamera;
    }

    private void PlayEndButtonHoverRotationTo(float targetRotationZ)
    {
        if (endButtonHoverRotationTarget == null)
            return;

        if (endButtonHoverRotationRoutine != null)
            StopCoroutine(endButtonHoverRotationRoutine);

        endButtonHoverRotationRoutine = StartCoroutine(
            RotateEndButtonHoverToRoutine(targetRotationZ)
        );
    }

    private IEnumerator RotateEndButtonHoverToRoutine(float targetRotationZ)
    {
        float duration = Mathf.Max(0.01f, endButtonHoverRotationDuration);
        float elapsed = 0f;
        float startRotationZ = GetTransformRotationZ(endButtonHoverRotationTarget);

        while (elapsed < duration)
        {
            elapsed += useUnscaledTimeForEndButtonHoverRotation ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            SetTransformRotationZ(endButtonHoverRotationTarget, Mathf.LerpAngle(startRotationZ, targetRotationZ, easedT));
            yield return null;
        }

        SetTransformRotationZ(endButtonHoverRotationTarget, targetRotationZ);
        endButtonHoverRotationRoutine = null;
    }

    private void PlayEndButtonHoverSfx()
    {
        if (!playEndButtonHoverSfx)
            return;

        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(endButtonHoverSfxId, endButtonHoverSfxVolume);
    }

    private void PlayTimelineSlotSlideSfx()
    {
        if (!playTimelineSlotSlideSfx)
            return;

        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(timelineSlotSlideSfxId, timelineSlotSlideSfxVolume);
    }

    private void PlayTimelineSlideGearRotation(int completedStepCount, float durationOverride = -1f)
    {
        if (completedStepCount <= 0)
            return;

        AutoFindSelectedSlotEffectIfNeeded();
        AutoFindSelectedSlotGearEffectsIfNeeded();
        AutoBindEndButtonHoverRotationTargetIfNeeded();

        bool hasTarget =
            selectedSlotEffect != null ||
            selectedSlotLargeGearEffect != null ||
            selectedSlotSmallGearEffect != null ||
            endButtonHoverRotationTarget != null;

        if (!hasTarget)
            return;

        if (selectedSlotEffect != null && !selectedSlotEffect.gameObject.activeSelf)
            selectedSlotEffect.gameObject.SetActive(true);

        if (selectedSlotLargeGearEffect != null && !selectedSlotLargeGearEffect.gameObject.activeSelf)
            selectedSlotLargeGearEffect.gameObject.SetActive(true);

        if (selectedSlotSmallGearEffect != null && !selectedSlotSmallGearEffect.gameObject.activeSelf)
            selectedSlotSmallGearEffect.gameObject.SetActive(true);

        float mainTargetZ = GetTransformRotationZ(selectedSlotEffect) + selectedSlotEffectRotateStepZ * completedStepCount;
        float largeGearTargetZ = GetTransformRotationZ(selectedSlotLargeGearEffect) + selectedSlotLargeGearRotateStepZ * completedStepCount;
        float smallGearTargetZ = GetTransformRotationZ(selectedSlotSmallGearEffect) + selectedSlotSmallGearRotateStepZ * completedStepCount;

        float endButtonTargetZ = GetTransformRotationZ(endButtonHoverRotationTarget) + endButtonHoverRotationOffsetZ * completedStepCount;

        if (isEndButtonHovering)
            endButtonRotationBeforeHoverZ += endButtonHoverRotationOffsetZ * completedStepCount;

        if (selectedSlotEffectRoutine != null)
        {
            StopCoroutine(selectedSlotEffectRoutine);
            selectedSlotEffectRoutine = null;
        }

        if (endButtonHoverRotationRoutine != null)
        {
            StopCoroutine(endButtonHoverRotationRoutine);
            endButtonHoverRotationRoutine = null;
        }

        if (timelineSlideGearRotationRoutine != null)
            StopCoroutine(timelineSlideGearRotationRoutine);

        timelineSlideGearRotationRoutine = StartCoroutine(PlayTimelineSlideGearRotationRoutine(
            mainTargetZ,
            largeGearTargetZ,
            smallGearTargetZ,
            endButtonTargetZ,
            durationOverride
        ));
    }

    private IEnumerator PlayTimelineSlideGearRotationRoutine(
        float mainTargetZ,
        float largeGearTargetZ,
        float smallGearTargetZ,
        float endButtonTargetZ,
        float durationOverride)
    {
        float duration = durationOverride > 0f
            ? Mathf.Max(0.01f, durationOverride)
            : Mathf.Max(0.01f, timelineSlotSlideDuration);
        float elapsed = 0f;

        float mainStartZ = GetTransformRotationZ(selectedSlotEffect);
        float largeGearStartZ = GetTransformRotationZ(selectedSlotLargeGearEffect);
        float smallGearStartZ = GetTransformRotationZ(selectedSlotSmallGearEffect);
        float endButtonStartZ = GetTransformRotationZ(endButtonHoverRotationTarget);

        while (elapsed < duration)
        {
            float deltaTime = useUnscaledTimeForTimelineSlotSlide
                ? Time.unscaledDeltaTime
                : Time.deltaTime;
            elapsed += BattleConsecutiveActionPresentationContext.ScaleDeltaTime(deltaTime);
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            SetTransformRotationZ(selectedSlotEffect, Mathf.LerpAngle(mainStartZ, mainTargetZ, easedT));
            SetTransformRotationZ(selectedSlotLargeGearEffect, Mathf.LerpAngle(largeGearStartZ, largeGearTargetZ, easedT));
            SetTransformRotationZ(selectedSlotSmallGearEffect, Mathf.LerpAngle(smallGearStartZ, smallGearTargetZ, easedT));
            SetTransformRotationZ(endButtonHoverRotationTarget, Mathf.LerpAngle(endButtonStartZ, endButtonTargetZ, easedT));

            yield return null;
        }

        SetTransformRotationZ(selectedSlotEffect, mainTargetZ);
        SetTransformRotationZ(selectedSlotLargeGearEffect, largeGearTargetZ);
        SetTransformRotationZ(selectedSlotSmallGearEffect, smallGearTargetZ);
        SetTransformRotationZ(endButtonHoverRotationTarget, endButtonTargetZ);
        timelineSlideGearRotationRoutine = null;
    }

    private float GetTransformRotationZ(Transform target)
    {
        if (target == null)
            return 0f;

        return NormalizeAngle(target.localEulerAngles.z);
    }

    private void SetTransformRotationZ(Transform target, float zRotation)
    {
        if (target == null)
            return;

        Vector3 eulerAngles = target.localEulerAngles;
        eulerAngles.z = zRotation;
        target.localEulerAngles = eulerAngles;
    }

    private sealed class EndButtonHoverRotationRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private BattleTimelineController owner;

        public void Initialize(BattleTimelineController controller)
        {
            owner = controller;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            owner?.OnEndButtonHoverEnter();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            owner?.OnEndButtonHoverExit();
        }
    }

    private void AutoFindTotalUsedCostTextIfNeeded()
    {
        if (!autoFindTotalUsedCostText)
            return;

        if (totalUsedCostText != null)
            return;

        Transform searchRoot = GetTimelineSearchRoot();
        Transform found = FindChildRecursive(searchRoot, totalUsedCostTextObjectName);

        if (found == null)
        {
            BattleTimelineBarUI foundTimelineBar = FindFirstObjectByType<BattleTimelineBarUI>(FindObjectsInactive.Include);

            if (foundTimelineBar != null)
                found = FindChildRecursive(foundTimelineBar.transform, totalUsedCostTextObjectName);
        }

        if (found == null)
            return;

        totalUsedCostText = found.GetComponent<TMP_Text>();
    }

    private void RefreshTotalUsedCostText()
    {
        AutoFindTotalUsedCostTextIfNeeded();

        if (totalUsedCostText == null)
            return;

        int totalUsedCost = CalculateTotalReservedCost();
        string format = string.IsNullOrEmpty(totalUsedCostFormat) ? "{0}" : totalUsedCostFormat;
        totalUsedCostText.text = string.Format(format, totalUsedCost);
    }

    private int CalculateTotalReservedCost()
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int totalCost = 0;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null)
                    continue;

                totalCost += Mathf.Max(0, command.Cost);
            }
        }

        return totalCost;
    }

    private void AutoFindSelectedSlotValueTextIfNeeded()
    {
        if (!autoFindSelectedSlotValueText)
            return;

        if (selectedSlotValueText != null)
            return;

        Transform searchRoot = GetTimelineSearchRoot();
        Transform found = FindChildRecursive(searchRoot, "Value_text");

        if (found == null)
        {
            BattleTimelineBarUI foundTimelineBar = FindFirstObjectByType<BattleTimelineBarUI>(FindObjectsInactive.Include);

            if (foundTimelineBar != null)
                found = FindChildRecursive(foundTimelineBar.transform, "Value_text");
        }

        if (found == null)
            return;

        selectedSlotValueText = found.GetComponent<TMP_Text>();
    }

    private void AutoFindSelectedSlotEffectIfNeeded()
    {
        if (!autoFindSelectedSlotEffect)
            return;

        if (selectedSlotEffect != null)
            return;

        selectedSlotEffect = FindTimelineChildByName(selectedSlotEffectObjectName);
    }

    private void AutoFindSelectedSlotGearEffectsIfNeeded()
    {
        if (autoFindSelectedSlotLargeGearEffect && selectedSlotLargeGearEffect == null)
            selectedSlotLargeGearEffect = FindTimelineChildByName(selectedSlotLargeGearEffectObjectName);

        if (autoFindSelectedSlotSmallGearEffect && selectedSlotSmallGearEffect == null)
            selectedSlotSmallGearEffect = FindTimelineChildByName(selectedSlotSmallGearEffectObjectName);
    }


    private void AutoFindTimelineSpriteAnimationControllerIfNeeded()
    {
        if (!autoFindTimelineSpriteAnimationController)
            return;

        if (timelineSpriteAnimationController != null)
            return;

        BattleTimelineBarUI activeTimelineBarUI = GetActiveTimelineBarUI();

        if (activeTimelineBarUI != null)
        {
            timelineSpriteAnimationController = activeTimelineBarUI.GetComponentInParent<BattleTimelineSpriteAnimationController>(true);

            if (timelineSpriteAnimationController == null)
                timelineSpriteAnimationController = activeTimelineBarUI.GetComponentInChildren<BattleTimelineSpriteAnimationController>(true);
        }

        if (timelineSpriteAnimationController == null)
            timelineSpriteAnimationController = GetComponentInParent<BattleTimelineSpriteAnimationController>(true);

        if (timelineSpriteAnimationController == null)
            timelineSpriteAnimationController = GetComponentInChildren<BattleTimelineSpriteAnimationController>(true);

        if (timelineSpriteAnimationController == null)
            timelineSpriteAnimationController = FindFirstObjectByType<BattleTimelineSpriteAnimationController>(FindObjectsInactive.Include);
    }

    private Transform FindTimelineChildByName(string childName)
    {
        if (string.IsNullOrEmpty(childName))
            return null;

        Transform searchRoot = GetTimelineSearchRoot();
        Transform found = FindChildRecursive(searchRoot, childName);

        if (found != null)
            return found;

        BattleTimelineBarUI foundTimelineBar = FindFirstObjectByType<BattleTimelineBarUI>(FindObjectsInactive.Include);

        if (foundTimelineBar != null)
            found = FindChildRecursive(foundTimelineBar.transform, childName);

        return found;
    }

    private void AutoFindTimelineBarsIfNeeded()
    {
        if (timelineBarUI1 == null && timelineBarUI != null)
            timelineBarUI1 = timelineBarUI;

        if (timelineBarSlideTarget1 == null && timelineBarSlideTarget != null)
            timelineBarSlideTarget1 = timelineBarSlideTarget;

        Transform searchRoot = transform;

        if (timelineBarUI1 == null)
            timelineBarUI1 = FindTimelineBarUIByName(searchRoot, "TimelineBar1");

        if (timelineBarUI2 == null)
            timelineBarUI2 = FindTimelineBarUIByName(searchRoot, "TimelineBar2");

        if (timelineBarUI1 == null)
            timelineBarUI1 = FindTimelineBarUIByName(searchRoot, "TimelineBar");

        if (timelineBarSlideTarget1 == null && timelineBarUI1 != null)
            timelineBarSlideTarget1 = timelineBarUI1.GetComponent<RectTransform>();

        if (timelineBarSlideTarget2 == null && timelineBarUI2 != null)
            timelineBarSlideTarget2 = timelineBarUI2.GetComponent<RectTransform>();

        if (timelineBarUI == null)
            timelineBarUI = timelineBarUI1;
    }

    private BattleTimelineBarUI FindTimelineBarUIByName(Transform searchRoot, string objectName)
    {
        Transform found = FindChildRecursive(searchRoot, objectName);

        if (found == null)
            return null;

        BattleTimelineBarUI barUI = found.GetComponent<BattleTimelineBarUI>();

        if (barUI == null)
            barUI = found.gameObject.AddComponent<BattleTimelineBarUI>();

        return barUI;
    }


    private void AutoBindReserveSlotsFromTimelineBarIfNeeded()
    {
        bool needsRebind = reserveSlots == null || reserveSlots.Length != 5;

        if (!needsRebind)
        {
            for (int i = 0; i < reserveSlots.Length; i++)
            {
                if (reserveSlots[i] == null)
                {
                    needsRebind = true;
                    break;
                }
            }
        }

        if (!needsRebind)
            return;

        AutoFindTimelineBarsIfNeeded();

        BattleTimelineBarUI sourceBar = timelineBarUI1 != null ? timelineBarUI1 : timelineBarUI2;
        if (sourceBar == null)
            return;

        ReserveTurnSlotUI[] resolvedSlots = sourceBar.GetOrCreateReserveSlots(this);
        if (resolvedSlots == null || resolvedSlots.Length == 0)
            return;

        reserveSlots = resolvedSlots;
        InitializeMonsterCommandSlots();
    }

    private void InitTimelineBars()
    {
        AutoFindTimelineBarsIfNeeded();

        if (timelineBarUI1 != null)
            timelineBarUI1.Init(this);

        if (timelineBarUI2 != null && timelineBarUI2 != timelineBarUI1)
            timelineBarUI2.Init(this);

        SetActiveTimelineSlotVisual(activeSlotIndex);
    }

    private BattleTimelineBarUI GetActiveTimelineBarUI()
    {
        AutoFindTimelineBarsIfNeeded();

        if (activeTimelineBarIndex == 0)
            return timelineBarUI1 != null ? timelineBarUI1 : timelineBarUI2;

        return timelineBarUI2 != null ? timelineBarUI2 : timelineBarUI1;
    }

    private BattleTimelineBarUI GetStandbyTimelineBarUI()
    {
        AutoFindTimelineBarsIfNeeded();

        if (activeTimelineBarIndex == 0)
            return timelineBarUI2;

        return timelineBarUI1;
    }

    private RectTransform GetActiveTimelineBarSlideTarget()
    {
        AutoFindTimelineBarsIfNeeded();

        if (activeTimelineBarIndex == 0)
            return timelineBarSlideTarget1 != null ? timelineBarSlideTarget1 : timelineBarSlideTarget2;

        return timelineBarSlideTarget2 != null ? timelineBarSlideTarget2 : timelineBarSlideTarget1;
    }

    private RectTransform GetStandbyTimelineBarSlideTarget()
    {
        AutoFindTimelineBarsIfNeeded();

        if (activeTimelineBarIndex == 0)
            return timelineBarSlideTarget2;

        return timelineBarSlideTarget1;
    }

    private RectTransform[] GetTimelineBarSlideTargets()
    {
        AutoFindTimelineBarsIfNeeded();

        // 진행 연출 중에는 현재 활성 TimelineBar만 이동합니다.
        // 대기 Bar까지 같이 움직이면 턴 종료 직전에 화면을 가로질러
        // 휙 지나가는 것처럼 보일 수 있습니다.
        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();
        return activeTarget != null ? new[] { activeTarget } : System.Array.Empty<RectTransform>();
    }

    private void SetActiveTimelineSlotVisual(int slotIndex)
    {
        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        BattleTimelineBarUI standbyBar = GetStandbyTimelineBarUI();

        if (activeBar != null)
        {
            activeBar.SetActiveTimelineSlot(slotIndex);
            activeBar.SetTurnMarkChildrenVisible(true);
        }

        if (standbyBar != null && standbyBar != activeBar)
        {
            standbyBar.SetActiveTimelineSlot(-1);
            standbyBar.SetTurnMarkChildrenVisible(false);
        }
    }

    private void AutoBindTimelineSlotSlideTargetsIfNeeded()
    {
        AutoFindTimelineBarsIfNeeded();
    }

    private void CaptureTimelineSlotOriginalPositionsIfNeeded()
    {
        AutoFindTimelineBarsIfNeeded();

        if (timelineBarOriginalPositionCaptured)
            return;

        if (timelineBarSlideTarget1 != null)
            timelineBar1OriginalAnchoredPosition = timelineBarSlideTarget1.anchoredPosition;

        if (timelineBarSlideTarget2 != null)
            timelineBar2OriginalAnchoredPosition = timelineBarSlideTarget2.anchoredPosition;
        else if (timelineBarSlideTarget1 != null)
            timelineBar2OriginalAnchoredPosition = timelineBar1OriginalAnchoredPosition + new Vector2(standbyTimelineBarOffsetX, 0f);

        // 두 TimelineBar의 실제 RectTransform 너비나 현재 배치값을 기준으로 간격을 다시 계산하지 않습니다.
        // Inspector에서 지정한 Standby Timeline Bar Offset X 값만 사용해야
        // 0 / 1420 위치를 번갈아 쓰는 구조가 흔들리지 않습니다.
        resolvedStandbyTimelineBarOffsetX = Mathf.Abs(standbyTimelineBarOffsetX);

        if (resolvedStandbyTimelineBarOffsetX <= 0.01f)
            resolvedStandbyTimelineBarOffsetX = 1420f;

        timelineBarOriginalPositionCaptured = true;
    }

    private Vector2 GetTimelineBarBasePosition()
    {
        Vector2 basePosition = timelineBarSlideTarget1 != null
            ? timelineBar1OriginalAnchoredPosition
            : timelineBar2OriginalAnchoredPosition;

        basePosition.x = timelineBarStartPositionX;
        return basePosition;
    }



    public void ResetTimelineBarsForNewBattleRoom()
    {
        AutoFindTimelineBarsIfNeeded();
        CaptureTimelineSlotOriginalPositionsIfNeeded();

        if (timelineSlotSlideRoutine != null)
        {
            StopCoroutine(timelineSlotSlideRoutine);
            timelineSlotSlideRoutine = null;
        }

        if (timelineSlideGearRotationRoutine != null)
        {
            StopCoroutine(timelineSlideGearRotationRoutine);
            timelineSlideGearRotationRoutine = null;
        }

        activeTimelineBarIndex = 0;
        completedTimelineBarPositionApplied = false;
        timelineSlotSlideStepIndex = 0;

        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();
        RectTransform standbyTarget = GetStandbyTimelineBarSlideTarget();
        Vector2 basePosition = GetTimelineBarBasePosition();

        if (activeTarget != null)
            activeTarget.anchoredPosition = basePosition;

        if (standbyTarget != null && standbyTarget != activeTarget)
            standbyTarget.anchoredPosition = basePosition + new Vector2(resolvedStandbyTimelineBarOffsetX, 0f);

        // 체인은 턴마다 초기화하지 않고, 새 전투방 최초 진입에서만 시작 위치로 맞춥니다.
        ResetChainLoopForBar(timelineBarUI1);
        if (timelineBarUI2 != null && timelineBarUI2 != timelineBarUI1)
            ResetChainLoopForBar(timelineBarUI2);

        ConfigureTimelineSpriteAnimationRootForActiveBar();

        if (timelineSpriteAnimationController != null)
            timelineSpriteAnimationController.ResetTimelineSpritesForNextTurn();

        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        BattleTimelineBarUI standbyBar = GetStandbyTimelineBarUI();

        if (activeBar != null)
        {
            activeBar.SetActiveTimelineSlot(activeSlotIndex);
            activeBar.SetTurnMarkChildrenVisible(true);
            activeBar.SetEmptyUseSkillSlotsVisible(true);
        }

        if (standbyBar != null && standbyBar != activeBar)
        {
            standbyBar.Clear();
            standbyBar.SetPlayerLockedSlot(-1);
            standbyBar.SetActiveTimelineSlot(-1);
            standbyBar.SetTurnMarkChildrenVisible(false);
            standbyBar.SetEmptyUseSkillSlotsVisible(false);
        }

        RefreshTimeline();
    }

    private void PrepareTimelineBarsForActiveTurn(bool swapActiveBar)
    {
        AutoFindTimelineBarsIfNeeded();
        CaptureTimelineSlotOriginalPositionsIfNeeded();

        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();
        RectTransform standbyTarget = GetStandbyTimelineBarSlideTarget();

        Vector3[] chainWorldPositions = null;
        ChainLoopScroller activeChain = GetChainLoopScroller(activeBar);
        if (activeChain != null)
            chainWorldPositions = activeChain.CaptureWorldPositions();

        if (swapActiveBar && activeBar != null)
        {
            // 현재 슬롯 세트는 갈림 연출의 마지막 프레임/숨김 상태가 남아 있을 수 있습니다.
            // 이 세트가 곧 다음 Next 슬롯으로 재활용되므로 승격/교체 전에 원래 비주얼로 복구합니다.
            ConfigureTimelineSpriteAnimationRootForActiveBar();
            if (timelineSpriteAnimationController != null)
                timelineSpriteAnimationController.ResetTimelineSpritesForNextTurn();

            ReserveTurnSlotUI[] promotedSlots = activeBar.PromoteTrailingTimelineGroupsToCurrent(this);
            if (promotedSlots != null && promotedSlots.Length > 0)
                reserveSlots = promotedSlots;
        }

        completedTimelineBarPositionApplied = false;

        Vector2 activeBasePosition = GetTimelineBarBasePosition();
        if (activeTarget != null)
            activeTarget.anchoredPosition = activeBasePosition;

        if (standbyTarget != null && standbyTarget != activeTarget)
            standbyTarget.anchoredPosition = activeBasePosition + new Vector2(resolvedStandbyTimelineBarOffsetX, 0f);

        if (chainWorldPositions != null && activeChain != null)
            activeChain.RestoreWorldPositions(chainWorldPositions);

        ConfigureTimelineSpriteAnimationRootForActiveBar();

        // Current/Next 슬롯의 이름과 역할이 교체되면 animationRoot 자체는 같은 TimelineBar이므로
        // SetAnimationRoot만 호출해서는 SpriteAnimationController의 기존 Image 참조가 갱신되지 않습니다.
        // 반드시 새 TimelineSlot01~05를 다시 탐색한 뒤 Current 쪽만 원본 프레임으로 복구해야 합니다.
        // 그렇지 않으면 이전 Current(현재 Next)의 TurnMark/Use_skill이 계속 애니메이션 대상으로 남아
        // Next TurnMark에 갈림 프레임이 남고 비어 있는 Order 루트까지 다시 활성화됩니다.
        if (swapActiveBar && timelineSpriteAnimationController != null)
        {
            timelineSpriteAnimationController.RefreshTargets();
            timelineSpriteAnimationController.ResetTimelineSpritesForNextTurn();
        }

        SetActiveTimelineSlotVisual(activeSlotIndex);

        if (activeBar != null)
        {
            activeBar.SetEmptyUseSkillSlotsVisible(true);
            activeBar.SetTurnMarkChildrenVisible(true);
        }

        BattleTimelineBarUI standbyBar = GetStandbyTimelineBarUI();
        if (standbyBar != null && standbyBar != activeBar)
        {
            standbyBar.SetActiveTimelineSlot(-1);
            standbyBar.SetTurnMarkChildrenVisible(false);
            standbyBar.SetEmptyUseSkillSlotsVisible(false);
        }
    }

    private static ChainLoopScroller GetChainLoopScroller(BattleTimelineBarUI barUI)
    {
        if (barUI == null)
            return null;

        ChainLoopScroller scroller = barUI.GetComponent<ChainLoopScroller>();
        if (scroller != null)
            return scroller;

        return barUI.GetComponentInChildren<ChainLoopScroller>(true);
    }

    private static void ResetChainLoopForBar(BattleTimelineBarUI barUI)
    {
        ChainLoopScroller scroller = GetChainLoopScroller(barUI);
        if (scroller != null)
            scroller.ResetPositions();
    }

    private void ConfigureTimelineSpriteAnimationRootForActiveBar()
    {
        AutoFindTimelineSpriteAnimationControllerIfNeeded();

        if (timelineSpriteAnimationController == null)
            return;

        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();
        timelineSpriteAnimationController.SetAnimationRoot(activeTarget != null ? activeTarget : null);
    }

    private bool HasTimelineSlotSlideTargets()
    {
        return GetTimelineBarSlideTargets().Length > 0;
    }

    private IEnumerator MoveAllTimelineSlotSlideTargetsByOffsetRoutine(float offsetX, float durationOverride = -1f, bool allowCompletedClamp = false)
    {
        RectTransform[] targets = GetTimelineBarSlideTargets();

        if (targets == null || targets.Length <= 0 || Mathf.Approximately(offsetX, 0f))
            yield break;

        // 두 개의 TimelineBar가 0 / 1420 위치를 번갈아 쓰는 구조에서
        // 진행 중인 Bar가 완료 위치에 도착할 때 추가 보정 이동이 들어가면 안 됩니다.
        // 따라서 모든 라인 이동 요청은 완료 위치를 넘지 않도록 항상 한 번 제한합니다.
        float appliedOffsetX = ClampTimelineBarOffsetToCompletedPosition(offsetX);

        if (Mathf.Approximately(appliedOffsetX, 0f))
            yield break;

        Vector2[] startPositions = new Vector2[targets.Length];
        Vector2[] targetPositions = new Vector2[targets.Length];

        for (int i = 0; i < targets.Length; i++)
        {
            startPositions[i] = targets[i].anchoredPosition;
            targetPositions[i] = startPositions[i] + new Vector2(appliedOffsetX, 0f);
        }

        yield return MoveTimelineBarsToPositionsRoutine(targets, startPositions, targetPositions, durationOverride);
    }

    private float ClampTimelineBarOffsetToCompletedPosition(float offsetX)
    {
        RectTransform activeTarget = GetActiveTimelineBarSlideTarget();

        if (activeTarget == null || Mathf.Approximately(offsetX, 0f))
            return offsetX;

        float completedX = completedTurnTimelineBarPositionX;
        float currentX = activeTarget.anchoredPosition.x;
        float targetX = currentX + offsetX;

        if (targetX < completedX)
            return completedX - currentX;

        return offsetX;
    }

    private IEnumerator MoveTimelineSlotSlideTargetsToOriginalOneByOneRoutine()
    {
        PrepareTimelineBarsForActiveTurn(true);
        yield break;
    }

    private IEnumerator MoveTimelineBarsToPositionsRoutine(
        RectTransform[] targets,
        Vector2[] startPositions,
        Vector2[] targetPositions,
        float durationOverride = -1f)
    {
        if (timelineSlotSlideRoutine != null)
            StopCoroutine(timelineSlotSlideRoutine);

        timelineSlotSlideRoutine = StartCoroutine(MoveTimelineBarsCoroutine(
            targets,
            startPositions,
            targetPositions,
            durationOverride));

        yield return timelineSlotSlideRoutine;
    }

    private IEnumerator MoveTimelineBarsCoroutine(
        RectTransform[] targets,
        Vector2[] startPositions,
        Vector2[] targetPositions,
        float durationOverride = -1f)
    {
        if (targets == null || startPositions == null || targetPositions == null)
            yield break;

        float duration = durationOverride > 0f
            ? Mathf.Max(0.01f, durationOverride)
            : Mathf.Max(0.01f, timelineSlotSlideDuration);
        float elapsed = 0f;
        Transform[] gearTargets = GetTimelineBarGearTargets();
        float[] gearRotateSteps = GetTimelineBarGearRotateSteps();
        float[] gearStartRotations = CaptureTimelineBarGearRotationState(gearTargets);

        while (elapsed < duration)
        {
            float deltaTime = useUnscaledTimeForTimelineSlotSlide
                ? Time.unscaledDeltaTime
                : Time.deltaTime;
            elapsed += BattleConsecutiveActionPresentationContext.ScaleDeltaTime(deltaTime);
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null || i >= startPositions.Length || i >= targetPositions.Length)
                    continue;

                targets[i].anchoredPosition = Vector2.Lerp(startPositions[i], targetPositions[i], easedT);
            }

            ApplyTimelineBarGearRotation(
                gearTargets,
                gearStartRotations,
                gearRotateSteps,
                easedT);

            yield return null;
        }

        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null || i >= targetPositions.Length)
                continue;

            targets[i].anchoredPosition = targetPositions[i];
        }

        CompleteTimelineBarGearRotation(
            gearTargets,
            gearStartRotations,
            gearRotateSteps);

        timelineSlotSlideRoutine = null;
    }

    private void PlayTimelineGearTickSfx()
    {
        if (!playTimelineGearTickSfx)
            return;

        if (string.IsNullOrWhiteSpace(timelineGearTickSfxId))
            return;

        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(timelineGearTickSfxId, timelineGearTickSfxVolume);
    }

    private Transform[] GetTimelineBarGearTargets()
    {
        return new[]
        {
            leftLargeGear,
            leftMediumGear,
            leftSmallGear,
            rightLargeGear1,
            rightLargeGear2,
            rightMediumGear,
            rightSmallGear
        };
    }

    private float[] GetTimelineBarGearRotateSteps()
    {
        return new[]
        {
            leftLargeGearRotateStepZ,
            leftMediumGearRotateStepZ,
            leftSmallGearRotateStepZ,
            rightLargeGear1RotateStepZ,
            rightLargeGear2RotateStepZ,
            rightMediumGearRotateStepZ,
            rightSmallGearRotateStepZ
        };
    }

    private float[] CaptureTimelineBarGearRotationState(Transform[] gearTargets)
    {
        if (gearTargets == null)
            return System.Array.Empty<float>();

        float[] startRotations = new float[gearTargets.Length];

        for (int i = 0; i < gearTargets.Length; i++)
            startRotations[i] = GetTransformRotationZ(gearTargets[i]);

        return startRotations;
    }

    private void ApplyTimelineBarGearRotation(
        Transform[] gearTargets,
        float[] startRotations,
        float[] rotateSteps,
        float progress)
    {
        if (gearTargets == null || startRotations == null || rotateSteps == null)
            return;

        int count = Mathf.Min(gearTargets.Length, startRotations.Length, rotateSteps.Length);

        for (int i = 0; i < count; i++)
        {
            if (gearTargets[i] == null)
                continue;

            float targetRotation = startRotations[i] + rotateSteps[i];
            SetTransformRotationZ(
                gearTargets[i],
                Mathf.LerpAngle(startRotations[i], targetRotation, progress));
        }
    }

    private void CompleteTimelineBarGearRotation(
        Transform[] gearTargets,
        float[] startRotations,
        float[] rotateSteps)
    {
        if (gearTargets == null || startRotations == null || rotateSteps == null)
            return;

        int count = Mathf.Min(gearTargets.Length, startRotations.Length, rotateSteps.Length);

        for (int i = 0; i < count; i++)
        {
            if (gearTargets[i] == null)
                continue;

            SetTransformRotationZ(gearTargets[i], startRotations[i] + rotateSteps[i]);
        }
    }

    private Transform GetTimelineSearchRoot()
    {
        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();

        if (activeBar != null)
            return activeBar.transform;

        return transform;
    }

    private void PlaySelectedSlotEffect(int previousSlotIndex, int currentSlotIndex)
    {
        AutoFindSelectedSlotEffectIfNeeded();
        AutoFindSelectedSlotGearEffectsIfNeeded();

        if (selectedSlotEffect == null &&
            selectedSlotLargeGearEffect == null &&
            selectedSlotSmallGearEffect == null)
        {
            return;
        }

        int rotateDirection = GetSelectedSlotEffectRotateDirection(previousSlotIndex, currentSlotIndex);

        if (rotateDirection == 0)
            return;

        if (selectedSlotEffect != null && !selectedSlotEffect.gameObject.activeSelf)
            selectedSlotEffect.gameObject.SetActive(true);

        if (selectedSlotLargeGearEffect != null && !selectedSlotLargeGearEffect.gameObject.activeSelf)
            selectedSlotLargeGearEffect.gameObject.SetActive(true);

        if (selectedSlotSmallGearEffect != null && !selectedSlotSmallGearEffect.gameObject.activeSelf)
            selectedSlotSmallGearEffect.gameObject.SetActive(true);

        PlaySelectedSlotEffectSfx();

        if (selectedSlotEffectRoutine != null)
            StopCoroutine(selectedSlotEffectRoutine);

        selectedSlotEffectRoutine = StartCoroutine(PlaySelectedSlotEffectRoutine(rotateDirection));
    }

    private void PlaySelectedSlotEffectSfx()
    {
        if (!playSelectedSlotEffectSfx)
            return;

        if (AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(selectedSlotEffectSfxId, selectedSlotEffectSfxVolume);
    }

    private int GetSelectedSlotEffectRotateDirection(int previousSlotIndex, int currentSlotIndex)
    {
        if (currentSlotIndex < 0)
            return 0;

        if (previousSlotIndex < 0)
            return 1;

        if (currentSlotIndex > previousSlotIndex)
            return 1;

        if (currentSlotIndex < previousSlotIndex)
            return -1;

        return 0;
    }

    private IEnumerator PlaySelectedSlotEffectRoutine(int rotateDirection)
    {
        float duration = Mathf.Max(0.01f, selectedSlotEffectDuration);
        float elapsed = 0f;

        float mainStartZ = GetTransformRotationZ(selectedSlotEffect);
        float mainTargetZ = mainStartZ + selectedSlotEffectRotateStepZ * rotateDirection;

        float largeGearStartZ = GetTransformRotationZ(selectedSlotLargeGearEffect);
        float largeGearTargetZ = largeGearStartZ + selectedSlotLargeGearRotateStepZ * rotateDirection;

        float smallGearStartZ = GetTransformRotationZ(selectedSlotSmallGearEffect);
        float smallGearTargetZ = smallGearStartZ + selectedSlotSmallGearRotateStepZ * rotateDirection;

        while (elapsed < duration)
        {
            elapsed += useUnscaledTimeForSelectedSlotEffect ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            SetTransformRotationZ(selectedSlotEffect, Mathf.LerpAngle(mainStartZ, mainTargetZ, easedT));
            SetTransformRotationZ(selectedSlotLargeGearEffect, Mathf.LerpAngle(largeGearStartZ, largeGearTargetZ, easedT));
            SetTransformRotationZ(selectedSlotSmallGearEffect, Mathf.LerpAngle(smallGearStartZ, smallGearTargetZ, easedT));
            yield return null;
        }

        SetTransformRotationZ(selectedSlotEffect, mainTargetZ);
        SetTransformRotationZ(selectedSlotLargeGearEffect, largeGearTargetZ);
        SetTransformRotationZ(selectedSlotSmallGearEffect, smallGearTargetZ);
        selectedSlotEffectRoutine = null;
    }

    private float GetSelectedSlotEffectRotationZ()
    {
        AutoFindSelectedSlotEffectIfNeeded();

        if (selectedSlotEffect == null)
            return 0f;

        return NormalizeAngle(selectedSlotEffect.localEulerAngles.z);
    }

    private float NormalizeAngle(float angle)
    {
        while (angle > 180f)
            angle -= 360f;

        while (angle <= -180f)
            angle += 360f;

        return angle;
    }

    private void SetSelectedSlotEffectRotation(float zRotation)
    {
        AutoFindSelectedSlotEffectIfNeeded();

        if (selectedSlotEffect == null)
            return;

        Vector3 eulerAngles = selectedSlotEffect.localEulerAngles;
        eulerAngles.z = zRotation;
        selectedSlotEffect.localEulerAngles = eulerAngles;
    }

    private void RefreshSelectedSlotValueText()
    {
        AutoFindSelectedSlotValueTextIfNeeded();

        if (selectedSlotValueText == null)
            return;

        if (activeSlotIndex < 0)
            selectedSlotValueText.text = emptySelectedSlotText;
        else
            selectedSlotValueText.text = (activeSlotIndex + 1).ToString();
    }

    private Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (child.name == childName)
                return child;

            Transform found = FindChildRecursive(child, childName);

            if (found != null)
                return found;
        }

        return null;
    }

    public void ShowSkillHoverRangePreview(CharacterRuntimeData runtimeData, SkillMasterData skillData)
    {
        if (runtimeData == null || skillData == null)
            return;

        if (activeSlotIndex < 0)
            return;

        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        if (playerSkillReservationController == null)
            return;

        playerSkillReservationController.ShowSkillHoverRangePreview(
            runtimeData,
            skillData,
            activeSlotIndex
        );
    }

    public void CancelGridSelectionWhenHoveringDifferentSkill(
        CharacterRuntimeData runtimeData,
        SkillMasterData skillData)
    {
        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        playerSkillReservationController?.CancelSelectionWhenHoveringDifferentSkill(
            runtimeData,
            skillData
        );
    }

    public void ClearSkillHoverRangePreview()
    {
        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        if (playerSkillReservationController != null)
            playerSkillReservationController.ClearSkillHoverRangePreview();
    }

    /// <summary>
    /// 현재 선택 중인 이동/스킬 예약만 취소합니다. 타임라인에 확정된 행동은 유지합니다.
    /// 우클릭과 ESC, 슬롯 변경에서 공통으로 사용합니다.
    /// </summary>
    public bool CancelPendingActionSelection(bool playSound = true)
    {
        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        bool hadSelection = selectedSkill != null ||
                            (playerSkillReservationController != null &&
                             playerSkillReservationController.IsSkillSelectionActive());
        bool hadPendingInsertion = HasPendingPlayerInsertion;
        ClearPendingPlayerInsertion();
        if (!hadSelection)
            return hadPendingInsertion;

        playerSkillReservationController?.ClearPreview();
        selectedSkill = null;
        if (playSound)
            AudioManager.Instance?.PlaySfx(selectionCancelSfxId);
        return true;
    }

    internal bool IsSelectingGridFor(CharacterRuntimeData runtime, SkillMasterData skillData)
    {
        return playerSkillReservationController != null &&
               playerSkillReservationController.IsGridSelectionActiveFor(runtime, skillData);
    }

    public void RejectPendingActionSelection(bool playSound = false)
    {
        if (selectedSkill != null)
            PlayerReservationResolved?.Invoke(selectedCharacter, selectedSkill, false, false);

        CancelPendingActionSelection(playSound);
        ClearPendingPlayerInsertion();
    }

    public void CancelSkillReservationPreviewFromSkillList(CharacterRuntimeData runtimeData)
    {
        if (runtimeData != null &&
            selectedCharacter != null &&
            selectedCharacter != runtimeData &&
            selectedCharacter.CharacterId != runtimeData.CharacterId)
        {
            return;
        }

        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        if (playerSkillReservationController != null)
            playerSkillReservationController.ClearPreview();

        selectedSkill = null;
        ClearPendingPlayerInsertion();
    }

    private void TryStartSkillReservation(float previewSeconds = 0f)
    {
        if (activeSlotIndex < 0)
        {
            if (selectedSkill != null)
                ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectTimelineSlotFirst));

            return;
        }

        if (selectedCharacter == null && selectedSkill == null)
            return;

        if (selectedCharacter == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SelectCharacterFirst));
            return;
        }

        if (selectedSkill == null)
            return;

        if (reserveSlots == null || reserveSlots.Length <= 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotMissing));
            selectedSkill = null;
            return;
        }

        if (activeSlotIndex >= reserveSlots.Length)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotUnavailable));
            selectedSkill = null;
            return;
        }

        ReserveTurnSlotUI slot = reserveSlots[activeSlotIndex];

        if (slot == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotUnavailable));
            selectedSkill = null;
            return;
        }

        PlayerReservedCommand costCheckCommand =
            new PlayerReservedCommand(selectedCharacter, selectedSkill);
        bool canMergeMoveCommand =
            CanMergeMoveCommandInSlot(activeSlotIndex, selectedCharacter, selectedSkill);

        if (!canMergeMoveCommand)
        {
            PrepareCommandForReservation(activeSlotIndex, costCheckCommand);

            string blockReason = GetReserveBlockReason(costCheckCommand);
            if (!string.IsNullOrEmpty(blockReason))
            {
                ShowBattleWarning(blockReason);
                RejectPendingActionSelection();
                return;
            }
        }

        if (!canMergeMoveCommand && !CanAddPlayerCommandToSlot(activeSlotIndex))
        {
            ShowCombinedSlotCapacityWarning();
            RejectPendingActionSelection();
            return;
        }

        int casterGridIndex = GetPreviewGridIndexAtSlotEnd(selectedCharacter, activeSlotIndex);

        if (casterGridIndex < 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.CharacterPositionMissing));
            Debug.LogWarning($"[BattleTimelineController] 캐릭터 위치를 찾을 수 없습니다: {selectedCharacter.CharacterId}");
            RejectPendingActionSelection();
            return;
        }

        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        if (playerSkillReservationController == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillReservationControllerMissing));
            Debug.LogWarning("[BattleTimelineController] PlayerSkillReservationController가 없습니다.");
            RejectPendingActionSelection();
            return;
        }

        BattleDirection casterDirection = GetPreviewDirection(selectedCharacter, activeSlotIndex);

        playerSkillReservationController.StartReservation(
            selectedCharacter,
            selectedSkill,
            casterGridIndex,
            activeSlotIndex,
            casterDirection,
            GetSelectedCharacterSprite(),
            previewSeconds
        );
    }

    public bool ConfirmPlayerCommand(int slotIndex, PlayerReservedCommand command)
    {
        if (SteamBattleStateSynchronizer.TryHandlePlayerCommandReservation(
                this,
                slotIndex,
                command,
                pendingPlayerInsertionSlotIndex == slotIndex
                    ? pendingPlayerInsertionIndex
                    : -1,
                out bool networkAccepted))
        {
            return networkAccepted;
        }

        return ConfirmPlayerCommandFromNetwork(slotIndex, command);
    }

    public bool ConfirmPlayerCommandFromNetwork(int slotIndex, PlayerReservedCommand command)
    {
        return ConfirmPlayerCommandFromNetwork(slotIndex, command, false);
    }

    public bool ConfirmPlayerCommandFromNetwork(
        int slotIndex,
        PlayerReservedCommand command,
        bool ignoreNetworkViewedSlotLock,
        bool clearLocalSelectionOnReject = true)
    {
        if (command == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillReservationMissing));
            return false;
        }

        if (!TutorialBattleSequence.CanAcceptTutorialCommand(command, this))
            return false;

        if (reserveSlots == null || reserveSlots.Length <= 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotMissing));
            return false;
        }

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotUnavailable));
            return false;
        }

        if (IsPlayerSlotLocked(slotIndex, ignoreNetworkViewedSlotLock))
        {
            ShowPlayerLockedSlotWarning();
            return false;
        }

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];
        bool hasExplicitInsertion =
            pendingPlayerInsertionSlotIndex == slotIndex &&
            pendingPlayerInsertionIndex >= 0;

        if (slot == null)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineSlotUnavailable));
            return false;
        }

        string equipmentBlockReason = GetEquipmentReservationBlockReason(command, slotIndex);
        if (!string.IsNullOrEmpty(equipmentBlockReason))
        {
            ShowBattleWarning(equipmentBlockReason);
            if (clearLocalSelectionOnReject)
                RejectPendingActionSelection();
            return false;
        }

        if (!hasExplicitInsertion &&
            !HasTrailingFacingFlip(slot, command) &&
            TryHandleMoveCommandMerge(
                slot,
                command,
                clearLocalSelectionOnReject,
                out bool mergeSucceeded))
        {
            if (mergeSucceeded)
            {
                selectedSkill = null;
                PlayerReservationResolved?.Invoke(command.UserRuntime, command.SkillData, false, true);
            }

            return mergeSucceeded;
        }

        PrepareCommandForReservation(slotIndex, command);

        string blockReason = GetReserveBlockReason(command);
        if (!string.IsNullOrEmpty(blockReason))
        {
            ShowBattleWarning(blockReason);
            if (clearLocalSelectionOnReject)
                RejectPendingActionSelection();
            return false;
        }

        if (!CanAddPlayerCommandToSlot(
                slotIndex,
                command.TimelineEntryCost,
                ignoreNetworkViewedSlotLock))
        {
            ShowCombinedSlotCapacityWarning();
            if (clearLocalSelectionOnReject)
                RejectPendingActionSelection();
            return false;
        }

        bool added = hasExplicitInsertion
            ? slot.InsertCommand(pendingPlayerInsertionIndex, command)
            : slot.AddCommand(command);

        if (!added)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillReservationFailed));
            Debug.LogWarning("[BattleTimelineController] 예약 슬롯이 가득 찼습니다.");
            if (clearLocalSelectionOnReject)
                RejectPendingActionSelection();
            return false;
        }

        MergePrecedingFacingFlipIntoCommand(slot, command);

        BattleEquipmentEffectService.TryApplyAndConsumeSpiderWebMoveCostPenalty(command);
        RecordPlayerReservation(slotIndex, command);

        RecalculateAllReservedCosts();

        RefreshReservationSimulation();
        RefreshTimeline();
        GetActiveTimelineBarUI()?.PlayPlayerReservationFeedback(slotIndex, command);
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
        selectedSkill = null;
        ClearPendingPlayerInsertion();
        PlayerReservationResolved?.Invoke(command.UserRuntime, command.SkillData, command.IsFacingFlipCommand, true);

        return true;
    }

    public bool AddPlayerCommandFromNetworkSnapshot(int slotIndex, PlayerReservedCommand command)
    {
        if (command == null)
            return false;

        if (reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return false;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null ||
            !slot.CanAddCommand(command) ||
            !CanAddPlayerCommandToSlot(
                slotIndex,
                command.TimelineEntryCost,
                ignoreNetworkViewedSlotLock: true))
        {
            return false;
        }

        PrepareCommandForReservation(slotIndex, command);

        if (!slot.AddCommand(command))
            return false;

        return true;
    }

    public void FinalizeNetworkSnapshotReservations()
    {
        RebindPlayerReservationHistoryCommands();
        RecalculateAllReservedCosts();
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
        selectedSkill = null;
        PlayerReservationHistoryChanged?.Invoke();
    }

    private string GetEquipmentReservationBlockReason(
        PlayerReservedCommand command,
        int slotIndex)
    {
        CharacterRuntimeData runtime = command?.UserRuntime;

        if (runtime == null)
            return string.Empty;

        if (BattleEquipmentEffectService.IsSlotBlockedByEquipment(runtime, slotIndex))
            return GameLocalization.Get(LocalizationKeys.Battle.SkillSlotBlocked);

        if (BattleEquipmentEffectService.ConflictsWithRelicMoveSlot(command, GetPlayerCommands(slotIndex)))
            return "이 유물을 장착하면 같은 슬롯에 이동과 기억을 함께 예약할 수 없습니다.";

        int maxSlotCount = BattleEquipmentEffectService.GetMaxRegistrableSlotCount(runtime);

        if (maxSlotCount == int.MaxValue)
            return string.Empty;

        int occupiedSlotCount = CountPlayerOccupiedSlots(runtime.CharacterId, command);
        bool targetSlotAlreadyOccupied = HasPlayerCommandInSlot(runtime.CharacterId, slotIndex, command);

        if (!targetSlotAlreadyOccupied)
            occupiedSlotCount++;

        return occupiedSlotCount > maxSlotCount
            ? GameLocalization.Format(LocalizationKeys.Battle.SkillSlotLimit, maxSlotCount)
            : string.Empty;
    }

    private bool TryHandleMoveCommandMerge(
        ReserveTurnSlotUI slot,
        PlayerReservedCommand command,
        bool clearLocalSelectionOnReject,
        out bool mergeSucceeded)
    {
        mergeSucceeded = false;

        if (!IsMoveCommand(command) || command.IsFacingFlipCommand || slot == null || slot.Commands == null)
            return false;

        PlayerReservedCommand existingMoveCommand =
            FindTrailingMoveCommandInSlot(slot, command.CharacterId);

        if (existingMoveCommand == null)
            return false;

        if (!CanReserveMergedMoveCommand(existingMoveCommand, command, out string blockReason))
        {
            ShowBattleWarning(blockReason);
            if (clearLocalSelectionOnReject)
                RejectPendingActionSelection();
            return true;
        }

        existingMoveCommand.MergeMoveReservation(command);
        int slotIndex = GetSlotIndexOf(slot);
        RecordPlayerReservation(slotIndex, existingMoveCommand);
        RecalculateAllReservedCosts();
        RefreshReservationSimulation();
        RefreshTimeline();
        GetActiveTimelineBarUI()?.PlayPlayerReservationFeedback(slotIndex, existingMoveCommand);
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();

        mergeSucceeded = true;
        return true;
    }

    public static bool ShouldMergeConsecutiveMoveCommands(
        bool previousIsMove,
        string previousCharacterId,
        bool nextIsMove,
        string nextCharacterId,
        bool hasExplicitInsertion,
        bool hasInterveningCommand)
    {
        return previousIsMove && nextIsMove &&
               !hasExplicitInsertion && !hasInterveningCommand &&
               !string.IsNullOrWhiteSpace(previousCharacterId) &&
               string.Equals(previousCharacterId, nextCharacterId, System.StringComparison.Ordinal);
    }

    private PlayerReservedCommand FindTrailingMoveCommandInSlot(
        ReserveTurnSlotUI slot,
        string characterId)
    {
        if (slot == null || slot.Commands == null || slot.Commands.Count <= 0)
            return null;

        PlayerReservedCommand trailing = slot.Commands[slot.Commands.Count - 1];
        return ShouldMergeConsecutiveMoveCommands(
            IsMoveCommand(trailing),
            trailing?.CharacterId,
            true,
            characterId,
            false,
            false)
            ? trailing
            : null;
    }

    private static bool HasTrailingFacingFlip(
        ReserveTurnSlotUI slot,
        PlayerReservedCommand command)
    {
        if (slot == null || slot.Commands == null || slot.Commands.Count <= 0 || command == null)
            return false;

        PlayerReservedCommand trailing = slot.Commands[slot.Commands.Count - 1];
        return trailing != null &&
               trailing.IsFacingFlipCommand &&
               trailing.CharacterId == command.CharacterId;
    }

    private bool IsSelfFlipMoveCommand(PlayerReservedCommand command)
    {
        return IsMoveCommand(command) &&
               command.ReservedMoveGridIndex >= 0 &&
               command.MoveOffset == Vector2Int.zero;
    }

    private PlayerReservedCommand FindMoveCommandInSlot(
        ReserveTurnSlotUI slot,
        string characterId)
    {
        if (slot == null || slot.Commands == null || string.IsNullOrWhiteSpace(characterId))
            return null;

        for (int i = slot.Commands.Count - 1; i >= 0; i--)
        {
            PlayerReservedCommand command = slot.Commands[i];

            if (command == null || command.IsFacingFlipCommand)
                continue;

            if (!IsMoveCommand(command))
                continue;

            if (command.CharacterId == characterId)
                return command;
        }

        return null;
    }

    private bool CanMergeMoveCommandInSlot(
        int slotIndex,
        CharacterRuntimeData runtime,
        SkillMasterData skillData)
    {
        if (runtime == null || skillData == null || reserveSlots == null)
            return false;

        if (skillData.Category != Category.Move)
            return false;

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return false;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        return FindTrailingMoveCommandInSlot(slot, runtime.CharacterId) != null;
    }

    private bool CanReserveMergedMoveCommand(
        PlayerReservedCommand existingCommand,
        PlayerReservedCommand nextCommand,
        out string blockReason)
    {
        blockReason = string.Empty;

        if (existingCommand == null || nextCommand == null || nextCommand.UserRuntime == null)
            return false;

        CharacterRuntimeData runtime = nextCommand.UserRuntime;
        int mergedMoveDistance =
            Mathf.Max(0, existingCommand.PlannedMoveDistance) +
            Mathf.Max(0, nextCommand.PlannedMoveDistance);
        int moveDistancePerCost = Mathf.Max(
            1,
            nextCommand.MoveDistancePerCost > 0
                ? nextCommand.MoveDistancePerCost
                : existingCommand.MoveDistancePerCost);
        int mergedCost = PlayerReservedCommand.CalculateMoveCost(
            mergedMoveDistance,
            moveDistancePerCost);
        int additionalCost = Mathf.Max(0, mergedCost - Mathf.Max(0, existingCommand.Cost));

        if (runtime.CanReserveCost(additionalCost))
            return true;

        blockReason = GameLocalization.Get("warning.battle.mana_insufficient");
        return false;
    }

    public bool ConfirmPlayerCommands(
        int slotIndex,
        IReadOnlyList<PlayerReservedCommand> commands)
    {
        if (commands == null || commands.Count <= 0)
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillReservationMissing));
            return false;
        }

        int addedCount = 0;

        for (int i = 0; i < commands.Count; i++)
        {
            if (ConfirmPlayerCommand(slotIndex, commands[i]))
            {
                addedCount++;
                continue;
            }

            RollbackLastPlayerCommands(slotIndex, addedCount);
            return false;
        }

        return true;
    }

    private void RollbackLastPlayerCommands(int slotIndex, int rollbackCount)
    {
        if (rollbackCount <= 0 || reserveSlots == null)
            return;

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null)
            return;

        for (int i = 0; i < rollbackCount; i++)
        {
            int removeIndex = slot.Commands != null
                ? slot.Commands.Count - 1
                : -1;

            if (removeIndex < 0)
                break;

            if (slot.RemoveCommandAt(removeIndex, out PlayerReservedCommand removedCommand))
            {
                RemoveReservedCosts(removedCommand);
                RemovePlayerReservationHistoryEntries(removedCommand);
            }
        }

        reservationVersion++;
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
    }

    private void RecordPlayerReservation(
        int slotIndex,
        PlayerReservedCommand command,
        bool preserveRedoHistory = false)
    {
        if (command == null || command.IsFacingFlipCommand)
            return;

        if (slotIndex < 0)
            return;

        if (!preserveRedoHistory)
            playerReservationRedoHistory.Clear();

        RemovePlayerReservationHistoryEntries(command);
        int orderIndex = reserveSlots != null && slotIndex < reserveSlots.Length && reserveSlots[slotIndex] != null
            ? reserveSlots[slotIndex].IndexOfCommand(command)
            : -1;
        playerReservationHistory.Add(new PlayerReservationHistoryEntry(
            slotIndex,
            command,
            orderIndex));
        PlayerReservationHistoryChanged?.Invoke();
    }

    private static void MergePrecedingFacingFlipIntoCommand(
        ReserveTurnSlotUI slot,
        PlayerReservedCommand command)
    {
        if (slot == null || command == null || command.IsFacingFlipCommand)
            return;

        int commandIndex = slot.IndexOfCommand(command);
        if (commandIndex <= 0)
            return;

        PlayerReservedCommand previous = slot.Commands[commandIndex - 1];
        if (previous == null || !previous.IsFacingFlipCommand ||
            previous.UserRuntime == null || command.UserRuntime == null ||
            previous.UserRuntime.CharacterId != command.UserRuntime.CharacterId)
        {
            return;
        }

        command.SetFlipBeforeAction();
        slot.RemoveCommandAt(commandIndex - 1, out _);
    }

    private void NotifyPlayerReservationHistoryChanged(PlayerReservationHistoryAction performedAction)
    {
        PlayerReservationHistoryChanged?.Invoke();
        PlayerReservationHistoryPerformed?.Invoke(performedAction);
    }

    public string GetNextPlayerReservationHistoryCharacterId(PlayerReservationHistoryAction action)
    {
        if (action == PlayerReservationHistoryAction.Undo)
        {
            PruneInvalidPlayerReservationHistory();
            return playerReservationHistory.Count > 0
                ? playerReservationHistory[playerReservationHistory.Count - 1]?.Command?.CharacterId
                : string.Empty;
        }

        return playerReservationRedoHistory.Count > 0
            ? playerReservationRedoHistory[playerReservationRedoHistory.Count - 1]?.Command?.CharacterId
            : string.Empty;
    }

    private int GetSlotIndexOf(ReserveTurnSlotUI slot)
    {
        if (slot == null || reserveSlots == null)
            return -1;

        for (int i = 0; i < reserveSlots.Length; i++)
        {
            if (reserveSlots[i] == slot)
                return i;
        }

        return -1;
    }

    private void PruneInvalidPlayerReservationHistory()
    {
        while (playerReservationHistory.Count > 0 &&
               (playerReservationHistory[playerReservationHistory.Count - 1] == null ||
                playerReservationHistory[playerReservationHistory.Count - 1].Command == null))
        {
            playerReservationHistory.RemoveAt(playerReservationHistory.Count - 1);
        }
    }

    private bool IsPlayerReservationEntryValid(PlayerReservationHistoryEntry entry)
    {
        if (entry == null || entry.Command == null)
            return false;

        if (entry.Operation == PlayerReservationHistoryOperation.Delete)
        {
            return reserveSlots != null &&
                   entry.DestinationSlotIndex >= 0 &&
                   entry.DestinationSlotIndex < reserveSlots.Length &&
                   reserveSlots[entry.DestinationSlotIndex] != null &&
                   GetPlayerCommandIndex(entry.Command, entry.DestinationSlotIndex) < 0;
        }

        if (entry.Operation == PlayerReservationHistoryOperation.Move)
        {
            PlayerReservedCommand current = FindPlayerCommand(
                entry.Command,
                entry.DestinationSlotIndex);
            if (current == null)
                return false;

            entry.RebindCommand(current);
            return true;
        }

        if (reserveSlots == null ||
            entry.DestinationSlotIndex < 0 ||
            entry.DestinationSlotIndex >= reserveSlots.Length)
            return false;

        ReserveTurnSlotUI slot = reserveSlots[entry.DestinationSlotIndex];

        if (slot == null || slot.Commands == null)
            return false;

        PlayerReservedCommand currentCommand = FindPlayerCommand(
            entry.Command,
            entry.DestinationSlotIndex);
        if (currentCommand == null)
            return false;

        entry.RebindCommand(currentCommand);
        return true;
    }

    private bool TryRestoreDeletedPlayerReservation(PlayerReservationHistoryEntry entry)
    {
        if (entry == null || entry.Command == null || reserveSlots == null ||
            entry.SlotIndex < 0 || entry.SlotIndex >= reserveSlots.Length ||
            IsPlayerSlotLocked(entry.SlotIndex))
        {
            return false;
        }

        ReserveTurnSlotUI slot = reserveSlots[entry.SlotIndex];
        if (slot == null || slot.Commands == null ||
            slot.IndexOfCommand(entry.Command) >= 0 ||
            !string.IsNullOrEmpty(GetEquipmentReservationBlockReason(entry.Command, entry.SlotIndex)) ||
            !CanAddPlayerCommandToSlot(entry.SlotIndex, entry.Command.TimelineEntryCost) ||
            !slot.InsertCommand(entry.OrderIndex, entry.Command))
        {
            return false;
        }

        RecalculateAllReservedCosts();
        if (!AreAllReservedCommandTotalsAffordable())
        {
            int insertedIndex = slot.IndexOfCommand(entry.Command);
            if (insertedIndex >= 0)
                slot.RemoveCommandAt(insertedIndex, out _);

            entry.Command.UserRuntime?.ClearReservedCosts();
            RecalculateAllReservedCosts();
            return false;
        }

        BattleEquipmentEffectService.TryApplyAndConsumeSpiderWebMoveCostPenalty(entry.Command);
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
        return true;
    }

    private bool TryApplyPlayerReservationMoveHistory(
        PlayerReservationHistoryEntry entry,
        bool undo)
    {
        if (entry == null || entry.Command == null || reserveSlots == null)
            return false;

        int expectedSlotIndex = undo ? entry.DestinationSlotIndex : entry.SourceSlotIndex;
        int targetSlotIndex = undo ? entry.SourceSlotIndex : entry.DestinationSlotIndex;
        int targetOrderIndex = undo ? entry.SourceOrderIndex : entry.DestinationOrderIndex;
        PlayerReservedCommand currentCommand = FindPlayerCommand(entry.Command, expectedSlotIndex);
        if (currentCommand == null)
            return false;

        entry.RebindCommand(currentCommand);
        int currentOrderIndex = GetPlayerCommandIndex(entry.Command, expectedSlotIndex);

        if (currentOrderIndex < 0)
            return false;

        int insertionIndex = targetOrderIndex;
        if (expectedSlotIndex == targetSlotIndex && currentOrderIndex < targetOrderIndex)
            insertionIndex++;

        bool moved = TryMovePlayerReservationInternal(
            entry.Command,
            targetSlotIndex,
            insertionIndex,
            false,
            false,
            false);

        if (moved)
        {
            RelicTrace.Log(
                $"[BattleTimelineController] 예약 이동 {(undo ? "되돌리기" : "다시 실행")} / " +
                $"From:{expectedSlotIndex}:{currentOrderIndex} / To:{targetSlotIndex}:{targetOrderIndex}");
        }

        return moved;
    }

    private int GetPlayerCommandIndex(PlayerReservedCommand command, int slotIndex)
    {
        if (command == null || reserveSlots == null ||
            slotIndex < 0 || slotIndex >= reserveSlots.Length)
        {
            return -1;
        }

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];
        if (slot == null || slot.Commands == null)
            return -1;

        int referenceIndex = slot.IndexOfCommand(command);
        if (referenceIndex >= 0)
            return referenceIndex;

        if (string.IsNullOrWhiteSpace(command.ReservationId))
            return -1;

        for (int i = 0; i < slot.Commands.Count; i++)
        {
            if (string.Equals(
                    slot.Commands[i]?.ReservationId,
                    command.ReservationId,
                    System.StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private PlayerReservedCommand FindPlayerCommand(
        PlayerReservedCommand command,
        int slotIndex)
    {
        int commandIndex = GetPlayerCommandIndex(command, slotIndex);
        if (commandIndex < 0 || reserveSlots == null ||
            slotIndex < 0 || slotIndex >= reserveSlots.Length)
        {
            return null;
        }

        IReadOnlyList<PlayerReservedCommand> commands = reserveSlots[slotIndex]?.Commands;
        return commands != null && commandIndex < commands.Count
            ? commands[commandIndex]
            : null;
    }

    private void RebindPlayerReservationHistoryCommands()
    {
        Dictionary<string, PlayerReservedCommand> commandsByReservationId = new();
        if (reserveSlots != null)
        {
            for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
            {
                IReadOnlyList<PlayerReservedCommand> slotCommands = reserveSlots[slotIndex]?.Commands;
                if (slotCommands == null)
                    continue;

                for (int commandIndex = 0; commandIndex < slotCommands.Count; commandIndex++)
                {
                    PlayerReservedCommand command = slotCommands[commandIndex];
                    if (command != null && !string.IsNullOrWhiteSpace(command.ReservationId))
                        commandsByReservationId[command.ReservationId] = command;
                }
            }
        }

        RebindPlayerReservationHistoryCommands(playerReservationHistory, commandsByReservationId);
        RebindPlayerReservationHistoryCommands(playerReservationRedoHistory, commandsByReservationId);
    }

    private static void RebindPlayerReservationHistoryCommands(
        IReadOnlyList<PlayerReservationHistoryEntry> history,
        IReadOnlyDictionary<string, PlayerReservedCommand> commandsByReservationId)
    {
        if (history == null || commandsByReservationId == null)
            return;

        for (int i = 0; i < history.Count; i++)
        {
            PlayerReservationHistoryEntry entry = history[i];
            string reservationId = entry?.Command?.ReservationId;
            if (!string.IsNullOrWhiteSpace(reservationId) &&
                commandsByReservationId.TryGetValue(reservationId, out PlayerReservedCommand command))
            {
                entry.RebindCommand(command);
            }
        }
    }

    private void RemovePlayerReservationHistoryEntries(PlayerReservedCommand command)
    {
        if (command == null)
            return;

        for (int i = playerReservationHistory.Count - 1; i >= 0; i--)
        {
            if (playerReservationHistory[i] != null && playerReservationHistory[i].Command == command)
                playerReservationHistory.RemoveAt(i);
        }
    }

    private int FindOriginalAddHistoryIndex(PlayerReservedCommand command)
    {
        for (int i = playerReservationHistory.Count - 1; i >= 0; i--)
        {
            PlayerReservationHistoryEntry entry = playerReservationHistory[i];
            if (entry == null || entry.Command != command)
                continue;

            if (entry.Operation == PlayerReservationHistoryOperation.Add)
                return i;

            if (entry.Operation == PlayerReservationHistoryOperation.Move &&
                entry.OriginalAddHistoryIndex >= 0)
            {
                return entry.OriginalAddHistoryIndex;
            }
        }

        return -1;
    }

    private void RestoreMissingAddHistoryAfterMoveUndo(PlayerReservationHistoryEntry moveEntry)
    {
        if (moveEntry == null || moveEntry.Command == null ||
            moveEntry.OriginalAddHistoryIndex < 0)
        {
            return;
        }

        for (int i = 0; i < playerReservationHistory.Count; i++)
        {
            PlayerReservationHistoryEntry entry = playerReservationHistory[i];
            if (entry != null && entry.Command == moveEntry.Command &&
                entry.Operation == PlayerReservationHistoryOperation.Add)
            {
                return;
            }
        }

        int insertionIndex = Mathf.Clamp(
            moveEntry.OriginalAddHistoryIndex,
            0,
            playerReservationHistory.Count);
        playerReservationHistory.Insert(
            insertionIndex,
            new PlayerReservationHistoryEntry(
                moveEntry.SourceSlotIndex,
                moveEntry.Command,
                moveEntry.SourceOrderIndex));
    }

    private void RemovePlayerReservationHistoryEntriesInSlot(int slotIndex)
    {
        for (int i = playerReservationHistory.Count - 1; i >= 0; i--)
        {
            if (playerReservationHistory[i] != null && playerReservationHistory[i].SlotIndex == slotIndex)
                playerReservationHistory.RemoveAt(i);
        }
    }

    private bool RemovePlayerReservationEntry(
        PlayerReservationHistoryEntry entry,
        bool showLog,
        out int removedOrderIndex)
    {
        removedOrderIndex = -1;

        if (!IsPlayerReservationEntryValid(entry))
            return false;

        ReserveTurnSlotUI slot = reserveSlots[entry.SlotIndex];

        for (int i = slot.Commands.Count - 1; i >= 0; i--)
        {
            if (slot.Commands[i] != entry.Command)
                continue;

            bool removed = slot.RemoveCommandAt(i, out PlayerReservedCommand removedCommand);

            if (!removed)
                return false;

            removedOrderIndex = i;

            RemoveReservedCosts(removedCommand);
            RemovePlayerReservationHistoryEntries(removedCommand);

            RecalculateAllReservedCosts();
            RefreshReservationSimulation();
            RefreshTimeline();
            RefreshPlayerHUDs();
            RefreshMoveGhostPreview();

            if (showLog)
                RelicTrace.Log($"[BattleTimelineController] 마지막 예약 되돌리기 / Slot:{entry.SlotIndex} / Order:{i}");

            return true;
        }

        return false;
    }

    public int GetRemainingPlayerCommandCapacity(int slotIndex)
    {
        if (reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return 0;

        if (IsPlayerSlotLocked(slotIndex))
            return 0;

        if (reserveSlots[slotIndex] == null)
            return 0;

        return GetRemainingCombinedCommandCapacity(slotIndex);
    }

    private bool CanAddPlayerCommandToSlot(
        int slotIndex,
        bool ignoreNetworkViewedSlotLock = false)
    {
        return CanAddPlayerCommandToSlot(
            slotIndex,
            requestedOccupiedOrders: 1,
            ignoreNetworkViewedSlotLock: ignoreNetworkViewedSlotLock);
    }

    private bool CanAddPlayerCommandToSlot(
        int slotIndex,
        int requestedOccupiedOrders,
        bool ignoreNetworkViewedSlotLock = false)
    {
        if (reserveSlots == null)
            return false;

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return false;

        if (IsPlayerSlotLocked(slotIndex, ignoreNetworkViewedSlotLock))
            return false;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null)
            return false;

        if (requestedOccupiedOrders <= 0)
            return true;

        return slot.CanAddCommand() && BattleTimelineCapacityPolicy.CanFit(
            ReserveTurnSlotUI.MaxCommandCount,
            GetCombinedOccupiedOrderCount(slotIndex),
            requestedOccupiedOrders);
    }

    private int GetRemainingCombinedCommandCapacity(int slotIndex)
    {
        return BattleTimelineCapacityPolicy.GetRemainingCapacity(
            ReserveTurnSlotUI.MaxCommandCount,
            GetCombinedOccupiedOrderCount(slotIndex));
    }

    private int GetCombinedOccupiedOrderCount(int slotIndex)
    {
        if (slotIndex < 0)
            return ReserveTurnSlotUI.MaxCommandCount;

        return GetPlayerOccupiedOrderCount(slotIndex) + GetMonsterOccupiedOrderCount(slotIndex);
    }

    private int GetPlayerOccupiedOrderCount(int slotIndex)
    {
        if (reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return 0;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        return slot != null ? slot.OccupiedOrderCount : 0;
    }

    private int GetMonsterOccupiedOrderCount(int slotIndex)
    {
        InitializeMonsterCommandSlots();

        if (slotIndex < 0 || slotIndex >= monsterCommandsBySlot.Length)
            return 0;

        List<MonsterReservedCommand> commands = monsterCommandsBySlot[slotIndex];

        if (commands == null)
            return 0;

        int occupiedOrders = 0;

        for (int i = 0; i < commands.Count; i++)
        {
            MonsterReservedCommand command = commands[i];
            if (command != null)
                occupiedOrders += command.TimelineEntryCost;
        }

        return occupiedOrders;
    }

    private void ShowCombinedSlotCapacityWarning()
    {
        ShowBattleWarning(GameLocalization.Get("warning.timeline.combined_action_limit"));
    }

    public int GetPreviewReservationCostValue(
        CharacterRuntimeData runtimeData,
        SkillMasterData skillData)
    {
        if (skillData == null)
            return 0;

        PlayerReservedCommand command = new(runtimeData, skillData);

        if (HasActiveReservationSlot())
            PrepareCommandForReservation(activeSlotIndex, command);

        return GetReservationCostValue(command, skillData.ReferenceResource);
    }

    private bool HasActiveReservationSlot()
    {
        return reserveSlots != null &&
               activeSlotIndex >= 0 &&
               activeSlotIndex < reserveSlots.Length;
    }

    private int GetReservationCostValue(
        PlayerReservedCommand command,
        ReferenceResource resource)
    {
        if (command == null)
            return 0;

        switch (resource)
        {
            case ReferenceResource.HP:
                return command.HPCost;

            case ReferenceResource.Cost:
            case ReferenceResource.MovePoint:
                return command.Cost;

            case ReferenceResource.UniqueResource:
                return command.ResourceCost;

            default:
                return 0;
        }
    }

    public IReadOnlyList<PlayerReservedCommand> GetPlayerCommands(int slotIndex)
    {
        if (reserveSlots == null)
            return null;

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return null;

        if (reserveSlots[slotIndex] == null)
            return null;

        return reserveSlots[slotIndex].Commands;
    }

    public int CountPlayerOccupiedSlots(string characterId)
    {
        return CountPlayerOccupiedSlots(characterId, null);
    }

    public int CountPlayerEmptySlots(string characterId)
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        return Mathf.Max(0, reserveSlots.Length - CountPlayerOccupiedSlots(characterId));
    }

    public int GetPlayerEmptySlotMask(string characterId)
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int mask = 0;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            if (!HasPlayerCommandInSlot(characterId, slotIndex, null))
                mask |= 1 << slotIndex;
        }

        return mask;
    }

    public int CountPlayerAttackSkillCommands(string characterId)
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int count = 0;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (!IsPlayerCommandForCharacter(command, characterId, null))
                    continue;

                if (command.SkillData != null && command.SkillData.SkillType == SkillType.Attack)
                    count++;
            }
        }

        return count;
    }

    public IReadOnlyList<MonsterReservedCommand> GetMonsterCommands(int slotIndex)
    {
        InitializeMonsterCommandSlots();

        if (slotIndex < 0 || slotIndex >= monsterCommandsBySlot.Length)
            return null;

        return monsterCommandsBySlot[slotIndex];
    }

    public void PreparePreviewCommandForReservation(int slotIndex, PlayerReservedCommand command)
    {
        PrepareCommandForReservation(slotIndex, command);
        BattleEquipmentEffectService.RefreshRelicMemoryCounts(this, command);
    }

    public int GetPreviewGridIndexAtSlotEnd(CharacterRuntimeData runtimeData, int targetSlotIndex)
    {
        if (runtimeData == null)
            return -1;

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return GetPreviewGridIndexBeforeCommand(runtimeData, targetSlotIndex, int.MaxValue);

        int safeSlotIndex = Mathf.Clamp(targetSlotIndex, 0, reserveSlots.Length - 1);

        return GetPreviewGridIndexBeforeCommand(runtimeData, safeSlotIndex, int.MaxValue);
    }

    public List<int> GetAlivePartyPreviewGridIndicesAtSlotEnd(int targetSlotIndex)
    {
        return GetAlivePartyPreviewGridIndicesBeforeCommand(targetSlotIndex, int.MaxValue);
    }

    public List<int> GetAlivePartyPreviewGridIndicesBeforeCommand(
        int targetSlotIndex,
        int targetPlayerCommandIndex)
    {
        List<int> result = new();

        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null ||
                character.RuntimeData == null ||
                character.RuntimeData.IsDead)
            {
                continue;
            }

            int gridIndex = GetPreviewGridIndexBeforeCommand(
                character.RuntimeData,
                targetSlotIndex,
                targetPlayerCommandIndex
            );

            if (gridIndex >= 0 && !result.Contains(gridIndex))
                result.Add(gridIndex);
        }

        return result;
    }

    private void PrepareCommandForReservation(int slotIndex, PlayerReservedCommand command)
    {
        if (command == null)
            return;

        bool isFirstMoveCommand =
            BattleEquipmentEffectService.IsMoveCommand(command) &&
            !HasEarlierMoveCommand(command.UserRuntime, slotIndex);

        bool isLastTimelineSlot =
            reserveSlots != null &&
            slotIndex == reserveSlots.Length - 1;
        bool isFirstSkillInSlot = !HasEarlierCommandInSlot(
            command.UserRuntime,
            slotIndex,
            command);
        bool hadEarlierMoveInSlot = HasEarlierMoveCommandInSlot(
            command.UserRuntime,
            slotIndex,
            command);
        int sameSlotMoveCostBeforeCommand = GetEarlierMoveCostInSlot(
            command.UserRuntime,
            slotIndex,
            command);
        int earlierAttackReservationCount = GetEarlierAttackCommandCount(
            command.UserRuntime,
            slotIndex,
            command);
        int earlierSkillReservationCount = GetEarlierSkillCommandCount(
            command.UserRuntime,
            slotIndex,
            command);

        command.SetEarlierAttackReservationCount(earlierAttackReservationCount);
        command.SetEarlierSkillReservationCount(earlierSkillReservationCount);

        BattleEquipmentEffectService.ApplyReservationCostModifiers(
            command,
            slotIndex,
            isFirstMoveCommand,
            isLastTimelineSlot,
            isFirstSkillInSlot,
            hadEarlierMoveInSlot,
            sameSlotMoveCostBeforeCommand);
    }

    private bool HasEarlierMoveCommand(CharacterRuntimeData runtime, int targetSlotIndex)
    {
        if (runtime == null || reserveSlots == null || reserveSlots.Length <= 0)
            return false;

        int safeTargetSlotIndex = Mathf.Clamp(targetSlotIndex, 0, reserveSlots.Length - 1);

        for (int slotIndex = 0; slotIndex <= safeTargetSlotIndex; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                if (command.UserRuntime.CharacterId != runtime.CharacterId)
                    continue;

                if (BattleEquipmentEffectService.IsMoveCommand(command))
                    return true;
            }
        }

        return false;
    }

    private int GetEarlierAttackCommandCount(
        CharacterRuntimeData runtime,
        int targetSlotIndex,
        PlayerReservedCommand currentCommand)
    {
        if (runtime == null || reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int safeTargetSlotIndex = Mathf.Clamp(targetSlotIndex, 0, reserveSlots.Length - 1);
        int count = 0;

        for (int slotIndex = 0; slotIndex <= safeTargetSlotIndex; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand candidate = slot.Commands[i];

                if (candidate == currentCommand)
                    return count;

                if (!IsSameRuntimeCommand(runtime, candidate) || candidate.SkillData == null)
                    continue;

                if (candidate.SkillData.SkillType == SkillType.Attack)
                    count++;
            }
        }

        return count;
    }

    private int GetEarlierSkillCommandCount(
        CharacterRuntimeData runtime,
        int targetSlotIndex,
        PlayerReservedCommand currentCommand)
    {
        if (runtime == null || reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int safeTargetSlotIndex = Mathf.Clamp(targetSlotIndex, 0, reserveSlots.Length - 1);
        int count = 0;

        for (int slotIndex = 0; slotIndex <= safeTargetSlotIndex; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];
            if (slot?.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand candidate = slot.Commands[i];
                if (candidate == currentCommand)
                    return count;

                if (IsSameRuntimeCommand(runtime, candidate) &&
                    candidate.SkillData != null &&
                    !BattleEquipmentEffectService.IsMoveCommand(candidate))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private bool HasEarlierCommandInSlot(
        CharacterRuntimeData runtime,
        int slotIndex,
        PlayerReservedCommand currentCommand)
    {
        return FindEarlierCommandInSlot(runtime, slotIndex, currentCommand, _ => true) != null;
    }

    private bool HasEarlierMoveCommandInSlot(
        CharacterRuntimeData runtime,
        int slotIndex,
        PlayerReservedCommand currentCommand)
    {
        return FindEarlierCommandInSlot(
            runtime,
            slotIndex,
            currentCommand,
            BattleEquipmentEffectService.IsMoveCommand) != null;
    }

    private int GetEarlierMoveCostInSlot(
        CharacterRuntimeData runtime,
        int slotIndex,
        PlayerReservedCommand currentCommand)
    {
        if (runtime == null || reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return 0;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null || slot.Commands == null)
            return 0;

        int totalCost = 0;

        for (int i = 0; i < slot.Commands.Count; i++)
        {
            PlayerReservedCommand candidate = slot.Commands[i];

            if (candidate == currentCommand)
                break;

            if (!IsSameRuntimeCommand(runtime, candidate))
                continue;

            if (!BattleEquipmentEffectService.IsMoveCommand(candidate))
                continue;

            totalCost += Mathf.Max(0, candidate.Cost);
        }

        return totalCost;
    }

    private PlayerReservedCommand FindEarlierCommandInSlot(
        CharacterRuntimeData runtime,
        int slotIndex,
        PlayerReservedCommand currentCommand,
        System.Predicate<PlayerReservedCommand> predicate)
    {
        if (runtime == null ||
            reserveSlots == null ||
            slotIndex < 0 ||
            slotIndex >= reserveSlots.Length)
        {
            return null;
        }

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null || slot.Commands == null)
            return null;

        for (int i = 0; i < slot.Commands.Count; i++)
        {
            PlayerReservedCommand candidate = slot.Commands[i];

            if (candidate == currentCommand)
                return null;

            if (!IsSameRuntimeCommand(runtime, candidate))
                continue;

            if (predicate == null || predicate(candidate))
                return candidate;
        }

        return null;
    }

    private static bool IsSameRuntimeCommand(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command)
    {
        if (runtime == null || command == null || command.UserRuntime == null)
            return false;

        return command.UserRuntime.CharacterId == runtime.CharacterId;
    }

    private int CountPlayerOccupiedSlots(
        string characterId,
        PlayerReservedCommand ignoreCommand)
    {
        if (reserveSlots == null || reserveSlots.Length <= 0)
            return 0;

        int count = 0;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            if (HasPlayerCommandInSlot(characterId, slotIndex, ignoreCommand))
                count++;
        }

        return count;
    }

    private bool HasPlayerCommandInSlot(
        string characterId,
        int slotIndex,
        PlayerReservedCommand ignoreCommand)
    {
        if (reserveSlots == null ||
            slotIndex < 0 ||
            slotIndex >= reserveSlots.Length ||
            string.IsNullOrWhiteSpace(characterId))
        {
            return false;
        }

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null || slot.Commands == null)
            return false;

        for (int i = 0; i < slot.Commands.Count; i++)
        {
            if (IsPlayerCommandForCharacter(slot.Commands[i], characterId, ignoreCommand))
                return true;
        }

        return false;
    }

    private static bool IsPlayerCommandForCharacter(
        PlayerReservedCommand command,
        string characterId,
        PlayerReservedCommand ignoreCommand)
    {
        if (command == null || command == ignoreCommand || command.UserRuntime == null)
            return false;

        return command.UserRuntime.CharacterId == characterId;
    }

    private void RecalculateAllReservedCosts()
    {
        BattleEquipmentEffectService.RefreshRelicMemoryCounts(this);
        reservationVersion++;

        List<CharacterRuntimeData> runtimes = CollectReservedRuntimes();

        for (int i = 0; i < runtimes.Count; i++)
            runtimes[i].ClearReservedCosts();

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return;

        HashSet<string> firstMoveAppliedCharacterIds = new();

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            BattleEquipmentEffectService.PrepareRelicSlot(slot.Commands);

            bool isLastTimelineSlot = slotIndex == reserveSlots.Length - 1;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                bool isMoveContinuationCommand = command.IsMoveContinuationCommand;
                bool isMoveCommand = BattleEquipmentEffectService.IsMoveCommand(command);
                bool isFirstMoveCommand =
                    isMoveCommand &&
                    !isMoveContinuationCommand &&
                    !firstMoveAppliedCharacterIds.Contains(command.CharacterId);
                bool isFirstSkillInSlot = !HasEarlierCommandInSlot(
                    command.UserRuntime,
                    slotIndex,
                    command);
                bool hadEarlierMoveInSlot = HasEarlierMoveCommandInSlot(
                    command.UserRuntime,
                    slotIndex,
                    command);
                int sameSlotMoveCostBeforeCommand = GetEarlierMoveCostInSlot(
                    command.UserRuntime,
                    slotIndex,
                    command);
                int earlierAttackReservationCount = GetEarlierAttackCommandCount(
                    command.UserRuntime,
                    slotIndex,
                    command);
                int earlierSkillReservationCount = GetEarlierSkillCommandCount(
                    command.UserRuntime,
                    slotIndex,
                    command);

                command.SetEarlierAttackReservationCount(earlierAttackReservationCount);
                command.SetEarlierSkillReservationCount(earlierSkillReservationCount);

                BattleEquipmentEffectService.ApplyReservationCostModifiers(
                    command,
                    slotIndex,
                    isFirstMoveCommand,
                    isLastTimelineSlot,
                    isFirstSkillInSlot,
                    hadEarlierMoveInSlot,
                    sameSlotMoveCostBeforeCommand);

                AddReservedCosts(command);

                if (isMoveCommand &&
                    !isMoveContinuationCommand &&
                    !firstMoveAppliedCharacterIds.Contains(command.CharacterId))
                {
                    firstMoveAppliedCharacterIds.Add(command.CharacterId);
                }
            }
        }
    }

    private List<CharacterRuntimeData> CollectReservedRuntimes()
    {
        List<CharacterRuntimeData> runtimes = new();

        if (reserveSlots == null)
            return runtimes;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
                AddRuntimeIfNeeded(runtimes, slot.Commands[i] != null ? slot.Commands[i].UserRuntime : null);
        }

        return runtimes;
    }

    private void AddRuntimeIfNeeded(List<CharacterRuntimeData> runtimes, CharacterRuntimeData runtime)
    {
        if (runtimes == null || runtime == null)
            return;

        for (int i = 0; i < runtimes.Count; i++)
        {
            if (runtimes[i] != null && runtimes[i].CharacterId == runtime.CharacterId)
                return;
        }

        runtimes.Add(runtime);
    }

    private void AddReservedCosts(PlayerReservedCommand command)
    {
        if (command == null || command.UserRuntime == null)
            return;

        command.UserRuntime.AddReservedHP(command.HPCost);
        command.UserRuntime.AddReservedCost(command.Cost);
        command.UserRuntime.AddReservedResource(command.ResourceCost);
        command.UserRuntime.AddReservedShield(command.ShieldCost);
    }

    private bool CanReserveCommand(PlayerReservedCommand command)
    {
        return string.IsNullOrEmpty(GetReserveBlockReason(command));
    }

    private string GetReserveBlockReason(PlayerReservedCommand command)
    {
        if (command == null)
            return GameLocalization.Get("battle.no_skill_to_reserve");

        if (command.UserRuntime == null)
            return GameLocalization.Get("battle.no_character_selected");

        CharacterRuntimeData runtime = command.UserRuntime;

        if (!command.IsSkillCostResolved)
        {
            int available = SkillCostCalculator.GetPreviewResource(
                runtime,
                command.SkillData != null
                    ? command.SkillData.ReferenceResource
                    : ReferenceResource.Cost);
            ReferenceResource resourceType = command.SkillData != null
                ? command.SkillData.ReferenceResource
                : ReferenceResource.Cost;
            if (resourceType == ReferenceResource.Cost || resourceType == ReferenceResource.MovePoint)
                return GameLocalization.Get("warning.battle.mana_insufficient");
            if (resourceType == ReferenceResource.UniqueResource)
                return GameLocalization.Get("warning.battle.karma_insufficient");
            return BuildShortageMessage(GetCostLabel(resourceType), command.MinimumSkillCost, available);
        }

        string shortageMessage = GetShortageMessage(runtime, command);
        if (!string.IsNullOrEmpty(shortageMessage))
            return shortageMessage;

        return string.Empty;
    }

    private string GetShortageMessage(CharacterRuntimeData runtime, PlayerReservedCommand command)
    {
        if (runtime == null || command == null)
            return GameLocalization.Get("battle.no_skill_to_reserve");

        if (!runtime.CanReserveHP(command.HPCost))
            return BuildShortageMessage(GameLocalization.Get("common.hp"), command.HPCost, runtime.CurrentHP - runtime.ReservedHPCost);

        if (!runtime.CanReserveCost(command.Cost))
            return GameLocalization.Get("warning.battle.mana_insufficient");

        if (!runtime.CanReserveResource(command.ResourceCost))
            return GameLocalization.Get("warning.battle.karma_insufficient");

        if (!runtime.CanReserveShield(command.ShieldCost))
            return BuildShortageMessage(GameLocalization.Get("common.armor"), command.ShieldCost, runtime.CurrentShield - runtime.ReservedShieldCost);

        return string.Empty;
    }

    private string BuildShortageMessage(string label, int required, int available)
    {
        int safeAvailable = Mathf.Max(0, available);
        return GameLocalization.Format("battle.resource.shortage", label, required, safeAvailable);
    }

    private string GetCostLabel(ReferenceResource resource)
    {
        switch (resource)
        {
            case ReferenceResource.HP:
                return "HP";

            case ReferenceResource.Cost:
            case ReferenceResource.MovePoint:
                return "Cost";

            case ReferenceResource.UniqueResource:
                return GameLocalization.Get("resource.unique");

            default:
                return GameLocalization.Get("common.resource");
        }
    }

    public int GetPreviewGridIndex(CharacterRuntimeData runtimeData)
    {
        if (runtimeData == null)
            return -1;

        int gridIndex = GetCurrentBattleCharacterGridIndex(runtimeData.CharacterId);

        if (gridIndex < 0)
            gridIndex = GetRuntimeStartGridIndex(runtimeData.CharacterId);

        if (gridIndex < 0)
            return -1;

        if (reserveSlots == null)
            return gridIndex;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                if (command.UserRuntime.CharacterId != runtimeData.CharacterId)
                    continue;

                if (TryGetCommandPreviewMoveGridIndex(command, out int previewMoveGridIndex))
                    gridIndex = previewMoveGridIndex;
            }
        }

        return gridIndex;
    }

    public bool TryGetLastMoveGhostPreviewResult(
        CharacterRuntimeData runtimeData,
        out int gridIndex,
        out BattleDirection direction)
    {
        gridIndex = -1;
        direction = runtimeData != null
            ? runtimeData.Direction
            : BattleDirection.Right;

        if (runtimeData == null || reserveSlots == null)
            return false;

        PlayerReservedCommand lastMoveCommand = null;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (!IsGhostMoveCommandForRuntime(command, runtimeData.CharacterId))
                    continue;

                lastMoveCommand = command;
            }
        }

        if (lastMoveCommand == null)
            return false;

        gridIndex = lastMoveCommand.PreviewMoveGridIndex;
        direction = lastMoveCommand.PreviewMoveDirection;
        return gridIndex >= 0;
    }

    public BattleDirection GetPreviewDirection(CharacterRuntimeData runtimeData, int targetSlotIndex)
    {
        return GetPreviewDirectionBeforeCommand(runtimeData, targetSlotIndex, int.MaxValue);
    }

    public BattleDirection GetPreviewDirectionBeforeCommand(
        CharacterRuntimeData runtimeData,
        int targetSlotIndex,
        int targetPlayerCommandIndex)
    {
        if (runtimeData == null)
            return BattleDirection.Right;

        BattleDirection direction = runtimeData.Direction;

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return direction;

        if (targetSlotIndex < 0)
            return direction;

        int lastSlotIndex = Mathf.Clamp(targetSlotIndex, 0, reserveSlots.Length - 1);

        for (int slotIndex = 0; slotIndex <= lastSlotIndex; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                if (slotIndex == lastSlotIndex && i >= targetPlayerCommandIndex)
                    break;

                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                if (command.UserRuntime.CharacterId != runtimeData.CharacterId)
                    continue;

                direction = GetDirectionAfterCommand(direction, command);
            }
        }

        return direction;
    }

    private BattleDirection GetDirectionAfterCommand(
        BattleDirection currentDirection,
        PlayerReservedCommand command)
    {
        if (command == null)
            return currentDirection;

        if (command.FlipBeforeAction)
            return command.Direction;

        if (command.ReservedMoveGridIndex < 0)
            return currentDirection;

        return command.Direction;
    }

    private int GetCurrentBattleCharacterGridIndex(string characterId)
    {
        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i] == null)
                continue;

            if (characters[i].CharacterId != characterId)
                continue;

            return characters[i].CurrentGridIndex;
        }

        return -1;
    }

    private int GetRuntimeStartGridIndex(string characterId)
    {
        if (DataManager.Instance == null)
            return -1;

        var partyStore = DataManager.Instance.PartyRuntimeStore;

        for (int slotIndex = 0; slotIndex < partyStore.MaxPartyCountValue; slotIndex++)
        {
            if (partyStore.GetCharacterId(slotIndex) == characterId)
                return partyStore.GetSpawnGridIndex(slotIndex);
        }

        return -1;
    }

    private Sprite GetSelectedCharacterSprite()
    {
        BattleCharacter[] battleCharacters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < battleCharacters.Length; i++)
        {
            BattleCharacter battleCharacter = battleCharacters[i];

            if (battleCharacter == null || battleCharacter.RuntimeData == null)
                continue;

            if (battleCharacter.RuntimeData.CharacterId != selectedCharacter.CharacterId)
                continue;

            SpriteRenderer spriteRenderer = battleCharacter.GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null)
                return spriteRenderer.sprite;
        }

        return null;
    }

    private void InitializeMonsterCommandSlots()
    {
        for (int i = 0; i < monsterCommandsBySlot.Length; i++)
        {
            if (monsterCommandsBySlot[i] == null)
                monsterCommandsBySlot[i] = new List<MonsterReservedCommand>();
        }
    }

    public void AddMonsterCommand(int slotIndex, MonsterReservedCommand command) =>
        AddMonsterCommand(slotIndex, command, refreshOnlyChangedSlot: false);

    internal void AddMonsterCommand(int slotIndex, MonsterReservedCommand command, bool refreshOnlyChangedSlot)
    {
        InitializeMonsterCommandSlots();

        if (command == null)
            return;

        int resolvedSlotIndex = ResolveMonsterSlotIndex(slotIndex, command);

        if (resolvedSlotIndex < 0)
        {
            Debug.LogWarning(
                $"[BattleTimelineController] 몬스터 행동을 넣을 슬롯이 없습니다. " +
                $"Monster:{command.RuntimeId} / Skill:{command.SkillId}"
            );
            return;
        }

        monsterCommandsBySlot[resolvedSlotIndex].Add(command);
        RefreshAfterMonsterReservation(resolvedSlotIndex, refreshOnlyChangedSlot);
    }

    internal bool TryAddLinkedMonsterCommands(
        int preferredSlotIndex, MonsterReservedCommand attack, MonsterReservedCommand move, bool refreshOnlyChangedSlot)
    {
        InitializeMonsterCommandSlots();
        if (attack == null || move == null || attack.RuntimeId != move.RuntimeId)
            return false;

        int slotIndex = ResolveMonsterSlotIndex(preferredSlotIndex, attack, move);
        if (slotIndex < 0)
            return false;

        // Register the pair before refreshing so capacity cannot separate its commands.
        monsterCommandsBySlot[slotIndex].Add(attack);
        monsterCommandsBySlot[slotIndex].Add(move);
        RefreshAfterMonsterReservation(slotIndex, refreshOnlyChangedSlot);
        return true;
    }

    private void RefreshAfterMonsterReservation(int slotIndex, bool refreshOnlyChangedSlot)
    {
        reservationVersion++;

        // The planner clears the timeline before registering commands, so only this slot changed.
        BattleTimelineBarUI activeBar = refreshOnlyChangedSlot ? GetActiveTimelineBarUI() : null;
        if (activeBar != null)
            activeBar.Refresh(reserveSlots, monsterCommandsBySlot, slotIndex);
        else
            RefreshTimeline();
    }

    public void RefreshMonsterCommandPresentation()
    {
        RefreshTimeline();
    }

    private int ResolveMonsterSlotIndex(int preferredSlotIndex, MonsterReservedCommand command,
        MonsterReservedCommand followingCommand = null)
    {
        if (command == null)
            return -1;

        int monsterSlotCount = GetMonsterReservationSlotCount();

        if (monsterSlotCount <= 0)
            return -1;

        if (preferredSlotIndex < 0)
            preferredSlotIndex = 0;

        if (preferredSlotIndex >= monsterSlotCount)
            preferredSlotIndex = monsterSlotCount - 1;

        if (CanMonsterUseSlot(preferredSlotIndex, command, followingCommand))
            return preferredSlotIndex;

        for (int i = preferredSlotIndex + 1; i < monsterSlotCount; i++)
        {
            if (CanMonsterUseSlot(i, command, followingCommand))
                return i;
        }

        for (int i = preferredSlotIndex - 1; i >= 0; i--)
        {
            if (CanMonsterUseSlot(i, command, followingCommand))
                return i;
        }

        return -1;
    }

    // Preview without constructing a command, which would roll reserved damage.
    internal bool CanPlanEmptyMonsterSlot(int slot, MonsterSkillData skill, MonsterSkillData following = null)
    {
        if (slot < 0 || slot >= GetMonsterReservationSlotCount() ||
            monsterCommandsBySlot[slot]?.Count > 0 || skill == null ||
            !LycanAI.IsSkillAllowedInSlot(skill.SkillId, slot) ||
            !LycanAI.IsSkillAllowedInSlot(following?.SkillId, slot))
            return false;

        int cost = BattleTimelineCapacityPolicy.NormalizeOccupiedOrders(skill.TimelineEntryCost);
        if (following != null)
            cost += BattleTimelineCapacityPolicy.NormalizeOccupiedOrders(following.TimelineEntryCost);
        return BattleTimelineCapacityPolicy.CanFit(ReserveTurnSlotUI.MaxCommandCount,
            GetCombinedOccupiedOrderCount(slot), cost);
    }

    internal bool CanMonsterUseSlot(int slotIndex, MonsterReservedCommand requestedCommand,
        MonsterReservedCommand followingCommand = null)
    {
        if (slotIndex < 0 || slotIndex >= GetMonsterReservationSlotCount())
            return false;

        if (requestedCommand == null || string.IsNullOrWhiteSpace(requestedCommand.RuntimeId))
            return false;

        if (!LycanAI.IsSkillAllowedInSlot(requestedCommand.SkillId, slotIndex) ||
            !LycanAI.IsSkillAllowedInSlot(followingCommand?.SkillId, slotIndex))
            return false;

        if (!BattleTimelineCapacityPolicy.CanFit(
                ReserveTurnSlotUI.MaxCommandCount,
                GetCombinedOccupiedOrderCount(slotIndex),
                requestedCommand.TimelineEntryCost + (followingCommand?.TimelineEntryCost ?? 0)))
            return false;

        List<MonsterReservedCommand> commands = monsterCommandsBySlot[slotIndex];

        if (commands == null || commands.Count <= 0)
            return true;

        int newCommandCount = followingCommand != null ? 2 : 1;
        if (commands.Count + newCommandCount > MaxMonsterCommandsPerSlot)
            return false;

        for (int i = 0; i < commands.Count; i++)
        {
            MonsterReservedCommand command = commands[i];

            if (command == null || command.RuntimeId != requestedCommand.RuntimeId)
                return false;
        }

        return true;
    }

    private int GetMonsterReservationSlotCount()
    {
        if (monsterCommandsBySlot == null)
            return 0;

        if (reserveSlots == null || reserveSlots.Length <= 0)
            return monsterCommandsBySlot.Length;

        return Mathf.Min(reserveSlots.Length, monsterCommandsBySlot.Length);
    }

    public void ClearMonsterReservations()
    {
        InitializeMonsterCommandSlots();

        for (int i = 0; i < monsterCommandsBySlot.Length; i++)
            monsterCommandsBySlot[i].Clear();

        reservationVersion++;
        RefreshTimeline();
    }

    public void RemoveCommand(int slotIndex, int orderIndex)
    {
        if (SteamBattleStateSynchronizer.TryHandleRemoveCommand(
                this,
                slotIndex,
                orderIndex,
                out _))
        {
            return;
        }

        RemoveCommandFromPlayerAction(slotIndex, orderIndex);
    }


    public void RemoveCommand(int slotIndex, PlayerReservedCommand command)
    {
        if (command == null || reserveSlots == null ||
            slotIndex < 0 || slotIndex >= reserveSlots.Length)
        {
            return;
        }

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];
        if (slot == null || slot.Commands == null)
            return;

        for (int commandIndex = 0; commandIndex < slot.Commands.Count; commandIndex++)
        {
            if (!ReferenceEquals(slot.Commands[commandIndex], command))
                continue;

            RemoveCommand(slotIndex, commandIndex);
            return;
        }
    }

    public bool TryMovePlayerReservation(
        PlayerReservedCommand command,
        int destinationSlotIndex,
        int destinationPlayerIndex)
    {
        return TryMovePlayerReservationInternal(
            command,
            destinationSlotIndex,
            destinationPlayerIndex,
            true,
            false,
            true);
    }

    public bool TryMovePlayerReservationFromNetwork(
        PlayerReservedCommand command,
        int destinationSlotIndex,
        int destinationPlayerIndex)
    {
        return TryMovePlayerReservationInternal(
            command,
            destinationSlotIndex,
            destinationPlayerIndex,
            false,
            true,
            true);
    }

    private bool TryMovePlayerReservationInternal(
        PlayerReservedCommand command,
        int destinationSlotIndex,
        int destinationPlayerIndex,
        bool allowNetworkDispatch,
        bool ignoreNetworkViewedSlotLocks,
        bool recordHistory)
    {
        if (command == null || reserveSlots == null ||
            destinationSlotIndex < 0 || destinationSlotIndex >= reserveSlots.Length ||
            IsPlayerSlotLocked(destinationSlotIndex, ignoreNetworkViewedSlotLocks))
        {
            return false;
        }

        int sourceSlotIndex = -1;
        int sourceCommandIndex = -1;
        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI candidate = reserveSlots[slotIndex];
            int commandIndex = candidate != null ? candidate.IndexOfCommand(command) : -1;
            if (commandIndex < 0)
                continue;

            sourceSlotIndex = slotIndex;
            sourceCommandIndex = commandIndex;
            break;
        }

        if (sourceSlotIndex < 0)
            return false;

        if (IsPlayerSlotLocked(sourceSlotIndex, ignoreNetworkViewedSlotLocks) ||
            !string.IsNullOrEmpty(GetEquipmentReservationBlockReason(command, destinationSlotIndex)))
        {
            return false;
        }

        if (allowNetworkDispatch &&
            SteamBattleStateSynchronizer.TryHandleMovePlayerCommand(
                this,
                sourceSlotIndex,
                sourceCommandIndex,
                destinationSlotIndex,
                destinationPlayerIndex,
                out bool networkAccepted))
        {
            return networkAccepted;
        }

        ReserveTurnSlotUI sourceSlot = reserveSlots[sourceSlotIndex];
        ReserveTurnSlotUI destinationSlot = reserveSlots[destinationSlotIndex];
        if (sourceSlot == null || destinationSlot == null)
            return false;

        List<PlayerReservedCommand> originalSourceCommands = new(sourceSlot.Commands);
        List<PlayerReservedCommand> originalDestinationCommands =
            sourceSlotIndex == destinationSlotIndex
                ? null
                : new List<PlayerReservedCommand>(destinationSlot.Commands);

        if (sourceSlotIndex == destinationSlotIndex)
        {
            List<PlayerReservedCommand> reordered =
                TimelineReservationLayoutUtility.BuildReorderedList(
                    sourceSlot.Commands,
                    command,
                    destinationPlayerIndex);
            if (reordered == null)
                return false;

            sourceSlot.Clear();
            for (int i = 0; i < reordered.Count; i++)
                sourceSlot.AddCommand(reordered[i]);
        }
        else
        {
            if (!destinationSlot.CanAddCommand(command) ||
                !CanAddPlayerCommandToSlot(
                    destinationSlotIndex,
                    command.TimelineEntryCost,
                    ignoreNetworkViewedSlotLocks))
            {
                return false;
            }

            if (!sourceSlot.RemoveCommandAt(sourceCommandIndex, out PlayerReservedCommand removed) ||
                !ReferenceEquals(removed, command))
            {
                return false;
            }

            if (!destinationSlot.InsertCommand(destinationPlayerIndex, command))
            {
                sourceSlot.InsertCommand(sourceCommandIndex, command);
                return false;
            }
        }

        RecalculateAllReservedCosts();
        if (!AreAllReservedCommandTotalsAffordable())
        {
            RestoreSlotCommands(sourceSlot, originalSourceCommands);
            if (originalDestinationCommands != null)
                RestoreSlotCommands(destinationSlot, originalDestinationCommands);
            RecalculateAllReservedCosts();
            return false;
        }

        if (recordHistory)
        {
            int destinationCommandIndex = destinationSlot.IndexOfCommand(command);
            bool locationChanged =
                sourceSlotIndex != destinationSlotIndex ||
                sourceCommandIndex != destinationCommandIndex;
            if (locationChanged)
            {
                playerReservationRedoHistory.Clear();
                playerReservationHistory.Add(PlayerReservationHistoryEntry.Move(
                    command,
                    sourceSlotIndex,
                    sourceCommandIndex,
                    destinationSlotIndex,
                    destinationCommandIndex,
                    FindOriginalAddHistoryIndex(command)));
            }
        }

        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
        PlayerReservationHistoryChanged?.Invoke();
        return true;
    }

    private static void RestoreSlotCommands(
        ReserveTurnSlotUI slot,
        IReadOnlyList<PlayerReservedCommand> commands)
    {
        if (slot == null)
            return;
        slot.Clear();
        if (commands == null)
            return;
        for (int i = 0; i < commands.Count; i++)
            slot.AddCommand(commands[i]);
    }

    private bool AreAllReservedCommandTotalsAffordable()
    {
        List<CharacterRuntimeData> runtimes = CollectReservedRuntimes();
        for (int runtimeIndex = 0; runtimeIndex < runtimes.Count; runtimeIndex++)
        {
            CharacterRuntimeData runtime = runtimes[runtimeIndex];
            int hp = 0;
            int cost = 0;
            int resource = 0;
            int shield = 0;
            for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
            {
                IReadOnlyList<PlayerReservedCommand> commands = reserveSlots[slotIndex]?.Commands;
                if (commands == null)
                    continue;
                for (int commandIndex = 0; commandIndex < commands.Count; commandIndex++)
                {
                    PlayerReservedCommand reserved = commands[commandIndex];
                    if (reserved == null || reserved.UserRuntime != runtime)
                        continue;
                    if (!reserved.IsSkillCostResolved)
                        return false;
                    hp += reserved.HPCost;
                    cost += reserved.Cost;
                    resource += reserved.ResourceCost;
                    shield += reserved.ShieldCost;
                }
            }

            if ((hp > 0 && hp >= runtime.CurrentHP) ||
                cost > runtime.CurrentCost ||
                resource > SkillCostCalculator.GetCurrentResource(runtime, ReferenceResource.UniqueResource) ||
                shield > runtime.CurrentShield)
            {
                return false;
            }
        }
        return true;
    }

    public int CancelMoveAndAttackReservations(CharacterRuntimeData runtime)
    {
        if (runtime == null || reserveSlots == null)
            return 0;

        int removedCount = 0;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int commandIndex = slot.Commands.Count - 1; commandIndex >= 0; commandIndex--)
            {
                PlayerReservedCommand command = slot.Commands[commandIndex];

                if (command == null || command.UserRuntime != runtime)
                    continue;

                bool isMove = IsMoveCommand(command) ||
                              (command.SkillData != null &&
                               command.SkillData.TimelineNotation == TimelineActionType.Move);
                bool isAttack = command.SkillData != null &&
                                (command.SkillData.SkillType == SkillType.Attack ||
                                 command.SkillData.TimelineNotation == TimelineActionType.Attack);

                if (!isMove && !isAttack)
                    continue;

                if (!slot.RemoveCommandAt(commandIndex, out PlayerReservedCommand removedCommand))
                    continue;

                RemoveReservedCosts(removedCommand);
                RemovePlayerReservationHistoryEntries(removedCommand);
                removedCount++;
            }
        }

        if (removedCount <= 0)
            return 0;

        playerReservationRedoHistory.Clear();
        reservationVersion++;
        RecalculateAllReservedCosts();
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();

        RelicTrace.Log($"[BattleTimelineController] 위치 변경으로 이동/공격 예약 취소 / Character:{runtime.CharacterId} / Count:{removedCount}");
        return removedCount;
    }

    public bool RemoveCommandFromNetwork(int slotIndex, int orderIndex)
    {
        return RemoveCommandInternal(slotIndex, orderIndex, false, false);
    }

    public bool RemoveCommandFromPlayerAction(int slotIndex, int orderIndex)
    {
        PlayerReservedCommand command = GetPlayerCommandAt(slotIndex, orderIndex);
        if (!RemoveCommandInternal(slotIndex, orderIndex, true, true))
            return false;

        RecordDirectPlayerReservationRemoval(slotIndex, orderIndex, command);
        return true;
    }

    private bool RemoveCommandInternal(
        int slotIndex,
        int orderIndex,
        bool preserveUndoHistory,
        bool preserveRedoHistory)
    {
        if (reserveSlots == null)
            return false;

        if (slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return false;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];

        if (slot == null)
            return false;

        bool removed = slot.RemoveCommandAt(orderIndex, out PlayerReservedCommand removedCommand);

        if (!removed)
            return false;

        if (!preserveRedoHistory)
            playerReservationRedoHistory.Clear();
        RemoveReservedCosts(removedCommand);
        if (!preserveUndoHistory)
            RemovePlayerReservationHistoryEntries(removedCommand);

        RecalculateAllReservedCosts();
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();

        RelicTrace.Log($"[BattleTimelineController] 예약 취소 / Slot:{slotIndex} / Order:{orderIndex}");
        PlayerReservationHistoryChanged?.Invoke();
        return true;
    }

    private PlayerReservedCommand GetPlayerCommandAt(int slotIndex, int orderIndex)
    {
        if (reserveSlots == null || slotIndex < 0 || slotIndex >= reserveSlots.Length)
            return null;

        ReserveTurnSlotUI slot = reserveSlots[slotIndex];
        if (slot == null || slot.Commands == null || orderIndex < 0 || orderIndex >= slot.Commands.Count)
            return null;

        return slot.Commands[orderIndex];
    }

    private void RecordDirectPlayerReservationRemoval(
        int slotIndex,
        int orderIndex,
        PlayerReservedCommand command)
    {
        if (command == null || command.IsFacingFlipCommand)
            return;

        playerReservationRedoHistory.Clear();
        playerReservationHistory.Add(PlayerReservationHistoryEntry.Delete(
            command,
            slotIndex,
            orderIndex));
        PlayerReservationHistoryChanged?.Invoke();
    }

    private bool IsMoveCommand(PlayerReservedCommand command)
    {
        return command != null &&
               command.ReservedMoveGridIndex >= 0 &&
               !command.IsFacingFlipCommand;
    }

    /// <summary>
    /// 현재 턴에서 플레이어 캐릭터가 등록한 예약만 모두 취소합니다.
    /// 몬스터 예약과 현재 선택 중인 타임라인 슬롯은 유지합니다.
    /// </summary>
    public void ClearAllPlayerReservations()
    {
        if (playerSkillReservationController == null)
            playerSkillReservationController = FindFirstObjectByType<PlayerSkillReservationController>(FindObjectsInactive.Include);

        playerSkillReservationController?.ClearPreview();
        playerReservationHistory.Clear();
        playerReservationRedoHistory.Clear();
        reservationVersion++;

        if (reserveSlots != null)
        {
            for (int i = 0; i < reserveSlots.Length; i++)
            {
                ReserveTurnSlotUI slot = reserveSlots[i];
                if (slot == null || slot.Commands == null)
                    continue;

                for (int j = slot.Commands.Count - 1; j >= 0; j--)
                {
                    if (slot.RemoveCommandAt(j, out PlayerReservedCommand removedCommand))
                        RemoveReservedCosts(removedCommand);
                }

                slot.Clear();
            }
        }

        selectedSkill = null;

        RecalculateAllReservedCosts();
        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        RefreshMoveGhostPreview();
        PlayerReservationHistoryChanged?.Invoke();
    }

    public void ClearAllReservations()
    {
        ClearAllReservationsInternal(false);
    }

    public void ClearAllReservationsFromNetworkSnapshot()
    {
        ClearAllReservationsInternal(true);
    }

    private void ClearAllReservationsInternal(bool preservePlayerHistory)
    {
        ClearSelectedSlotSelection();
        ClearPlayerLockedSlot();
        if (!preservePlayerHistory)
        {
            playerReservationHistory.Clear();
            playerReservationRedoHistory.Clear();
        }
        reservationVersion++;

        if (reserveSlots != null)
        {
            for (int i = 0; i < reserveSlots.Length; i++)
            {
                if (reserveSlots[i] == null)
                    continue;

                var commands = reserveSlots[i].Commands;

                for (int j = commands.Count - 1; j >= 0; j--)
                {
                    if (reserveSlots[i].RemoveCommandAt(j, out PlayerReservedCommand removedCommand))
                        RemoveReservedCosts(removedCommand);
                }

                reserveSlots[i].Clear();
            }
        }

        ClearAllMonsterCommandsWithoutRefresh();

        RefreshReservationSimulation();
        RefreshTimeline();
        RefreshPlayerHUDs();
        if (!preservePlayerHistory)
            PlayerReservationHistoryChanged?.Invoke();
    }

    public int ApplyBlockedMoveCostRefunds()
    {
        int totalRefund = 0;

        if (reserveSlots == null)
            return totalRefund;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (!IsMoveCommand(command))
                    continue;

                int refund = command.ApplyBlockedMoveCostRefund();

                if (refund <= 0)
                    continue;

                totalRefund += refund;
                RelicTrace.Log(
                    $"[BattleTimelineController] Move Cost refund / " +
                    $"Character:{command.CharacterId} / Refund:{refund}"
                );
            }
        }

        if (totalRefund > 0)
            RefreshPlayerHUDs();

        return totalRefund;
    }

    private void ClearAllMonsterCommandsWithoutRefresh()
    {
        InitializeMonsterCommandSlots();

        if (monsterCommandsBySlot == null)
            return;

        for (int i = 0; i < monsterCommandsBySlot.Length; i++)
        {
            if (monsterCommandsBySlot[i] != null)
                monsterCommandsBySlot[i].Clear();
        }
    }

    private void RemoveReservedCosts(PlayerReservedCommand command)
    {
        if (command == null || command.UserRuntime == null)
            return;

        command.UserRuntime.RemoveReservedHP(command.HPCost);

        if (!command.MoveCostConsumed)
            command.UserRuntime.RemoveReservedCost(command.Cost);

        command.UserRuntime.RemoveReservedResource(command.ResourceCost);
        command.UserRuntime.RemoveReservedShield(command.ShieldCost);
    }

    private void RefreshReservationSimulation()
    {
        if (gridManager == null)
            return;

        BattleActionSimulationService simulator = new(gridManager);
        simulator.Simulate(this);
    }

    private void ShowBattleWarning(string message)
    {
        BattleWarningUI.ShowMessage(NormalizeBattleWarningMessage(message));
    }

    private string NormalizeBattleWarningMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return GameLocalization.Get("battle.cannot_reserve_now");

        if (!LooksLikeBrokenKorean(message))
            return message;

        if (message.Contains("HP"))
            return GameLocalization.Get("battle.hp_shortage");

        if (message.Contains("Cost"))
            return GameLocalization.Get("battle.cost_shortage");

        return GameLocalization.Get("battle.cannot_reserve_now");
    }

    private bool LooksLikeBrokenKorean(string message)
    {
        return message.Contains("??") ||
               message.Contains("\uFFFD") ||
               message.Contains("?");
    }

    // Called during action execution when an applied Swift status changes.
    // Reservations remain untouched; only their displayed order is refreshed.
    public void RefreshTimelineAfterAppliedSwift()
    {
        RefreshTimeline();
    }

    private void RefreshTimeline()
    {
        BattleTimelineBarUI activeBar = GetActiveTimelineBarUI();
        BattleTimelineBarUI standbyBar = GetStandbyTimelineBarUI();

        if (activeBar != null)
        {
            activeBar.Refresh(reserveSlots, monsterCommandsBySlot);
            activeBar.SetPlayerLockedSlot(playerLockedSlotIndex);
        }
        else
        {
            ShowBattleWarning(GameLocalization.Get(LocalizationKeys.Warning.TimelineUiMissing));
            Debug.LogWarning("[BattleTimelineController] active timelineBarUI가 없습니다.");
        }

        if (standbyBar != null && standbyBar != activeBar)
        {
            standbyBar.Clear();
            standbyBar.SetPlayerLockedSlot(-1);
            standbyBar.SetTurnMarkChildrenVisible(false);
            standbyBar.SetEmptyUseSkillSlotsVisible(false);
        }

        if (activeBar != null)
        {
            activeBar.SetTurnMarkChildrenVisible(true);
            activeBar.SetEmptyUseSkillSlotsVisible(true);
        }

        RefreshTotalUsedCostText();
    }

    private void RefreshPlayerHUDs()
    {
        PlayerHUDSlot[] hudSlots = FindObjectsByType<PlayerHUDSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < hudSlots.Length; i++)
        {
            if (hudSlots[i] != null)
                hudSlots[i].Refresh();
        }
    }

    public int GetMoveSelectionOrigin(CharacterRuntimeData runtime, int slotIndex)
    {
        if (runtime == null || slotIndex < 0)
            return -1;

        int insertion = GetPendingPlayerInsertionIndex(slotIndex);
        // Walk backwards from the insertion point, using the same moves as the ghost.
        for (int slot = slotIndex; slot >= 0; slot--)
        {
            var commands = GetPlayerCommands(slot);
            if (commands == null)
                continue;

            int end = slot == slotIndex && insertion >= 0
                ? Mathf.Min(insertion, commands.Count) : commands.Count;
            for (int i = end - 1; i >= 0; i--)
            {
                if (IsGhostMoveCommandForRuntime(commands[i], runtime.CharacterId))
                    return commands[i].PreviewMoveGridIndex;
            }
        }

        int current = GetCurrentBattleCharacterGridIndex(runtime.CharacterId);
        return current >= 0 ? current : GetRuntimeStartGridIndex(runtime.CharacterId);
    }

    public int GetPreviewGridIndexBeforeCommand(
    CharacterRuntimeData runtimeData,
    int targetSlotIndex,
    int targetPlayerCommandIndex)
    {
        if (runtimeData == null)
            return -1;

        int gridIndex = GetCurrentBattleCharacterGridIndex(runtimeData.CharacterId);

        if (gridIndex < 0)
            gridIndex = GetRuntimeStartGridIndex(runtimeData.CharacterId);

        if (gridIndex < 0)
            return -1;

        if (reserveSlots == null)
            return gridIndex;

        for (int slotIndex = 0; slotIndex <= targetSlotIndex; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                if (command.UserRuntime.CharacterId != runtimeData.CharacterId)
                    continue;

                if (slotIndex == targetSlotIndex && i >= targetPlayerCommandIndex)
                    break;

                if (TryGetCommandPreviewMoveGridIndex(command, out int previewMoveGridIndex))
                    gridIndex = previewMoveGridIndex;
            }
        }

        return gridIndex;
    }

    private void RefreshMoveGhostPreview()
    {
        RefreshStationaryFlipBodyFacing();

        if (moveGhostPreview == null)
            moveGhostPreview = FindFirstObjectByType<MoveGhostPreview>(FindObjectsInactive.Include);

        if (moveGhostPreview == null)
            return;

        if (reserveSlots == null)
        {
            moveGhostPreview.ClearAll();
            return;
        }

        Dictionary<string, PlayerReservedCommand> lastMoveCommands =
            GetLastMoveGhostCommandsByCharacter();

        foreach (var pair in lastMoveCommands)
        {
            PlayerReservedCommand command = pair.Value;

            if (command == null || command.UserRuntime == null)
                continue;

            Sprite sprite = GetCharacterSprite(command.UserRuntime.CharacterId);

            // 이동 후 예약된 Flip은 현재 위치의 본체가 아닌 이동 Shadow에 반영합니다.
            // 마지막 이동 이후 Flip이 있을 경우에만 전체 예약 결과 방향을 적용합니다.
            BattleDirection ghostDirection = command.PreviewMoveDirection;
            if (HasFlipAfterLastGhostMove(command.UserRuntime.CharacterId, command))
                ghostDirection = GetPreviewDirection(command.UserRuntime, reserveSlots.Length - 1);

            moveGhostPreview.Show(
                command.UserRuntime.CharacterId,
                sprite,
                command.PreviewMoveGridIndex,
                ghostDirection
            );
        }

        moveGhostPreview.ClearExcept(lastMoveCommands.Keys);
    }

    private bool HasFlipAfterLastGhostMove(string characterId, PlayerReservedCommand lastMove)
    {
        if (lastMove == null || reserveSlots == null)
            return false;

        bool afterLastMove = false;
        bool hasFlip = false;
        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];
            if (slot == null || slot.Commands == null)
                continue;

            foreach (PlayerReservedCommand command in slot.Commands)
            {
                if (command == null || command.CharacterId != characterId)
                    continue;

                if (ReferenceEquals(command, lastMove))
                {
                    afterLastMove = true;
                    hasFlip = false;
                }
                else if (afterLastMove && (command.IsFacingFlipCommand || command.FlipBeforeAction))
                {
                    hasFlip = true;
                }
            }
        }
        return hasFlip;
    }

    private void RefreshStationaryFlipBodyFacing()
    {
        if (reserveSlots == null)
            return;

        // 예약 중에는 RuntimeData.Direction을 바꾸지 않습니다.
        // 실행 때 사용할 원래 방향은 유지하며, 시각적 본체만 갱신합니다.
        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (BattleCharacter character in characters)
        {
            if (character == null || character.RuntimeData == null)
                continue;

            string characterId = character.CharacterId;
            bool hasFlip = false;
            bool hasActualMove = false;
            for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
            {
                ReserveTurnSlotUI slot = reserveSlots[slotIndex];
                if (slot == null || slot.Commands == null)
                    continue;
                foreach (PlayerReservedCommand command in slot.Commands)
                {
                    if (command == null || command.CharacterId != characterId)
                        continue;
                    hasFlip |= command.IsFacingFlipCommand || command.FlipBeforeAction;
                    hasActualMove |= IsGhostMoveCommandForRuntime(command, characterId);
                }
            }

            // 위치 이동 예약이 있는 경우에는 기존 이동 프리뷰가 방향을 담당합니다.
            BattleUnitFacing facing = character.GetComponent<BattleUnitFacing>();
            if (facing == null)
                continue;

            if (hasFlip && !hasActualMove)
            {
                facing.FaceRight(GetPreviewDirection(character.RuntimeData, reserveSlots.Length - 1)
                    == BattleDirection.Right);
                stationaryFlipPreviewCharacters.Add(characterId);
            }
            else if (stationaryFlipPreviewCharacters.Remove(characterId))
            {
                // 마지막 Flip 취소 또는 Reset 시 원래 방향으로 복원합니다.
                facing.FaceRight(character.RuntimeData.Direction == BattleDirection.Right);
            }
        }
    }

    private Dictionary<string, PlayerReservedCommand> GetLastMoveGhostCommandsByCharacter()
    {
        Dictionary<string, PlayerReservedCommand> result = new();

        if (reserveSlots == null)
            return result;

        for (int slotIndex = 0; slotIndex < reserveSlots.Length; slotIndex++)
        {
            ReserveTurnSlotUI slot = reserveSlots[slotIndex];

            if (slot == null || slot.Commands == null)
                continue;

            for (int i = 0; i < slot.Commands.Count; i++)
            {
                PlayerReservedCommand command = slot.Commands[i];

                if (command == null || command.UserRuntime == null)
                    continue;

                if (!IsGhostMoveCommandForRuntime(command, command.UserRuntime.CharacterId))
                    continue;

                result[command.UserRuntime.CharacterId] = command;
            }
        }

        return result;
    }

    private bool IsGhostMoveCommandForRuntime(PlayerReservedCommand command, string characterId)
    {
        if (command == null || command.UserRuntime == null || command.IsFacingFlipCommand)
            return false;

        if (command.PreviewMoveGridIndex < 0)
            return false;

        bool hasReservedMove = command.ReservedMoveGridIndex >= 0;
        bool hasSkillMovePreview =
            command.HasSimulatedResult &&
            command.SimulatedMoveGridIndex >= 0 &&
            command.SimulatedMoveOffset != Vector2Int.zero;

        if (!hasReservedMove && !hasSkillMovePreview)
            return false;

        return command.UserRuntime.CharacterId == characterId;
    }

    private static bool TryGetCommandPreviewMoveGridIndex(
        PlayerReservedCommand command,
        out int gridIndex)
    {
        gridIndex = -1;

        if (command == null)
            return false;

        // 예약 UI는 충돌 시뮬레이션 결과를 노출하지 않고 사용자가 지정한 도착 위치를 유지합니다.
        // 예약 위치가 없는 이동형 스킬만 기존 시뮬레이션 위치를 fallback으로 사용합니다.
        gridIndex = command.PreviewMoveGridIndex;
        return gridIndex >= 0;
    }

    private Sprite GetCharacterSprite(string characterId)
    {
        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];

            if (character == null || character.RuntimeData == null)
                continue;

            if (character.RuntimeData.CharacterId != characterId)
                continue;

            SpriteRenderer spriteRenderer =
                character.GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null)
                return spriteRenderer.sprite;
        }

        return null;
    }
    private enum PlayerReservationHistoryOperation
    {
        Add,
        Move,
        Delete
    }

    private sealed class PlayerReservationHistoryEntry
    {
        public PlayerReservationHistoryEntry(
            int slotIndex,
            PlayerReservedCommand command,
            int orderIndex = -1)
        {
            Operation = PlayerReservationHistoryOperation.Add;
            Command = command;
            SourceSlotIndex = -1;
            SourceOrderIndex = -1;
            DestinationSlotIndex = slotIndex;
            DestinationOrderIndex = orderIndex;
        }

        private PlayerReservationHistoryEntry(
            PlayerReservationHistoryOperation operation,
            PlayerReservedCommand command,
            int sourceSlotIndex,
            int sourceOrderIndex,
            int destinationSlotIndex,
            int destinationOrderIndex,
            int originalAddHistoryIndex = -1)
        {
            Operation = operation;
            Command = command;
            SourceSlotIndex = sourceSlotIndex;
            SourceOrderIndex = sourceOrderIndex;
            DestinationSlotIndex = destinationSlotIndex;
            DestinationOrderIndex = destinationOrderIndex;
            OriginalAddHistoryIndex = originalAddHistoryIndex;
        }

        public PlayerReservationHistoryOperation Operation { get; }
        public PlayerReservedCommand Command { get; private set; }
        public int SourceSlotIndex { get; }
        public int SourceOrderIndex { get; }
        public int DestinationSlotIndex { get; }
        public int DestinationOrderIndex { get; }
        public int OriginalAddHistoryIndex { get; }
        public int SlotIndex => DestinationSlotIndex;
        public int OrderIndex => DestinationOrderIndex;

        public void RebindCommand(PlayerReservedCommand command)
        {
            if (command != null &&
                string.Equals(Command?.ReservationId, command.ReservationId, System.StringComparison.Ordinal))
            {
                Command = command;
            }
        }

        public static PlayerReservationHistoryEntry Move(
            PlayerReservedCommand command,
            int sourceSlotIndex,
            int sourceOrderIndex,
            int destinationSlotIndex,
            int destinationOrderIndex,
            int originalAddHistoryIndex)
        {
            return new PlayerReservationHistoryEntry(
                PlayerReservationHistoryOperation.Move,
                command,
                sourceSlotIndex,
                sourceOrderIndex,
                destinationSlotIndex,
                destinationOrderIndex,
                originalAddHistoryIndex);
        }

        public static PlayerReservationHistoryEntry Delete(
            PlayerReservedCommand command,
            int slotIndex,
            int orderIndex)
        {
            return new PlayerReservationHistoryEntry(
                PlayerReservationHistoryOperation.Delete,
                command,
                -1,
                -1,
                slotIndex,
                orderIndex);
        }
    }

}
