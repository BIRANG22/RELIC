using System;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class BattleMonsterTurnPlanner
{
    private sealed class LinkedMoveRequest
    {
        public readonly MonsterUnit Unit;
        public readonly MonsterAILinkedMove Plan;
        public readonly MonsterSkillData Attack;
        public readonly MonsterSkillData Move;

        public LinkedMoveRequest(MonsterUnit unit, MonsterAILinkedMove plan, MonsterSkillDatabase skills)
        {
            Unit = unit;
            Plan = plan;
            Attack = string.IsNullOrEmpty(plan.AttackSkillId) ? null : skills.Get(plan.AttackSkillId);
            Move = string.IsNullOrEmpty(plan.MoveSkillId) ? null : skills.Get(plan.MoveSkillId);
        }

        public MonsterReservedCommand BuildMove(Vector2Int offset)
        {
            var command = new MonsterReservedCommand(Unit.RuntimeData, Move);
            command.SetMoveOffset(offset);
            BattleDirection direction = offset.x == 0 ? Unit.RuntimeData.Direction
                : offset.x > 0 ? BattleDirection.Right : BattleDirection.Left;
            command.SetForcedDirection(direction);
            return command;
        }
    }

    private void ReserveLinkedMonsterMoves(
        List<LinkedMoveRequest> requests, MonsterReservationOccupancy occupancy,
        List<MonsterReservedCommandPlan> plans)
    {
        if (requests.Count == 0 || timelineController == null)
            return;

        int firstSlot = GetMonsterMinimumSlotIndex();
        int endSlot = Mathf.Min(firstSlot + 3, timelineController.SlotCount);
        if (IsTutorialBattle1Map() && timelineController.SlotCount > 2)
        {
            firstSlot = 2;
            endSlot = 3;
        }

        if (firstSlot >= endSlot)
            return;

        var chosen = MonsterLinkedMoveScheduler.SelectMoves(firstSlot, endSlot, requests.Count, SelectOffset);
        var reserved = new HashSet<int>();
        foreach (var placement in chosen)
        {
            LinkedMoveRequest request = requests[placement.RequestIndex];
            ReserveAttack(request, placement.Slot);
            plans.Add(new MonsterReservedCommandPlan(
                placement.Slot, request.BuildMove(placement.Offset), followsLinkedAttack: request.Attack != null));
            request.Plan.OnMoveReserved?.Invoke();
            reserved.Add(placement.RequestIndex);
        }

        // An evasive attack can still be used when the retreat path stays blocked.
        for (int index = 0; index < requests.Count; index++)
        {
            if (reserved.Contains(index) || requests[index].Attack == null)
                continue;

            LinkedMoveRequest request = requests[index];
            int start = BattleRandom.Range(firstSlot, endSlot);
            for (int i = 0; i < endSlot - firstSlot; i++)
            {
                int slot = firstSlot + (start - firstSlot + i) % (endSlot - firstSlot);
                if (!IsSlotAvailableForMonster(request.Unit.RuntimeData, slot, plans))
                    continue;
                ReserveAttack(request, slot);
                break;
            }
        }

        Vector2Int SelectOffset(
            int index, int slot, IReadOnlyList<MonsterLinkedMoveScheduler.Placement> earlier,
            Predicate<Vector2Int> isNewCandidate)
        {
            LinkedMoveRequest request = requests[index];
            if (request.Move == null || !IsSlotAvailableForMonster(request.Unit.RuntimeData, slot, plans))
                return Vector2Int.zero;

            var projectedPlans = new List<MonsterReservedCommandPlan>(plans);
            foreach (var placement in earlier)
                projectedPlans.Add(new MonsterReservedCommandPlan(
                    placement.Slot, requests[placement.RequestIndex].BuildMove(placement.Offset)));

            Dictionary<MonsterUnit, Vector2Int> departures = occupancy.ProjectBeforeSlot(slot, projectedPlans);
            // A linked attack and move occupy both monster command positions in a slot.
            MonsterReservedCommand attack = request.Attack != null
                ? new MonsterReservedCommand(request.Unit.RuntimeData, request.Attack) : null;
            if (attack != null && projectedPlans.Exists(planned => planned.SlotIndex == slot))
                return Vector2Int.zero;

            return request.Plan.SelectOffset(offset =>
            {
                if (!isNewCandidate(offset) ||
                    (attack != null && !timelineController.CanMonsterUseSlot(slot, attack, request.BuildMove(offset))) ||
                    occupancy.WouldCollide(request.Unit, offset, slot, projectedPlans, departures, checkPlayerCells: true))
                    return false;

                Vector2Int reachable = occupancy.Trace(request.Unit, offset, departures);
                return reachable != Vector2Int.zero && (!request.Plan.RequireFullMove || reachable == offset);
            });
        }

        void ReserveAttack(LinkedMoveRequest request, int slot)
        {
            if (request.Attack == null)
                return;
            var command = BuildMonsterCommand(request.Unit, request.Attack, request.Plan.AttackAction);
            plans.Add(new MonsterReservedCommandPlan(slot, command));
        }
    }

    private sealed class MonsterReservationOccupancy
    {
        private readonly GridManager grid;
        private readonly Dictionary<MonsterRuntimeData, MonsterUnit> units = new();
        private readonly Dictionary<MonsterUnit, List<Vector2Int>> footprints = new();
        private readonly HashSet<Vector2Int> players = new();
        private readonly HashSet<Vector2Int> terrain = new();

        public MonsterReservationOccupancy(GridManager gridManager, List<MonsterUnit> monsters)
        {
            grid = gridManager;
            if (grid == null)
                return;

            foreach (MonsterUnit unit in monsters)
            {
                if (unit == null || unit.RuntimeData == null || unit.RuntimeData.IsDead ||
                    unit.MainGridIndex < 0)
                    continue;

                units[unit.RuntimeData] = unit;
                var cells = new List<Vector2Int>();
                foreach (int index in unit.OccupiedGridIndices)
                    if (index >= 0)
                        cells.Add(grid.IndexToCoord(index));
                if (cells.Count == 0)
                    cells.Add(grid.IndexToCoord(unit.MainGridIndex));
                footprints[unit] = cells;
            }

            foreach (BattleCharacter player in Object.FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
                if (player != null && player.CurrentGridIndex >= 0)
                    players.Add(grid.IndexToCoord(player.CurrentGridIndex));

            var effects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            if (effects != null)
            {
                for (int index = 0; index < grid.Width * grid.Height; index++)
                    if (effects.IsBlocked(index))
                        terrain.Add(grid.IndexToCoord(index));
            }
        }

        public Dictionary<MonsterUnit, Vector2Int> ProjectBeforeSlot(
            int slot, List<MonsterReservedCommandPlan> plans)
        {
            var departures = new Dictionary<MonsterUnit, Vector2Int>();
            for (int previousSlot = 0; previousSlot < slot; previousSlot++)
            {
                foreach (MonsterReservedCommandPlan planned in plans)
                {
                    if (planned.SlotIndex != previousSlot || !TryGetMovingUnit(planned.Command, out MonsterUnit unit))
                        continue;

                    // An immobilized unit cannot be assumed to vacate its cells.
                    if (unit.RuntimeData.StatusEffects?.Exists(
                        effect => effect != null && effect.EffectId == "E_Bondage" && effect.Stack > 0) == true)
                        continue;

                    Vector2Int moved = Trace(unit, planned.Command.MoveOffset, departures);
                    if (moved != Vector2Int.zero)
                        departures[unit] = OffsetOf(unit, departures) + moved;
                }
            }
            return departures;
        }

        public Vector2Int Trace(MonsterUnit mover, Vector2Int offset, Dictionary<MonsterUnit, Vector2Int> departures)
        {
            if (grid == null || !footprints.TryGetValue(mover, out List<Vector2Int> footprint))
                return Vector2Int.zero;

            return ProjectReservedMoveOffset(
                footprint, OffsetOf(mover, departures), offset,
                cell => grid.IsValidCoord(cell) && !terrain.Contains(cell) &&
                        !players.Contains(cell) && !IsOccupiedByOther(cell, mover, departures));
        }

        public Vector2Int FindAlternative(
            MonsterUnit mover, MonsterSkillData skill, Vector2Int requested, int slot,
            List<MonsterReservedCommandPlan> plans, MonsterAIPlan plan)
        {
            // 전용 회피 및 연계 이동은 각 AI의 후보 선택 규칙을 유지한다.
            if (skill.SkillId == ArabellaAI.MoveSkillId)
                return Vector2Int.zero;

            var departures = ProjectBeforeSlot(slot, plans);
            Vector2Int origin = grid.IndexToCoord(mover.MainGridIndex) + OffsetOf(mover, departures);
            Vector2Int goal = origin + requested;
            bool muck = skill.SkillId == "S_Monster_01";
            if (muck)
            {
                var shot = plan.Actions.Find(a => a != null && a.SkillId == "S_Monster_02");
                if (shot?.ExplicitRangeGridIndices != null && shot.ExplicitRangeGridIndices.Count > 0)
                    goal = grid.IndexToCoord(shot.ExplicitRangeGridIndices[0]);
            }

            var offsets = MonsterSkillRangeService.BuildRangeOffsets(
                skill, mover.RuntimeData.Direction == BattleDirection.Right);
            int bestScore = int.MaxValue;
            Vector2Int best = Vector2Int.zero;
            foreach (Vector2Int step in offsets)
            {
                if (step == Vector2Int.zero || step == requested ||
                    (!muck && step.x * requested.x + step.y * requested.y < 0) ||
                    Trace(mover, step, departures) != step ||
                    WouldCollide(mover, step, slot, plans, departures))
                    continue;

                Vector2Int remaining = goal - origin - step;
                int score = remaining.sqrMagnitude;
                if (score >= bestScore)
                    continue;

                bestScore = score;
                best = step;
            }
            return best;
        }

        public bool WouldCollide(
            MonsterUnit mover, Vector2Int offset, int slot, List<MonsterReservedCommandPlan> plans,
            Dictionary<MonsterUnit, Vector2Int> departures = null, bool checkPlayerCells = false)
        {
            if (grid == null || !footprints.TryGetValue(mover, out List<Vector2Int> cells))
                return true;

            departures ??= ProjectBeforeSlot(slot, plans);
            var proposed = SweptCells(cells, OffsetOf(mover, departures), offset);
            // 한 칸 대각선은 실제 실행과 같은 축 순서로 지나가는 칸만 검사한다.
            if (Mathf.Abs(offset.x) == 1 && Mathf.Abs(offset.y) == 1)
            {
                if (Trace(mover, offset, departures) != offset)
                    return true;

                Vector2Int horizontal = new Vector2Int(offset.x, 0);
                Vector2Int first = Trace(mover, horizontal, departures) == horizontal
                    ? horizontal : new Vector2Int(0, offset.y);
                proposed.Clear();
                foreach (Vector2Int origin in cells)
                {
                    Vector2Int start = origin + OffsetOf(mover, departures);
                    proposed.Add(start);
                    proposed.Add(start + first);
                    proposed.Add(start + offset);
                }
            }
            foreach (Vector2Int cell in proposed)
                if (IsOccupiedByOther(cell, mover, departures) || checkPlayerCells && players.Contains(cell))
                    return true;

            // Simultaneous or future plans still reserve their swept footprint.
            // Earlier moves contribute only the cells they still occupy at this slot.
            foreach (MonsterReservedCommandPlan planned in plans)
            {
                if (planned.SlotIndex < slot || !TryGetMovingUnit(planned.Command, out MonsterUnit other) ||
                    other == mover)
                    continue;

                if (proposed.Overlaps(SweptCells(footprints[other], OffsetOf(other, departures), planned.Command.MoveOffset)))
                    return true;
            }
            return false;
        }

        private bool TryGetMovingUnit(MonsterReservedCommand command, out MonsterUnit unit)
        {
            unit = null;
            return command?.UserRuntime != null && !command.IsPortalMove &&
                   command.MoveOffset != Vector2Int.zero &&
                   command.SkillData?.TimelineNotation == TimelineActionType.Move &&
                   units.TryGetValue(command.UserRuntime, out unit);
        }

        private bool IsOccupiedByOther(
            Vector2Int cell, MonsterUnit mover, Dictionary<MonsterUnit, Vector2Int> departures)
        {
            foreach (var pair in footprints)
                if (pair.Key != mover && pair.Value.Contains(cell - OffsetOf(pair.Key, departures)))
                    return true;
            return false;
        }

        private static Vector2Int OffsetOf(MonsterUnit unit, Dictionary<MonsterUnit, Vector2Int> departures) =>
            departures.TryGetValue(unit, out Vector2Int offset) ? offset : Vector2Int.zero;

        private HashSet<Vector2Int> SweptCells(
            List<Vector2Int> footprint, Vector2Int startOffset, Vector2Int moveOffset)
        {
            var cells = new HashSet<Vector2Int>();
            foreach (Vector2Int origin in footprint)
            {
                for (int x = Mathf.Min(0, moveOffset.x); x <= Mathf.Max(0, moveOffset.x); x++)
                    for (int y = Mathf.Min(0, moveOffset.y); y <= Mathf.Max(0, moveOffset.y); y++)
                    {
                        Vector2Int cell = origin + startOffset + new Vector2Int(x, y);
                        if (grid.IsValidCoord(cell))
                            cells.Add(cell);
                    }
            }
            return cells;
        }
    }

    public static Vector2Int ProjectReservedMoveOffset(
        IReadOnlyList<Vector2Int> footprint, Vector2Int startOffset, Vector2Int requestedOffset,
        Predicate<Vector2Int> canEnter)
    {
        Vector2Int horizontalFirst = Trace(true);
        if (requestedOffset.x == 0 || requestedOffset.y == 0 || horizontalFirst == requestedOffset)
            return horizontalFirst;

        Vector2Int verticalFirst = Trace(false);
        return Mathf.Abs(verticalFirst.x) + Mathf.Abs(verticalFirst.y) >
               Mathf.Abs(horizontalFirst.x) + Mathf.Abs(horizontalFirst.y)
            ? verticalFirst : horizontalFirst;

        Vector2Int Trace(bool horizontalFirst)
        {
            Vector2Int applied = Vector2Int.zero;
            bool firstHorizontal = horizontalFirst;
            for (int axis = 0; axis < 2; axis++)
            {
                bool horizontal = axis == 0 ? horizontalFirst : !horizontalFirst;
                int distance = horizontal ? requestedOffset.x : requestedOffset.y;
                Vector2Int step = (horizontal ? Vector2Int.right : Vector2Int.up) * Math.Sign(distance);
                for (int i = 0; i < Mathf.Abs(distance); i++)
                {
                    Vector2Int next = applied + step;
                    foreach (Vector2Int cell in footprint)
                        if (!canEnter(cell + startOffset + next))
                            return applied;
                    applied = next;
                }
            }
            return applied;
        }
    }
}
