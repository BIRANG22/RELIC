using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public class BlobAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_03";
        private const string AttackSkillId = "S_Monster_04";

        // 같은 예약 턴에서 먼저 계획한 블롭의 목표를 공유합니다.
        private static readonly Dictionary<MonsterUnit, int> reservedTargets = new();

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return AttackSkillId;
        }

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            MonsterAIPlan plan = new();

            if (monsterUnit == null || monsterUnit.RuntimeData == null || gridManager == null)
                return plan;

            MonsterSkillData attackSkill =
                DataManager.Instance?.MonsterSkillDatabase?.Get(AttackSkillId);

            // 블롭은 단순히 가장 가까운 캐릭터보다 이번 행동에서 실제로 좌우 공격을
            // 성공시킬 수 있는 캐릭터를 우선 타겟으로 고정합니다.
            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

            // Choose a character with a reachable horizontal attack position.
            // Distance alone can cause endless oscillation around a blocked attack lane.
            int targetGridIndex = FindReachableBlobTarget(
                monsterUnit, attackSkill, gridManager, gridEffectController,
                out Vector2Int moveOffset);

            if (targetGridIndex < 0)
                return plan;

            int plannedMoveGridIndex = GetProjectedMainGridIndex(
                monsterUnit,
                gridManager,
                moveOffset);

            bool isCharacterCollisionMove = IsCharacterCollisionMoveCandidate(
                monsterUnit,
                plannedMoveGridIndex,
                targetGridIndex,
                gridEffectController);

            bool canMoveNormally = moveOffset != Vector2Int.zero &&
                                   CanMonsterMove(monsterUnit, gridManager, moveOffset);
            bool canMove = moveOffset != Vector2Int.zero &&
                           (canMoveNormally || isCharacterCollisionMove);

            int group = 1;

            if (canMove)
            {
                plan.Add(new MonsterAIAction(
                    MoveSkillId,
                    moveOffset,
                    MonsterAISlotPreference.Front,
                    group,
                    0
                ));
            }

            int projectedGridIndex = GetProjectedMainGridIndex(
                monsterUnit,
                gridManager,
                canMove ? moveOffset : Vector2Int.zero);

            // 이동 목표는 예약 시점에 선택한 우선 타겟으로 고정합니다.
            // 다른 캐릭터가 공격 범위에 들어오더라도 이동/공격 방향을 바꾸지 않습니다.
            int attackTargetGridIndex = CanAttackTargetFromGrid(
                monsterUnit,
                projectedGridIndex,
                targetGridIndex,
                attackSkill,
                gridManager)
                ? targetGridIndex
                : -1;

            // 공격 범위 안에 캐릭터가 있으면 그 캐릭터 방향을 공격합니다.
            // 범위 안에 캐릭터가 없어도 공격 예약을 취소하지 않고 이동 후 바라보는 정면을 공격합니다.
            BattleDirection attackDirection = attackTargetGridIndex >= 0
                ? GetBlobAttackDirection(projectedGridIndex, attackTargetGridIndex, gridManager)
                : ResolveForwardAttackDirection(
                    monsterUnit,
                    moveOffset,
                    projectedGridIndex,
                    targetGridIndex,
                    gridManager);

            plan.Add(new MonsterAIAction(
                AttackSkillId,
                Vector2Int.zero,
                MonsterAISlotPreference.SameSlot,
                group,
                canMove ? 1 : 0,
                projectedGridIndex,
                true,
                attackDirection,
                rangeOriginCasterGridIndex: projectedGridIndex
            ));

            // 예약에 사용한 공격 방향을 전투 화면에도 즉시 반영합니다.
            SetFacingForReservation(monsterUnit, attackDirection);

            return plan;
        }

        private int FindReachableBlobTarget(
            MonsterUnit monsterUnit,
            MonsterSkillData attackSkill,
            GridManager gridManager,
            BattleGridEffectController gridEffectController,
            out Vector2Int moveOffset)
        {
            moveOffset = Vector2Int.zero;
            if (monsterUnit == null || attackSkill == null || gridManager == null ||
                monsterUnit.MainGridIndex < 0)
                return -1;

            List<int> targets = FindCharacterTargetGridIndices();
            int chosen = -1;
            int lowestCost = int.MaxValue;
            List<int> tiedTargets = new();
            List<Vector2Int> tiedMoves = new();

            for (int i = 0; i < targets.Count; i++)
            {
                int target = targets[i];
                if (target < 0 || gridManager.GetCellByIndex(target) == null)
                    continue;

                if (!TryFindAttackRoute(monsterUnit, target, attackSkill, gridManager,
                        gridEffectController, out Vector2Int step, out int cost))
                    continue;

                if (cost < lowestCost)
                {
                    lowestCost = cost;
                    tiedTargets.Clear();
                    tiedMoves.Clear();
                }
                if (cost == lowestCost)
                {
                    tiedTargets.Add(target);
                    tiedMoves.Add(step);
                }
            }

            if (tiedTargets.Count > 0)
            {
                int pick = BattleRandom.Range(0, tiedTargets.Count);
                chosen = tiedTargets[pick];
                moveOffset = tiedMoves[pick];
                return chosen;
            }

            // 공격 경로를 찾지 못한 경우에도 무작위로 헤매지 않고
            // 가장 가까운 캐릭터와 같은 행을 맞출 수 있는 이동을 선택합니다.
            int bestFallbackCost = int.MaxValue;
            List<Vector2Int> fallbackMoveDirections = GetSkillRangeOffsets(monsterUnit, MoveSkillId);
            for (int i = 0; i < targets.Count; i++)
            {
                int target = targets[i];
                if (target < 0 || gridManager.GetCellByIndex(target) == null)
                    continue;
                Vector2Int targetCoord = gridManager.IndexToCoord(target);
                Vector2Int currentCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
                int currentScore = Mathf.Abs(targetCoord.y - currentCoord.y) * 10 +
                                   Mathf.Abs(targetCoord.x - currentCoord.x);
                for (int d = 0; d < fallbackMoveDirections.Count; d++)
                {
                    Vector2Int step = fallbackMoveDirections[d];
                    if (!CanMonsterMove(monsterUnit, gridManager, step)) continue;
                    int next = GetProjectedMainGridIndex(monsterUnit, gridManager, step);
                    if (next < 0 || IsRiskyGroundEffect(monsterUnit, next, gridEffectController)) continue;
                    Vector2Int nextCoord = gridManager.IndexToCoord(next);
                    int score = Mathf.Abs(targetCoord.y - nextCoord.y) * 10 +
                                Mathf.Abs(targetCoord.x - nextCoord.x);
                    if (score >= currentScore || score >= bestFallbackCost) continue;
                    bestFallbackCost = score;
                    chosen = target;
                    moveOffset = step;
                }
            }
            return chosen;
        }

        private bool TryFindAttackRoute(
            MonsterUnit monsterUnit, int targetGridIndex, MonsterSkillData attackSkill,
            GridManager gridManager, BattleGridEffectController gridEffectController,
            out Vector2Int firstMove, out int routeCost)
        {
            firstMove = Vector2Int.zero;
            routeCost = int.MaxValue;
            int count = gridManager.Width * gridManager.Height;
            int origin = monsterUnit.MainGridIndex;
            if (origin < 0 || origin >= count || targetGridIndex < 0 ||
                targetGridIndex >= count)
                return false;

            // A character one step ahead is a valid collision destination.
            Vector2Int sourceCoord = gridManager.IndexToCoord(origin);
            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);
            Vector2Int delta = targetCoord - sourceCoord;
            if (delta.y == 0 && Mathf.Abs(delta.x) == 1 &&
                IsCharacterCollisionMoveCandidate(monsterUnit, targetGridIndex,
                    targetGridIndex, gridEffectController))
            {
                firstMove = delta;
                routeCost = 1;
                return true;
            }

            int[] costs = new int[count];
            Vector2Int[] initialSteps = new Vector2Int[count];
            bool[] done = new bool[count];
            for (int i = 0; i < count; i++) costs[i] = int.MaxValue;
            costs[origin] = 0;
            List<Vector2Int> routeMoveDirections = GetSkillRangeOffsets(monsterUnit, MoveSkillId);

            for (int iteration = 0; iteration < count; iteration++)
            {
                int current = -1;
                for (int i = 0; i < count; i++)
                    if (!done[i] && costs[i] != int.MaxValue &&
                        (current < 0 || costs[i] < costs[current])) current = i;
                if (current < 0) break;
                done[current] = true;

                if (CanAttackTargetFromGrid(monsterUnit, current, targetGridIndex,
                    attackSkill, gridManager))
                {
                    // 이미 좌우 공격이 가능하면 자리를 유지하여 공격 기회를 확보합니다.
                    if (current == origin)
                    {
                        firstMove = Vector2Int.zero;
                        routeCost = 0;
                        return true;
                    }
                    firstMove = initialSteps[current];
                    routeCost = costs[current];
                    return true;
                }

                Vector2Int currentCoord = gridManager.IndexToCoord(current);
                for (int d = 0; d < routeMoveDirections.Count; d++)
                {
                    Vector2Int direction = routeMoveDirections[d];
                    Vector2Int nextCoord = currentCoord + direction;
                    if (!gridManager.IsValidCoord(nextCoord)) continue;
                    int next = gridManager.CoordToIndex(nextCoord);
                    if (next < 0 || next >= count || done[next] ||
                        gridManager.GetCellByIndex(next) == null ||
                        (gridEffectController != null && gridEffectController.IsBlocked(next)) ||
                        BattleOccupancyService.IsOccupiedByAnyUnit(next, null, monsterUnit))
                        continue;
                    if (current == origin && !CanMonsterMove(monsterUnit, gridManager, direction))
                        continue;

                    int cost = costs[current] + 10 +
                        (IsRiskyGroundEffect(monsterUnit, next, gridEffectController) ? 1000 : 0);
                    if (cost >= costs[next]) continue;
                    costs[next] = cost;
                    initialSteps[next] = current == origin ? direction : initialSteps[current];
                }
            }
            return false;
        }

        private bool CanAttackTargetFromGrid(
            MonsterUnit monsterUnit,
            int originGridIndex,
            int targetGridIndex,
            MonsterSkillData attackSkill,
            GridManager gridManager)
        {
            if (monsterUnit == null ||
                attackSkill == null ||
                gridManager == null ||
                originGridIndex < 0 ||
                targetGridIndex < 0)
            {
                return false;
            }

            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (rangeDatabase == null)
                return false;

            Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);

            // 블롭의 공격은 좌우 방향 공격이므로 같은 가로 라인에 있는 대상만 유효합니다.
            if (originCoord.y != targetCoord.y)
                return false;

            BattleDirection direction = targetCoord.x >= originCoord.x
                ? BattleDirection.Right
                : BattleDirection.Left;

            List<int> attackRange = MonsterSkillRangeService.BuildRangeGridIndices(
                monsterUnit,
                attackSkill,
                gridManager,
                direction == BattleDirection.Right,
                originGridIndex,
                rangeDatabase);

            return attackRange != null && attackRange.Contains(targetGridIndex);
        }

        private static BattleDirection GetBlobAttackDirection(
            int originGridIndex,
            int targetGridIndex,
            GridManager gridManager)
        {
            if (gridManager == null || originGridIndex < 0 || targetGridIndex < 0)
                return BattleDirection.Right;

            Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);

            return targetCoord.x >= originCoord.x
                ? BattleDirection.Right
                : BattleDirection.Left;
        }

        private static BattleDirection ResolveForwardAttackDirection(
            MonsterUnit monsterUnit,
            Vector2Int moveOffset,
            int originGridIndex,
            int targetGridIndex,
            GridManager gridManager)
        {
            // 가로 이동을 예약했다면 이동 실행 시 바라보게 되는 방향이 곧 정면입니다.
            if (moveOffset.x > 0)
                return BattleDirection.Right;

            if (moveOffset.x < 0)
                return BattleDirection.Left;

            // 세로 이동이거나 이동하지 못한 경우, 예약 시점에 고정한 타겟이 좌우 어느 쪽에 있는지로 정면을 잡습니다.
            if (gridManager != null && originGridIndex >= 0 && targetGridIndex >= 0)
            {
                Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
                Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);

                if (targetCoord.x > originCoord.x)
                    return BattleDirection.Right;

                if (targetCoord.x < originCoord.x)
                    return BattleDirection.Left;
            }

            BattleUnitFacing facing = monsterUnit != null
                ? monsterUnit.GetComponent<BattleUnitFacing>()
                : null;

            return facing == null || facing.IsFacingRight
                ? BattleDirection.Right
                : BattleDirection.Left;
        }

        private static void SetFacingForReservation(MonsterUnit monsterUnit, BattleDirection direction)
        {
            if (monsterUnit == null) return;
            BattleUnitFacing facing = monsterUnit.GetComponentInChildren<BattleUnitFacing>(true);
            if (facing != null)
                facing.FaceRight(direction == BattleDirection.Right);
            if (monsterUnit.RuntimeData != null)
                monsterUnit.RuntimeData.Direction = direction;
        }
    }
}
