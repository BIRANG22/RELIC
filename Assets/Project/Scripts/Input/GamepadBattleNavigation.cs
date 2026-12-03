using UnityEngine;
using UnityEngine.InputSystem;

public sealed class GamepadBattleNavigation : MonoBehaviour
{
    public BattleCharacterPanelUI characters;
    public BattleTimelineController timeline;
    public PlayerSkillReservationController reservation;
    public GridManager grid;
    public GamepadNavigationScope scope;
    int partyIndex;
    int gridIndex = -1;
    bool wasTargeting;
    public bool Targeting => reservation != null && reservation.IsGridSelectionActive();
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
            if (profile.Pressed(pad, profile.Cancel)) { timeline.CancelPendingActionSelection(); wasTargeting = false; return true; }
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
        if (profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Previous)) || profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Next)))
        {
            int delta = profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.Previous)) ? -1 : 1;
            if (characters != null)
            {
                for (int i = 0; i < 3; i++) if (characters.GetPartyRuntime(i) == timeline.SelectedCharacter) partyIndex = i;
                for (int i = 0; i < 3; i++) { partyIndex = (partyIndex + delta + 3) % 3; if (characters.SelectPartyIndex(partyIndex)) break; }
            }
            return true;
        }
        if (profile.Pressed(pad, profile.GetBinding(GamepadControlProfile.Binding.ChangeRegion)))
        { scope.regionIndex = scope.regionIndex == 0 ? 1 : 0; scope.selected = null;
            if (scope.regionIndex == 1) FocusTimelineSlot(); return true; }
        if (scope.regionIndex == 1 && direction.x != 0) { timeline.MoveSelectedTimelineSlot(direction.x); FocusTimelineSlot(); return true; }
        return false;
    }
}
