using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public sealed class GamepadBattleNavigation : MonoBehaviour
{
    public BattleCharacterPanelUI characters;
    public BattleTimelineController timeline;
    public PlayerSkillReservationController reservation;
    public GridManager grid;
    public GamepadNavigationScope scope;
    public BattleConsumablePanelUI consumables;
    public bool IsConsumableTarget(GameObject target) => consumables != null && consumables.IsGamepadSlot(target);
    public void CollectConsumableTargets(List<GameObject> targets)
    {
        targets.Clear();
        if (consumables != null) consumables.CollectGamepadTargets(targets);
    }
    private const int TimelineOrderRegion = 1;
    internal const int ConsumableRegion = 2;
    private GameObject timelineReturnTarget;
    private GameObject lastTimelineTarget;
    internal bool IsInspectingTimelineOrders => scope != null && scope.regionIndex == TimelineOrderRegion;
    private int returnRegion;
    private GameObject returnTarget;
    internal bool IsSelectingConsumable => scope.regionIndex == ConsumableRegion;
    internal bool ShowingGamepadEffects => BattleHudTabGroup.ShowingGamepadEffects;
    private bool reservationFocusPending = true;
    private bool reservationInputWasActive;

    [Tooltip("켜면 예전처럼 L3로 타임라인 슬롯 영역에 들어갑니다. 끄면 L3는 HUD 탭 전환에 씁니다.")]
    [SerializeField] private bool leftStickTimelineFocus = false;
    [SerializeField] private TMP_Text endTurnHoldHint;
    [SerializeField] private Image endTurnHoldFill;
    [SerializeField, Min(0.1f)] private float endTurnHoldDuration = 0.5f;
    private float endTurnHoldStartedAt = -1f;
    private bool endTurnHoldCanComplete;

    [SerializeField, Min(0.1f)] private float statusEffectHoldDuration = 0.5f;
    private float effectHoldStartedAt = -1f;
    internal float StatusHoldProgress => effectHoldStartedAt < 0f ? 0f :
        Mathf.Clamp01((Time.unscaledTime - effectHoldStartedAt) / Mathf.Max(0.1f, statusEffectHoldDuration));

    private bool CanUseBattleShortcuts => IsReservationInputActive && !UIPanelButton.IsMenuPanelOpen &&
        !TutorialGuideController.IsModalOpen && UIManager.Instance?.IsConfirmDialogOpen != true;

    internal TMP_Text EndTurnHoldHint => endTurnHoldHint;
    internal bool IsReservationInputActive => timeline != null && timeline.IsPlayerReservationInputActive;
    internal bool CanHoldEndTurn => CanUseBattleShortcuts && !Targeting && !IsSelectingConsumable &&
        TutorialBattleSequence.CanClickTutorialEndTurn() && BattleFirstTutorialController.CanExecuteEndTurn &&
        scope.primaryButton != null && scope.primaryButton.isActiveAndEnabled && scope.primaryButton.IsInteractable();
    int gridIndex = -1;
    bool wasTargeting;
    readonly List<GameObject> regionTargets = new List<GameObject>();
    private readonly List<TimelineOrderClickTarget> timelineOrders = new List<TimelineOrderClickTarget>();
    public bool Targeting => reservation != null && reservation.IsGridSelectionActive();
    internal bool UsesPartyDirections => CanUseBattleShortcuts && characters != null &&
        !Targeting && !IsSelectingConsumable && !IsInspectingTimelineOrders;

    internal bool IsMoveTargeting => Targeting && reservation.IsMoveSkillSelectionActive();
    private void OnEnable()
    {
        reservationInputWasActive = false;
        RequestReservationFocus();
        BattleTurnExecutor.PlayerTurnReturned += RequestReservationFocus;
    }

    private void OnDisable()
    {
        BattleTurnExecutor.PlayerTurnReturned -= RequestReservationFocus;
        CancelGamepadMovePath();
        ResetEffectHold();
    }

    private void RequestReservationFocus()
    {
        reservationFocusPending = true;
        if (scope == null) return;
        ExitConsumableSelection();
        ExitTimelineOrderFocus();
        lastTimelineTarget = null;
    }

    internal void CancelGamepadMovePath()
    {
        if (reservation != null) reservation.CancelGamepadMovePath();
        wasTargeting = false;
    }

    internal bool TryRestoreReservationFocus(List<GameObject> targets)
    {
        bool reservationInputActive = IsReservationInputActive;
        if (reservationInputActive && !reservationInputWasActive)
            reservationFocusPending = true;
        reservationInputWasActive = reservationInputActive;

        if (!reservationFocusPending || !reservationInputActive ||
            Targeting || IsSelectingConsumable || !targets.Contains(scope.firstSelection))
            return false;

        reservationFocusPending = false;
        scope.selected = scope.firstSelection;
        return true;
    }

    public void CollectTimelineTargets(List<GameObject> targets)
    {
        targets.Clear();
        if (timeline == null || scope.regions.Length <= TimelineOrderRegion || scope.regions[TimelineOrderRegion] == null)
            return;

        // The trailing decorations reuse the same slot indexes and swap roles each turn.
        BattleTimelineGroupUI group = timeline.GetActiveSlotGroupForGamepad();
        if (group == null || !group.gameObject.activeInHierarchy)
            return;

        group.GetComponentsInChildren(false, timelineOrders);
        timelineOrders.Sort((a, b) => a.OrderIndex.CompareTo(b.OrderIndex));
        foreach (var order in timelineOrders)
            if (order.HasAction && GamepadNavigationScope.IsUsable(order.gameObject))
                targets.Add(order.gameObject);

        if (targets.Count == 0 && group.TryGetComponent<ReserveTurnSlotUI>(out _) &&
            GamepadNavigationScope.IsUsable(group.gameObject))
            targets.Add(group.gameObject);
    }

    internal bool ToggleTimelineOrderFocus(Gamepad pad, GamepadControlProfile profile)
    {
        if (!leftStickTimelineFocus || !profile.Pressed(pad, profile.RegionAction) || !IsReservationInputActive ||
            Targeting || IsSelectingConsumable)
            return false;

        if (IsInspectingTimelineOrders)
        {
            ExitTimelineOrderFocus();
            return true;
        }

        if (scope.regions.Length <= TimelineOrderRegion ||
            scope.regions[TimelineOrderRegion] == null ||
            !scope.regions[TimelineOrderRegion].gameObject.activeInHierarchy)
            return false;

        CollectTimelineTargets(regionTargets);
        timelineReturnTarget = scope.selected;
        scope.regionIndex = TimelineOrderRegion;
        scope.selected = regionTargets.Contains(lastTimelineTarget)
            ? lastTimelineTarget
            : regionTargets.Count > 0 ? regionTargets[0] : null;
        return true;
    }

    // Active has a vertical command column and a horizontal skill row.
    // A missing edge keeps focus in place instead of falling back to spatial navigation.
    internal GameObject GetActiveNeighbor(Vector2Int direction, List<GameObject> targets)
    {
        GameObject current = scope.selected;
        if (current == null || scope.CurrentRoot == null) return null;
        string next = (current.name, direction.x, direction.y) switch
        {
            ("Move", 0, -1) => "Flip",
            ("Flip", 0, 1) => "Move",
            ("Flip", 0, -1) => "Cancel",
            ("Cancel", 0, 1) => "Flip",
            ("Move" or "Flip" or "Cancel", 1, 0) => "Skill01",
            ("Skill01", -1, 0) => "Move",
            ("Skill01", 1, 0) => "Skill02",
            ("Skill02", -1, 0) => "Skill01",
            ("Skill02", 1, 0) => "Skill03",
            ("Skill03", -1, 0) => "Skill02",
            ("Skill03", 1, 0) => "Ultimate",
            ("Ultimate", -1, 0) => "Skill03",
            _ => null
        };
        if (next == null) return null;
        Transform target = scope.CurrentRoot.Find(next);
        return target != null && targets.Contains(target.gameObject) ? target.gameObject : null;
    }

    private void MoveTimelineOrderFocus(int delta)
    {
        CollectTimelineTargets(regionTargets);
        int current = regionTargets.IndexOf(scope.selected);
        if (current < 0 && regionTargets.Count > 0)
        {
            scope.selected = regionTargets[0];
            return;
        }

        int adjacent = current + delta;
        if (adjacent >= 0 && adjacent < regionTargets.Count)
            scope.selected = regionTargets[adjacent];
        else
            MoveTimelineSlot(delta, focusLastOrder: delta < 0);
    }

    private void MoveTimelineSlot(int delta, bool focusLastOrder)
    {
        int previousIndex = timeline.ActiveSlotIndex;
        timeline.MoveTimelineSlotWithGamepad(delta);
        if (!IsInspectingTimelineOrders || timeline.ActiveSlotIndex == previousIndex) return;

        CollectTimelineTargets(regionTargets);
        scope.selected = regionTargets.Count == 0 ? null :
            regionTargets[focusLastOrder ? regionTargets.Count - 1 : 0];
    }

    internal void ExitTimelineOrderFocus()
    {
        if (!IsInspectingTimelineOrders) return;
        lastTimelineTarget = scope.selected;
        scope.regionIndex = 0;
        scope.selected = timelineReturnTarget;
        timelineReturnTarget = null;
    }

    public bool Handle(Gamepad pad, GamepadControlProfile profile, Vector2Int direction)
    {
        if (!CanUseBattleShortcuts || Targeting || IsSelectingConsumable)
            ResetEndTurnHold();
        if (!IsReservationInputActive)
        {
            ExitConsumableSelection();
            ExitTimelineOrderFocus();
            CancelGamepadMovePath();
            return true;
        }
        if (Targeting)
        {
            if (profile.Pressed(pad, profile.Cancel))
            {
                GameObject returnFocus = reservation.IsMoveSkillSelectionActive() && characters != null
                    ? characters.MoveFocusTarget
                    : scope.selected;
                timeline.CancelPendingActionSelection();
                CancelGamepadMovePath();
                scope.regionIndex = 0;
                scope.selected = returnFocus;
                return true;
            }

            // The grid uses down-positive rows for both kinds of targeting.
            Vector2Int gridDirection = new Vector2Int(direction.x, -direction.y);
            bool confirm = profile.Pressed(pad, profile.Confirm);
            if (reservation.IsMoveSkillSelectionActive())
            {
                wasTargeting = false;
                reservation.HandleGamepadMovePath(gridDirection, confirm);
                return true;
            }

            if (!wasTargeting)
            {
                gridIndex = reservation.GamepadInitialGrid;
                if (grid != null && !reservation.GamepadCanSelectGrid(gridIndex))
                    for (int i = 0; i < grid.Width * grid.Height; i++)
                        if (reservation.GamepadCanSelectGrid(i)) { gridIndex = i; break; }
            }
            wasTargeting = true;
            if (grid == null) return true;
            if (gridDirection != Vector2Int.zero)
            {
                var origin = grid.IndexToCoord(Mathf.Max(0, gridIndex));
                float best = float.PositiveInfinity;
                int next = gridIndex;
                for (int i = 0; i < grid.Width * grid.Height; i++)
                {
                    if (!reservation.GamepadCanSelectGrid(i)) continue;
                    Vector2 offset = grid.IndexToCoord(i) - origin;
                    float forward = Vector2.Dot(offset, gridDirection);
                    if (forward <= 0) continue;
                    float score = forward + Mathf.Abs(offset.x * gridDirection.y - offset.y * gridDirection.x) * 3f;
                    if (score < best) { best = score; next = i; }
                }
                gridIndex = next;
            }
            reservation.GamepadHover(gridIndex);
            if (confirm) reservation.GamepadConfirm(gridIndex);
            return true;
        }
        wasTargeting = false;
        if (IsSelectingConsumable)
            return HandleConsumableSelection(pad, profile, direction.x);
        if (UsesPartyDirections && HandlePartyDirection(pad, null, profile)) return true;
        if (IsInspectingTimelineOrders && (profile.Pressed(pad, profile.Confirm) || profile.Pressed(pad, profile.Cancel)))
        {
            ExitTimelineOrderFocus();
            return true;
        }
        if (HandleMainAction(pad[profile.MainAction]))
            return true;
        if (HandleTimelineShoulders(pad)) return true;
        if (profile.Pressed(pad, profile.Cancel)) { timeline.CancelLatestPlayerReservation(); return true; }
        if (!IsInspectingTimelineOrders) return false;
        if (direction.x != 0) MoveTimelineOrderFocus(direction.x);
        return true;
    }

    internal bool HandleOtherHudTabInput(Gamepad pad, BattleHudTabGroup tabs, GamepadControlProfile profile)
    {
        if (!CanUseBattleShortcuts || Targeting) return false;
        if (!tabs.Locked && characters != null && HandlePartyDirection(pad, tabs, profile)) return true;
        return HandleTimelineShoulders(pad);
    }

    private bool HandlePartyDirection(Gamepad pad, BattleHudTabGroup tabs, GamepadControlProfile profile)
    {
        var cycle = profile.GetBinding(GamepadControlProfile.Binding.CycleCharacter);
        if (cycle != GamepadControlProfile.Unassigned && pad[cycle].wasPressedThisFrame)
        {
            if (characters.SelectNextPartyCharacter() && tabs != null && tabs.CurrentIndex != 0)
                tabs.Show(0);
            return true;
        }
        int index = -1;
        for (int i = 0; i < 3; i++)
        {
            var button = profile.PartyButton(i);
            if (button == GamepadControlProfile.Unassigned || !pad[button].wasPressedThisFrame) continue;
            index = i;
            break;
        }
        if (index < 0) return false;
        if (characters.SelectPartyIndex(index) && tabs != null && tabs.CurrentIndex != 0)
            tabs.Show(0);
        return true;
    }

    private bool HandleTimelineShoulders(Gamepad pad)
    {
        if (!pad.leftShoulder.wasPressedThisFrame && !pad.rightShoulder.wasPressedThisFrame) return false;
        MoveTimelineSlot(pad.leftShoulder.wasPressedThisFrame ? -1 : 1, focusLastOrder: false);
        return true;
    }

    private bool HandleMainAction(UnityEngine.InputSystem.Controls.ButtonControl button)
    {
        if (!CanUseBattleShortcuts) return false;

        if (button.wasPressedThisFrame)
        {
            endTurnHoldStartedAt = Time.unscaledTime;
            endTurnHoldCanComplete = CanHoldEndTurn;
        }

        if (endTurnHoldStartedAt < 0f) return button.isPressed;

        endTurnHoldCanComplete &= CanHoldEndTurn;
        float elapsed = Time.unscaledTime - endTurnHoldStartedAt;
        float duration = Mathf.Max(0.1f, endTurnHoldDuration);
        bool released = button.wasReleasedThisFrame;
        if (!button.isPressed)
        {
            bool endTurn = released && elapsed >= duration && endTurnHoldCanComplete;
            ResetEndTurnHold();
            if (endTurn)
                scope.primaryButton.onClick.Invoke();
            // X 짧게 누르기는 동작하지 않습니다. (탭 전환은 L3, 캐릭터 선택은 LT / RT)
            return true;
        }

        if (endTurnHoldFill != null)
            endTurnHoldFill.fillAmount = endTurnHoldCanComplete ? Mathf.Clamp01(elapsed / duration) : 0f;

        if (elapsed >= duration && endTurnHoldCanComplete)
        {
            endTurnHoldStartedAt = -1f;
            scope.primaryButton.onClick.Invoke();
        }
        return true;
    }

    // 라우터가 X(주 동작)를 이 스크립트에 맡길지 판단할 때 씁니다. (배틀 탭 예약 입력 중)
    internal bool HandlesMainAction => CanUseBattleShortcuts && !Targeting && !IsSelectingConsumable;

    // 가방 / 몬스터 탭이 앞에 있을 때 라우터가 X 홀드 턴 종료를 맡깁니다. (짧게 누르기는 동작 없음)
    internal bool HandleEndTurnHoldFromHudTab(UnityEngine.InputSystem.Controls.ButtonControl button) =>
        !Targeting && !IsSelectingConsumable && HandleMainAction(button);

    // 턴 종료 홀드 진행도 (0~1). 홀드 중이 아니면 0입니다. (EndButton 회전 연출 ButtonHoverRotate에서 사용)
    internal float EndTurnHoldProgress => endTurnHoldStartedAt < 0f || !endTurnHoldCanComplete ? 0f
        : Mathf.Clamp01((Time.unscaledTime - endTurnHoldStartedAt) / Mathf.Max(0.1f, endTurnHoldDuration));

    internal void ResetEndTurnHold()
    {
        endTurnHoldStartedAt = -1f;
        endTurnHoldCanComplete = false;
        if (endTurnHoldFill != null) endTurnHoldFill.fillAmount = 0f;
    }

    internal bool HandleEffectAction(UnityEngine.InputSystem.Controls.ButtonControl button)
    {
        if (!CanUseBattleShortcuts)
        {
            ResetEffectHold();
            return false;
        }

        if (button.wasPressedThisFrame)
            effectHoldStartedAt = Time.unscaledTime;
        if (effectHoldStartedAt < 0f) return false;

        bool isHold = StatusHoldProgress >= 1f;
        if (button.isPressed)
        {
            if (isHold && characters != null) characters.SetGamepadStatusPreview(true);
            return false;
        }

        ResetEffectHold();
        if (isHold || !button.wasReleasedThisFrame) return false;

        BattleHudTabGroup.ToggleGamepadEffects();
        return true;
    }

    internal void ResetEffectHold()
    {
        effectHoldStartedAt = -1f;
        if (characters != null) characters.SetGamepadStatusPreview(false);
    }

    private bool HandleConsumableSelection(Gamepad pad, GamepadControlProfile profile, int horizontal)
    {
        if (IsSelectingConsumable)
        {
            if (!pad.leftTrigger.isPressed)
            {
                ExitConsumableSelection();
                return true;
            }

            CollectConsumableTargets(regionTargets);
            if (regionTargets.Count == 0)
            {
                ExitConsumableSelection();
                return true;
            }

            int index = regionTargets.IndexOf(scope.selected);
            scope.selected = regionTargets[index < 0 ? 0 : Mathf.Clamp(index + horizontal, 0, regionTargets.Count - 1)];
            if (profile.Pressed(pad, profile.Confirm))
                consumables.RequestGamepadUse(scope.selected);
            return true;
        }

        CollectConsumableTargets(regionTargets);
        if (regionTargets.Count == 0)
            return false;

        ResetEndTurnHold();
        returnRegion = scope.regionIndex;
        returnTarget = scope.selected;
        scope.regionIndex = ConsumableRegion;
        scope.selected = regionTargets[0];
        if (consumables != null) consumables.SetGamepadSelectionActive(true);
        return true;
    }

    internal void ExitConsumableSelection()
    {
        if (consumables != null) consumables.SetGamepadSelectionActive(false);
        if (!IsSelectingConsumable) return;
        scope.regionIndex = returnRegion;
        scope.selected = returnTarget;
        returnTarget = null;
    }
}
