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

    private static bool Immobilized(MonsterUnit unit) => unit.RuntimeData.StatusEffects?.Exists(
        effect => effect != null && effect.EffectId == "E_Bondage" && effect.Stack > 0) == true;

    private sealed class VespaRoute
    {
        public Vector2Int[] Cells;
        public int[] Moves;
        public VespaRoute Previous;
        public int Slot, Actor, Cost, Score;
        public Vector2Int Step, Dash;
        public const int Finished = 3;

        public VespaRoute Advance(int slot, int actor, Vector2Int step, Vector2Int dash, Vector2Int end)
        {
            var next = new VespaRoute {
                Previous = this, Slot = slot, Actor = actor, Step = step, Dash = dash,
                Cells = (Vector2Int[])Cells.Clone(), Moves = (int[])Moves.Clone(),
                Cost = Cost + slot + (step == Vector2Int.zero ? 0 : 10)
            };
            next.Cells[actor] = end;
            next.Moves[actor] = dash != Vector2Int.zero ? Finished : Moves[actor] + 1;
            return next;
        }

        public void Evaluate(HashSet<Vector2Int> targets, int reach)
        {
            Score = -Cost;
            for (int i = 0; i < Cells.Length; i++)
            {
                if (Moves[i] == Finished) { Score += 100000; continue; }
                int best = 1000;
                foreach (var target in targets)
                {
                    var delta = target - Cells[i];
                    int x = Mathf.Abs(delta.x);
                    int distance = Mathf.Abs(delta.y) * 2 + (x == 0 ? 1 : Mathf.Max(0, x - reach));
                    if (delta.y == 0 && x > 0)
                    {
                        foreach (var ally in Cells)
                            if (ally.y == target.y && (ally.x - target.x) * (ally.x - Cells[i].x) < 0)
                            {
                                distance += 4;
                                break;
                            }
                    }
                    best = Mathf.Min(best, distance);
                }
                Score -= best * 100;
            }
        }
    }

    // Stop on the last free cell, never on the first unit struck.
    private static bool TryVespaDash(Vector2Int origin, Vector2Int direction, int reach,
        HashSet<Vector2Int> blocked, HashSet<Vector2Int> damageable, HashSet<Vector2Int> targets,
        Vector2Int[] allies, int actor, out Vector2Int end)
    {
        end = origin;
        for (int distance = 1; distance <= reach; distance++)
        {
            var cell = end + direction;
            int occupant = Array.IndexOf(allies, cell);
            if (occupant >= 0 && occupant != actor) return false;
            if (targets.Contains(cell)) return true;
            if (blocked.Contains(cell) || damageable.Contains(cell)) return false;
            end = cell;
        }
        return false;
    }

    private void ReserveVespaGroup(List<MonsterUnit> group, MonsterReservationOccupancy occupancy,
        List<MonsterReservedCommandPlan> plans)
    {
        var db = DataManager.Instance.MonsterSkillDatabase;
        var move = db.Get("S_Monster_11");
        var attack = db.Get("S_Monster_12");
        if (move == null || attack == null || occupancy.Targets.Count == 0) return;
        int reach = attack.GridMove > 0 ? attack.GridMove : gridManager.Width;
        var steps = MonsterSkillRangeService.BuildRangeOffsets(move, true);
        var directions = new[] { Vector2Int.left, Vector2Int.right };
        var offsets = new Dictionary<MonsterUnit, Vector2Int>();
        var initial = new VespaRoute {
            Cells = group.ConvertAll(u => gridManager.IndexToCoord(u.MainGridIndex)).ToArray(),
            Moves = new int[group.Count]
        };
        initial.Evaluate(occupancy.Targets, reach);
        var routes = new List<VespaRoute> { initial };
        int minimum = GetMonsterMinimumSlotIndex();
        for (int slot = 0; slot < timelineController.SlotCount; slot++)
        {
            var blocked = occupancy.ProjectSlot(slot, plans, group, offsets);
            routes.RemoveAll(route => Array.Exists(route.Cells, blocked.Contains));
            if (slot < minimum || !IsSlotAvailableForMonster(group[0].RuntimeData, slot, plans)) continue;

            // Waiting is legal, including while another monster clears a lane.
            var next = new List<VespaRoute>(routes);
            bool canWalk = timelineController.CanPlanEmptyMonsterSlot(slot, move);
            bool canDash = timelineController.CanPlanEmptyMonsterSlot(slot, attack);
            bool canCombine = timelineController.CanPlanEmptyMonsterSlot(slot, move, attack);
            for (int i = 0; i < group.Count; i++)
            {
                var unit = group[i];
                if (Immobilized(unit)) continue;

                foreach (var route in routes)
                {
                    if (route.Moves[i] == VespaRoute.Finished) continue;
                    var origin = route.Cells[i];
                    if (canDash) AddDashes(Vector2Int.zero);
                    if (!canWalk || route.Moves[i] >= 2) continue;
                    foreach (var step in steps)
                    {
                        if (step == Vector2Int.zero || (step.x != 0 && step.y != 0)) continue;
                        var end = origin + step;
                        if (!gridManager.IsValidCoord(end)) continue;
                        var cell = origin;
                        var delta = new Vector2Int(Math.Sign(step.x), Math.Sign(step.y));
                        while (cell != end)
                        {
                            cell += delta;
                            if (blocked.Contains(cell) || occupancy.Targets.Contains(cell) ||
                                Array.IndexOf(route.Cells, cell) >= 0) break;
                            if (cell != end) continue;
                            next.Add(route.Advance(slot, i, step, Vector2Int.zero, end));
                            if (route.Moves[i] == 1 && canCombine) AddDashes(step);
                        }
                    }

                    void AddDashes(Vector2Int step)
                    {
                        foreach (var dir in directions)
                            if (TryVespaDash(origin + step, dir, reach, blocked, occupancy.Damageable,
                                occupancy.Targets, route.Cells, i, out var end))
                                next.Add(route.Advance(slot, i, step, dir, end));
                    }
                }
            }

            // Bound planning time on crowded maps. Keep the unchanged starting state as a fallback.
            for (int n = routes.Count; n < next.Count; n++) next[n].Evaluate(occupancy.Targets, reach);
            next.Sort((a, b) => b.Score.CompareTo(a.Score));
            const int limit = 256;
            if (next.Count > limit)
            {
                next.RemoveRange(limit, next.Count - limit);
                if (routes.Contains(initial) && !next.Contains(initial)) next.Add(initial);
            }
            routes = next;
        }

        if (routes.Count == 0) return;
        int ties = routes.FindAll(r => r.Score == routes[0].Score).Count;
        var winner = routes[ties > 1 ? BattleRandom.Range(0, ties) : 0];
        var actions = new Stack<VespaRoute>();
        for (var r = winner; r.Previous != null; r = r.Previous) actions.Push(r);
        var started = new HashSet<MonsterUnit>();
        foreach (var r in actions)
        {
            var unit = group[r.Actor];
            var origin = r.Previous.Cells[r.Actor];
            bool first = started.Add(unit);
            if (r.Step != Vector2Int.zero)
            {
                int horizontal = r.Step.x;
                if (horizontal == 0 && first)
                {
                    foreach (var later in actions)
                        if (later.Actor == r.Actor && (later.Dash.x != 0 || later.Step.x != 0))
                        {
                            horizontal = later.Dash.x != 0 ? later.Dash.x : later.Step.x;
                            break;
                        }
                }
                var facing = horizontal == 0 ? unit.RuntimeData.Direction :
                    horizontal > 0 ? BattleDirection.Right : BattleDirection.Left;
                if (first)
                {
                    unit.RuntimeData.Direction = facing;
                    unit.GetComponentInChildren<BattleUnitFacing>(true)?.FaceRight(facing == BattleDirection.Right);
                }
                var action = new MonsterAIAction(move.SkillId, r.Step, MonsterAISlotPreference.Front,
                    -1, 0, -1, horizontal != 0, facing);
                plans.Add(new MonsterReservedCommandPlan(r.Slot, BuildMonsterCommand(unit, move, action)));
            }
            if (r.Dash == Vector2Int.zero) continue;
            var direction = r.Dash.x > 0 ? BattleDirection.Right : BattleDirection.Left;
            if (first)
            {
                unit.RuntimeData.Direction = direction;
                unit.GetComponentInChildren<BattleUnitFacing>(true)?.FaceRight(direction == BattleDirection.Right);
            }
            var dash = new MonsterAIAction(attack.SkillId, Vector2Int.zero, MonsterAISlotPreference.Front,
                1, 0, gridManager.CoordToIndex(origin + r.Step), true, direction);
            plans.Add(new MonsterReservedCommandPlan(r.Slot, BuildMonsterCommand(unit, attack, dash)));
        }
    }

    private sealed class MonsterReservationOccupancy
    {
        private readonly GridManager grid;
        private readonly Dictionary<MonsterRuntimeData, MonsterUnit> units = new();
        private readonly Dictionary<MonsterUnit, List<Vector2Int>> footprints = new();
        private readonly HashSet<Vector2Int> players = new();
        private readonly HashSet<Vector2Int> terrain = new();

        public readonly HashSet<Vector2Int> Targets = new();
        public readonly HashSet<Vector2Int> Damageable = new();

        public HashSet<Vector2Int> ProjectSlot(int slot, List<MonsterReservedCommandPlan> plans,
            List<MonsterUnit> group, Dictionary<MonsterUnit, Vector2Int> offsets)
        {
            var blocked = new HashSet<Vector2Int>(terrain);
            blocked.UnionWith(players);
            foreach (var pair in footprints)
                if (!group.Contains(pair.Key))
                    foreach (var cell in pair.Value)
                        blocked.Add(cell + OffsetOf(pair.Key, offsets));

            foreach (var plan in plans)
            {
                var cmd = plan.Command;
                if (plan.SlotIndex != slot || cmd?.UserRuntime == null ||
                    !units.TryGetValue(cmd.UserRuntime, out var unit) || Immobilized(unit))
                    continue;

                var start = OffsetOf(unit, offsets);
                var footprint = footprints[unit];
                if (cmd.IsPortalMove || cmd.SkillId == ArabellaAI.LeapSkillId)
                {
                    if (cmd.RangeOriginGridIndex < 0) continue;
                    int index = cmd.SkillId == ArabellaAI.LeapSkillId
                        ? ArabellaLeapLandingResolver.Resolve(unit, grid, cmd.RangeOriginGridIndex)
                        : cmd.RangeOriginGridIndex;
                    if (index < 0) continue;
                    var end = grid.IndexToCoord(index) - grid.IndexToCoord(unit.MainGridIndex);
                    if (footprint.Exists(c => !grid.IsValidCoord(c + end) || terrain.Contains(c + end) ||
                        players.Contains(c + end) || IsOccupiedByOther(c + end, unit, offsets))) continue;
                    offsets[unit] = end;
                    foreach (var cell in footprint) blocked.Add(cell + end);
                    continue;
                }

                Vector2Int moved;
                if (cmd.SkillId == LycanAI.ChargeSkill)
                {
                    var facing = cmd.HasForcedDirection ? cmd.ForcedDirection : unit.RuntimeData.Direction;
                    int length = cmd.SkillData.GridMove > 0 ? cmd.SkillData.GridMove : grid.Width;
                    moved = ProjectReservedMoveOffset(footprint, start,
                        (facing == BattleDirection.Right ? Vector2Int.right : Vector2Int.left) * length,
                        c => grid.IsValidCoord(c) && !terrain.Contains(c) && !players.Contains(c) &&
                            !Damageable.Contains(c) && !IsOccupiedByOther(c, unit, offsets));
                }
                else if (TryGetMovingUnit(cmd, out _))
                    moved = Trace(unit, cmd.MoveOffset, offsets);
                else continue;

                blocked.UnionWith(SweptCells(footprint, start, moved));
                offsets[unit] = start + moved;
            }
            return blocked;
        }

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
                {
                    players.Add(grid.IndexToCoord(player.CurrentGridIndex));
                    if (player.RuntimeData != null && !player.RuntimeData.IsDead)
                        Targets.Add(grid.IndexToCoord(player.CurrentGridIndex));
                }

            var effects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            if (effects != null)
            {
                for (int index = 0; index < grid.Width * grid.Height; index++)
                {
                    if (effects.IsBlocked(index)) terrain.Add(grid.IndexToCoord(index));
                    if (effects.HasDamageableEffect(index)) Damageable.Add(grid.IndexToCoord(index));
                }
                foreach (int index in effects.GetCharacterTargetGridIndices())
                    if (index >= 0) Targets.Add(grid.IndexToCoord(index));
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
                    if (Immobilized(unit))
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
