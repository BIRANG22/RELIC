using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Relic.Gameplay.Monster;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DefaultExecutionOrder(-90)]
public sealed class GamepadNavigationRouter : BaseRaycaster
{
    public GamepadControlProfile profile;
    public EventSystem eventSystem;
    public Button menuButton;
    [SerializeField] private Button battleSettingButton;
    [SerializeField] private TMP_Text menuButtonHint;
    [SerializeField] private Button lobbyReadyButton;
    [SerializeField] private TMP_Text lobbyReadyHint;
    private TMP_Text demoEndingHint;
    [SerializeField] private GamepadNavigationScope lobbyHomeScope;
    public Button characterButton;
    public Button bagButton;
    [SerializeField] private TMP_Text battleMenuHint;
    [SerializeField] private BattleErosionGaugeUI battleErosionGauge;
    [SerializeField] private BattleSceneController battleScene;
    [SerializeField] private BattleMenuTarget[] battleMenuTargets;
    [SerializeField] private BattleLogPanelUI battleLog;
    [SerializeField] private TMP_Text logButtonHint;
    [Tooltip("켜면 예전처럼 RT 홀드로 세팅/메뉴 선택 메뉴를 엽니다. 끄면 RT는 배틀 HUD 탭 전환에 씁니다.")]
    [SerializeField] private bool enableRightTriggerBattleMenu = false;
    private GamepadBattleNavigation cachedBattleNavigation;
    private TMP_Text partyPreviousHint, partyNextHint;

    [System.Serializable]
    private sealed class BattleMenuTarget
    {
        public Button Button;
        public GameObject Back;
        public GameObject Select;
    }

    private int battleMenuIndex = -1;
    private bool IsInBattleMenu => battleMenuIndex >= 0;
    public RectTransform focusFrame;
    public TMP_Text prompt;
    [SerializeField] private RectTransform endTurnHoldTemplate;
    private RectTransform statusHoldGroup;
    private TMP_Text statusHoldButton;
    private Image statusHoldFill;
    private const string HoldSlot = "<link=\"status-hold\"><mspace=38px><color=#00000000>M</color></mspace></link>";

    private string StatusHoldPrompt(Gamepad pad) =>
        "   " + (statusHoldGroup != null ? HoldSlot : profile.Icon(profile.EffectAction, pad)) +
        " " + PadLabel("상태 효과");

    private void PositionStatusHold(TMP_TextInfo info)
    {
        if (statusHoldGroup == null) return;
        for (int i = 0; i < info.linkCount; i++)
        {
            var link = info.linkInfo[i];
            if (link.GetLinkID() != "status-hold" || link.linkTextfirstCharacterIndex >= info.characterCount) continue;
            var glyph = info.characterInfo[link.linkTextfirstCharacterIndex];
            statusHoldGroup.localPosition = new Vector3((glyph.bottomLeft.x + glyph.topRight.x) * 0.5f,
                (glyph.bottomLeft.y + glyph.topRight.y) * 0.5f, 0f);
            return;
        }
    }

    private void RefreshStatusHoldHint()
    {
        if (statusHoldGroup == null || profile == null) return;
        var pad = Gamepad.current;
        bool visible = UsingGamepad && pad != null && prompt.isActiveAndEnabled &&
            scope != null && scope.Visible && prompt.text.Contains(HoldSlot);
        SetGroupedIconHint(statusHoldButton, profile.EffectAction, pad, visible);
        float progress = 0f;
        if (visible && scope.battle != null)
            progress = scope.battle.StatusHoldProgress;
        else if (visible && scope.TryGetComponent(out BattleHudMonsterTabContent monster))
            progress = monster.StatusHoldProgress;
        statusHoldFill.fillAmount = progress;
    }

    public Canvas overlay;
    public TMP_Text characterHint;
    public TMP_Text bagHint;
    readonly List<GameObject> scopeTargets = new List<GameObject>();

    public static bool UsingGamepad { get; private set; }

    internal static bool ShouldShowCursor(bool usingGamepad) => !usingGamepad;

    internal static void RefreshCursorVisibility()
    {
        bool visible = ShouldShowCursor(UsingGamepad);
        if (Cursor.visible != visible)
            Cursor.visible = visible;
    }

    internal static bool LobbyEffectsEnabled { get; private set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLobbyEffects() => LobbyEffectsEnabled = true;

    internal static bool ToggleLobbyEffects() => LobbyEffectsEnabled = !LobbyEffectsEnabled;
    public static bool UsingGamepadPointer { get; private set; }
    private static Vector2 activeGamepadPointerPosition;
    internal static Vector2 HoverScreenPosition => UsingGamepadPointer ? activeGamepadPointerPosition : (Vector2)Input.mousePosition;
    internal static GameObject GamepadPointerTarget { get; private set; }
    internal static event System.Action InputDeviceChanged;
    public static bool Dispatching { get; private set; }
    internal static bool SuppressBattleFocusTooltip { get; private set; }
    public static GamepadControlProfile ActiveProfile { get; private set; }
    private static BattleSceneController activeBattleScene;
    internal static bool AreControlHintsSuppressed =>
        SceneFlowManager.Instance?.IsLoading == true ||
        CanvasMaterialSceneTransition.Instance?.IsTransitionRootActive == true ||
        (activeBattleScene != null && activeBattleScene.IsRoomTransitionCoverPlaying);
    public static bool IsGamepadFocused(Transform target)
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        return UsingGamepad && !UsingGamepadPointer && target != null && selected != null && selected.transform.IsChildOf(target);
    }
    readonly List<GameObject> targets = new List<GameObject>();
    GamepadNavigationScope scope;
    GameObject hovered;
    int hoveredTimelineRevision;
    bool hoveredTimelineShowsEffects;
    Button focusedLobbyIcon;
    Button openingLobbyPanelIcon;
    Button lastLockedLobbyIcon;
    float lobbyPanelPromptHoldUntil;
    GamepadNavigationScope visibleLobbyArrowBar;
    GameObject deferredHover;
    bool deferHoverUntilLateUpdate;
    bool suspendedForSceneTransition;
    Vector2Int lastDirection;
    float repeatAt;
    int transitionFrame;
    bool originalNavigation;
    Gamepad lastPad;
    bool leftTriggerHeld;
    bool rightTriggerHeld;
    Button readyHoldButton;
    float readyHoldStartedAt;
    bool readyHoldCompleted;
    const float GamepadPointerSpeed = 0.65f;
    const float ShortcutPressDuration = 0.16f;
    readonly List<RaycastResult> gamepadPointerHits = new List<RaycastResult>();
    readonly List<RaycastHit2D> characterPointerHits = new List<RaycastHit2D>();
    int gamepadPointerOpenedByClickFrame = -1;
    PointerEventData gamepadPointer;
    Vector2 gamepadPointerPosition;
    bool hasGamepadPointerPosition;
    bool gamepadPointerOverControl;
    bool waitForPointerStickNeutral;
    float gamepadPointerClickUntil;
    const float LobbyPanelPromptHoldTimeout = 0.75f;
    const float ConfirmationHintFadeDuration = 0.15f;
    readonly Dictionary<GameObject, HintFade> hintFades = new Dictionary<GameObject, HintFade>();
    bool fadeHintChanges;

    sealed class HintFade
    {
        public CanvasGroup group;
        public float originalAlpha;
        public bool originalBlocksRaycasts;
        public bool visible;
        public Coroutine routine;
    }
    Coroutine shortcutPressRoutine;
    Coroutine cultureCraftFocusRoutine;
    System.Action pendingConfirmation;
    string confirmationText;
    public override Camera eventCamera => null;
    public override int sortOrderPriority => int.MaxValue;
    public override int renderOrderPriority => int.MaxValue;

