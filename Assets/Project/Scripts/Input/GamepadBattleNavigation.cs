using UnityEngine;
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
    public void CollectConsumableTargets(System.Collections.Generic.List<GameObject> targets)
    {
        targets.Clear();
        if (consumables != null) consumables.CollectGamepadTargets(targets);
    }
    int partyIndex;
    int gridIndex = -1;
    bool wasTargeting;
    readonly System.Collections.Generic.List<GameObject> regionTargets = new System.Collections.Generic.List<GameObject>();
    public bool Targeting => reservation != null && reservation.IsGridSelectionActive();
    public void CollectTimelineTargets(System.Collections.Generic.List<GameObject> targets)
    {
        targets.Clear();
        if (timeline == null || scope.regions.Length < 2 || scope.regions[1] == null) return;
        foreach (var group in scope.regions[1].GetComponentsInChildren<BattleTimelineGroupUI>())
        {
            if (group.SlotIndex != timeline.ActiveSlotIndex) continue;
            foreach (var order in group.GetComponentsInChildren<TimelineOrderClickTarget>())
                if (order.HasAction && GamepadNavigationScope.IsUsable(order.gameObject)) targets.Add(order.gameObject);
            if (targets.Count == 0 && GamepadNavigationScope.IsUsable(group.gameObject)) targets.Add(group.gameObject);
            return;
        }
    }
    void FocusTimelineSlot()
    {
        if (scope.regions.Length < 2 || scope.regions[1] == null) return;
        foreach (var slot in scope.regions[1].GetComponentsInChildren<ReserveTurnSlotUI>())
            if (slot.SlotIndex == timeline.ActiveSlotIndex) { scope.selected = slot.gameObject; return; }
    }
    public bool Handle(Gamepad pad, GamepadControlProfile profile, Vector2Int direction)
    {
        if (timeline == null || !timeline.IsPlayerReservationInputActive) return true;
        if (Targeting)
        {
            if (!wasTargeting)
            {
                gridIndex = reservation.GamepadInitialGrid;
                if (grid != null && !reservation.GamepadCanSelectGrid(gridIndex))
                    for (int i = 0; i < grid.Width * grid.Height; i++)
                        if (reservation.GamepadCanSelectGrid(i)) { gridIndex = i; break; }
            }
            wasTargeting = true;
            if (profile.Pressed(pad, profile.Cancel))
            {
                timeline.CancelPendingActionSelection();
                wasTargeting = false; scope.regionIndex = 0; scope.selected = null;
                return true;
            }
            if (grid == null) return true;
            if (direction != Vector2Int.zero)
            {
                // Grid rows increase downward; stick up must move to the previous row.
                direction = new Vector2Int(direction.x, -direction.y);
                var origin = grid.IndexToCoord(Mathf.Max(0, gridIndex));
                float best = float.PositiveInfinity;
                int next = gridIndex;
                for (int i = 0; i < grid.Width * grid.Height; i++)
                {
                    if (!reservation.GamepadCanSelectGrid(i)) continue;
                    Vector2 offset = grid.IndexToCoord(i) - origin;
                    float forward = Vector2.Dot(offset, direction);
                    if (forward <= 0) continue;
                    float score = forward + Mathf.Abs(offset.x * direction.y - offset.y * direction.x) * 3f;
                    if (score < best) { best = score; next = i; }
                }
                gridIndex = next;
            }
            reservation.GamepadHover(gridIndex);
            if (profile.Pressed(pad, profile.Confirm)) reservation.GamepadConfirm(gridIndex);
            return true;
        }
        wasTargeting = false;
        if (scope.regionIndex == 2)
        {
            scope.Collect(regionTargets);
            if (regionTargets.Count == 0) { scope.regionIndex = 0; scope.selected = null; }
        }
        if (scope.regionIndex == 1 && profile.Pressed(pad, profile.Confirm))
        { scope.regionIndex = 0; scope.selected = null; return true; }
        if (profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Previous)) || profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Next)))
        {
            int delta = profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Previous)) ? -1 : 1;
            if (scope.regionIndex == 1)
            { timeline.MoveSelectedTimelineSlot(delta); FocusTimelineSlot(); return true; }
            if (characters != null)
            {
                for (int i = 0; i < 3; i++) if (characters.GetPartyRuntime(i) == timeline.SelectedCharacter) partyIndex = i;
                for (int i = 0; i < 3; i++) { partyIndex = (partyIndex + delta + 3) % 3; if (characters.SelectPartyIndex(partyIndex)) break; }
            }
            return true;
        }
        if (profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.ChangeRegion)))
        {
            for (int i = 0; i < scope.regions.Length; i++)
            {
                scope.regionIndex = (scope.regionIndex + 1) % scope.regions.Length;
                scope.Collect(regionTargets);
                if (regionTargets.Count > 0) break;
            }
            scope.selected = null;
            if (scope.regionIndex == 1) FocusTimelineSlot();
            return true;
        }
        if (profile.Pressed(pad, profile.Cancel)) { timeline.CancelLatestPlayerReservation(); return true; }
        // Directional navigation within the timeline is handled by the router;
        // shoulder buttons alone change the active timeline slot.
        return false;
    }
}
