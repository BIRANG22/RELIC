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
    internal bool ShowingGamepadEffects { get; private set; }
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

    internal bool ToggleTimelineOrderFocus(Gamepad pad)
    {
        if (!leftStickTimelineFocus || !pad.leftStickButton.wasPressedThisFrame || !IsReservationInputActive ||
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
        if (IsInspectingTimelineOrders && (profile.Pressed(pad, profile.Confirm) || profile.Pressed(pad, profile.Cancel)))
        {
            ExitTimelineOrderFocus();
            return true;
        }
        if (HandleMainAction(pad[profile.MainAction]))
            return true;
        if (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame)
        {
            int delta = pad.leftShoulder.wasPressedThisFrame ? -1 : 1;
            MoveTimelineSlot(delta, focusLastOrder: false);
            return true;
        }
        if (profile.Pressed(pad, profile.Cancel)) { timeline.CancelLatestPlayerReservation(); return true; }
        if (!IsInspectingTimelineOrders) return false;
        if (direction.x != 0) MoveTimelineOrderFocus(direction.x);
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

    private struct GridUnitEntry
    {
        public BattleCharacter Character;
        public Relic.Gameplay.Monster.MonsterUnit Monster;
        public int GridIndex;
    }
    private readonly List<GridUnitEntry> gridUnitBuffer = new List<GridUnitEntry>();

    // LT / RT: 살아 있는 캐릭터와 몬스터를 현재 그리드 위치 기준 왼쪽→오른쪽(같은 열은 위→아래)으로 줄 세워
    // 지금 선택된 대상의 이전/다음 대상을 선택합니다. 끝에서는 반대쪽 끝으로 넘어갑니다.
    internal void CycleGridUnitSelection(int step)
    {
        if (grid == null || step == 0) return;
        gridUnitBuffer.Clear();
        foreach (BattleCharacter character in FindObjectsByType<BattleCharacter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (character != null && character.RuntimeData != null && !character.RuntimeData.IsDead && character.CurrentGridIndex >= 0)
                gridUnitBuffer.Add(new GridUnitEntry { Character = character, GridIndex = character.CurrentGridIndex });
        foreach (Relic.Gameplay.Monster.MonsterUnit monster in FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead && monster.MainGridIndex >= 0)
                gridUnitBuffer.Add(new GridUnitEntry { Monster = monster, GridIndex = monster.MainGridIndex });
        int count = gridUnitBuffer.Count;
        if (count == 0) return;

        gridUnitBuffer.Sort((a, b) =>
        {
            Vector2Int ca = grid.IndexToCoord(a.GridIndex);
            Vector2Int cb = grid.IndexToCoord(b.GridIndex);
            int compare = ca.x.CompareTo(cb.x);
            return compare != 0 ? compare : ca.y.CompareTo(cb.y);
        });

        Relic.Gameplay.Monster.MonsterUnit selectedMonster = Relic.Gameplay.Monster.MonsterUnit.CurrentInfoSelectedMonster;
        Relic.Gameplay.Data.CharacterRuntimeData selectedCharacter = timeline != null ? timeline.SelectedCharacter : null;
        int current = -1;
        for (int i = 0; i < count; i++)
        {
            GridUnitEntry entry = gridUnitBuffer[i];
            bool isCurrent = selectedMonster != null
                ? entry.Monster == selectedMonster
                : entry.Character != null && selectedCharacter != null && entry.Character.CharacterId == selectedCharacter.CharacterId;
            if (isCurrent) { current = i; break; }
        }

        // 선택할 수 없는 캐릭터(조작 권한 없음 등)는 건너뛰고 다음 대상을 찾습니다.
        int index = current;
        for (int attempt = 0; attempt < count; attempt++)
        {
            index = index < 0 ? (step > 0 ? 0 : count - 1) : ((index + step) % count + count) % count;
            if (index == current) return;
            GridUnitEntry target = gridUnitBuffer[index];
            if (target.Monster != null)
            {
                target.Monster.SelectForInfoFromTimeline();
                return;
            }
            if (target.Character != null && characters != null && characters.SelectPartyCharacter(target.Character.RuntimeData))
                return;
        }
    }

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

        bool isHold = Time.unscaledTime - effectHoldStartedAt >= Mathf.Max(0.1f, statusEffectHoldDuration);
        if (button.isPressed)
        {
            if (isHold && characters != null) characters.SetGamepadStatusPreview(true);
            return false;
        }

        ResetEffectHold();
        if (isHold || !button.wasReleasedThisFrame) return false;

        ShowingGamepadEffects = !ShowingGamepadEffects;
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