    public override void Raycast(PointerEventData pointer, List<RaycastResult> results)
    {
        if (!UsingGamepad || eventSystem == null || eventSystem != EventSystem.current ||
            pointer is not ExtendedPointerEventData { pointerType: UIPointerType.MouseOrPen })
            return;

        // Route the real pointer away from UI without consuming its device input or moving it.
        results.Add(new RaycastResult
        {
            gameObject = eventSystem.gameObject,
            module = this,
            index = results.Count,
            screenPosition = pointer.position
        });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInputState()
    {
        UsingGamepad = false;
        UsingGamepadPointer = false;
        GamepadPointerTarget = null;
        Dispatching = false;
        SuppressBattleFocusTooltip = false;
        ActiveProfile = null;
        activeBattleScene = null;
    }

    protected override void Awake()
    {
        base.Awake();
        if (prompt != null && endTurnHoldTemplate != null)
        {
            statusHoldGroup = Instantiate(endTurnHoldTemplate, prompt.transform, false);
            statusHoldGroup.name = "StatusHoldHint";
            statusHoldGroup.gameObject.SetActive(false);
            statusHoldButton = statusHoldGroup.Find("HoldButtonIcon").GetComponent<TMP_Text>();
            statusHoldFill = statusHoldGroup.Find("HoldRingTrack/HoldRingFill").GetComponent<Image>();
        }
        if (eventSystem != null) originalNavigation = eventSystem.sendNavigationEvents;
        RefreshCursorVisibility();
        HideOverlay();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (lobbyHomeScope != null)
            Canvas.preWillRenderCanvases += LayoutLobbyActionHints;
        if (statusHoldGroup != null) prompt.OnPreRenderText += PositionStatusHold;
        ResetPromptLabels(null);
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += ResetPromptLabels;
        if (battleScene != null) activeBattleScene = battleScene;
    }

    protected override void OnDisable()
    {
        UpdatePartyHint(ref partyPreviousHint, true, false);
        UpdatePartyHint(ref partyNextHint, false, false);
        Canvas.preWillRenderCanvases -= LayoutLobbyActionHints;
        foreach (var hint in inlineButtonHints.Values) hint.Restore();
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= ResetPromptLabels;
        if (prompt != null) prompt.OnPreRenderText -= PositionStatusHold;
        base.OnDisable();
        if (activeBattleScene == battleScene) activeBattleScene = null;
        HideGamepadPointer();
        openingLobbyPanelIcon = null;
        if (shortcutPressRoutine != null)
        {
            StopCoroutine(shortcutPressRoutine);
            shortcutPressRoutine = null;
        }
        if (cultureCraftFocusRoutine != null)
        {
            StopCoroutine(cultureCraftFocusRoutine);
            cultureCraftFocusRoutine = null;
        }
        deferHoverUntilLateUpdate = false;
        deferredHover = null;
        HideScopedEffectTooltips();
        SetHover(null); HideOverlay();
        if (eventSystem != null) eventSystem.sendNavigationEvents = originalNavigation;
        // Keep the last input device when this scene hands over to the next router.
        Dispatching = false;
    }
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            ResetReadyHold();
            scope?.battle?.ResetEndTurnHold();
            scope?.battle?.ResetEffectHold();
            ResetMonsterStatusHold();
            HideGamepadPointer();
        }
    }

    void Update()
    {
        fadeHintChanges = false;
        if (profile == null || eventSystem == null) return;
        ActiveProfile = profile;
        var pad = Gamepad.current;
        if (pad != lastPad)
        {
            ResetReadyHold();
            scope?.battle?.ResetEndTurnHold();
            scope?.battle?.ResetEffectHold();
            ResetMonsterStatusHold();
            HideGamepadPointer();
            lastPad = pad;
            waitForPointerStickNeutral = false;
            lastDirection = Vector2Int.zero;
            transitionFrame = Time.frameCount;
            leftTriggerHeld = rightTriggerHeld = false;
        }
        bool triggerPressed = ReadTriggerPress(pad, out int characterDirection);
        Vector2 stickInput = pad == null ? Vector2.zero : pad.leftStick.ReadValue();
        Vector2 dpadInput = pad == null ? Vector2.zero : pad.dpad.ReadValue();
        Vector2 moveInput = stickInput + dpadInput;
        float horizontalInput = moveInput.x;
        Vector2Int direction = Quantize(moveInput, profile.deadzone);
        Vector2 pointerStick = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
        bool pointerMoving = pointerStick.sqrMagnitude > profile.deadzone * profile.deadzone;
        bool padActivity = pad != null && (triggerPressed || direction != Vector2Int.zero || pointerMoving || pad.allControls.ExistsButtonPress());
        bool pointerActivity = (Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > 4f || Mouse.current.scroll.ReadValue().sqrMagnitude > 0f || Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame || Mouse.current.middleButton.wasPressedThisFrame)) || (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);
        bool wasUsingGamepad = UsingGamepad;
        if (pointerActivity || pad == null) { UsingGamepad = false; pendingConfirmation = null; }
        else if (padActivity) UsingGamepad = true;
        if (UsingGamepad && !wasUsingGamepad)
        {
            ClearWorldPointerHover();
            deferHoverUntilLateUpdate = true;
        }
        RefreshCursorVisibility();
        if (wasUsingGamepad && !UsingGamepad)
        {
            HideScopedEffectTooltips();
            scope?.battle?.ExitConsumableSelection();
            scope?.battle?.ExitTimelineOrderFocus();
            scope?.battle?.CancelGamepadMovePath();
        }
        if (wasUsingGamepad != UsingGamepad)
            InputDeviceChanged?.Invoke();
        if (HideHintsDuringSceneTransition())
        {
            eventSystem.sendNavigationEvents = false;
            return;
        }
        if (OptionPanelUI.BlockGamepadNavigation)
        {
            HideGamepadPointer();
            eventSystem.sendNavigationEvents = false;
            HideOverlay();
            return;
        }
        bool resumeAfterTransition = suspendedForSceneTransition;
        suspendedForSceneTransition = false;
        if (resumeAfterTransition)
            lastDirection = Vector2Int.zero;

        eventSystem.sendNavigationEvents = UsingGamepad ? false : originalNavigation;
        if (!UsingGamepad)
        {
            SetHint(demoEndingHint, false, "", null, allowFade: false);
            HideGamepadPointer();
            openingLobbyPanelIcon = null;
            focusedLobbyIcon = null;
            SetHover(null);
            HideOverlay();
            return;
        }
        if (LobbyTutorialController.BlocksLobbyInput)
        {
            HideGamepadPointer();
            SetHover(null);
            HideOverlay();
            Button confirm = LobbyTutorialController.DemoEndingButton;
            if (confirm != null && GamepadNavigationScope.IsUsable(confirm.gameObject))
            {
                if (demoEndingHint == null && lobbyReadyHint != null)
                {
                    demoEndingHint = Instantiate(lobbyReadyHint, confirm.transform, false);
                    demoEndingHint.name = "DemoEndingHint";
                    demoEndingHint.raycastTarget = false;
                }
                SetHint(demoEndingHint, true, profile.Icon(profile.MainAction, pad), pad, allowFade: false);
                if (profile.Pressed(pad, profile.MainAction)) Invoke(confirm);
            }
            return;
        }
        int tab = profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Previous)) ? -1 :
            profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Next)) ? 1 : 0;
        var nextScope = ResolveScope();
        if (openingLobbyPanelIcon != null)
        {
            bool targetReady = nextScope != null && nextScope.lobbyPanelIcon == openingLobbyPanelIcon;
            if (!targetReady && Time.unscaledTime < lobbyPanelPromptHoldUntil)
            {
                if (tab != 0 && CanSwitchLobbyPanels && scope.lobbyIconBar.tabsSelectImmediately)
                    PressLobbyTab(tab);
                return;
            }

            openingLobbyPanelIcon = null;
            focusedLobbyIcon = null;
            transitionFrame = Time.frameCount;
        }
        bool scopeChanged = nextScope != scope;
        bool returningFromConfirmation = scopeChanged && scope != null && scope.directConfirmation;
        bool openingConfirmation = scopeChanged && scope != null && !scope.directConfirmation &&
            nextScope != null && nextScope.directConfirmation;
        if (scopeChanged)
            ChangeScope(nextScope, openingConfirmation);

        if (scope != null && (scopeChanged || !wasUsingGamepad) &&
            scope.TryGetComponent(out RecordPanelUI openedRecord))
            openedRecord.ShowGamepadEffectTooltips();

        if (scope != null && scope.explorationResult != null && pendingConfirmation == null &&
            (profile.Pressed(pad, profile.MainAction) || profile.Pressed(pad, profile.EffectAction)))
        {
            HideGamepadPointer();
            SetHover(null);
            if (profile.Pressed(pad, profile.MainAction))
            {
                Button confirm = scope.WestActionButton;
                if (confirm != null) RequestButton(confirm, false, string.Empty);
            }
            else
                scope.explorationResult.ToggleGamepadStatistics();
            if (scope != null && scope.Visible) RefreshOverlay(pad);
            return;
        }

        if (battleScene != null && HandleRoomShortcuts(pad))
            return;

        if (scope != null && scope.TryGetComponent(out BattleHudMonsterTabContent monsterTab))
        {
            if (!CanUseBattleHudShortcuts || pendingConfirmation != null)
                monsterTab.ResetStatusHold();
            else
            {
                if (triggerPressed)
                    monsterTab.GetComponentInParent<BattleHudMonsterTabController>()?.StepMonster(characterDirection);
                bool preview = monsterTab.HandleStatusHold(pad[profile.EffectAction]);
                if (preview) SetHover(null);
                if (preview || triggerPressed)
                {
                    RefreshOverlay(pad);
                    return;
                }
            }
        }

        if (CanToggleBattleLog && profile.Pressed(pad, profile.LogAction))
        {
            battleLog.ToggleLog();
            if (scope != null) RefreshOverlay(pad);
            return;
        }

        bool scrollingLog = CanScrollBattleLog;
        if (scrollingLog)
        {
            battleLog.ScrollWithStick(stickInput.y, profile.deadzone);
            stickInput.y = 0f;
            moveInput = stickInput + dpadInput;
            horizontalInput = moveInput.x;
            direction = Quantize(moveInput, profile.deadzone);
        }

        if (HandleBattleHudShortcuts(pad, triggerPressed ? characterDirection : 0))
        {
            RefreshBattleMenuHint(pad);
            return;
        }

        if (scope?.relicRewardPanel?.IsShowingReward == true && !scope.Visible)
        {
            HideGamepadPointer();
            HideOverlay();
            return;
        }

        if (scope != null && pendingConfirmation == null && !IsInBattleMenu &&
            scope.mapScroll == null && scope.TryGetComponent<BattleHudMonsterTabContent>(out _))
            direction.y = 0;

        bool battleDpadInput = scope?.battle != null && dpadInput != Vector2.zero;
        bool battleEffectsInput = scope?.battle != null && (pad[profile.EffectAction].isPressed || pad[profile.EffectAction].wasReleasedThisFrame);
        bool battleMenuPressed = characterDirection > 0 || pad.rightTrigger.wasPressedThisFrame;
        bool navigationInput = IsInBattleMenu || direction != Vector2Int.zero || battleDpadInput || battleEffectsInput || triggerPressed || tab != 0 ||
            pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
            pad[profile.MainAction].wasPressedThisFrame || pad[profile.EffectAction].wasPressedThisFrame ||
            pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
            profile.Pressed(pad, profile.RegionAction) || profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Menu)) || profile.Pressed(pad, profile.LogAction);
        if (UpdateGamepadPointer(pad, pointerStick, pointerMoving, navigationInput))
        {
            if (scope != null && scope.Visible)
                RefreshOverlay(pad);
            else
                RefreshBattleMenuHint(pad);
            return;
        }

        if (scope == null)
        {
            // The lobby bar is visible before its CanvasGroup accepts input again.
            if (GetTransitioningReadyScope() != null)
                return;
            if (HandleBattleMenu(pad, horizontalInput, battleMenuPressed) && IsInBattleMenu)
            {
                RefreshBattleMenuHint(pad);
                RefreshBattleMenuPrompt(pad);
            }
            else
            {
                HideOverlay(keepRoomHints: true);
                RefreshBattleMenuHint(pad);
            }
            return;
        }
        if (cultureCraftFocusRoutine != null)
        {
            RefreshOverlay(pad);
            return;
        }
        if (!wasUsingGamepad && scope.readyPanel != null)
            scope.equipmentSelection?.EnableGamepadEffects();
        fadeHintChanges = openingConfirmation || returningFromConfirmation;
        UpdateLobbyArrowBar();
        scope.Collect(targets);
        if (scope.erosionCatalog != null && scope.regionIndex == 1 && targets.Count == 0)
            FocusErosionRegion(0);
        if (scope.switchRegionsWithLeftStick && scope.characterSetting == null && targets.Count == 0)
            TryFocusPanelRegion(scope.regionIndex == 0 ? 1 : 0);
        if (scope.stageChoiceShortcuts && pendingConfirmation == null)
        {
            SetHover(null);
            scope.selected = null;
            if (Time.frameCount != transitionFrame && targets.Count > 0)
            {
                if (profile.Pressed(pad, profile.MainAction)) Activate(targets[0]);
                else if (targets.Count > 1 && profile.Pressed(pad, profile.EffectAction)) Activate(targets[1]);
            }
            RefreshOverlay(pad);
            return;
        }
        bool isRecord = scope.TryGetComponent(out RecordPanelUI record);
        if (isRecord && (scopeChanged || !wasUsingGamepad || !targets.Contains(scope.selected)))
            FocusRecordTabContent(record);
        scope.TryGetComponent(out OptionPanelUI options);
        if (options != null && (!wasUsingGamepad ||
            (scopeChanged && (!returningFromConfirmation || !targets.Contains(scope.selected)))))
            FocusOptionTabContent(options);
        if (!wasUsingGamepad && scope.directConfirmation)
            scope.selected = scope.cancelButton != null ? scope.cancelButton.gameObject : null;
        if (!targets.Contains(scope.selected))
        {
            scope.selected = targets.Contains(scope.firstSelection) ? scope.firstSelection : targets.Count > 0 ? targets[0] : null;
            if (scope.switchRegionsWithLeftStick && scope.selected != null)
                Reveal(scope.selected);
        }
        if (scope.confirmOnly)
        {
            SetHover(scope.selected);
            if (Time.frameCount != transitionFrame && profile.Pressed(pad, profile.Confirm))
                Activate(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        bool restoredReservationFocus = scope.battle != null && scope.battle.TryRestoreReservationFocus(targets);
        if (pendingConfirmation != null) scope.battle?.ResetEffectHold();
        if (HandleBattleMenu(pad, horizontalInput, battleMenuPressed))
        {
            RefreshOverlay(pad);
            return;
        }
        if (pendingConfirmation == null && scope.CanToggleMapErosionList)
        {
            var erosionList = scope.mapErosionList;
            bool toggleTab = profile.Pressed(pad, profile.RegionAction);
            if (toggleTab)
            {
                erosionList.Toggle();
                lastDirection = Vector2Int.zero;
            }
            if (erosionList.IsErosionOpen)
            {
                SetHover(null);
                erosionList.UpdateGamepadFocus(toggleTab ? Vector2Int.zero : ReadDirectionStep(direction),
                    profile.Pressed(pad, profile.EffectAction));
                RefreshOverlay(pad);
                return;
            }
            if (toggleTab)
            {
                SetHover(scope.selected);
                RefreshOverlay(pad);
                return;
            }
        }
        bool toggledBattleEffects = scope.battle != null && pendingConfirmation == null && scope.battle.HandleEffectAction(pad[profile.EffectAction]);
        if (scope.battle != null && pendingConfirmation == null && scope.battle.ToggleTimelineOrderFocus(pad, profile))
        {
            scope.Collect(targets);
            if (!targets.Contains(scope.selected))
                scope.selected = targets.Contains(scope.firstSelection) ? scope.firstSelection : targets.Count > 0 ? targets[0] : null;
            SetHover(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        bool isTransitionFrame = Time.frameCount == transitionFrame;
        if (restoredReservationFocus) SetHover(null);
        if (resumeAfterTransition || !wasUsingGamepad || isTransitionFrame || restoredReservationFocus)
            SetHover(scope.battle != null && scope.battle.Targeting ? null : scope.selected);
        Button westAction = AvailableWestAction;
        if (pendingConfirmation == null && westAction != null && profile.Pressed(pad, profile.MainAction))
        {
            RequestButton(westAction, false, string.Empty);
            RefreshOverlay(pad);
            return;
        }
        if (scope.explorationResult != null && pendingConfirmation == null)
        {
            RefreshOverlay(pad);
            return;
        }
        if (scope.battleSetting != null && pendingConfirmation == null)
        {
            if (profile.Pressed(pad, profile.MainAction))
            {
                Invoke(scope.cancelButton);
                return;
            }

            if (profile.Pressed(pad, profile.EffectAction))
            {
                scope.battleSetting.ToggleGamepadEffects();
                RefreshOverlay(pad);
                return;
            }

            int characterStep = tab;
            if (characterStep != 0)
            {
                scope.selected = scope.battleSetting.GetAdjacentCharacterTarget(scope.selected, characterStep, targets);
                SetHover(scope.selected);
                if (scope.selected != null)
                    Reveal(scope.selected);
                RefreshOverlay(pad);
                return;
            }
        }
        if (pendingConfirmation == null && scope.relicRewardPanel != null && profile.Pressed(pad, profile.EffectAction))
        {
            scope.relicRewardPanel.ToggleGamepadEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (pendingConfirmation == null && scope.useWestForPrimary &&
            profile.Pressed(pad, profile.EffectAction) && scope.TryGetComponent(out BattleBagPanelUI battleBag))
        {
            battleBag.ToggleGamepadEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (pendingConfirmation == null && profile.Pressed(pad, profile.EffectAction) &&
            scope.TryGetComponent(out BattleRewardSkillPanelUI rewardSkills))
        {
            rewardSkills.ToggleGamepadEffects();
            RefreshOverlay(pad);
            return;
        }
        bool monsterPhaseTriggers = isRecord && record.CanCycleMonsterPhase;
        if (scope.characterSetting != null && pendingConfirmation == null && focusedLobbyIcon == null &&
            characterDirection != 0)
        {
            if (scope.characterSetting.CycleGamepadCharacter(characterDirection) != null)
            {
                var hint = characterDirection < 0 ? scope.characterPreviousHint : scope.characterNextHint;
                if (hint != null)
                    hint.GetComponentInParent<ButtonAnimationCoroutine>()?.PlayClickFeedback();
            }
            scope.Collect(targets);
            if (!targets.Contains(scope.selected))
                scope.selected = targets.Count > 0 ? targets[0] : null;
            if (hovered == scope.selected && !deferHoverUntilLateUpdate)
                scope.characterSetting.RefreshGamepadEffectTooltip(scope.selected);
            SetHover(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (monsterPhaseTriggers && pendingConfirmation == null && triggerPressed)
        {
            record.CycleMonsterPhase();
            RefreshOverlay(pad);
            return;
        }

        if (CanUseLobbyReadyShortcut() && profile.Pressed(pad, profile.MainAction))
        {
            if (lobbyReadyButton.TryGetComponent(out HoverClickObjectToggle readyFeedback))
                readyFeedback.PulsePress(ShortcutPressDuration);
            Invoke(lobbyReadyButton);
            RefreshOverlay(pad);
            return;
        }

        if (IsLobbyHome && pendingConfirmation == null && profile.Pressed(pad, profile.EffectAction) &&
            LobbyResumeIcon(scope) is Button lobbyIcon)
        {
            OpenLobbyIcon(lobbyIcon);
            if (openingLobbyPanelIcon == null)
                RefreshOverlay(pad);
            return;
        }

        bool readyRegionPressed = scope.readyPanel != null && profile.Pressed(pad, profile.RegionAction);
        bool readyEffectPressed = scope.readyPanel != null && profile.Pressed(pad, profile.EffectAction);
        bool readyPlayPressed = scope.readyPanel != null && profile.Pressed(pad, profile.MainAction);
        int readyCharacterDirection = scope.readyPanel != null ? tab : 0;
        bool readyShortcutOnDeviceSwitch = !wasUsingGamepad &&
            (readyRegionPressed || readyEffectPressed || readyPlayPressed || readyCharacterDirection != 0);
        bool optionShortcutOnDeviceSwitch = !wasUsingGamepad && options != null &&
            (profile.Pressed(pad, profile.MainAction) ||
                (options.IsGamepadControlTab &&
                 profile.Pressed(pad, profile.EffectAction)));
        bool relicShortcutOnDeviceSwitch = !wasUsingGamepad && scope.relicShop != null &&
            (profile.Pressed(pad, profile.MainAction) ||
             profile.Pressed(pad, profile.EffectAction));
        bool erosionRegionPressed = scope.erosionCatalog != null && profile.Pressed(pad, profile.RegionAction);
        bool erosionShortcutOnDeviceSwitch = !wasUsingGamepad && scope.erosionCatalog != null &&
            (erosionRegionPressed || profile.Pressed(pad, profile.MainAction) ||
             profile.Pressed(pad, profile.EffectAction));
        bool regionSwitchPressed = scope.switchRegionsWithLeftStick && scope.regions.Length == 2 &&
            profile.Pressed(pad, profile.RegionAction);
        bool regionShortcutOnDeviceSwitch = !wasUsingGamepad && scope.switchRegionsWithLeftStick &&
            (regionSwitchPressed || profile.Pressed(pad, profile.MainAction) ||
             profile.Pressed(pad, profile.EffectAction));
        bool recordEffectOnDeviceSwitch = !wasUsingGamepad && isRecord &&
            profile.Pressed(pad, profile.EffectAction);
        bool characterEffectOnDeviceSwitch = !wasUsingGamepad && scope.characterSetting != null &&
            profile.Pressed(pad, profile.EffectAction);
        if (toggledBattleEffects && !scope.battle.IsInspectingTimelineOrders)
        {
            // LT 홀드 소모품 선택은 사용하지 않습니다. (가방 탭에서 십자패드로 선택)
            {
                scope.battle.ExitConsumableSelection();
                scope.Collect(targets);
            }
            SetHover(null);
            if (!scope.battle.Targeting) SetHover(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (scope.eventShop != null && pendingConfirmation == null)
        {
            if (HandleReadyHold(pad, profile.Pressed(pad, profile.MainAction)))
            {
                RefreshOverlay(pad);
                return;
            }

            Vector2Int shopStep = ReadDirectionStep(Quantize(new Vector2(horizontalInput, 0f), profile.deadzone));
            if (shopStep.x != 0)
                Move(shopStep);
            SetHover(scope.selected);
            scope.eventShop.SetGamepadFocus(scope.selected);

            if (profile.Pressed(pad, profile.EffectAction))
                scope.eventShop.ToggleGamepadEffects();
            else if (!isTransitionFrame && profile.Pressed(pad, profile.Confirm))
                Activate(scope.selected);

            RefreshOverlay(pad);
            return;
        }
        bool lobbyTabPressed = tab != 0 && CanSwitchLobbyPanels && scope.lobbyIconBar.tabsSelectImmediately;
        bool battleShortcutPressed = scope.battle != null &&
            (pad[profile.MainAction].wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame);
        bool mainActionSelecting = scope.confirmUsesMainAction && profile.Pressed(pad, GetSelectionButton(scope));
        scope.TryGetComponent(out GuidePanelUI guide);
        bool guideShortcutOnDeviceSwitch = !wasUsingGamepad && guide != null && (characterDirection != 0 || tab != 0);
        if (isTransitionFrame && !guideShortcutOnDeviceSwitch && !mainActionSelecting && !battleShortcutPressed && !lobbyTabPressed && !optionShortcutOnDeviceSwitch &&
            !relicShortcutOnDeviceSwitch && !erosionShortcutOnDeviceSwitch && !recordEffectOnDeviceSwitch &&
            !characterEffectOnDeviceSwitch && !regionShortcutOnDeviceSwitch && !readyShortcutOnDeviceSwitch)
        {
            RefreshOverlay(pad);
            return;
        }
        if (pendingConfirmation != null)
        {
            if (profile.Pressed(pad, profile.Cancel)) pendingConfirmation = null;
            else if (profile.Pressed(pad, profile.Confirm)) { var action = pendingConfirmation; pendingConfirmation = null; action(); transitionFrame = Time.frameCount; }
            RefreshOverlay(pad); return;
        }
        if (scope.readyPanel != null && HandleReadyHold(pad, readyPlayPressed))
        {
            RefreshOverlay(pad);
            return;
        }
        if (readyRegionPressed)
        {
            // Ready 패널은 L3로 영역을 나누지 않습니다. (십자패드 위아래로 영역 이동)
            RefreshOverlay(pad);
            return;
        }
        if (readyCharacterDirection != 0)
        {
            SetCharacterTriggerHints(pad, true);
            Invoke(readyCharacterDirection < 0 ? scope.previousTabButton : scope.nextTabButton);
            RefreshOverlay(pad);
            return;
        }
        if (readyEffectPressed)
        {
            scope.equipmentSelection?.ToggleGamepadEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (regionSwitchPressed)
        {
            focusedLobbyIcon = null;
            int nextRegion = scope.regionIndex == 0 ? 1 : 0;
            if (scope.characterSetting != null)
                FocusSecondaryRegion(nextRegion);
            else
                TryFocusPanelRegion(nextRegion);
            SetHover(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (erosionRegionPressed && focusedLobbyIcon == null)
        {
            if (scope.regionIndex == 1 || scope.erosionCatalog.HasSelectedErosionSlots)
                FocusErosionRegion(scope.regionIndex == 0 ? 1 : 0);
            else
                SettingWarningUI.ShowMessage(GameLocalization.Get("warning.erosion.no_active_conditions", "활성화된 침식 조건이 없습니다."));
            RefreshOverlay(pad);
            return;
        }

        if (battleScene == null && !scope.directConfirmation && !LobbyTutorialController.IsDemoEndingOpen &&
            profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Menu)))
        {
            Invoke(menuButton);
            RefreshOverlay(pad);
            return;
        }
        bool targeting = scope.battle != null && scope.battle.Targeting;
        if (scope.battle != null)
        {
            if (scope.battle.IsSelectingConsumable)
                direction = Quantize(new Vector2(horizontalInput, 0f), profile.deadzone);
            else if (!targeting)
                direction = scope.battle.IsInspectingTimelineOrders
                    ? Quantize(new Vector2(horizontalInput, 0f), profile.deadzone)
                    : Quantize(moveInput, profile.deadzone);
        }
        if (scope.mapScroll != null && scope.mapScroll.isActiveAndEnabled && direction.x != 0)
        {
            ScrollMapHorizontally(scope.mapScroll, horizontalInput);
            direction = Vector2Int.zero;
        }

        Vector2Int step = ReadDirectionStep(direction);
        if (scope.directConfirmation)
        {
            if (step.x != 0)
                Move(new Vector2Int(step.x, 0));
            SetHover(scope.selected);
            HandleDirectConfirmation(profile.Pressed(pad, profile.Confirm), profile.Pressed(pad, profile.Cancel));
            RefreshOverlay(pad);
            return;
        }
        if (scope.battle != null && scope.battle.Handle(pad, profile, step))
        {
            scope.Collect(targets);
            if (!targets.Contains(scope.selected))
                scope.selected = targets.Contains(scope.firstSelection) ? scope.firstSelection : targets.Count > 0 ? targets[0] : null;
            SetHover(scope.battle.Targeting || !scope.battle.IsReservationInputActive ? null : scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (isRecord &&
            profile.Pressed(pad, profile.EffectAction))
        {
            record.ToggleGamepadEffectTooltips();
            RefreshOverlay(pad);
            return;
        }

        if (CanCancelCurrentScope && profile.Pressed(pad, profile.Cancel))
        {
            if (focusedLobbyIcon != null)
            {
                focusedLobbyIcon = null;
                SetHover(scope.selected);
            }
            else if (isRecord && !record.GamepadStartsInIconGrid && IsRecordIcon(scope.selected))
            {
                record.ClearInfoSelection();
                FocusRecordTabContent(record, enterIconGrid: false);
                SetHover(scope.selected);
            }
            else if (!scope.CancelInner())
            {
                if (scope.cancelButton != null) RequestButton(scope.cancelButton, scope.confirmCancel, PadLabel("선택을 건너뛸까요?"));
                else scope.onCancel.Invoke();
            }
            RefreshOverlay(pad); return;
        }
        if (guide != null)
        {
            if (tab != 0)
                Invoke(tab < 0 ? scope.previousTabButton : scope.nextTabButton);
            else if (characterDirection < 0)
                guide.ShowPreviousPage();
            else if (characterDirection > 0)
                guide.ShowNextPage();

            scope.selected = scope.tabs[guide.TabIndex].gameObject;
            SetHover(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (tab != 0 && scope.readyPanel == null)
        {
            if (CanSwitchLobbyPanels)
            {
                PressLobbyTab(tab);
                if (openingLobbyPanelIcon == null)
                    RefreshOverlay(pad);
                return;
            }
            if (scope.erosionCatalog == null && !scope.switchRegionsWithLeftStick)
            {
                ChangeRegion(tab);
                scope.Collect(targets);
                if (!targets.Contains(scope.selected)) scope.selected = targets.Count > 0 ? targets[0] : null;
                SetHover(scope.selected);
            }
            RefreshOverlay(pad);
            return;
        }
        if (focusedLobbyIcon != null)
        {
            if (scope.lobbyIconBar == null || !scope.lobbyIconBar.Visible ||
                !GamepadNavigationScope.IsUsable(focusedLobbyIcon.gameObject))
            {
                focusedLobbyIcon = null;
                SetHover(scope.selected);
            }
            else
            {
                if (profile.Pressed(pad, profile.Confirm))
                {
                    OpenLobbyIcon(focusedLobbyIcon);
                    if (openingLobbyPanelIcon != null)
                        return;

                    focusedLobbyIcon = null;
                    SetHover(scope.selected);
                }
                RefreshOverlay(pad);
                return;
            }
        }
        bool secondaryPressed = profile.Pressed(pad, profile.MainAction);
        if (secondaryPressed && scope.erosionCatalog != null)
        {
            RunShortcutWithFeedback(scope.erosionCatalog.ClearErosionButton, scope.erosionCatalog.RequestClearSelectedErosions);
            RefreshOverlay(pad);
            return;
        }
        if (options != null && secondaryPressed)
        {
            RunShortcutWithFeedback(options.SaveOptionsButton, options.RequestSaveSettings);
            RefreshOverlay(pad);
            return;
        }
        if (secondaryPressed && scope.secondaryButton != null)
        {
            Button button = scope.secondaryButton;
            scope.TryGetComponent(out LobbyCultureTankPanelPresenter cultureTank);
            if (cultureTank != null && GamepadNavigationScope.IsUsable(button.gameObject))
            {
                cultureCraftFocusRoutine = StartCoroutine(CraftWithRestoredFocus(scope, cultureTank, button));
                RefreshOverlay(pad);
                return;
            }
            string message = ActionQuestion(scope.secondaryLabel);
            if (scope.relicShop != null || cultureTank != null ||
                (button.IsInteractable() && button.TryGetComponent<HoverClickObjectToggle>(out _)))
                RequestButtonWithFeedback(button, scope.confirmSecondary, message);
            else
                RequestButton(button, scope.confirmSecondary, message);
            RefreshOverlay(pad);
            return;
        }
        if (scope.characterSetting != null &&
            profile.Pressed(pad, profile.EffectAction))
        {
            scope.characterSetting.ToggleGamepadEffects(deferHoverUntilLateUpdate ? null : scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (scope.TryGetComponent(out LobbyCultureTankPanelPresenter storagePanel) &&
            profile.Pressed(pad, profile.EffectAction))
        {
            storagePanel.ToggleStorageEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (scope.relicShop != null &&
            profile.Pressed(pad, profile.EffectAction))
        {
            scope.relicShop.ToggleGamepadEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (scope.erosionCatalog != null && focusedLobbyIcon == null &&
            profile.Pressed(pad, profile.EffectAction))
        {
            scope.erosionCatalog.ToggleGamepadEffects(scope.selected);
            RefreshOverlay(pad);
            return;
        }
        if (scope.primaryUsesCancel && profile.Pressed(pad, GetPrimaryActionButton(scope)))
        {
            if (scope.cancelButton != null) RequestButton(scope.cancelButton, scope.confirmCancel, PadLabel("선택을 건너뛸까요?"));
            else { scope.onCancel.Invoke(); transitionFrame = Time.frameCount; }
            RefreshOverlay(pad); return;
        }
        if (scope.readyPanel == null && scope.battle == null && !scope.useWestForPrimary &&
            profile.Pressed(pad, profile.EffectAction) && scope.primaryButton != null &&
            !(scope.placement != null && scope.placement.GamepadHasSelection) &&
            !(scope.equipmentSelection != null && scope.equipmentSelection.GamepadHasSelection))
        {
            Button button = scope.primaryButton;
            bool confirm = scope.confirmPrimary;
            string message = ActionQuestion(scope.primaryLabel);
            if (options != null && options.IsGamepadControlTab)
                RequestButtonWithFeedback(button, confirm, message);
            else
                RequestButton(button, confirm, message);
            RefreshOverlay(pad);
            return;
        }

        if (step != Vector2Int.zero) Move(step);
        SetHover(scope.selected);
        bool canConfirm = isRecord
            ? record.CanEnterGamepadView(scope.selected)
            : options == null || options.IsGamepadControlTab;
        if (!IsLobbyHome && canConfirm && profile.Pressed(pad, GetSelectionButton(scope)) &&
            GamepadNavigationScope.IsUsable(scope.selected) && !IsEquippedRelicFocus)
        {
            if (isRecord)
            {
                Activate(scope.selected);
                if (TryFocusFirstRecordIcon(record))
                    SetHover(scope.selected);
                RefreshOverlay(pad);
                return;
            }
            if (scope.erosionCatalog != null && scope.regionIndex == 1)
            {
                int index = targets.IndexOf(scope.selected);
                Activate(scope.selected);
                scope.Collect(targets);
                if (targets.Count == 0)
                    FocusErosionRegion(0);
                else if (!targets.Contains(scope.selected))
                    FocusErosionTarget(targets[Mathf.Clamp(index, 0, targets.Count - 1)]);
                RefreshOverlay(pad);
                return;
            }
            if (scope.selected == (scope.primaryButton != null ? scope.primaryButton.gameObject : null) && scope.confirmPrimary)
                RequestButton(scope.primaryButton, true, ActionQuestion(scope.primaryLabel));
            else if (scope.selected == (scope.cancelButton != null ? scope.cancelButton.gameObject : null) && scope.confirmCancel)
                RequestButton(scope.cancelButton, true, PadLabel("선택을 건너뛸까요?"));
            else
            {
                bool hadSelection = HasInnerSelection();
                GameObject origin = scope.selected;

                Activate(origin);
                if (options != null && scope.tabs.Any(button => button != null && button.gameObject == origin))
                {
                    FocusOptionTabContent(options);
                    SetHover(scope.selected);
                }
                else if (!hadSelection && HasInnerSelection() && scope.regions.Length > 1)
                {
                    scope.returnSelection = origin; scope.selected = null;
                    scope.Collect(targets);
                    if (targets.Count > 0) { scope.selected = targets[0]; SetHover(scope.selected); Reveal(scope.selected); }
                }
                else if (hadSelection && !HasInnerSelection())
                { scope.selected = scope.returnSelection; }
            }
        }
        RefreshOverlay(pad);
    }
    bool UpdateGamepadPointer(Gamepad pad, Vector2 stick, bool moving, bool navigationInput)
    {
        if (!moving)
            waitForPointerStickNeutral = false;

        if (!Application.isFocused || navigationInput)
        {
            waitForPointerStickNeutral = moving;
            HideGamepadPointer();
            return false;
        }

        if (!UsingGamepadPointer)
        {
            bool openByClick = profile.Pressed(pad, GamepadButton.RightStick);
            if ((!moving && !openByClick) || waitForPointerStickNeutral)
                return false;

            if (openByClick)
                gamepadPointerOpenedByClickFrame = Time.frameCount;

            SetBattleMenuFocus(-1);
            SetHover(null);
            scope?.eventShop?.ResetGamepadFocus();
            ResetReadyHold();
            scope?.battle?.ResetEndTurnHold();
            scope?.battle?.CancelGamepadMovePath();
            if (!hasGamepadPointerPosition)
            {
                Rect bounds = GetGamepadPointerBounds();
                gamepadPointerPosition = scope != null && scope.selected != null
                    ? Position(scope.selected) : bounds.center;
                hasGamepadPointerPosition = true;
            }

            UsingGamepadPointer = true;
        }

        Rect view = GetGamepadPointerBounds();
        Vector2 previousPosition = gamepadPointerPosition;
        if (moving)
        {
            float speed = GamepadPointerSpeed * view.height;
            gamepadPointerPosition += stick * (speed * Time.unscaledDeltaTime);
        }

        gamepadPointerPosition.x = Mathf.Clamp(gamepadPointerPosition.x, view.xMin, view.xMax - 1f);
        gamepadPointerPosition.y = Mathf.Clamp(gamepadPointerPosition.y, view.yMin, view.yMax - 1f);

        gamepadPointer ??= new PointerEventData(eventSystem) { pointerId = -1, button = PointerEventData.InputButton.Left };
        gamepadPointer.position = gamepadPointerPosition;
        gamepadPointer.delta = gamepadPointerPosition - previousPosition;
        activeGamepadPointerPosition = gamepadPointerPosition;
        if (!deferHoverUntilLateUpdate)
            DispatchGamepadPointer(pad);

        return true;
    }

    private static void ScrollMapHorizontally(ScrollRect map, float input)
    {
        const float normalizedSpeed = 0.6f;
        map.StopMovement();
        float delta = Mathf.Clamp(input, -1f, 1f) * Time.unscaledDeltaTime * normalizedSpeed;
        map.horizontalNormalizedPosition = Mathf.Clamp01(map.horizontalNormalizedPosition + delta);
    }

    void DispatchGamepadPointer(Gamepad pad)
    {
        gamepadPointerHits.Clear();
        eventSystem.RaycastAll(gamepadPointer, gamepadPointerHits);
        gamepadPointer.pointerCurrentRaycast = gamepadPointerHits.Count > 0 ? gamepadPointerHits[0] : default;
        GameObject hit = gamepadPointer.pointerCurrentRaycast.gameObject;
        GamepadPointerTarget = hit;
        bool overUi = hit != null && gamepadPointer.pointerCurrentRaycast.module is GraphicRaycaster &&
                      !MonsterUnit.IsWorldPointerHoverHud(hit.transform);
        if (overUi)
            ClearWorldPointerHover();

        SetGamepadPointerTarget(hit);
        if (gamepadPointer.IsPointerMoving())
        {
            foreach (GameObject item in gamepadPointer.hovered)
                ExecuteEvents.Execute(item, gamepadPointer, ExecuteEvents.pointerMoveHandler);
        }

        if (!overUi)
        {
            MonsterUnit.UpdateGamepadPointerHover(gamepadPointer.position);
            if (activeBattleScene != null || scope?.battle != null || scope?.mapScroll != null)
                UpdateCharacterPointerHover(gamepadPointer.position);
        }

        GameObject clickTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        gamepadPointerOverControl = clickTarget != null;
        if (clickTarget != null && pad != null && Time.frameCount != gamepadPointerOpenedByClickFrame &&
            profile.Pressed(pad, GamepadButton.RightStick))
            ClickGamepadPointer(hit, clickTarget);
    }

    private void UpdateCharacterPointerHover(Vector2 screenPosition)
    {
        BattleMapCharacterResourceHover mapTarget = null;
        BattleCharacter battleTarget = null;
        if (Camera.main is Camera camera && camera.pixelRect.Contains(screenPosition))
        {
            Ray ray = camera.ScreenPointToRay(screenPosition);
            int mask = camera.cullingMask & camera.eventMask;
            int count = Physics2D.GetRayIntersection(ray, Mathf.Infinity, characterPointerHits, mask);
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = characterPointerHits[i].collider;
                if (collider == null) continue;
                mapTarget = collider.GetComponentInParent<BattleMapCharacterResourceHover>();
                if (mapTarget != null && mapTarget.CanShowPointerHover)
                    break;

                mapTarget = null;
                battleTarget = collider.GetComponentInParent<BattleCharacter>();
                if (battleTarget != null && battleTarget.CanShowWorldPointerHover())
                    break;

                battleTarget = null;
            }

            if (mapTarget == null && battleTarget == null &&
                Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, mask))
            {
                mapTarget = hit.collider.GetComponentInParent<BattleMapCharacterResourceHover>();
                if (mapTarget != null && !mapTarget.CanShowPointerHover)
                    mapTarget = null;
            }
        }

        BattleMapCharacterResourceHover.SetPointerHover(mapTarget);
        BattleCharacter.SetWorldPointerHover(battleTarget);
    }

    private static void ClearWorldPointerHover()
    {
        MonsterUnit.ClearWorldPointerHover();
        BattleMapCharacterResourceHover.SetPointerHover(null);
        BattleCharacter.SetWorldPointerHover(null);
    }

    Rect GetGamepadPointerBounds()
    {
        return overlay != null ? overlay.rootCanvas.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
    }

    void SetGamepadPointerTarget(GameObject target)
    {
        GameObject previous = gamepadPointer.pointerEnter;
        if (previous == target && (target != null || gamepadPointer.hovered.Count == 0))
            return;

        if (previous == null || target == null)
        {
            foreach (GameObject item in gamepadPointer.hovered)
                ExecuteEvents.Execute(item, gamepadPointer, ExecuteEvents.pointerExitHandler);
            gamepadPointer.hovered.Clear();
        }

        Transform common = null;
        for (Transform oldParent = previous != null ? previous.transform : null; oldParent != null && common == null; oldParent = oldParent.parent)
            for (Transform newParent = target != null ? target.transform : null; newParent != null && common == null; newParent = newParent.parent)
                if (oldParent == newParent) common = oldParent;

        if (previous != null && target != null)
        {
            for (Transform current = previous.transform; current != null && current != common; current = current.parent)
            {
                ExecuteEvents.Execute(current.gameObject, gamepadPointer, ExecuteEvents.pointerExitHandler);
                gamepadPointer.hovered.Remove(current.gameObject);
            }
        }

        gamepadPointer.pointerEnter = target;
        for (Transform current = target != null ? target.transform : null; current != null && current != common; current = current.parent)
        {
            ExecuteEvents.Execute(current.gameObject, gamepadPointer, ExecuteEvents.pointerEnterHandler);
            gamepadPointer.hovered.Add(current.gameObject);
        }
    }

    void ClickGamepadPointer(GameObject hit, GameObject clickTarget)
    {
        gamepadPointerClickUntil = Time.unscaledTime + ShortcutPressDuration;
        gamepadPointer.pressPosition = gamepadPointer.position;
        gamepadPointer.pointerPressRaycast = gamepadPointer.pointerCurrentRaycast;
        gamepadPointer.rawPointerPress = hit;
        gamepadPointer.eligibleForClick = true;
        gamepadPointer.clickCount = 1;

        GameObject press = ExecuteEvents.ExecuteHierarchy(hit, gamepadPointer, ExecuteEvents.pointerDownHandler);
        gamepadPointer.pointerPress = press != null ? press : clickTarget;
        ExecuteEvents.Execute(gamepadPointer.pointerPress, gamepadPointer, ExecuteEvents.pointerUpHandler);
        if (gamepadPointer.pointerPress == clickTarget && gamepadPointer.eligibleForClick)
            ExecuteEvents.Execute(clickTarget, gamepadPointer, ExecuteEvents.pointerClickHandler);

        gamepadPointer.eligibleForClick = false;
        gamepadPointer.pointerPress = null;
        gamepadPointer.rawPointerPress = null;
    }

    void HideGamepadPointer()
    {
        if (!UsingGamepadPointer)
            return;

        if (gamepadPointer != null)
            SetGamepadPointerTarget(null);
        ClearWorldPointerHover();
        UsingGamepadPointer = false;
        GamepadPointerTarget = null;
        gamepadPointerOverControl = false;
        gamepadPointerClickUntil = 0f;
        if (scope != null && scope.Visible && UsingGamepad)
            SetHover(scope.battle != null && scope.battle.Targeting ? null : scope.selected);
    }

    void OnGUI()
    {
        if (UsingGamepadPointer && Event.current.type == EventType.Repaint)
            CursorClickColor.DrawGamepadPointer(gamepadPointerPosition, gamepadPointerOverControl,
                Time.unscaledTime < gamepadPointerClickUntil);
    }

    bool ReadTriggerPress(Gamepad pad, out int direction)
    {
        direction = 0;
        if (pad == null) return false;

        bool leftHeld = pad.leftTrigger.isPressed;
        bool rightHeld = pad.rightTrigger.isPressed;
        bool leftPressed = pad.leftTrigger.wasPressedThisFrame || (leftHeld && !leftTriggerHeld);
        bool rightPressed = pad.rightTrigger.wasPressedThisFrame || (rightHeld && !rightTriggerHeld);
        direction = (rightPressed ? 1 : 0) - (leftPressed ? 1 : 0);
        leftTriggerHeld = leftHeld;
        rightTriggerHeld = rightHeld;
        return leftPressed || rightPressed;
    }

    void HideScopedEffectTooltips()
    {
        if (scope == null)
            return;

        if (scope.TryGetComponent(out BattleHudMonsterTabContent monster))
            monster.ResetStatusHold();
        if (scope.TryGetComponent(out RecordPanelUI record))
            record.HideGamepadEffectTooltips();
        scope.relicShop?.HideGamepadEffects();
        scope.eventShop?.ResetGamepadFocus();
        scope.explorationResult?.HideGamepadStatistics();
        scope.erosionCatalog?.HideGamepadEffects();
        if (scope.characterSetting != null) scope.characterSetting.HideGamepadEffects();
        if (scope.readyPanel != null)
            scope.equipmentSelection?.HideGamepadEffects();
        if (scope.TryGetComponent(out LobbyCultureTankPanelPresenter cultureTank))
            cultureTank.HideStorageEffects();
    }


    bool ShowReadyHoldHint(Button button) => (scope.readyPanel != null || scope.eventShop != null) &&
        scope.Visible && pendingConfirmation == null &&
        !UIPanelButton.IsMenuPanelOpen && (UIManager.Instance == null || !UIManager.Instance.IsConfirmDialogOpen) &&
        button != null && button.gameObject.activeInHierarchy;

    bool CanHoldReadyAction(Button button) => ShowReadyHoldHint(button) && !HasInnerSelection() &&
        GamepadNavigationScope.IsUsable(button.gameObject);

    bool HandleReadyHold(Gamepad pad, bool playPressed)
    {

        if (!Application.isFocused || profile.Pressed(pad, profile.Cancel) ||
            profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Menu)))
        {
            ResetReadyHold();
            return false;
        }

        if (readyHoldButton == null)
        {
            Button pressedButton = playPressed ? scope.primaryButton : null;
            if (!CanHoldReadyAction(pressedButton))
                return false;

            readyHoldButton = pressedButton;
            readyHoldStartedAt = Time.unscaledTime;
        }

        if (!CanHoldReadyAction(readyHoldButton))
        {
            ResetReadyHold();
            return false;
        }

        if (readyHoldCompleted)
        {
            Button completedButton = readyHoldButton;
            ResetReadyHold();
            Invoke(completedButton);
            return true;
        }

        if (!pad[profile.MainAction].isPressed)
        {
            ResetReadyHold();
            return false;
        }

        float duration = Mathf.Max(0.1f, scope.readyActionHoldDuration);
        float progress = Mathf.Clamp01((Time.unscaledTime - readyHoldStartedAt) / duration);
        Image fill = scope.readyPlayHoldFill;
        if (fill != null)
            fill.fillAmount = progress;

        // Render the fully filled ring before invoking the action on the next frame.
        readyHoldCompleted = progress >= 1f;
        return true;
    }

    void ResetReadyHold()
    {
        readyHoldButton = null;
        readyHoldCompleted = false;
        if (scope == null)
            return;

        if (scope.readyPlayHoldFill != null)
            scope.readyPlayHoldFill.fillAmount = 0f;
    }
    private bool IsEquippedRelicFocus => scope.relicRewardPanel != null && scope.selected != null &&
        scope.selected.TryGetComponent<BattleRelicSlotTooltipHover>(out _);

    Button AvailableWestAction => scope.characterSetting != null && (focusedLobbyIcon != null || UsingGamepadPointer)
        ? null : scope.WestActionButton;

    private bool CanCancelCurrentScope => !scope.disableCancel && scope.mapScroll == null &&
        scope.eventShop == null && !scope.useWestForSkip &&
        (!scope.useWestForPrimary || scope.characterSetting != null || scope.cancelButton != null) &&
        (scope.eventRoom == null || (scope.cancelButton != null && GamepadNavigationScope.IsUsable(scope.cancelButton.gameObject)));

    bool HasInnerSelection() => (scope.placement != null && scope.placement.GamepadHasSelection) ||
        (scope.equipmentSelection != null && scope.equipmentSelection.GamepadHasSelection);

    void ChangeScope(GamepadNavigationScope nextScope, bool fadeOutgoingHints)
    {
        fadeHintChanges = fadeOutgoingHints;
        HideScopedEffectTooltips();
        HideLocalHints();
        focusedLobbyIcon = null;
        SetHover(null);
        setupHeldSince = -1f;
        scope = nextScope;
        if (scope != null && scope.readyPanel != null)
            scope.equipmentSelection?.EnableGamepadEffects();
        pendingConfirmation = null;
        if (scope != null && scope.directConfirmation)
            scope.selected = scope.cancelButton != null ? scope.cancelButton.gameObject : null;
        transitionFrame = Time.frameCount;
        lastDirection = Vector2Int.zero;
    }

    private bool CanUseBattleHudShortcuts => scope?.directConfirmation != true &&
        !LobbyTutorialController.IsDemoEndingOpen &&
        !BattleBossCinematicInputGate.IsBlocked && !UIPanelButton.IsMenuOrGuideOpen && UIManager.Instance?.IsConfirmDialogOpen != true &&
        UIManager.Instance?.IsOptionPanelOpen != true && UIManager.Instance?.IsRecordPanelOpen != true;

    private bool CanShowBattleHudTabHint =>
        BattleHudTabGroup.Current != null && BattleHudTabGroup.Current.isActiveAndEnabled &&
        pendingConfirmation == null && CanUseBattleHudShortcuts &&
        IsBattleHudScope(scope);

    // 배틀 HUD 패드 단축키
    // - L3(왼쪽 스틱 누르기): HUD 탭 전환 (배틀 → 가방 → 몬스터, Clickable이 꺼진 탭은 건너뜀)
    // - 가방과 몬스터 탭에서도 캐릭터 선택과 타임라인 이동을 공유합니다.
    private bool CanCycleParty =>
        scope != null && (scope.battle != null || scope.TryGetComponent<BattleBagPanelUI>(out _)) &&
        BattleHudTabGroup.Current != null && BattleHudTabGroup.Current.isActiveAndEnabled &&
        !BattleHudTabGroup.Current.Locked && cachedBattleNavigation != null && cachedBattleNavigation.CanCycleCharacters &&
        pendingConfirmation == null && CanUseBattleHudShortcuts && !IsInBattleMenu;

    private void RefreshPartyTriggerHints()
    {
        bool visible = UsingGamepad && !UsingGamepadPointer && !AreControlHintsSuppressed &&
            Gamepad.current != null && !OptionPanelUI.BlockGamepadNavigation && CanCycleParty;
        UpdatePartyHint(ref partyPreviousHint, true, visible);
        UpdatePartyHint(ref partyNextHint, false, visible);
    }

    private void UpdatePartyHint(ref TMP_Text hint, bool previous, bool visible)
    {
        if (visible && hint == null)
        {
            Transform anchor = cachedBattleNavigation.characters.PartyTriggerAnchor(previous);
            if (anchor == null) return;
            hint = new GameObject(previous ? "PartyPreviousHint" : "PartyNextHint",
                typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            hint.gameObject.layer = anchor.gameObject.layer;
            hint.raycastTarget = false;
            hint.alignment = TextAlignmentOptions.Center;
            hint.fontSize = 24f;
            RectTransform rect = hint.rectTransform;
            rect.SetParent(anchor, false);
            rect.anchorMin = rect.anchorMax = new Vector2(previous ? 0f : 1f, 1f);
            rect.sizeDelta = new Vector2(48f, 32f);
            rect.anchoredPosition = new Vector2(previous ? 20f : -20f, -16f);
        }
        var trigger = previous ? GamepadButton.LeftTrigger : GamepadButton.RightTrigger;
        SetHint(hint, visible, visible ? profile.Icon(trigger, Gamepad.current) : "", Gamepad.current, allowFade: false);
    }

    bool HandleBattleHudShortcuts(Gamepad pad, int triggerDirection)
    {
        BattleHudTabGroup hudTabs = BattleHudTabGroup.Current;
        if (pad == null || hudTabs == null || !hudTabs.isActiveAndEnabled) return false;
        if (pendingConfirmation != null || !CanUseBattleHudShortcuts) return false;
        bool battleHudScope = IsBattleHudScope(scope);
        if (!battleHudScope) return false;

        if (cachedBattleNavigation == null)
            cachedBattleNavigation = FindFirstObjectByType<GamepadBattleNavigation>();
        GamepadBattleNavigation battleNav = cachedBattleNavigation;
        bool targeting = battleNav != null && battleNav.Targeting;
        if (CanCycleParty && triggerDirection != 0)
        {
            HideGamepadPointer();
            if (battleNav.characters.SelectNextPartyCharacter(triggerDirection) && hudTabs.CurrentIndex != 0)
                hudTabs.Show(0);
            return true;
        }
        if (scope != null && scope.battle == null && battleNav != null &&
            !(UsingGamepadPointer && pad.rightStickButton.wasPressedThisFrame) &&
            battleNav.HandleOtherHudTabInput(pad))
        {
            HideGamepadPointer();
            if (hudTabs.CurrentIndex == 0) SetHover(null);
            return true;
        }

        // X 길게: 가방 / 몬스터 탭에서도 턴 종료 홀드 (배틀 탭에서는 GamepadBattleNavigation이 직접 처리)
        if (scope != null && scope.battle == null && battleNav != null && !targeting &&
            battleNav.HandleEndTurnHoldFromHudTab(pad[profile.MainAction]))
            return true;

        // 영역 전환 버튼으로 HUD 탭 순환
        if (profile.Pressed(pad, profile.RegionAction) && !targeting)
        {
            if (!hudTabs.ShowNextClickable()) return false;
            if (battleNav != null) battleNav.ExitConsumableSelection();
            lastDirection = Vector2Int.zero;
            SetHover(null);
            return true;
        }

        // 가방 탭에서는 X로 버리지 않습니다. (버리기는 버리기 버튼으로만)
        if (scope != null && scope.GetComponent<BattleBagPanelUI>() != null && profile.Pressed(pad, profile.MainAction))
            return true;

        return false;
    }

    // 배틀 HUD 범위: 배틀 탭(BattleHUDCanvas), 가방 탭(BagPanel), 몬스터 탭(MonsterContent)
    static bool IsBattleHudScope(GamepadNavigationScope target) =>
        target == null || target.battle != null || target.GetComponent<BattleBagPanelUI>() != null ||
        target.GetComponent<BattleHudMonsterTabContent>() != null;

    string BattleHudShortcutPromptText(Gamepad pad)
    {
        if (BattleHudTabGroup.Current == null) return string.Empty;
        return "   " + profile.Icon(profile.RegionAction, pad) + " " + PadLabel("탭 전환");
    }

    GamepadNavigationScope ResolveScope()
    {
        GamepadNavigationScope best = null;
        GamepadNavigationScope foreground = null;
        bool rewardActive = false;
        foreach (var candidate in GamepadNavigationScope.Active)
        {
            if (candidate == null || !candidate.isActiveAndEnabled) continue;
            // The reward panel owns input through its intro and exit, even while its buttons are disabled.
            if (!candidate.Visible && candidate.relicRewardPanel?.IsShowingReward != true) continue;
            if (candidate.requireTargets) { candidate.Collect(scopeTargets); if (scopeTargets.Count == 0) continue; }
            if (HasPriority(candidate, best)) best = candidate;
            if (candidate.rewardPanel != null || candidate.stageChoiceShortcuts ||
                candidate.relicRewardPanel != null || candidate.TryGetComponent<BattleRewardSkillPanelUI>(out _))
                rewardActive = true;
            if (!IsBattleHudScope(candidate) && candidate.mapScroll == null && HasPriority(candidate, foreground))
                foreground = candidate;
        }
        return rewardActive ? foreground : best;

        static bool HasPriority(GamepadNavigationScope a, GamepadNavigationScope b) =>
            b == null || a.InputPriority > b.InputPriority || (a.InputPriority == b.InputPriority && a.opened > b.opened);
    }
    private Vector2Int ReadDirectionStep(Vector2Int direction)
    {
        if (direction == Vector2Int.zero)
        {
            lastDirection = Vector2Int.zero;
            return Vector2Int.zero;
        }

        if (direction == lastDirection && Time.unscaledTime < repeatAt)
            return Vector2Int.zero;

        repeatAt = Time.unscaledTime + (direction != lastDirection ? profile.repeatDelay : profile.repeatInterval);
        lastDirection = direction;
        return direction;
    }

    private bool CanOpenBattleMenu => pendingConfirmation == null && scope?.directConfirmation != true &&
        battleMenuTargets != null && battleMenuTargets.Length > 0 &&
        !LobbyTutorialController.IsDemoEndingOpen &&
        !BattleBossCinematicInputGate.IsBlocked && !UIPanelButton.IsMenuOrGuideOpen && UIManager.Instance?.IsConfirmDialogOpen != true &&
        UIManager.Instance?.IsOptionPanelOpen != true && UIManager.Instance?.IsRecordPanelOpen != true;

    private bool HandleBattleMenu(Gamepad pad, float horizontal, bool triggerPressed)
    {
        if (!CanOpenBattleMenu)
        {
            if (!IsInBattleMenu) return false;
            SetBattleMenuFocus(-1);
            SetHover(null);
            return true;
        }

        if (!IsInBattleMenu)
        {
            if (!enableRightTriggerBattleMenu || !triggerPressed || !pad.rightTrigger.isPressed) return false;

            int first = FindFirstBattleMenuTarget();
            if (first < 0) return false;

            scope?.battle?.ExitConsumableSelection();
            scope?.battle?.ResetEndTurnHold();
            lastDirection = Vector2Int.zero;
            SetBattleMenuFocus(first);
            SetHover(battleMenuTargets[first].Button.gameObject);
            return true;
        }

        if (!pad.rightTrigger.isPressed || profile.Pressed(pad, profile.Cancel))
        {
            SetBattleMenuFocus(-1);
            lastDirection = Vector2Int.zero;
            SetHover(scope?.battle?.Targeting == true ? null : scope?.selected);
            return true;
        }

        if (!GamepadNavigationScope.IsUsable(battleMenuTargets[battleMenuIndex]?.Button?.gameObject))
        {
            int first = FindFirstBattleMenuTarget();
            SetBattleMenuFocus(first);
            if (first < 0)
            {
                SetHover(null);
                return true;
            }
        }

        int step = ReadDirectionStep(Quantize(new Vector2(horizontal, 0f), profile.deadzone)).x;
        if (step != 0)
        {
            for (int i = battleMenuIndex + step; i >= 0 && i < battleMenuTargets.Length; i += step)
            {
                if (!GamepadNavigationScope.IsUsable(battleMenuTargets[i]?.Button?.gameObject)) continue;
                SetBattleMenuFocus(i);
                break;
            }
        }

        GameObject selected = battleMenuTargets[battleMenuIndex]?.Button?.gameObject;
        if (profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Menu)) ||
            profile.Pressed(pad, profile.Confirm))
        {
            Button button = profile.Pressed(pad, profile.Confirm) ? battleMenuTargets[battleMenuIndex]?.Button : menuButton;
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
            {
                SetBattleMenuFocus(-1);
                lastDirection = Vector2Int.zero;
                SetHover(null);
                Invoke(button);
                return true;
            }
        }

        SetHover(selected);
        return true;
    }

    private int FindFirstBattleMenuTarget()
    {
        for (int i = 0; i < battleMenuTargets.Length; i++)
            if (GamepadNavigationScope.IsUsable(battleMenuTargets[i]?.Button?.gameObject))
                return i;

        return -1;
    }

    private const float SetupHoldDuration = 0.5f;
    private float setupHeldSince = -1f;
    private TMP_Text setupHoldHint;
    private Image setupHoldFill;
    // MenuRoot belongs to the whole battle scene, including rooms without a navigation scope.
    private bool RoomShortcutsAvailable => !IsInBattleMenu && pendingConfirmation == null &&
        scope?.battleSetting == null && scope?.explorationResult == null &&
        CanUseBattleHudShortcuts;

    private bool HandleRoomShortcuts(Gamepad pad)
    {
        var key = pad[profile.SetupAction];
        bool menuPressed = key.wasPressedThisFrame;
        bool canHold = RoomShortcutsAvailable && battleSettingButton != null &&
            GamepadNavigationScope.IsUsable(battleSettingButton.gameObject) && !BattleSettingPanelUI.IsAnyPanelOpen();
        if (canHold && menuPressed) setupHeldSince = Time.unscaledTime;
        if (canHold && setupHeldSince >= 0f)
        {
            bool held = Time.unscaledTime - setupHeldSince >= SetupHoldDuration;
            if (!held && key.isPressed) return false;
            menuPressed = !held;
        }
        else if (!menuPressed)
        {
            setupHeldSince = -1f;
            return false;
        }
        setupHeldSince = -1f;
        bool closingMenu = menuPressed && UIPanelButton.IsMenuPanelOpen &&
            pendingConfirmation == null && scope?.directConfirmation != true &&
            UIManager.Instance?.IsConfirmDialogOpen != true && UIManager.Instance?.IsOptionPanelOpen != true &&
            UIManager.Instance?.IsRecordPanelOpen != true && UIManager.Instance?.IsGuidePanelOpen != true;
        if (!closingMenu && !RoomShortcutsAvailable) return false;
        Button button = menuPressed ? menuButton : battleSettingButton;
        if (button == null || !GamepadNavigationScope.IsUsable(button.gameObject)) return false;
        if (!menuPressed && BattleSettingPanelUI.IsAnyPanelOpen()) return false;

        ResetReadyHold();
        HideGamepadPointer();
        SetHover(null);
        lastDirection = Vector2Int.zero;
        Invoke(button);
        return true;
    }

    private void RefreshRoomHints()
    {
        if (battleScene == null) return;
        Gamepad pad = UsingGamepad && profile != null && !OptionPanelUI.BlockGamepadNavigation &&
            RoomShortcutsAvailable ? Gamepad.current : null;
        bool showMenu = pad != null && menuButton != null && GamepadNavigationScope.IsUsable(menuButton.gameObject);
        SetHint(menuButtonHint, showMenu, showMenu
            ? profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Menu), pad) : "", pad, allowFade: false);
        RefreshBattleSettingHint(pad);
    }

    private void RefreshBattleSettingHint(Gamepad pad)
    {
        bool visible = pad != null && battleSettingButton != null && GamepadNavigationScope.IsUsable(battleSettingButton.gameObject);
        if (!visible) setupHeldSince = -1f;
        if (visible && setupHoldHint == null && endTurnHoldTemplate != null)
        {
            var root = Instantiate(endTurnHoldTemplate, battleSettingButton.transform, false);
            root.name = "SetupHoldHint";
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(0f, -22f);
            setupHoldHint = root.Find("HoldButtonIcon").GetComponent<TMP_Text>();
            setupHoldFill = root.Find("HoldRingTrack/HoldRingFill").GetComponent<Image>();
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }
        if (setupHoldHint == null) return;
        SetGroupedIconHint(setupHoldHint, profile.SetupAction, pad, visible);
        setupHoldFill.fillAmount = setupHeldSince < 0f ? 0f :
            Mathf.Clamp01((Time.unscaledTime - setupHeldSince) / SetupHoldDuration);
    }

    private void RefreshBattleMenuHint(Gamepad pad)
    {
        // RT 홀드 메뉴를 끈 상태에서는 같은 힌트를 RT HUD 탭 전환 아이콘으로 씁니다.
        bool visible = enableRightTriggerBattleMenu
            ? !UsingGamepadPointer && CanOpenBattleMenu && FindFirstBattleMenuTarget() >= 0
            : CanShowBattleHudTabHint;
        string battleMenuIcon = enableRightTriggerBattleMenu
            ? profile.Icon(GamepadButton.RightTrigger, pad)
            : profile.Icon(profile.RegionAction, pad);
        SetHint(battleMenuHint, visible, battleMenuIcon, pad, allowFade: false);
    }

    private void RefreshBattleMenuPrompt(Gamepad pad)
    {
        string movement = profile.LeftStickMovementIcon(pad) + " / " + profile.DpadHorizontalIcon(pad);
        SetHint(prompt, true, movement + " " + PadLabel("이동") + "   " + profile.Icon(profile.Confirm, pad) + " " + PadLabel("열기") + "   " +
            profile.Icon(profile.Cancel, pad) + " " + PadLabel("나가기"), pad, allowFade: false);
    }

    private void SetBattleMenuFocus(int index)
    {
        if (index == battleMenuIndex) return;
        if (IsInBattleMenu) SetBattleMenuVisual(battleMenuTargets[battleMenuIndex], false);
        battleMenuIndex = index;
        if (IsInBattleMenu) SetBattleMenuVisual(battleMenuTargets[battleMenuIndex], true);
    }

    private static void SetBattleMenuVisual(BattleMenuTarget target, bool visible)
    {
        if (target.Back != null) target.Back.SetActive(visible);
        if (target.Select != null) target.Select.SetActive(visible);
    }

    public static Vector2Int Quantize(Vector2 value, float deadzone)
    {
        if (value.sqrMagnitude < deadzone * deadzone) return Vector2Int.zero;
        return Mathf.Abs(value.x) > Mathf.Abs(value.y) ? new Vector2Int(value.x > 0 ? 1 : -1, 0) : new Vector2Int(0, value.y > 0 ? 1 : -1);
    }
    static bool CanOpenLobbyIcon(Button icon)
    {
        if (icon == null || !GamepadNavigationScope.IsUsable(icon.gameObject)) return false;
        var shortcuts = icon.GetComponentInParent<LobbyPositionPanelShortcutUI>();
        return shortcuts != null && shortcuts.CanOpenShortcut(icon);
    }

    static bool IsLockedLobbyIcon(Button icon)
    {
        if (icon == null || !GamepadNavigationScope.IsUsable(icon.gameObject)) return false;
        var shortcuts = icon.GetComponentInParent<LobbyPositionPanelShortcutUI>();
        return shortcuts != null && shortcuts.IsLockedShortcut(icon);
    }

    static Button LobbyResumeIcon(GamepadNavigationScope bar)
    {
        var shortcuts = bar.GetComponentInChildren<LobbyPositionPanelShortcutUI>(true);
        if (shortcuts != null && CanOpenLobbyIcon(shortcuts.LastOpenedIcon))
            return shortcuts.LastOpenedIcon;
        return System.Array.Find(bar.tabs, CanOpenLobbyIcon);
    }

    void PressLobbyTab(int delta)
    {
        GamepadNavigationScope bar = scope.lobbyIconBar;
        Button arrow = delta < 0 ? bar.previousTabButton : bar.nextTabButton;
        if (arrow != null && GamepadNavigationScope.IsUsable(arrow.gameObject))
            Invoke(arrow);
        else
            FocusNextLobbyIcon(delta);
    }

    public void FocusNextLobbyIcon(int delta)
    {
        if (!UsingGamepad || !CanSwitchLobbyPanels || (delta != -1 && delta != 1))
            return;

        GamepadNavigationScope bar = scope.lobbyIconBar;
        var icons = bar.tabs;
        if (icons.Length == 0) return;

        Button current = openingLobbyPanelIcon != null ? openingLobbyPanelIcon :
            IsLobbyHome ? (IsLockedLobbyIcon(lastLockedLobbyIcon) ? lastLockedLobbyIcon : LobbyResumeIcon(bar)) :
            focusedLobbyIcon != null ? focusedLobbyIcon : scope.lobbyPanelIcon;
        int index = current != null
            ? System.Array.IndexOf(icons, current)
            : System.Array.FindIndex(icons, icon => icon != null && icon.gameObject == bar.selected);
        if (index < 0 && delta < 0) index = 0;
        for (int i = 0; i < icons.Length; i++)
        {
            index = (index + delta + icons.Length) % icons.Length;
            Button icon = icons[index];
            if (!CanOpenLobbyIcon(icon))
            {
                // A locked icon pressed from the lobby plays Elric's hint, like a mouse click does.
                // Switching between open panels still skips locked features.
                if (!IsLobbyHome || !IsLockedLobbyIcon(icon)) continue;
                lastLockedLobbyIcon = icon;
                Invoke(icon);
                return;
            }

            if (bar.tabsSelectImmediately)
            {
                OpenLobbyIcon(icon);
                return;
            }

            focusedLobbyIcon = icon;
            SetHover(icon.gameObject);
            if (hovered == icon.gameObject && eventSystem.currentSelectedGameObject != icon.gameObject)
                eventSystem.SetSelectedGameObject(icon.gameObject);
            return;
        }
    }

    void OpenLobbyIcon(Button icon)
    {
        if (!CanOpenLobbyIcon(icon)) return;
        lastLockedLobbyIcon = null;
        if (openingLobbyPanelIcon != null || scope.lobbyPanelIcon != icon)
        {
            openingLobbyPanelIcon = icon;
            lobbyPanelPromptHoldUntil = Time.unscaledTime + LobbyPanelPromptHoldTimeout;
        }

        scope.lobbyIconBar.selected = icon.gameObject;
        Invoke(icon);
    }

    public void FocusNextReadyCharacter(int delta)
    {
        if (!UsingGamepad || scope == null || scope.readyPanel == null || !scope.Visible ||
            (scope.placement != null && scope.placement.GamepadHasSelection))
            return;

        bool choosingEquipmentTarget = IsChoosingReadyEquipmentTarget();
        if (!choosingEquipmentTarget)
            scope.regionIndex = GamepadNavigationScope.ReadyCharacterRegion;
        scope.Collect(targets);
        var characterTargets = targets
            .Where(target => choosingEquipmentTarget
                ? target.GetComponentInParent<CharBtn>() != null
                : target.TryGetComponent<CharBtn>(out _))
            .GroupBy(target => target.GetComponentInParent<CharBtn>())
            .ToList();
        if (characterTargets.Count == 0)
            return;

        var focusedCharacter = scope.selected != null ? scope.selected.GetComponentInParent<CharBtn>() : null;
        int index = characterTargets.FindIndex(group => group.Key == focusedCharacter);
        int next = index < 0
            ? (delta < 0 ? characterTargets.Count - 1 : 0)
            : (index + delta + characterTargets.Count) % characterTargets.Count;
        FocusErosionTarget(characterTargets[next].First());
    }
    void ChangeRegion(int delta)
    {
        if (HasInnerSelection())
        {
            if (!scope.cancelInnerOnTab) return;
            scope.CancelInner();
        }
        if (scope.tabs != null && scope.tabs.Length > 0)
        {
            if (!scope.tabsSelectImmediately)
            {
                int focusedIndex = System.Array.FindIndex(scope.tabs, tab => tab != null && tab.gameObject == scope.selected);
                if (focusedIndex >= 0) scope.tabIndex = focusedIndex;
            }
            var options = scope.GetComponent<OptionPanelUI>();
            if (options != null)
            {
                int activeIndex = System.Array.IndexOf(scope.tabs, options.GamepadActiveTab);
                if (activeIndex >= 0) scope.tabIndex = activeIndex;
            }
            var record = scope.GetComponent<RecordPanelUI>();
            var tabButton = delta < 0 ? scope.previousTabButton : scope.nextTabButton;
            if (tabButton != null && (record != null || options != null))
            {
                Invoke(tabButton);
                if (record != null)
                {
                    FocusRecordTabContent(record);
                }
                else
                {
                    FocusOptionTabContent(options);
                }
                return;
            }
            if (record != null)
            {
                int activeIndex = System.Array.IndexOf(scope.tabs, record.GamepadActiveTab);
                if (activeIndex >= 0) scope.tabIndex = activeIndex;
            }
            for (int i = 0; i < scope.tabs.Length; i++)
            {
                scope.tabIndex = (scope.tabIndex + delta + scope.tabs.Length) % scope.tabs.Length;
                var tab = scope.tabs[scope.tabIndex];
                if (tab == null || !GamepadNavigationScope.IsUsable(tab.gameObject)) continue;
                if (scope.tabsSelectImmediately) Invoke(tab);
                scope.selected = tab.gameObject;
                if (scope.tabsSelectImmediately)
                {
                    if (record != null) FocusRecordTabContent(record);
                    else if (options != null) FocusOptionTabContent(options);
                }
                SetHover(scope.selected);
                return;
            }
        }
        else if (scope.regions != null && scope.regions.Length > 1)
        {
            for (int i = 0; i < scope.regions.Length; i++)
            {
                scope.regionIndex = (scope.regionIndex + delta + scope.regions.Length) % scope.regions.Length;
                scope.Collect(scopeTargets);
                if (scopeTargets.Count > 0) break;
            }
            scope.selected = null;
        }
    }
    void FocusOptionTabContent(OptionPanelUI options)
    {
        Canvas.ForceUpdateCanvases();
        scope.Collect(targets);
        scope.selected = FindFirstOptionControl(options) ?? options.GamepadActiveTab?.gameObject;
        if (scope.selected != null) Reveal(scope.selected);
    }

    GameObject FindFirstOptionControl(OptionPanelUI options)
    {
        GameObject content = options.GamepadActiveContent;
        if (content == null) return null;

        GameObject first = null;
        Vector2 firstPosition = new(float.PositiveInfinity, float.NegativeInfinity);
        foreach (GameObject target in targets)
        {
            if (!IsOptionContentControl(target, content))
                continue;

            Vector2 position = Position(target);
            if (position.y > firstPosition.y + 1f ||
                (Mathf.Abs(position.y - firstPosition.y) <= 1f && position.x < firstPosition.x))
            {
                first = target;
                firstPosition = position;
            }
        }
        return first;
    }


    static bool IsOptionContentControl(GameObject target, GameObject content)
    {
        if (target == null || content == null || target == content ||
            !target.transform.IsChildOf(content.transform) || target.GetComponent<Scrollbar>() != null)
            return false;

        // Brightness ticks are mouse targets. The slider represents the entire row on a pad.
        var brightness = target.GetComponentInParent<ChangeBrightness>();
        return brightness == null || brightness.gameObject == target;
    }

    GameObject FindAdjacentOptionControl(OptionPanelUI options, GameObject current, Vector2Int direction)
    {
        GameObject content = options.GamepadActiveContent;
        if (!IsOptionContentControl(current, content))
            return direction.y < 0 ? FindFirstOptionControl(options) : null;

        bool vertical = direction.y != 0;
        Vector2 origin = Position(current);
        if (vertical) origin.y = OptionRowY(current);

        GameObject next = null;
        float closestRow = float.PositiveInfinity;
        float best = float.PositiveInfinity;
        foreach (GameObject target in targets)
        {
            if (target == current || !IsOptionContentControl(target, content))
                continue;

            Vector2 position = Position(target);
            if (vertical) position.y = OptionRowY(target);
            Vector2 offset = position - origin;
            float forward = Vector2.Dot(offset, direction);
            if (forward < 1f) continue;

            if (vertical)
            {
                float side = Mathf.Abs(offset.x);
                if (forward < closestRow - 1f || (Mathf.Abs(forward - closestRow) <= 1f && side < best))
                {
                    closestRow = forward;
                    best = side;
                    next = target;
                }
            }
            else
            {
                float score = forward + Mathf.Abs(offset.y) * 3f;
                if (score < best)
                {
                    best = score;
                    next = target;
                }
            }
        }

        return next;
    }

    static float OptionRowY(GameObject target)
    {
        TMP_Dropdown dropdown = target.GetComponentInParent<TMP_Dropdown>();
        if (dropdown != null && dropdown.IsExpanded)
            return Position(target).y;

        var row = target.GetComponentInParent<OptionHoverItem>();
        return Position(row != null ? row.gameObject : target).y;
    }

    void FocusRecordTabContent(RecordPanelUI record, bool enterIconGrid = true)
    {
        var category = RecordCategoryFocus(record);
        if (category != null)
        {
            scope.selected = category;
            Reveal(scope.selected);
            return;
        }

        if (enterIconGrid && record.GamepadStartsInIconGrid && TryFocusFirstRecordIcon(record)) return;

        scope.selected = record.GamepadActiveTab != null ? record.GamepadActiveTab.gameObject : null;
    }

    bool TryFocusFirstRecordIcon(RecordPanelUI record)
    {
        var firstIcon = record.GetFirstGamepadIcon();
        if (firstIcon == null) return false;

        scope.selected = firstIcon;
        record.SelectGamepadIcon(firstIcon);
        Reveal(firstIcon);
        return true;
    }

    static bool IsRecordIcon(GameObject target) => target != null && target.TryGetComponent<RecordIconSlotUI>(out _);

    static GameObject RecordCategoryFocus(RecordPanelUI record)
    {
        var category = record.GamepadSelectedCategory;
        return category != null && GamepadNavigationScope.IsUsable(category.gameObject) ? category.gameObject : null;
    }

    bool IsChoosingReadyEquipmentTarget() => scope.readyPanel != null &&
        scope.equipmentSelection != null && scope.equipmentSelection.GamepadHasSelection;

    void Move(Vector2Int direction)
    {
        if (targets.Count == 0 || scope == scope.lobbyIconBar) return;
        var record = scope.GetComponent<RecordPanelUI>();
        bool inRecordIcons = record != null && IsRecordIcon(scope.selected);
        if (record != null && !inRecordIcons && MoveRecordCategory(record, direction)) return;
        if (MoveErosionCell(direction)) return;
        var settingOptions = scope.GetComponent<OptionPanelUI>();
        if (direction.x != 0 && settingOptions != null && settingOptions.IsGamepadControlTab)
            return;
        if (settingOptions != null && direction.x != 0 &&
            settingOptions.GamepadAdjustRow(scope.selected, direction.x, ActivateOptionArrow)) return;
        var slider = scope.selected != null ? scope.selected.GetComponent<Slider>() : null;
        if (slider != null && direction.x != 0)
        { slider.value += direction.x * (slider.wholeNumbers ? 1f : (slider.maxValue - slider.minValue) / 20f); return; }
        GameObject next = null;

        if (scope.relicRewardPanel != null)
        {
            next = scope.relicRewardPanel.GetAdjacentGamepadTarget(scope.selected, direction, targets);
        }
        else if (scope.battle != null && scope.regionIndex == 0 && !scope.battle.Targeting)
        {
            next = scope.battle.GetActiveNeighbor(direction, targets);
        }
        else if (scope.placementRoot != null && scope.selected != null &&
            scope.selected.TryGetComponent(out SpawnGridCell cell) &&
            scope.placementRoot.TryGetComponent(out SpawnGridUIWarpController grid))
        {
            SpawnGridCell adjacent = grid.GetAdjacentCell(cell, direction);
            if (adjacent != null && targets.Contains(adjacent.gameObject))
                next = adjacent.gameObject;
        }
        else if (scope.characterSetting != null && scope.regionIndex == 1 && direction.x != 0 &&
            scope.characterSetting.GetAdjacentGamepadRune(targets, scope.selected, direction.x) is GameObject rune)
        {
            next = rune;
        }
        else if (scope.switchRegionsWithLeftStick && direction.x != 0 &&
            scope.selected != null && scope.selected.TryGetComponent<CultureTankInventorySlotClickRelay>(out _))
        {
            int index = targets.IndexOf(scope.selected);
            next = targets[(index + direction.x + targets.Count) % targets.Count];
        }
        else if (inRecordIcons && direction.x != 0)
        {
            next = record.GetAdjacentGamepadIcon(scope.selected.GetComponent<RecordIconSlotUI>(), direction.x);
        }
        else if (settingOptions != null)
        {
            next = FindAdjacentOptionControl(settingOptions, scope.selected, direction);
        }
        else if (scope.horizontalList || scope.verticalList)
        {
            int delta = scope.horizontalList ? direction.x : -direction.y;
            if (delta == 0) return;
            targets.Sort((a,b) => scope.horizontalList ? Position(a).x.CompareTo(Position(b).x) : Position(b).y.CompareTo(Position(a).y));
            int index = Mathf.Max(0, targets.IndexOf(scope.selected));
            next = targets[Mathf.Clamp(index + delta, 0, targets.Count - 1)];
        }
        else if (scope.readyPanel != null && !IsChoosingReadyEquipmentTarget() && direction.y != 0 && scope.selected != null &&
            scope.GetReadyRowIndex(scope.selected.transform) >= 0)
        {
            // Ready 패널: 위아래는 Relic → Compound → CharacterSelect → Bag 순서로 한 줄씩 이동합니다.
            next = FindReadyRowTarget(direction.y);
        }
        else
        {
            Vector2 origin = Position(scope.selected);
            bool canMoveAcrossReadyCharacters = direction.x != 0 && scope.readyPanel != null;
            // 장비를 집은 상태(장착 대상 고르기)에서만 CharBtn 안에서 위아래 이동을 제한합니다.
            CharBtn readyCharacter = scope.readyPanel != null && IsChoosingReadyEquipmentTarget() && !canMoveAcrossReadyCharacters && scope.selected != null
                ? scope.selected.GetComponentInParent<CharBtn>() : null;
            ScrollRect compoundScroll = direction.x != 0 && scope.readyPanel != null &&
                scope.regionIndex == GamepadNavigationScope.ReadyCompoundRegion &&
                scope.selected != null && scope.selected.TryGetComponent<BattleBagItemSlotUI>(out _)
                ? scope.selected.GetComponentInParent<ScrollRect>() : null;
            RectTransform compoundContent = compoundScroll != null && compoundScroll.horizontal &&
                compoundScroll.transform.IsChildOf(scope.CurrentRoot) ? compoundScroll.content : null;
            // Ready 패널: 좌우 이동은 같은 줄 안에서만 합니다.
            int readyRow = scope.readyPanel != null && !IsChoosingReadyEquipmentTarget() && scope.selected != null
                ? scope.GetReadyRowIndex(scope.selected.transform) : -1;
            float best = float.PositiveInfinity;
            foreach (var target in targets)
            {
                if (target == scope.selected || (record != null && IsRecordIcon(target) != inRecordIcons)) continue;
                if (readyCharacter != null && !target.transform.IsChildOf(readyCharacter.transform)) continue;
                if (compoundContent != null && (!target.transform.IsChildOf(compoundContent) ||
                    !target.TryGetComponent<BattleBagItemSlotUI>(out _))) continue;
                if (readyRow >= 0 && scope.GetReadyRowIndex(target.transform) != readyRow) continue;
                Vector2 offset = Position(target) - origin;
                if (scope.switchRegionsWithLeftStick && scope.characterSetting == null && direction.x != 0 &&
                    !IsSamePanelRow(scope.selected, target, offset.y)) continue;
                float forward = Vector2.Dot(offset, direction);
                if (forward < 1f) continue;
                float side = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                float score = forward + side * 3f;
                if (score < best) { best = score; next = target; }
            }
        }
        if (next == null || next == scope.selected) return;
        if (record != null && next.TryGetComponent(out Button category) && record.GamepadCategories.Contains(category))
            next = RecordCategoryFocus(record) ?? next;
        scope.selected = next; scope.SyncReadyRegionToSelection(); SetHover(next); Reveal(next, direction.y);
        if (record != null) record.SelectGamepadIcon(next);
        if (scope.selectOnMove) Activate(next);
    }
    // Ready 패널: 바로 위/아래 줄(Relic → Compound → CharacterSelect → Bag)에서 가로 위치가 가장 가까운 칸을 찾습니다.
    // 그 줄에 갈 칸이 없으면 다음 줄로 건너뛰고, 더 갈 줄이 없으면 null을 돌려줍니다.
    GameObject FindReadyRowTarget(int verticalDirection)
    {
        int row = scope.GetReadyRowIndex(scope.selected.transform);
        if (row < 0)
            return null;

        Vector2 origin = Position(scope.selected);
        int step = verticalDirection > 0 ? -1 : 1;
        for (int r = row + step; r >= 0 && r < scope.ReadyRowCount; r += step)
        {
            GameObject rowBest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (var target in targets)
            {
                if (target == scope.selected || scope.GetReadyRowIndex(target.transform) != r)
                    continue;

                float distance = Mathf.Abs(Position(target).x - origin.x);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    rowBest = target;
                }
            }

            if (rowBest != null)
                return rowBest;
        }

        return null;
    }

    void FocusErosionRegion(int region) => FocusSecondaryRegion(region, skipEmpty: true);

    static bool IsSamePanelRow(GameObject current, GameObject target, float verticalOffset)
    {
        if (current == null)
            return false;
        var recipe = current.GetComponentInParent<CompoundRecipeSlotUI>();
        return recipe != null
            ? target.GetComponentInParent<CompoundRecipeSlotUI>() == recipe
            : Mathf.Abs(verticalOffset) < 1f;
    }

    bool TryFocusPanelRegion(int region)
    {
        int previousRegion = scope.regionIndex;
        scope.regionIndex = region;
        scope.Collect(scopeTargets);
        scope.regionIndex = previousRegion;
        if (scopeTargets.Count == 0)
            return false;

        FocusSecondaryRegion(region);
        return true;
    }

    void FocusSecondaryRegion(int region, bool skipEmpty = false)
    {
        if (region == 1)
            scope.returnSelection = scope.selected;

        scope.regionIndex = region;
        scope.Collect(targets);
        if (skipEmpty && region == 1 && targets.Count == 0)
        {
            scope.regionIndex = 0;
            scope.Collect(targets);
        }

        GameObject next = targets.Count > 0 ? targets[0] : null;
        if (scope.regionIndex == 0 && targets.Contains(scope.returnSelection))
            next = scope.returnSelection;
        FocusErosionTarget(next);
    }

    void FocusErosionTarget(GameObject target)
    {
        scope.selected = target;
        SetHover(target);
        if (target != null) Reveal(target);
    }

    bool MoveErosionCell(Vector2Int direction)
    {
        if (scope.erosionCatalog != null && scope.regionIndex == 1)
        {
            if (direction.y != 0)
            {
                int index = targets.IndexOf(scope.selected);
                int nextIndex = Mathf.Clamp(index - direction.y, 0, targets.Count - 1);
                if (nextIndex != index) FocusErosionTarget(targets[nextIndex]);
                else Reveal(targets[nextIndex]);
            }
            return true;
        }

        var current = scope.selected != null ? scope.selected.GetComponent<ErosionDifficultyLevelItemUI>() : null;
        if (current == null || !TryErosionCell(current, out Vector2Int origin)) return false;
        var next = FindErosionTarget(targets, origin, direction);
        // At an outer edge retain the current cell, never fall through to unrelated UI.
        if (next != null)
        {
            scope.selected = next; SetHover(next); Reveal(next);
        }
        return true;
    }

    static bool TryErosionCell(ErosionDifficultyLevelItemUI item, out Vector2Int cell)
    {
        if (item != null && item.CatalogPosition is Vector2Int position)
        {
            cell = position;
            return true;
        }

        cell = default;
        var data = item != null ? item.DifficultyData : null;
        if (data == null || string.IsNullOrEmpty(data.SlotName)) return false;
        int separator = data.SlotName.LastIndexOf('_');
        if (separator < 0 || !int.TryParse(data.SlotName.Substring(separator + 1), out int column)) return false;
        cell = new Vector2Int(column, -data.Tier);
        return true;
    }

    public static GameObject FindErosionTarget(List<GameObject> candidates, Vector2Int origin, Vector2Int direction)
    {
        GameObject aligned = null, adjacent = null;
        int alignedDistance = int.MaxValue, adjacentForward = int.MaxValue, adjacentSide = int.MaxValue;
        int adjacentTie = int.MaxValue;
        foreach (var target in candidates)
        {
            if (!GamepadNavigationScope.IsUsable(target)) continue;
            var item = target.GetComponent<ErosionDifficultyLevelItemUI>();
            if (!TryErosionCell(item, out Vector2Int cell)) continue;
            Vector2Int offset = cell - origin;
            int forward = offset.x * direction.x + offset.y * direction.y;
            if (forward <= 0) continue;
            int side = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
            if (side == 0 && forward < alignedDistance) { aligned = target; alignedDistance = forward; }
            // If the axis ends in X cells, use the nearest valid neighbour on that row/column.
            // Equal-distance vertical neighbours prefer right; horizontal neighbours prefer up.
            int tie = direction.y != 0 ? -offset.x : -offset.y;
            if (forward < adjacentForward || forward == adjacentForward &&
                (side < adjacentSide || side == adjacentSide && tie < adjacentTie))
            { adjacent = target; adjacentForward = forward; adjacentSide = side; adjacentTie = tie; }
        }
        return aligned != null ? aligned : adjacent;
    }

    bool MoveRecordCategory(RecordPanelUI record, Vector2Int direction)
    {
        if (record.GamepadCategories.Count == 0) return false;
        var categories = record.GamepadCategories;
        int current = -1;
        for (int i = 0; i < categories.Count; i++)
            if (categories[i] != null && categories[i].gameObject == scope.selected) current = i;
        bool onTab = System.Array.Exists(scope.tabs, tab => tab != null && tab.gameObject == scope.selected);
        GameObject next = null;
        bool selectCategory = false;
        if (current < 0 && ((onTab && direction.y < 0) || (!onTab && direction.x < 0)))
        {
            if (!onTab)
                foreach (var target in targets)
                {
                    if (target == scope.selected || record.GamepadCategoryContent == null ||
                        !target.transform.IsChildOf(record.GamepadCategoryContent) || target.GetComponent<Scrollbar>() != null ||
                        IsRecordIcon(target)) continue;
                    bool category = false;
                    foreach (var button in categories) if (button != null && button.gameObject == target) { category = true; break; }
                    if (!category && Position(target).x < Position(scope.selected).x - 1f) return false;
                }
            next = RecordCategoryFocus(record);
            if (next == null)
                foreach (var button in categories)
                    if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
                    {
                        next = button.gameObject;
                        break;
                    }
            selectCategory = next != null;
        }
        else if (current >= 0 && direction.y != 0)
        {
            int delta = direction.y < 0 ? 1 : -1;
            for (int i = current + delta; i >= 0 && i < categories.Count; i += delta)
                if (categories[i] != null && GamepadNavigationScope.IsUsable(categories[i].gameObject))
                { next = categories[i].gameObject; selectCategory = true; break; }
        }
        else if (current >= 0 && direction.x > 0)
        {
            float best = float.PositiveInfinity;
            foreach (var target in targets)
            {
                if (record.GamepadCategoryContent == null || !target.transform.IsChildOf(record.GamepadCategoryContent) ||
                    target.GetComponent<Scrollbar>() != null || IsRecordIcon(target)) continue;
                bool category = false;
                foreach (var button in categories) if (button != null && button.gameObject == target) { category = true; break; }
                if (category) continue;
                float distance = (Position(target) - Position(scope.selected)).sqrMagnitude;
                if (distance < best) { best = distance; next = target; }
            }
        }
        else return current >= 0;
        if (next != null)
        {
            scope.selected = next;
            SetHover(next);
            Reveal(next);
            if (selectCategory && next != RecordCategoryFocus(record)) Activate(next);
        }
        return true;
    }
    static Camera CameraFor(GameObject target)
    {
        var canvas = target != null ? target.GetComponentInParent<Canvas>() : null;
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }
    static Vector2 Position(GameObject target)
    {
        if (target == null) return Vector2.zero;
        var rect = target.transform as RectTransform;
        return RectTransformUtility.WorldToScreenPoint(CameraFor(target), rect != null ? rect.TransformPoint(rect.rect.center) : target.transform.position);
    }
    bool TryGetOptionScrollEdge(ScrollRect scroll, GameObject target, out float normalizedPosition)
    {
        normalizedPosition = 1f;
        if (!scroll.vertical || !target.transform.IsChildOf(scroll.content))
            return false;

        var options = scroll.GetComponentInParent<OptionPanelUI>();
        if (options == null || !options.IsGamepadControlScroll(scroll))
            return false;

        float targetY = OptionRowY(target);
        bool hasRowAbove = false;
        bool hasRowBelow = false;
        foreach (var candidate in targets)
        {
            if (candidate == target || !candidate.transform.IsChildOf(scroll.content) ||
                candidate.GetComponent<Scrollbar>() != null)
                continue;

            float rowY = OptionRowY(candidate);
            hasRowAbove |= rowY > targetY + 1f;
            hasRowBelow |= rowY < targetY - 1f;
            if (hasRowAbove && hasRowBelow) return false;
        }

        normalizedPosition = hasRowAbove ? 0f : 1f;
        return true;
    }

    bool TryRevealErosionSlot(ScrollRect scroll, RectTransform target)
    {
        if (scope == null || scope.erosionCatalog == null || scope.regionIndex != 1 ||
            !scroll.vertical || scroll.content != scope.CurrentRoot || targets.Count == 0)
            return false;

        scroll.StopMovement();
        if (target.gameObject == targets[0])
        {
            scroll.verticalNormalizedPosition = 1f;
            return true;
        }

        if (target.gameObject == targets[targets.Count - 1])
        {
            scroll.verticalNormalizedPosition = 0f;
            return true;
        }

        RectTransform viewport = scroll.viewport;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, target);
        // The focus marker can extend past the slot and is still hidden when focus first moves.
        if (target.TryGetComponent(out GamepadFocusIndicator focus) && focus.IndicatorRect is RectTransform indicator)
        {
            Rect rect = indicator.rect;
            bounds.Encapsulate(viewport.InverseTransformPoint(indicator.TransformPoint(rect.min)));
            bounds.Encapsulate(viewport.InverseTransformPoint(indicator.TransformPoint(new Vector2(rect.xMin, rect.yMax))));
            bounds.Encapsulate(viewport.InverseTransformPoint(indicator.TransformPoint(new Vector2(rect.xMax, rect.yMin))));
            bounds.Encapsulate(viewport.InverseTransformPoint(indicator.TransformPoint(rect.max)));
        }

        Rect view = viewport.rect;
        float padding = Mathf.Clamp((view.height - bounds.size.y) * 0.5f, 0f, 8f);
        float shift = bounds.min.y < view.yMin + padding ? view.yMin + padding - bounds.min.y :
                      bounds.max.y > view.yMax - padding ? view.yMax - padding - bounds.max.y : 0f;
        float contentHeight = viewport.InverseTransformVector(
            scroll.content.TransformVector(Vector3.up * scroll.content.rect.height)).y;
        float scrollableHeight = contentHeight - view.height;
        if (scrollableHeight > 0f && !Mathf.Approximately(shift, 0f))
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - shift / scrollableHeight);

        return true;
    }

    void Reveal(GameObject target, int verticalDirection = 0)
    {
        var scroll = target.GetComponentInParent<ScrollRect>();
        var rect = target.transform as RectTransform;
        if (scroll == null || scroll.content == null || scroll.viewport == null || rect == null) return;
        var record = scroll.GetComponentInParent<RecordPanelUI>();
        if (record != null && !rect.IsChildOf(scroll.content)) return;
        Canvas.ForceUpdateCanvases();
        if (scope.switchRegionsWithLeftStick && scope.characterSetting == null && scroll.vertical && rect.IsChildOf(scroll.content))
        {
            RevealPanelListItem(scroll, rect, verticalDirection);
            return;
        }
        if (TryRevealErosionSlot(scroll, rect)) return;
        if (scope.readyPanel != null && scope.regionIndex == GamepadNavigationScope.ReadyCompoundRegion &&
            scroll.horizontal && scroll.transform.IsChildOf(scope.CurrentRoot) && rect.IsChildOf(scroll.content))
        {
            RevealReadyCompoundSlot(scroll, rect);
            return;
        }
        if ((record != null && record.TryGetGamepadScrollEdge(scroll, rect, out float normalizedPosition)) ||
            TryGetOptionScrollEdge(scroll, target, out normalizedPosition))
        {
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = normalizedPosition;
            return;
        }

        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rect);
        var view = scroll.viewport.rect;
        Vector2 shift = Vector2.zero;
        if (scroll.vertical) shift.y = bounds.min.y < view.yMin ? view.yMin - bounds.min.y : bounds.max.y > view.yMax ? view.yMax - bounds.max.y : 0;
        if (scroll.horizontal) shift.x = bounds.min.x < view.xMin ? view.xMin - bounds.min.x : bounds.max.x > view.xMax ? view.xMax - bounds.max.x : 0;
        scroll.StopMovement(); scroll.content.anchoredPosition += shift;
    }

    void RevealReadyCompoundSlot(ScrollRect scroll, RectTransform item)
    {
        RectTransform viewport = scroll.viewport;
        float contentWidth = viewport.InverseTransformVector(
            scroll.content.TransformVector(Vector3.right * scroll.content.rect.width)).x;
        float scrollableWidth = contentWidth - viewport.rect.width;
        if (scrollableWidth <= 0f)
            return;

        float focusX = viewport.InverseTransformPoint(item.TransformPoint(item.rect.center)).x;
        bool hasSlotToLeft = false;
        bool hasSlotToRight = false;
        foreach (var target in targets)
        {
            if (!target.transform.IsChildOf(scroll.content) ||
                !target.TryGetComponent<BattleBagItemSlotUI>(out _) ||
                target.transform is not RectTransform other)
                continue;

            float x = viewport.InverseTransformPoint(other.TransformPoint(other.rect.center)).x;
            hasSlotToLeft |= x < focusX;
            hasSlotToRight |= x > focusX;
        }

        scroll.StopMovement();
        if (!hasSlotToLeft || !hasSlotToRight)
        {
            scroll.horizontalNormalizedPosition = !hasSlotToLeft ? 0f : 1f;
            return;
        }

        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, item);
        float shift = bounds.min.x < viewport.rect.xMin ? viewport.rect.xMin - bounds.min.x :
            bounds.max.x > viewport.rect.xMax ? viewport.rect.xMax - bounds.max.x : 0f;
        scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition - shift / scrollableWidth);
    }

    static void RevealPanelListItem(ScrollRect scroll, RectTransform item, int verticalDirection)
    {
        var view = scroll.viewport.rect;
        var content = scroll.content;
        float contentHeight = scroll.viewport.InverseTransformVector(
            content.TransformVector(Vector3.up * content.rect.height)).y;
        float range = contentHeight - view.height;
        if (range <= 0f)
            return;

        var recipe = item.GetComponentInParent<CompoundRecipeSlotUI>();
        bool isReference = recipe != null && recipe.transform.IsChildOf(content);
        var visibleItem = isReference ? (RectTransform)recipe.transform : item;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, visibleItem);
        float topMargin = isReference ? 0f : 16f;
        float bottomMargin = isReference ? (verticalDirection < 0 ? 30f : 0f) : 16f;
        float above = view.yMax - topMargin - bounds.max.y;
        float below = view.yMin + bottomMargin - bounds.min.y;
        float shift = isReference && verticalDirection < 0 && below > 0f ? below
            : above < 0f ? above : Mathf.Max(0f, below);
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - shift / range);
    }
    private bool HideHintsDuringSceneTransition()
    {
        if (!AreControlHintsSuppressed) return false;

        suspendedForSceneTransition = true;
        HideGamepadPointer();
        deferHoverUntilLateUpdate = false;
        deferredHover = null;
        SetHover(null);
        HideOverlay();
        return true;
    }

    // A lobby tab can activate after Update resolved input. Prepare its labels before the
    // first render. The openingLobbyPanelIcon gate in Update still waits for Visible.
    void PreviewOpeningLobbyHints()
    {
        if (openingLobbyPanelIcon == null || !UsingGamepad || UsingGamepadPointer ||
            Gamepad.current == null || pendingConfirmation != null || LobbyTutorialController.BlocksLobbyInput ||
            OptionPanelUI.BlockGamepadNavigation || UIPanelButton.IsMenuOrGuideOpen ||
            UIManager.Instance?.IsConfirmDialogOpen == true || UIManager.Instance?.IsRecordPanelOpen == true)
            return;

        foreach (var panel in GamepadNavigationScope.Active)
        {
            if (panel == null || !panel.isActiveAndEnabled || panel.lobbyPanelIcon != openingLobbyPanelIcon ||
                !LobbyPositionSharedModalBackground.IsPanelPresented(panel.gameObject))
                continue;

            if (scope != panel)
            {
                ChangeScope(panel, false);
                panel.Collect(targets);
                if (!targets.Contains(panel.selected))
                    panel.selected = targets.Contains(panel.firstSelection) ? panel.firstSelection :
                        targets.Count > 0 ? targets[0] : null;
            }
            RefreshOverlay(Gamepad.current);
            return;
        }
    }

    GamepadNavigationScope previewReadyScope;

    bool CanPreviewReadyTransition() =>
        lobbyHomeScope != null && profile != null && UsingGamepad && !UsingGamepadPointer &&
        Gamepad.current != null && pendingConfirmation == null && openingLobbyPanelIcon == null &&
        (scope == null || scope == lobbyHomeScope || scope.readyPanel != null) &&
        !AreControlHintsSuppressed && !LobbyTutorialController.BlocksLobbyInput &&
        !OptionPanelUI.BlockGamepadNavigation && !UIPanelButton.IsMenuOrGuideOpen &&
        UIManager.Instance?.IsConfirmDialogOpen != true && UIManager.Instance?.IsRecordPanelOpen != true;

    void ShowLobbyHomePrompt(Gamepad pad)
    {
        string homePrompt = profile.Icon(profile.EffectAction, pad) + " " + PadLabel("열기") + "   " +
            profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Menu), pad) + " " + PadLabel("메뉴");
        SetHint(prompt, true, homePrompt, pad, allowFade: false);
    }

    GamepadNavigationScope GetTransitioningReadyScope()
    {
        if (!CanPreviewReadyTransition() || !LobbyEquipPanelUI.IsAnyReadyPanelBlockingWorldInput)
            return null;
        foreach (var candidate in GamepadNavigationScope.Active)
            if (candidate != null && candidate.readyPanel != null && candidate.readyPanel.IsTransitioning)
                return candidate;
        return null;
    }

    void RefreshReadyTransitionHints()
    {
        if (lobbyHomeScope == null) return;
        GamepadNavigationScope ready = GetTransitioningReadyScope();
        if (previewReadyScope != null && ready != previewReadyScope)
        {
            if (!IsLobbyHome)
                SetHint(lobbyReadyHint, false, "", null, allowFade: false);
            if (scope != previewReadyScope || !UsingGamepad)
            {
                SetGroupedIconHint(previewReadyScope.primaryHint, profile.MainAction, null, false);
                SetGroupedIconHint(previewReadyScope.characterPreviousHint, profile.MainAction, null, false);
                SetGroupedIconHint(previewReadyScope.characterNextHint, profile.MainAction, null, false);
            }
            if (!IsLobbyHome && visibleLobbyArrowBar == lobbyHomeScope && scope?.lobbyIconBar != lobbyHomeScope)
                SetLobbyArrowBar(null);
        }
        previewReadyScope = ready;
        if (ready == null) return;

        // Button parents swap later in LateUpdate. Their children inherit visibility and alpha.
        Gamepad pad = Gamepad.current;
        SetHint(lobbyReadyHint, true, profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        SetGroupedIconHint(ready.primaryHint, profile.MainAction, pad, true);
        SetGroupedIconHint(ready.characterPreviousHint, profile.GetBinding(GamepadControlProfile.Binding.Previous), pad, true);
        SetGroupedIconHint(ready.characterNextHint, profile.GetBinding(GamepadControlProfile.Binding.Next), pad, true);
        SetLobbyArrowBar(lobbyHomeScope);
        SetHint(lobbyHomeScope.previousTabHint, true, profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Previous), pad), pad, false);
        SetHint(lobbyHomeScope.nextTabHint, true, profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Next), pad), pad, false);
        if (!ready.readyPanel.IsOpen)
        {
            if (focusFrame != null) focusFrame.gameObject.SetActive(false);
            if (prompt != null && !lobbyHomeScope.hidePrompt) ShowLobbyHomePrompt(pad);
        }
    }

    void LateUpdate()
    {
        RefreshPartyTriggerHints();
        RefreshStatusHoldHint();
        if (!AreControlHintsSuppressed)
            PreviewOpeningLobbyHints();
        RefreshReadyTransitionHints();
        foreach (var hint in inlineButtonHints.Values)
            if (hint != readyActionHint && hint != playActionHint)
                hint.UpdateLayout();
        if (HideHintsDuringSceneTransition()) return;
        RefreshRoomHints();

        if (deferHoverUntilLateUpdate)
        {
            // Let the EventSystem clear the real pointer's hover before starting the pad hover.
            deferHoverUntilLateUpdate = false;
            GameObject target = deferredHover;
            deferredHover = null;
            if (UsingGamepadPointer)
                DispatchGamepadPointer(Gamepad.current);
            else
                SetHover(target);
        }

        // A close animation can finish after Update has already resolved this frame's scope.
        if (LobbyTutorialController.BlocksLobbyInput || lobbyHomeScope == null || IsLobbyHome || !UsingGamepad ||
            OptionPanelUI.BlockGamepadNavigation || openingLobbyPanelIcon != null ||
            (scope != null && scope.Visible) || Gamepad.current == null ||
            ResolveScope() != lobbyHomeScope)
            return;

        ChangeScope(lobbyHomeScope, fadeOutgoingHints: false);
        UpdateLobbyArrowBar();
        RefreshOverlay(Gamepad.current);
    }

    void SetHover(GameObject target)
    {
        if (UsingGamepadPointer)
            target = null;

        if (deferHoverUntilLateUpdate)
        {
            deferredHover = target;
            return;
        }

        int timelineRevision = 0;
        bool showTimelineEffects = false;
        if (scope?.battle?.IsInspectingTimelineOrders == true && target != null &&
            target.TryGetComponent(out TimelineOrderClickTarget order))
        {
            timelineRevision = order.ContentRevision;
            showTimelineEffects = scope.battle.ShowingGamepadEffects;
        }

        if (hovered == target)
        {
            if (target == null ||
                (hoveredTimelineRevision == timelineRevision && hoveredTimelineShowsEffects == showTimelineEffects))
                return;

            // Orders keep their root object when their visible action is rebuilt.
            SetHover(null);
        }

        if (target == null && eventSystem != null && eventSystem.currentSelectedGameObject == hovered) eventSystem.SetSelectedGameObject(null);
        var pointer = new PointerEventData(eventSystem) { position = Position(target), button = PointerEventData.InputButton.Left };
        // Match pointer enter/exit propagation: row hover effects often live on
        // an ancestor of the selectable. Shared ancestors must not flicker.
        Transform common = null;
        for (Transform oldParent = hovered != null ? hovered.transform : null; oldParent != null && common == null; oldParent = oldParent.parent)
            for (Transform newParent = target != null ? target.transform : null; newParent != null; newParent = newParent.parent)
                if (oldParent == newParent) { common = oldParent; break; }
        Dispatching = true;
        try
        {
            for (Transform current = hovered != null ? hovered.transform : null; current != null && current != common; current = current.parent)
                ExecuteEvents.Execute(current.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        }
        finally { Dispatching = false; }
        hovered = target;
        hoveredTimelineRevision = timelineRevision;
        hoveredTimelineShowsEffects = showTimelineEffects;
        if (scope != null && scope.readyPanel != null)
            scope.equipmentSelection?.UpdateGamepadEffects(target);
        if (hovered != null)
        {
            eventSystem.SetSelectedGameObject(hovered);
            Dispatching = true;
            SuppressBattleFocusTooltip = scope?.battle != null && !scope.battle.ShowingGamepadEffects ||
                (scope != null && scope.useWestForPrimary && scope.TryGetComponent(out BattleBagPanelUI bag) &&
                 !bag.ShowingGamepadEffects);
            try
            {
                for (Transform current = hovered.transform; current != null && current != common; current = current.parent)
                    ExecuteEvents.Execute(current.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            }
            finally
            {
                SuppressBattleFocusTooltip = false;
                Dispatching = false;
            }
        }
    }
    void Activate(GameObject target)
    {
        if (!GamepadNavigationScope.IsUsable(target)) return;
        bool wasDispatching = Dispatching;
        Dispatching = true;
        try
        {
            var raycast = new RaycastResult { gameObject = target };
            var pointer = new PointerEventData(eventSystem)
            {
                position = Position(target),
                button = PointerEventData.InputButton.Left,
                clickCount = 1,
                eligibleForClick = true,
                pointerPress = target,
                rawPointerPress = target,
                pointerCurrentRaycast = raycast,
                pointerPressRaycast = raycast
            };
            // Existing reward/continue buttons validate a press and release over
            // the same target. Dispatch the normal UI lifecycle exactly once.
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
            if (target != null) ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
            if (GamepadNavigationScope.IsUsable(target) &&
                !ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler))
                ExecuteEvents.Execute(target, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
        }
        finally { Dispatching = wasDispatching; }
        transitionFrame = Time.frameCount;
    }
    void ActivateOptionArrow(Button button)
    {
        GameObject focus = scope.selected;
        Invoke(button);

        if (GamepadNavigationScope.IsUsable(focus) && eventSystem.currentSelectedGameObject != focus)
            eventSystem.SetSelectedGameObject(focus);
    }

    void HandleDirectConfirmation(bool confirmPressed, bool cancelPressed)
    {
        if (!cancelPressed && !confirmPressed)
            return;

        if (cancelPressed && scope.TryGetComponent<BootstrapConfirmDialogUI>(out var dialog) &&
            dialog.AcknowledgementOnly)
        {
            Activate(scope.firstSelection);
            return;
        }
        GameObject target = cancelPressed
            ? (scope.cancelButton != null ? scope.cancelButton.gameObject : null)
            : scope.selected;
        Activate(target);
    }
    void Invoke(Button button) { if (button != null) Activate(button.gameObject); }
    IEnumerator CraftWithRestoredFocus(GamepadNavigationScope origin, LobbyCultureTankPanelPresenter cultureTank, Button button)
    {
        int region = origin.regionIndex;
        GameObject previous = origin.selected;
        int previousIndex = targets.IndexOf(previous);
        var recipe = previous != null ? previous.GetComponentInParent<CompoundRecipeSlotUI>() : null;
        string compoundId = recipe != null ? recipe.CompoundId : null;
        string slotName = previous != null ? previous.name : null;
        string itemId = previous != null ? previous.GetComponent<BattleBagItemSlotUI>()?.ItemId : null;

        origin.selected = null;
        SetHover(null);
        foreach (DBAudioSource audioSource in button.GetComponents<DBAudioSource>())
            audioSource.PlayClickSound();
        if (button.TryGetComponent(out HoverClickObjectToggle hover))
            hover.PulsePress(ShortcutPressDuration);

        yield return new WaitForSecondsRealtime(ShortcutPressDuration);
        if (UsingGamepad && scope == origin && origin.Visible && GamepadNavigationScope.IsUsable(button.gameObject))
        {
            button.onClick.Invoke();
            while (origin != null && origin.Visible && cultureTank != null && cultureTank.IsCraftResultPending)
                yield return null;
            yield return null;
        }

        cultureCraftFocusRoutine = null;
        if (origin == null || !origin.Visible)
            yield break;

        origin.regionIndex = region;
        origin.Collect(scopeTargets);
        GameObject restored = null;
        if (!string.IsNullOrEmpty(compoundId))
        {
            restored = scopeTargets.Find(target => target.name == slotName &&
                target.GetComponentInParent<CompoundRecipeSlotUI>()?.CompoundId == compoundId);
        }
        else if (!string.IsNullOrEmpty(itemId))
        {
            restored = scopeTargets.Find(target => target.GetComponent<BattleBagItemSlotUI>()?.ItemId == itemId);
        }
        if (restored == null && scopeTargets.Contains(previous))
            restored = previous;
        if (restored == null && scopeTargets.Count > 0)
            restored = scopeTargets[Mathf.Clamp(previousIndex, 0, scopeTargets.Count - 1)];
        origin.selected = restored;
        if (UsingGamepad && scope == origin)
        {
            SetHover(restored);
            if (restored != null)
                Reveal(restored);
        }
    }

    void RunShortcutWithFeedback(Button button, System.Action action)
    {
        if (shortcutPressRoutine != null)
            return;

        if (button == null)
        {
            action();
            return;
        }

        if (!button.isActiveAndEnabled)
            return;

        foreach (DBAudioSource audioSource in button.GetComponents<DBAudioSource>())
            audioSource.PlayClickSound();

        if (button.TryGetComponent(out HoverClickObjectToggle hover))
            hover.PulsePress(ShortcutPressDuration);
        else if (button.TryGetComponent(out OptionHoverItem optionHover))
            optionHover.PulseGamepadPress(ShortcutPressDuration);
        else if (button.TryGetComponent(out LobbyRelicRefreshButtonUI relicRefresh))
            relicRefresh.PulseGamepadPress(ShortcutPressDuration);
        else
        {
            action();
            return;
        }

        shortcutPressRoutine = StartCoroutine(FinishShortcutPress(button, scope, action));
    }

    IEnumerator FinishShortcutPress(Button button, GamepadNavigationScope origin, System.Action action)
    {
        yield return new WaitForSecondsRealtime(ShortcutPressDuration);
        shortcutPressRoutine = null;
        if (UsingGamepad && origin != null && scope == origin && origin.Visible &&
            button != null && button.isActiveAndEnabled &&
            (UIManager.Instance == null || !UIManager.Instance.IsConfirmDialogOpen))
            action();
    }

    void RequestButtonWithFeedback(Button button, bool confirm, string message)
    {
        RunShortcutWithFeedback(button, () => RequestButton(button, confirm, message, () =>
        {
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
                button.onClick.Invoke();
        }));
    }

    private GamepadButton GetSelectionButton(GamepadNavigationScope inputScope) =>
        inputScope.confirmUsesMainAction ? profile.MainAction : profile.Confirm;

    private GamepadButton GetPrimaryActionButton(GamepadNavigationScope inputScope) =>
        inputScope.useWestForSkip || inputScope.useWestForPrimary
            ? profile.MainAction : profile.EffectAction;

    void RequestButton(Button button, bool confirm, string text, System.Action invokeAction = null)
    {
        if (button == null) return;
        if (!GamepadNavigationScope.IsUsable(button.gameObject))
        {
            if (button.TryGetComponent(out DisabledButtonClickRelay relay))
                relay.InvokeIfDisabled();
            return;
        }

        invokeAction ??= () => Invoke(button);
        if (!confirm) { invokeAction(); return; }
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowConfirmDialog(text,
                () => { UIManager.Instance.HideConfirmDialog(); invokeAction(); },
                () => UIManager.Instance.HideConfirmDialog());
            return;
        }
        confirmationText = text; pendingConfirmation = invokeAction;
    }
    void ResetMonsterStatusHold()
    {
        if (scope != null && scope.TryGetComponent(out BattleHudMonsterTabContent monster) && monster != null)
            monster.ResetStatusHold();
    }

    void HideOverlay(bool keepRoomHints = false)
    {
        ResetMonsterStatusHold();
        fadeHintChanges = false;
        foreach (var entry in hintFades)
        {
            StopCoroutine(entry.Value.routine);
            RestoreHintFade(entry.Key, entry.Value, false);
        }
        hintFades.Clear();

        if (focusFrame != null) focusFrame.gameObject.SetActive(false);
        if (prompt != null) prompt.gameObject.SetActive(false);
        SetHint(characterHint, false, "", null); SetHint(bagHint, false, "", null);
        SetHint(logButtonHint, false, "", null, allowFade: false);
        if (!keepRoomHints || battleScene == null)
        {
            RefreshBattleSettingHint(null);
            SetHint(menuButtonHint, false, "", null);
        }
        HideLocalHints();
        SetLobbyArrowBar(null);
    }
    void HideLocalHints()
    {
        if (scope != null && scope.mapErosionList != null) scope.mapErosionList.ClearGamepadFocus();
        if (battleErosionGauge != null) battleErosionGauge.SetGamepadEffectValueVisible(false);
        SetBattleMenuFocus(-1);
        SetHint(battleMenuHint, false, string.Empty, null, allowFade: false);
        ResetReadyHold();
        SetHint(lobbyReadyHint, false, "", null, allowFade: false);
        if (scope == null) return;
        scope.eventShop?.ResetGamepadFocus();
        if (scope.battle != null)
        {
            scope.battle.ResetEndTurnHold();
            scope.battle.ResetEffectHold();
            scope.battle.CancelGamepadMovePath();
            SetGroupedIconHint(scope.battle.EndTurnHoldHint, profile.MainAction, null, false);
        }
        SetCharacterTriggerHints(null, false);
        scope.SetCharacterRegionHighlight(false);
        scope.SetReadyRegionHighlight(false);
        if (scope.TryGetComponent(out LobbyCultureTankPanelPresenter cultureTank))
            cultureTank.SetGamepadRegionHighlight(-1);
        SetHint(scope.yesHint, false, "", null);
        SetHint(scope.noHint, false, "", null);
        if (scope.readyPanel != null)
        {
            SetGroupedIconHint(scope.primaryHint, profile.MainAction, null, false);
        }
        else if (scope.eventShop != null)
            SetGroupedIconHint(scope.primaryHint, profile.MainAction, null, false);
        else
            SetHint(scope.primaryHint, false, "", null);
        SetHint(scope.secondaryHint, false, "", null);
        var hintScope = scope.lobbyIconBar != null ? scope.lobbyIconBar : scope;
        SetHint(hintScope.previousTabHint, false, "", null);
        SetHint(hintScope.nextTabHint, false, "", null);
        if (scope.TryGetComponent(out GuidePanelUI guide))
        {
            SetHint(guide.PreviousPageHint, false, "", null, false);
            SetHint(guide.NextPageHint, false, "", null, false);
        }
        if (scope.TryGetComponent(out OptionPanelUI options))
        {
            SetHint(options.SaveOptionsHint, false, "", null);
            SetHint(options.ShortcutResetHint, false, "", null);
        }
        if (scope.erosionCatalog != null)
            SetHint(scope.erosionCatalog.ClearErosionHint, false, "", null);
        if (scope.TryGetComponent(out RecordPanelUI record))
        {
            SetHint(record.MonsterPhasePreviousHint, false, "", null);
            SetHint(record.MonsterPhaseNextHint, false, "", null);
        }
    }
    bool IsLobbyHome => scope != null && scope == scope.lobbyIconBar;

    bool CanSwitchLobbyPanels => scope != null &&
        scope.lobbyIconBar != null && scope.lobbyIconBar.Visible;

    void UpdateLobbyArrowBar()
    {
        GamepadNavigationScope bar = CanSwitchLobbyPanels ? scope.lobbyIconBar : null;
        if (scope.readyPanel != null && scope.readyPanel.IsTransitioning && CanPreviewReadyTransition())
            bar = lobbyHomeScope;
        if (scope.directConfirmation && visibleLobbyArrowBar != null && visibleLobbyArrowBar.Visible)
            bar = visibleLobbyArrowBar;

        SetLobbyArrowBar(bar);
    }

    void SetLobbyArrowBar(GamepadNavigationScope bar)
    {
        if (visibleLobbyArrowBar != bar)
        {
            SetLobbyArrowVisibility(visibleLobbyArrowBar, false);
            visibleLobbyArrowBar = bar;
        }

        SetLobbyArrowVisibility(visibleLobbyArrowBar, true);
    }

    static void SetLobbyArrowVisibility(GamepadNavigationScope bar, bool visible)
    {
        if (bar == null)
            return;

        if (bar.previousTabButton != null && bar.previousTabButton.gameObject.activeSelf != visible)
            bar.previousTabButton.gameObject.SetActive(visible);
        if (bar.nextTabButton != null && bar.nextTabButton.gameObject.activeSelf != visible)
            bar.nextTabButton.gameObject.SetActive(visible);
    }

    void SetHintVisibility(GameObject hint, bool visible, bool allowFade = true)
    {
        hintFades.TryGetValue(hint, out HintFade fade);
        if (allowFade && fade != null && fade.visible == visible)
            return;

        if (!allowFade || !fadeHintChanges || (!visible && !hint.activeInHierarchy))
        {
            if (fade != null)
            {
                StopCoroutine(fade.routine);
                RestoreHintFade(hint, fade, visible);
                hintFades.Remove(hint);
            }
            else if (hint.activeSelf != visible)
                hint.SetActive(visible);
            return;
        }

        if (fade == null)
        {
            if (hint.activeSelf == visible)
                return;

            if (!hint.TryGetComponent(out CanvasGroup group))
                group = hint.AddComponent<CanvasGroup>();
            fade = new HintFade
            {
                group = group,
                originalAlpha = group.alpha,
                originalBlocksRaycasts = group.blocksRaycasts
            };
            hintFades.Add(hint, fade);
            if (visible)
                group.alpha = 0f;
        }
        else
            StopCoroutine(fade.routine);

        fade.visible = visible;
        fade.group.blocksRaycasts = visible && fade.originalBlocksRaycasts;
        hint.SetActive(true);
        fade.routine = StartCoroutine(FadeHint(hint, fade));
    }

    IEnumerator FadeHint(GameObject hint, HintFade fade)
    {
        float startingAlpha = fade.group.alpha;
        float targetAlpha = fade.visible ? fade.originalAlpha : 0f;
        float startTime = Time.unscaledTime;
        while (fade.group != null)
        {
            yield return null;
            if (fade.group == null)
                break;

            float progress = (Time.unscaledTime - startTime) / ConfirmationHintFadeDuration;
            if (progress >= 1f)
                break;

            fade.group.alpha = Mathf.Lerp(startingAlpha, targetAlpha, progress);
        }

        RestoreHintFade(hint, fade, fade.visible);
        hintFades.Remove(hint);
    }

    static void RestoreHintFade(GameObject hint, HintFade fade, bool visible)
    {
        if (hint == null)
            return;

        hint.SetActive(visible);
        if (fade.group != null)
        {
            fade.group.alpha = fade.originalAlpha;
            fade.group.blocksRaycasts = fade.originalBlocksRaycasts;
        }
    }

    // Scene scopes store Korean action labels. Resolve only the label, never the sprite markup.
    private readonly Dictionary<string, string> promptLabels = new();
    private UnityEngine.Localization.Locale promptLocale;

    private void ResetPromptLabels(UnityEngine.Localization.Locale locale)
    {
        promptLocale = locale;
        promptLabels.Clear();
    }

    private string PadLabel(string source)
    {
        if (string.IsNullOrEmpty(source)) return source;
        var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
        if (locale == null) return source;
        if (promptLocale != locale) ResetPromptLabels(locale);
        if (promptLabels.TryGetValue(source, out string cached)) return cached;
        if (source == "로그 스크롤")
            return promptLabels[source] = OptionPanelUI.LocalizedOptionText(source, "Scroll log",
                "ログスクロール", "滚动日志", "捲動紀錄", "Desplazar registro");

        string key = source switch
        {
            "탭 전환" => "ui.gamepad.switch_tab",
            "대상 선택" => "ui.gamepad.target",
            "세팅" => "ui.gamepad.setup",
            "홀드 턴 종료" => "ui.gamepad.hold_end_turn",
            "나가기" => "ui.gamepad.exit",
            "효과 끄기" => "ui.gamepad.effects_off",
            "효과 보기" => "ui.gamepad.effects_on",
            "통계 보기" => "ui.gamepad.show_stats",
            "통계 숨기기" => "ui.gamepad.hide_stats",
            "메뉴" => "ui.gamepad.menu",
            "사용" => "ui.gamepad.use",
            "변경" => "ui.gamepad.change",
            "해제" => "ui.gamepad.deselect",
            "예약 취소" => "ui.gamepad.undo",
            "지도 이동" => "ui.gamepad.scroll_map",
            "노드 선택" => "ui.gamepad.move_node",
            "침식도 보기" => "ui.gamepad.erosion",
            "지도 보기" => "ui.gamepad.map",
            "캐릭터 이동" => "ui.gamepad.move_character",
            "유물 이동" => "ui.gamepad.move_relic",
            "전환" => "ui.gamepad.switch",
            "영역 전환" => "ui.gamepad.switch_area",
            "패널" => "ui.gamepad.panel",
            "슬롯 이동" => "ui.gamepad.move_slot",
            "돌아가기" => "ui.gamepad.back",
            "상태 효과" => "ui.gamepad.hold_status",
            "거래 종료" => "ui.gamepad.end_trade",
            "기본값 초기화" => "ui.gamepad.reset",
            "넘기기" => "ui.gamepad.skip",
            "추출" => "ui.gamepad.extract",
            "출정" => "ui.gamepad.depart",
            "선택을 건너뛸까요?" => "ui.gamepad.skip_question",
            "{0}을 진행할까요?" => "ui.gamepad.action_question",
            "교체" => "common.replace",
            "확인" => "common.confirm",
            "버리기" => "common.discard",
            "이동" => "common.move",
            "취소" => "common.cancel",
            "열기" => "ui.lobby.gamepad.open_selected",
            "예" => "ui.check.text_tmp.0d532a5c",
            "아니오" => "ui.check.text_tmp.22fa1548",
            "선택" => "ui.check.selectlabel.2220e9be",
            "턴 종료" => "ui.option.actionlabel.58d3a3b9",
            _ => null
        };
        if (key == null) return source;
        return promptLabels[source] = GameLocalization.Get(key, source);
    }

    private string ActionQuestion(string action) =>
        GameLocalization.ApplyFormatTemplate(PadLabel("{0}을 진행할까요?"), PadLabel(action));

    // Inline hints share the button's local coordinates. Keep hold rings around their glyph.
    sealed class InlineButtonHint
    {
        readonly TMP_Text caption, icon;
        readonly RectTransform root;
        readonly bool hasHoldRing;
        Vector4 originalMargin;
        bool applied;

        public InlineButtonHint(TMP_Text caption, TMP_Text icon, RectTransform root)
        {
            this.caption = caption;
            this.icon = icon;
            this.root = root;
            hasHoldRing = root.Find("HoldRingTrack") != null;
        }

        public void Restore()
        {
            if (applied && caption != null)
                caption.margin = originalMargin;
            applied = false;
        }

        public void UpdateLayout()
        {
            if (icon == null || !icon.isActiveAndEnabled || !caption.isActiveAndEnabled)
            {
                Restore();
                return;
            }

            if (!applied)
                originalMargin = caption.margin;

            if (!applied || icon.havePropertiesChanged)
                icon.ForceMeshUpdate();
            float width = (hasHoldRing ? root.rect.width : icon.textBounds.size.x) * root.localScale.x;
            var textRect = caption.rectTransform;
            var button = (RectTransform)root.parent;
            float inset = Mathf.Max(0f, (textRect.rect.width - button.rect.width) * 0.5f);
            var margin = originalMargin;
            margin.x += inset + width + 8f;
            margin.z += inset;
            if (caption.margin != margin)
                caption.margin = margin;
            if (!applied || caption.havePropertiesChanged)
                caption.ForceMeshUpdate();
            applied = true;

            Vector3 position = textRect.localPosition;
            position.x += caption.textBounds.min.x * textRect.localScale.x - 8f - width * 0.5f;
            root.localPosition = position;
        }
    }

    readonly Dictionary<TMP_Text, InlineButtonHint> inlineButtonHints = new();
    InlineButtonHint readyActionHint, playActionHint;

    // The footer swaps button roots after this router's LateUpdate. Measure the active
    // label and icon together before the canvas builds its first visible frame.
    void LayoutLobbyActionHints()
    {
        readyActionHint?.UpdateLayout();
        playActionHint?.UpdateLayout();
    }

    private static TMP_Text CreateStageHint(GameObject action)
    {
        if (action == null) return null;
        var slide = action.GetComponentInParent<BattleActionSlide>(true);
        if (slide == null) return null;
        var template = slide.transform.Find("RewardAction/NextButtonHint")?.GetComponent<TMP_Text>() ??
                   slide.transform.Find("DiceAction/RollButtonHint")?.GetComponent<TMP_Text>();
        if (template == null) return null;
        var hint = Instantiate(template, action.transform, false);
        hint.name = template.name;
        hint.gameObject.SetActive(false);
        return hint;
    }

    void RegisterInlineButtonHint(TMP_Text icon)
    {
        if (inlineButtonHints.ContainsKey(icon)) return;
        RectTransform root = icon.rectTransform;
        if (root.name == "HoldButtonIcon")
            root = (RectTransform)root.parent;
        if (lobbyReadyHint == null && root.name is not ("ExplorationConfirmHint" or "CheckButtonHint" or "SkipButtonHint" or "RelicExtractHint" or "RollButtonHint" or "NextButtonHint" or "TradeEndHoldHint")) return;
        string captionName = root.name switch
        {
            "DemoEndingHint" or "ExplorationConfirmHint" or "ExplorationHint" or "ClearErosionHint" or "GrowthHint" => "Label",
            "DepartureHoldHint" => "PlayText",
            "RelicRefreshHint" or "RelicExtractHint" or "CheckButtonHint" => "Text",
            "RollButtonHint" or "NextButtonHint" or "TradeEndHoldHint" => "Text (TMP)",
            "MixButtonHint" or "SkipButtonHint" => "Text (TMP)",
            _ => null
        };
        if (captionName != null && root.parent.Find(captionName)?.GetComponent<TMP_Text>() is TMP_Text caption)
        {
            var hint = new InlineButtonHint(caption, icon, root);
            inlineButtonHints.Add(icon, hint);
            if (lobbyHomeScope == null) return;
            if (icon == lobbyReadyHint) readyActionHint = hint;
            else if (root.name == "DepartureHoldHint") playActionHint = hint;
        }
    }


    void SetHint(TMP_Text label, bool visible, string value, Gamepad pad, bool allowFade = true)
    {
        if (label == null) return;
        SetHintVisibility(label.gameObject, visible, allowFade);
        if (!visible) return;
        RegisterInlineButtonHint(label);
        profile.ApplyIcons(label, pad);
        if (label.text != value) LocaleTMPFontGuard.SetText(label, value);
    }
    void SetSettingTabHint(TMP_Text hint, bool visible, GamepadControlProfile.Binding binding, Gamepad pad)
    {
        if (hint == null) return;
        var parent = hint.transform.parent;
        if (parent != null && parent.TryGetComponent<Button>(out var button))
            SetHintVisibility(button.gameObject, visible, allowFade: false);
        SetHint(hint, visible, visible ? profile.Icon(profile.GetBinding(binding), pad) : "", pad, allowFade: false);
    }

    void SetCharacterTriggerHints(Gamepad pad, bool visible)
    {
        if (scope.battleSetting != null)
        {
            visible = visible && !UsingGamepadPointer && pendingConfirmation == null;
            SetSettingTabHint(scope.characterPreviousHint, visible, GamepadControlProfile.Binding.Previous, pad);
            SetSettingTabHint(scope.characterNextHint, visible, GamepadControlProfile.Binding.Next, pad);
            return;
        }

        bool ready = scope.readyPanel != null;
        SetGroupedIconHint(scope.characterPreviousHint,
            ready ? profile.GetBinding(GamepadControlProfile.Binding.Previous) : GamepadButton.LeftTrigger, pad, visible);
        SetGroupedIconHint(scope.characterNextHint,
            ready ? profile.GetBinding(GamepadControlProfile.Binding.Next) : GamepadButton.RightTrigger, pad, visible);
    }

    void SetGroupedIconHint(TMP_Text hint, GamepadButton trigger, Gamepad pad, bool visible)
    {
        if (hint == null)
            return;

        GameObject group = hint.transform.parent.gameObject;
        if (group.activeSelf != visible)
            group.SetActive(visible);
        SetHint(hint, visible, visible ? profile.Icon(trigger, pad) : string.Empty, pad, allowFade: false);
    }

    bool CanUseLobbyReadyShortcut()
    {
        return scope != null && scope == scope.lobbyIconBar && pendingConfirmation == null &&
            lobbyReadyButton != null && GamepadNavigationScope.IsUsable(lobbyReadyButton.gameObject);
    }

    private void RefreshExplorationResultHints(Gamepad pad)
    {
        ExplorationResultPanelUI report = scope.explorationResult;
        bool showHints = !UsingGamepadPointer && pendingConfirmation == null;
        SetHint(scope.primaryHint, showHints && scope.WestActionButton != null,
            profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        SetHint(prompt, showHints && report.CanToggleGamepadStatistics,
            profile.Icon(profile.EffectAction, pad) + " " + PadLabel(report.ShowingGamepadStatistics ? "통계 숨기기" : "통계 보기"),
            pad, allowFade: false);
        SetHint(logButtonHint, false, "", null, allowFade: false);
        RefreshBattleSettingHint(null);
        SetHint(menuButtonHint, false, string.Empty, pad, allowFade: false);
        SetHint(characterHint, false, string.Empty, pad, allowFade: false);
        SetHint(bagHint, false, string.Empty, pad, allowFade: false);
        if (focusFrame != null)
            focusFrame.gameObject.SetActive(false);
    }

    private bool CanScrollBattleLog => !IsInBattleMenu && CanToggleBattleLog && battleLog.CanScroll;

    private bool CanToggleBattleLog =>
        battleLog != null && battleLog.isActiveAndEnabled && scope != null && scope.Visible &&
        pendingConfirmation == null && CanUseBattleHudShortcuts && scope.priority < 100 &&
        scope.explorationResult == null && GamepadNavigationScope.IsUsable(battleLog.gameObject);

    void RefreshOverlay(Gamepad pad)
    {
        if (scope.explorationResult != null)
        {
            RefreshExplorationResultHints(pad);
            return;
        }

        SetCharacterTriggerHints(pad, scope.characterSetting != null || scope.readyPanel != null || scope.battleSetting != null);
        scope.SetCharacterRegionHighlight(scope.characterSetting != null && focusedLobbyIcon == null);
        scope.SetReadyRegionHighlight(scope.readyPanel != null && pendingConfirmation == null);
        if (scope.TryGetComponent(out LobbyCultureTankPanelPresenter cultureTankPanel))
        {
            cultureTankPanel.SetGamepadRegionHighlight(focusedLobbyIcon == null ? scope.regionIndex : -1);
            if (focusedLobbyIcon == null)
                cultureTankPanel.UpdateStorageEffects(scope.selected);
            else
                cultureTankPanel.HideStorageEffects();
        }

        ErosionDifficultyCatalogUI erosion = scope.erosionCatalog;
        if (erosion != null)
        {
            if (focusedLobbyIcon != null)
                erosion.HideGamepadEffects();
            else
                erosion.UpdateGamepadEffects(scope.selected);
        }

        LobbyRelicShopPresenter relicShop = scope.relicShop;
        if (relicShop != null)
        {
            if (focusedLobbyIcon != null)
                relicShop.HideGamepadEffects();
            else
                relicShop.UpdateGamepadEffects(scope.selected);
        }

        bool onlyBattleMenuHint = scope.battle != null && !scope.battle.IsReservationInputActive;
        if (battleErosionGauge != null)
            battleErosionGauge.SetGamepadEffectValueVisible(scope.battle != null && !onlyBattleMenuHint &&
                pendingConfirmation == null && scope.battle.ShowingGamepadEffects);
        RefreshBattleMenuHint(pad);
        bool showMenuHint = pendingConfirmation == null && !scope.directConfirmation && scope.priority < 100 &&
            menuButton != null && GamepadNavigationScope.IsUsable(menuButton.gameObject);
        string menuIcon = showMenuHint ? profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Menu), pad) : "";
        if (battleScene == null) SetHint(menuButtonHint, showMenuHint, menuIcon, pad);
        if (logButtonHint != null)
            SetHint(logButtonHint, CanToggleBattleLog, profile.Icon(profile.LogAction, pad), pad, allowFade: false);
        SetHint(characterHint, false, "", null);
        SetHint(bagHint, false, "", null);
        BootstrapConfirmDialogUI dialog = null;
        bool hasConfirmIcon = scope.directConfirmation &&
            scope.TryGetComponent(out dialog) && dialog.HasGamepadConfirmIcon;
        bool showConfirmationFocusHints = scope.directConfirmation && !hasConfirmIcon;
        SetHint(scope.yesHint, showConfirmationFocusHints && scope.yesButton != null && scope.selected == scope.yesButton.gameObject, profile.Icon(profile.Confirm, pad), pad, allowFade: false);
        SetHint(scope.noHint, showConfirmationFocusHints && scope.cancelButton != null && scope.selected == scope.cancelButton.gameObject, profile.Icon(profile.Confirm, pad), pad, allowFade: false);
        if (hasConfirmIcon)
            dialog.RefreshGamepadConfirmIcon(profile, pad);
        if (scope.battle != null)
            SetGroupedIconHint(scope.battle.EndTurnHoldHint, profile.MainAction, pad,
                !IsInBattleMenu && pendingConfirmation == null && scope.battle.CanHoldEndTurn);
        else if (cachedBattleNavigation != null)
            // 가방 / 몬스터 탭에서도 X 홀드 턴 종료 표시를 유지하고, 그 밖의 화면에서는 숨깁니다.
            SetGroupedIconHint(cachedBattleNavigation.EndTurnHoldHint, profile.MainAction, pad,
                IsBattleHudScope(scope) && !IsInBattleMenu && pendingConfirmation == null && cachedBattleNavigation.CanHoldEndTurn);
        if (scope.readyPanel != null)
        {
            bool showPlay = ShowReadyHoldHint(scope.primaryButton) ||
                (scope.primaryButton != null && scope.readyPanel.IsTransitioning && CanPreviewReadyTransition());
            SetGroupedIconHint(scope.primaryHint, profile.MainAction, pad, showPlay);
        }
        else if (scope.eventShop != null)
        {
            bool visible = !UsingGamepadPointer && !IsInBattleMenu && CanHoldReadyAction(scope.primaryButton);
            SetGroupedIconHint(scope.primaryHint, profile.MainAction, pad, visible);
        }
        else if (scope.useWestForSkip)
        {
            bool visible = !UsingGamepadPointer && !IsInBattleMenu && pendingConfirmation == null &&
                scope.cancelButton != null && GamepadNavigationScope.IsUsable(scope.cancelButton.gameObject);
            SetHint(scope.primaryHint, visible, profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        }
        else if (scope.battleSetting != null)
        {
            bool visible = !UsingGamepadPointer && pendingConfirmation == null && scope.cancelButton != null &&
                scope.cancelButton.isActiveAndEnabled;
            SetHint(scope.primaryHint, visible, profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        }
        else if (scope.stageChoiceShortcuts)
        {
            var first = scope.explicitTargets[0];
            var second = scope.explicitTargets[1];
            if (scope.primaryHint == null) scope.primaryHint = CreateStageHint(first);
            if (scope.secondaryHint == null) scope.secondaryHint = CreateStageHint(second);
            bool visible = !UsingGamepadPointer && pendingConfirmation == null && !IsInBattleMenu;
            bool hasFirst = GamepadNavigationScope.IsUsable(first);
            SetHint(scope.primaryHint, visible && hasFirst, profile.Icon(profile.MainAction, pad), pad, false);
            SetHint(scope.secondaryHint, visible && GamepadNavigationScope.IsUsable(second),
                profile.Icon(hasFirst ? profile.EffectAction : profile.MainAction, pad), pad, false);
            SetHint(prompt, false, "", pad, false);
            if (focusFrame != null) focusFrame.gameObject.SetActive(false);
            return;
        }
        else if (scope.rewardPanel != null || scope.useWestForPrimary)
        {
            bool openingGrowth = openingLobbyPanelIcon != null && scope.lobbyPanelIcon == openingLobbyPanelIcon &&
                scope.characterSetting != null && scope.primaryButton != null && scope.primaryButton.isActiveAndEnabled;
            bool visible = !UsingGamepadPointer && !IsInBattleMenu && pendingConfirmation == null &&
                (openingGrowth || AvailableWestAction != null);
            SetHint(scope.primaryHint, visible, profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        }
        else if (scope.primaryHint != null)
        {
            bool visible = pendingConfirmation == null && !scope.directConfirmation && focusedLobbyIcon == null &&
                scope.primaryButton != null && scope.primaryButton.isActiveAndEnabled;
            SetHint(scope.primaryHint, visible,
                profile.Icon(profile.EffectAction, pad) + " " + PadLabel(scope.primaryLabel), pad);
        }
        if (scope.secondaryHint != null)
        {
            bool visible = pendingConfirmation == null && !scope.directConfirmation && focusedLobbyIcon == null &&
                scope.secondaryButton != null && scope.secondaryButton.isActiveAndEnabled;
            string icon = profile.Icon(profile.MainAction, pad);
            SetHint(scope.secondaryHint, visible,
                string.IsNullOrEmpty(scope.secondaryLabel) ? icon : icon + " " + PadLabel(scope.secondaryLabel), pad);
        }
        var lobbyIconBar = scope.lobbyIconBar;
        var hintScope = lobbyIconBar != null ? lobbyIconBar : scope;
        bool hasTabHints = hintScope.previousTabHint != null && hintScope.nextTabHint != null;
        bool showTabHints = hasTabHints && pendingConfirmation == null && !scope.directConfirmation &&
            (lobbyIconBar == null || CanSwitchLobbyPanels);
        if (scope.TryGetComponent(out GuidePanelUI guide))
        {
            bool showPages = showTabHints && guide.HasMultiplePages;
            SetHint(guide.PreviousPageHint, showPages, profile.Icon(GamepadButton.LeftTrigger, pad), pad, false);
            SetHint(guide.NextPageHint, showPages, profile.Icon(GamepadButton.RightTrigger, pad), pad, false);
        }
        if (scope.erosionCatalog != null)
            SetHint(scope.erosionCatalog.ClearErosionHint, pendingConfirmation == null && focusedLobbyIcon == null,
                profile.Icon(profile.MainAction, pad), pad);
        scope.TryGetComponent(out OptionPanelUI options);
        bool showResetHint = options != null && options.IsGamepadControlTab && options.ShortcutResetHint != null &&
            pendingConfirmation == null && !scope.directConfirmation &&
            scope.primaryButton != null && scope.primaryButton.isActiveAndEnabled;
        if (options != null)
        {
            SetHint(options.SaveOptionsHint, showTabHints,
                profile.Icon(profile.MainAction, pad), pad);
            SetHint(options.ShortcutResetHint, showResetHint,
                profile.Icon(profile.EffectAction, pad), pad);
        }
        if (hasTabHints)
        {
            bool canCycleTabs = hintScope.tabs.Length > 1;
            bool canGoPrevious = hintScope.previousTabButton != null
                ? GamepadNavigationScope.IsUsable(hintScope.previousTabButton.gameObject) : canCycleTabs;
            bool canGoNext = hintScope.nextTabButton != null
                ? GamepadNavigationScope.IsUsable(hintScope.nextTabButton.gameObject) : canCycleTabs;
            SetHint(hintScope.previousTabHint, showTabHints && canGoPrevious,
                profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Previous), pad), pad);
            SetHint(hintScope.nextTabHint, showTabHints && canGoNext,
                profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Next), pad), pad);
        }
        scope.TryGetComponent(out RecordPanelUI record);
        if (record != null)
        {
            bool showPhaseHints = record.CanCycleMonsterPhase && pendingConfirmation == null;
            SetHint(record.MonsterPhasePreviousHint, showPhaseHints, profile.Icon(GamepadButton.LeftTrigger, pad), pad);
            SetHint(record.MonsterPhaseNextHint, showPhaseHints, profile.Icon(GamepadButton.RightTrigger, pad), pad);
        }
        if (scope.CanToggleMapErosionList && scope.mapErosionList.IsErosionOpen &&
            pendingConfirmation == null && !IsInBattleMenu)
        {
            var list = scope.mapErosionList;
            string hints = profile.Icon(profile.RegionAction, pad) + " " + PadLabel("지도 보기");
            if (list.HasGamepadSlots)
            {
                hints = profile.LeftStickMovementIcon(pad) + " " + PadLabel("슬롯 이동") + "   " + hints +
                    "   " + profile.Icon(profile.EffectAction, pad) + " " +
                    PadLabel(list.ShowingGamepadEffects ? "효과 끄기" : "효과 보기");
            }
            SetHint(prompt, !scope.hidePrompt, hints, pad, allowFade: false);
            if (focusFrame != null) focusFrame.gameObject.SetActive(false);
            return;
        }
        bool showPrompt = !scope.hidePrompt && !scope.directConfirmation && !scope.confirmOnly &&
            (!onlyBattleMenuHint || (showMenuHint && menuButtonHint == null));
        bool lobbyHome = IsLobbyHome && pendingConfirmation == null;
        bool keepReadyHint = scope.readyPanel != null && scope.readyPanel.IsTransitioning && CanPreviewReadyTransition();
        SetHint(lobbyReadyHint, (lobbyHome || keepReadyHint) && lobbyReadyButton != null,
            profile.Icon(profile.MainAction, pad), pad, allowFade: false);
        if (prompt != null)
        {
            if (scope.confirmOnly)
                SetHint(prompt, scope.Visible && !scope.hidePrompt, profile.Icon(profile.Confirm, pad) + " " + PadLabel("확인"), pad, allowFade: false);
            else if (IsInBattleMenu)
                RefreshBattleMenuPrompt(pad);
            else if (showPrompt && onlyBattleMenuHint)
                SetHint(prompt, true, menuIcon + " " + PadLabel("메뉴"), pad, allowFade: false);
            else if (showPrompt && lobbyHome)
            {
                ShowLobbyHomePrompt(pad);
            }
            else
                SetHintVisibility(prompt.gameObject, showPrompt);
        }
        if (prompt != null && showPrompt && !lobbyHome && !onlyBattleMenuHint && !IsInBattleMenu)
        {
            profile.ApplyIcons(prompt, pad);
            string text = pendingConfirmation != null ? confirmationText + "   " : "";
            bool isMap = scope.mapScroll != null;
            scope.TryGetComponent(out BattleBagPanelUI bag);
            scope.TryGetComponent(out BattleRewardSkillPanelUI rewardSkills);
            bool replacingSkill = rewardSkills != null && rewardSkills.IsSelectingReplacementSlot;
            bool isBattleBag = bag != null && scope.useWestForPrimary;
            bool isMonsterTab = scope.TryGetComponent(out BattleHudMonsterTabContent monsterContent);
            string bagSelectionLabel = isBattleBag ? bag.GetGamepadSelectionLabel(scope.selected) : null;
            if (isBattleBag && bagSelectionLabel == null && GamepadNavigationScope.IsUsable(scope.selected))
            {
                // 가방 탭의 소모품 칸 / 버리기 버튼도 A로 누를 수 있습니다.
                if (scope.selected.GetComponentInParent<BattleConsumablePanelUI>() != null) bagSelectionLabel = "사용";
                else if (scope.primaryButton != null && scope.selected == scope.primaryButton.gameObject) bagSelectionLabel = "버리기";
            }
            bool hasConfirmTarget = isBattleBag ? bagSelectionLabel != null :
                (!isMap && scope.eventRoom == null && scope.eventShop == null && !replacingSkill) ||
                GamepadNavigationScope.IsUsable(scope.selected);
            if (scope.readyPanel != null && scope.selected != null &&
                scope.selected.TryGetComponent(out BattleBagItemSlotUI readySlot) && !readySlot.HasItem)
                hasConfirmTarget = false;
            bool controlTab = options != null && options.IsGamepadControlTab;
            bool lobbyPanel = (lobbyIconBar != null && scope != lobbyIconBar) || scope.readyPanel != null;
            bool recordCanConfirm = record == null || record.CanEnterGamepadView(scope.selected);
            bool inErosionRegion = scope.erosionCatalog != null && focusedLobbyIcon == null;
            // The opening panel's CanvasGroup still blocks target collection during its fade.
            bool previewCharacterMovement = scope.characterSetting != null &&
                openingLobbyPanelIcon != null && scope.lobbyPanelIcon == openingLobbyPanelIcon;
            bool inCultureTankRegion = scope.TryGetComponent(out LobbyCultureTankPanelPresenter cultureTank) &&
                focusedLobbyIcon == null;
            var recipeSlot = inCultureTankRegion && scope.selected != null
                ? scope.selected.GetComponent<CompoundRecipeMaterialInteraction>() : null;
            var storageSlot = inCultureTankRegion && scope.selected != null
                ? scope.selected.GetComponent<BattleBagItemSlotUI>() : null;
            bool cultureTankCanConfirm = !inCultureTankRegion ||
                (recipeSlot != null && recipeSlot.CanConfirm) ||
                (storageSlot != null && storageSlot.HasItem);
            if (pendingConfirmation == null && scope.battleSetting != null)
            {
                if (scope.primaryHint == null)
                    text += profile.Icon(profile.MainAction, pad) + " " + PadLabel("확인");
            }
            else if (pendingConfirmation != null ||
                (options == null && guide == null && hasConfirmTarget && !isMonsterTab && !IsEquippedRelicFocus &&
                 recordCanConfirm && cultureTankCanConfirm &&
                 (!inErosionRegion || scope.selected != null)) || controlTab)
            {
                string confirmLabel = pendingConfirmation != null ? "예" :
                    controlTab ? "변경" : focusedLobbyIcon != null ? "선택" :
                    isBattleBag ? bagSelectionLabel : isMap ? "선택" :
                    replacingSkill ? "교체" :
                    string.IsNullOrEmpty(scope.confirmLabel) ? "확인" : scope.confirmLabel;
                if (pendingConfirmation == null && scope.readyPanel != null && scope.selected != null &&
                    ((scope.selected.TryGetComponent(out LobbyConsumableSlotUI bagSlot) && bagSlot.WillUnequipOnConfirm) ||
                     (scope.selected.TryGetComponent(out CharBtn readyButton) && readyButton.WillRemoveFromPartyOnConfirm)))
                    confirmLabel = "해제";
                else if (pendingConfirmation == null && inErosionRegion)
                {
                    bool canDeselect = scope.regionIndex == 1 ||
                        (scope.selected.TryGetComponent(out ErosionDifficultyLevelItemUI level) && level.IsSelected);
                    confirmLabel = canDeselect ? "해제" : "선택";
                }
                else if (pendingConfirmation == null && inCultureTankRegion)
                {
                    bool registered = recipeSlot != null
                        ? recipeSlot.IsRegistered
                        : cultureTank.IsRecipeMaterialSelected(storageSlot.ItemId);
                    confirmLabel = registered ? "해제" : "선택";
                }
                GamepadButton selectionButton = pendingConfirmation != null ? profile.Confirm : GetSelectionButton(scope);
                text += profile.Icon(selectionButton, pad) + " " + PadLabel(confirmLabel);
            }
            else if (options != null)
            {
                text += profile.DpadHorizontalIcon(pad) + " " + PadLabel("변경");
            }
            string cancelLabel = pendingConfirmation != null ? "아니오" :
                scope.battle != null && !scope.battle.Targeting ? "예약 취소" : "취소";
            if (pendingConfirmation == null && (guide != null || isBattleBag || inErosionRegion || options != null ||
                (lobbyPanel && focusedLobbyIcon == null && !HasInnerSelection()) ||
                (record != null && (record.GamepadStartsInIconGrid ||
                 (scope.selected != null && scope.selected.TryGetComponent(out Button category) &&
                  record.GamepadCategories.Contains(category))))))
                cancelLabel = "나가기";
            if (pendingConfirmation != null || (CanCancelCurrentScope && !isBattleBag))
                text += (text.Length > 0 ? "   " : "") + profile.Icon(profile.Cancel, pad) + " " + PadLabel(cancelLabel);
            if (pendingConfirmation == null)
            {
                if (isMap)
                {
                    text += "   " + profile.LeftStickHorizontalIcon(pad) + " / " +
                        profile.DpadHorizontalIcon(pad) + " " + PadLabel("지도 이동");
                    if (targets.Count > 0)
                        text += "   " + (CanScrollBattleLog ? "" : profile.LeftStickVerticalIcon(pad) + " / ") +
                            profile.DpadVerticalIcon(pad) + " " + PadLabel("노드 선택");
                    if (scope.CanToggleMapErosionList)
                        text += "   " + profile.Icon(profile.RegionAction, pad) + " " + PadLabel(scope.mapErosionList.IsErosionOpen ? "지도 보기" : "침식도 보기");
                }
                else if (scope.relicRewardPanel != null)
                {
                    text += "   " + profile.DpadVerticalIcon(pad) + " " + PadLabel("캐릭터 이동");
                    text += "   " + profile.DpadHorizontalIcon(pad) + " " + PadLabel("유물 이동");
                }
                else if (options != null)
                    text += "   " + profile.DpadVerticalIcon(pad) + " " + PadLabel("이동");
                else if (guide == null && (previewCharacterMovement || targets.Count > 1 ||
                          (inErosionRegion && scope.regionIndex == 1 && targets.Count == 1)) &&
                         scope != lobbyIconBar && focusedLobbyIcon == null)
                {
                    string movementIcon = isMonsterTab
                        ? profile.LeftStickHorizontalIcon(pad) + " / " + profile.DpadHorizontalIcon(pad)
                        : isBattleBag || scope.battle != null
                        ? (CanScrollBattleLog ? profile.LeftStickHorizontalIcon(pad) : profile.LeftStickMovementIcon(pad)) + " / " + profile.MovementIcon(pad)
                        : scope.showHorizontalDpadHint || replacingSkill || IsChoosingReadyEquipmentTarget()
                        ? profile.DpadHorizontalIcon(pad)
                        : scope.showVerticalDpadHint ? profile.DpadVerticalIcon(pad) : profile.MovementIcon(pad);
                    text += "   " + movementIcon + " " + PadLabel("이동");
                }
                if (scope.battle == null && (lobbyIconBar == null || !lobbyIconBar.Visible) &&
                    ((scope.tabs.Length > 0 && !hasTabHints) ||
                     (scope.readyPanel == null && scope.erosionCatalog == null && !scope.switchRegionsWithLeftStick && scope.regions.Length > 1)))
                    text += "   " + profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Previous), pad) + "/" + profile.Icon(profile.GetBinding(GamepadControlProfile.Binding.Next), pad) + " " + PadLabel("전환");
                if (scope.battle == null && !isBattleBag && scope.readyPanel == null && scope.primaryHint == null && (scope.primaryUsesCancel ||
                    (!showResetHint && scope.primaryButton != null && GamepadNavigationScope.IsUsable(scope.primaryButton.gameObject))))
                {
                    text += "   " + profile.Icon(GetPrimaryActionButton(scope), pad) + " " + PadLabel(scope.primaryLabel);
                }
                if (scope.battle == null && scope.secondaryHint == null && scope.secondaryButton != null &&
                    GamepadNavigationScope.IsUsable(scope.secondaryButton.gameObject))
                    text += "   " + profile.Icon(profile.MainAction, pad) + " " + PadLabel(scope.secondaryLabel);
                if (inErosionRegion || (scope.switchRegionsWithLeftStick && focusedLobbyIcon == null))
                    text += "   " + profile.Icon(profile.RegionAction, pad) + " " + PadLabel("영역 전환");

            }
            if (menuButtonHint == null && showMenuHint)
                text += (text.Length > 0 ? "   " : "") + menuIcon + " " + PadLabel("메뉴");
            if (pendingConfirmation == null && record != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) + (record.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && scope.readyPanel != null && scope.equipmentSelection != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) + (scope.equipmentSelection.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && inErosionRegion)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (erosion.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && focusedLobbyIcon == null && relicShop != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (relicShop.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && focusedLobbyIcon == null && cultureTankPanel != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (cultureTankPanel.ShowingStorageEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && scope.eventShop != null && targets.Count > 0)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (scope.eventShop.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && isBattleBag)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (bag.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && isMonsterTab)
                text += "   " + profile.Icon(profile.EffectAction, pad) + " " +
                    PadLabel(monsterContent.ShowingGamepadEffects ? "효과 끄기" : "효과 보기") + StatusHoldPrompt(pad);
            if (pendingConfirmation == null && (isBattleBag || isMonsterTab))
                text += BattleHudShortcutPromptText(pad);
            if (pendingConfirmation == null && scope.relicRewardPanel != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (scope.relicRewardPanel.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && rewardSkills != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (rewardSkills.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && scope.battleSetting != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (scope.battleSetting.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && focusedLobbyIcon == null && scope.characterSetting != null)
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (scope.characterSetting.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기"));
            if (pendingConfirmation == null && scope.battle != null)
            {
                string horizontalMovement = profile.LeftStickMovementIcon(pad) + " / " + profile.DpadHorizontalIcon(pad);
                if (scope.battle.IsSelectingConsumable)
                    text = horizontalMovement + " " + PadLabel("이동") + "   " + profile.Icon(profile.Confirm, pad) + " " + PadLabel("사용");
                else if (scope.battle.IsInspectingTimelineOrders)
                    text = horizontalMovement + " " + PadLabel("슬롯 이동") + "   " +
                        profile.Icon(profile.RegionAction, pad) + " " + PadLabel("영역 전환") + "   " + profile.Icon(profile.Cancel, pad) + " " + PadLabel("돌아가기");
                if (!scope.battle.IsSelectingConsumable && !scope.battle.Targeting)
                    text += BattleHudShortcutPromptText(pad);
                text += "   " + profile.Icon(profile.EffectAction, pad) +
                    (scope.battle.ShowingGamepadEffects ? " " + PadLabel("효과 끄기") : " " + PadLabel("효과 보기")) + StatusHoldPrompt(pad);
            }
            if (CanScrollBattleLog)
                text += "   " + profile.LeftStickVerticalIcon(pad) + " " + PadLabel("로그 스크롤");
            if (prompt.text != text) LocaleTMPFontGuard.SetText(prompt, text);
        }
        if (focusFrame == null) return;
        if (!profile.showFocusFrame || UsingGamepadPointer || scope.eventShop != null)
        {
            focusFrame.gameObject.SetActive(false);
            return;
        }
        var selected = IsInBattleMenu ? battleMenuTargets[battleMenuIndex]?.Button?.gameObject :
            scope.battle != null && scope.battle.Targeting ? null : scope.selected;
        var rect = selected != null ? selected.transform as RectTransform : null;
        focusFrame.gameObject.SetActive(rect != null && pendingConfirmation == null);
        if (rect == null) return;
        Vector3[] corners = new Vector3[4]; rect.GetWorldCorners(corners);
        var parent = focusFrame.parent as RectTransform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, RectTransformUtility.WorldToScreenPoint(CameraFor(selected), corners[0]), null, out Vector2 min);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, RectTransformUtility.WorldToScreenPoint(CameraFor(selected), corners[2]), null, out Vector2 max);
        focusFrame.anchoredPosition = (min + max) * 0.5f;
        focusFrame.sizeDelta = max - min + Vector2.one * 8f;
    }
}

internal static class GamepadControlActivity
{
    public static bool ExistsButtonPress(this UnityEngine.InputSystem.Utilities.ReadOnlyArray<UnityEngine.InputSystem.InputControl> controls)
    {
        foreach (var control in controls)
            if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.wasPressedThisFrame) return true;
        return false;
    }
}
