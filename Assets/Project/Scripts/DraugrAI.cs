using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    /// <summary>
    /// 드라우그 AI
    /// - 행동 범위: MonsterMasterData의 AttackRange(Range_02)
    /// - 이동: 주변 8방향 중 가장 가까운 캐릭터에게 가까워지는 방향으로 1칸
    /// - 기본 공격: 전방 첫 열 3칸과 둘째 열 중앙 1칸 가로베기
    /// - 반격: BattleActionRunner에서 공격 스킬 피격 후 S_Monster_17을 즉시 실행
    /// </summary>
    public class DraugrAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_15";
        private const string AttackSkillId = "S_Monster_16";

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
            if (monsterUnit == null || monsterUnit.RuntimeData == null || gridManager == null ||
                monsterUnit.MainGridIndex < 0)
                return plan;

            // A character directly beside this monster can be attacked without moving.
            // Do not stop for targets that merely fall inside the wider attack range.
            // Do this before considering any movement or another preferred target.
            int counterTarget = FindCounterTargetOnCurrentRow(monsterUnit.MainGridIndex, gridManager);
            if (counterTarget >= 0)
            {
                Vector2Int self = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
                Vector2Int other = gridManager.IndexToCoord(counterTarget);
                BattleDirection direction = other.x < self.x
                    ? BattleDirection.Left : BattleDirection.Right;
                SetFacingForReservedAttack(monsterUnit, direction);
                List<int> range = BuildSweepRange(
                    monsterUnit.MainGridIndex, gridManager,
                    direction == BattleDirection.Left ? -1 : 1);
                plan.Add(new MonsterAIAction(
                    AttackSkillId, Vector2Int.zero, MonsterAISlotPreference.Front,
                    1, 0, monsterUnit.MainGridIndex, false, direction, false, 0, range));
                return plan;
            }

            int targetIndex = FindPreferredTarget(monsterUnit.MainGridIndex, gridManager);
            if (targetIndex < 0)
                return plan;

            // Always reserve the sweep, even when the player is currently outside its range.
            // The player may enter the predicted area during the reservation phase.
            Vector2Int moveOffset = GetBestSafeOneTileMoveTowardTarget(
                monsterUnit, gridManager, targetIndex);
            int attackOrigin = monsterUnit.MainGridIndex;
            if (moveOffset != Vector2Int.zero)
            {
                attackOrigin = GetProjectedMainGridIndex(monsterUnit, gridManager, moveOffset);
                plan.Add(new MonsterAIAction(
                    MoveSkillId, moveOffset, MonsterAISlotPreference.Front, 1, 0));
            }

            // Facing is determined from the target, not from a successful hit test.
            Vector2Int originCoord = gridManager.IndexToCoord(attackOrigin);
            Vector2Int targetCoord = gridManager.IndexToCoord(targetIndex);
            BattleDirection attackDirection = targetCoord.x < originCoord.x
                ? BattleDirection.Left : targetCoord.x > originCoord.x
                    ? BattleDirection.Right
                    : GetCurrentFacing(monsterUnit);
            List<int> attackRange = BuildSweepRange(
                attackOrigin, gridManager,
                attackDirection == BattleDirection.Left ? -1 : 1);

            BattleDirection reservationDirection = attackDirection;
            if (moveOffset.x < 0)
                reservationDirection = BattleDirection.Left;
            else if (moveOffset.x > 0)
                reservationDirection = BattleDirection.Right;

            SetFacingForReservedAttack(monsterUnit, reservationDirection);

            plan.Add(new MonsterAIAction(
                AttackSkillId, Vector2Int.zero,
                moveOffset == Vector2Int.zero
                    ? MonsterAISlotPreference.Front
                    : MonsterAISlotPreference.SameSlot,
                1, moveOffset == Vector2Int.zero ? 0 : 1,
                attackOrigin, moveOffset != Vector2Int.zero,
                attackDirection, false, 0, attackRange));
            return plan;
        }

        private int FindCounterTargetOnCurrentRow(int originIndex, GridManager gridManager)
        {
            Vector2Int origin = gridManager.IndexToCoord(originIndex);
            int best = -1;
            int bestDistance = int.MaxValue;
            foreach (int index in FindCharacterTargetGridIndices())
            {
                if (index < 0 || gridManager.GetCellByIndex(index) == null)
                    continue;
                Vector2Int target = gridManager.IndexToCoord(index);
                int distance = Mathf.Abs(target.x - origin.x);
                if (target.y != origin.y || distance != 1)
                    continue;
                if (distance < bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static BattleDirection GetCurrentFacing(MonsterUnit unit)
        {
            return unit != null && unit.RuntimeData != null &&
                   unit.RuntimeData.Direction == BattleDirection.Left
                ? BattleDirection.Left : BattleDirection.Right;
        }

        private int FindPreferredTarget(int originIndex, GridManager gridManager)
        {
            return SelectTargetByDistance(
                originIndex, FindCharacterTargetGridIndices(), gridManager, -1,
                index => index >= 0 && gridManager.GetCellByIndex(index) != null ? index : -1);
        }

        private Vector2Int GetBestSafeOneTileMoveTowardTarget(
            MonsterUnit monsterUnit, GridManager gridManager, int targetIndex)
        {
            Vector2Int origin = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int target = gridManager.IndexToCoord(targetIndex);
            BattleGridEffectController effects =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            var candidates = new List<(Vector2Int Offset, bool Risky)>();
            foreach (Vector2Int offset in GetSkillRangeOffsets(monsterUnit, MoveSkillId))
            {
                Vector2Int next = origin + offset;
                if (next == target || !gridManager.IsValidCoord(next) || !CanMonsterMove(monsterUnit, gridManager, offset))
                    continue;

                int nextIndex = gridManager.CoordToIndex(next);
                candidates.Add((offset, IsRiskyGroundEffect(monsterUnit, nextIndex, effects)));
            }

            return SelectCounterApproachStep(origin, target, candidates);
        }

        public static Vector2Int SelectCounterApproachStep(
            Vector2Int origin, Vector2Int target, IReadOnlyList<(Vector2Int Offset, bool Risky)> candidates)
        {
            int currentRowGap = DistanceToTargetRow(origin, target);
            int currentDistance = TargetGridDistance(origin, target);
            int currentCardinalDistance = CardinalDistance(origin, target);
            Vector2Int best = Vector2Int.zero;
            var bestScore = (RowGap: currentRowGap, Distance: currentDistance, Cardinal: currentCardinalDistance, Risk: 0);

            foreach (var candidate in candidates)
            {
                Vector2Int next = origin + candidate.Offset;
                if (candidate.Offset == Vector2Int.zero || next == target)
                    continue;

                int rowGap = DistanceToTargetRow(next, target);
                int distance = TargetGridDistance(next, target);
                int cardinal = CardinalDistance(next, target);

                // Preserve row alignment and never step farther from the selected target.
                if (rowGap > currentRowGap || distance > currentDistance || cardinal > currentCardinalDistance)
                    continue;

                var score = (RowGap: rowGap, Distance: distance, Cardinal: cardinal, Risk: candidate.Risky ? 1 : 0);
                if (score.CompareTo(bestScore) < 0)
                {
                    bestScore = score;
                    best = candidate.Offset;
                }
            }
            return best;
        }

        private bool HasAttackableTargetOnSameHorizontalLine(
            int originGridIndex,
            GridManager gridManager)
        {
            if (originGridIndex < 0 || gridManager == null)
                return false;

            Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
            List<int> targets = FindCharacterTargetGridIndices();
            HashSet<int> attackRange = new(BuildSweepRange(originGridIndex, gridManager, 1));
            attackRange.UnionWith(BuildSweepRange(originGridIndex, gridManager, -1));

            for (int i = 0; i < targets.Count; i++)
            {
                int targetGridIndex = targets[i];

                if (!attackRange.Contains(targetGridIndex))
                    continue;

                Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);

                if (targetCoord.y == originCoord.y)
                    return true;
            }

            return false;
        }

        private static int CountTargetsOnSameHorizontalLine(
            Vector2Int originCoord,
            List<int> targetGridIndices,
            GridManager gridManager)
        {
            int count = 0;

            for (int i = 0; i < targetGridIndices.Count; i++)
            {
                Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndices[i]);

                if (targetCoord.y == originCoord.y)
                    count++;
            }

            return count;
        }

        private static int CountAttackableTargets(
            int originGridIndex,
            List<int> targetGridIndices,
            GridManager gridManager)
        {
            HashSet<int> targets = new(targetGridIndices);
            List<int> rightRange = BuildSweepRange(originGridIndex, gridManager, 1);
            List<int> leftRange = BuildSweepRange(originGridIndex, gridManager, -1);
            int count = 0;

            for (int i = 0; i < rightRange.Count; i++)
            {
                if (targets.Contains(rightRange[i]))
                    count++;
            }

            for (int i = 0; i < leftRange.Count; i++)
            {
                if (targets.Contains(leftRange[i]))
                    count++;
            }

            return count;
        }

        private bool TryBuildAttack(
            int originGridIndex,
            GridManager gridManager,
            out BattleDirection direction,
            out List<int> rangeGridIndices)
        {
            direction = BattleDirection.Right;
            rangeGridIndices = new List<int>();

            if (originGridIndex < 0 || gridManager == null)
                return false;

            HashSet<int> targetSet = new(FindCharacterTargetGridIndices());

            List<int> rightRange = BuildSweepRange(originGridIndex, gridManager, 1);
            List<int> leftRange = BuildSweepRange(originGridIndex, gridManager, -1);

            bool rightHasTarget = ContainsTarget(rightRange, targetSet);
            bool leftHasTarget = ContainsTarget(leftRange, targetSet);

            if (!rightHasTarget && !leftHasTarget)
                return false;

            if (rightHasTarget && leftHasTarget)
            {
                int rightDistance = FindNearestTargetDistance(originGridIndex, rightRange, targetSet, gridManager);
                int leftDistance = FindNearestTargetDistance(originGridIndex, leftRange, targetSet, gridManager);

                if (leftDistance < rightDistance)
                {
                    direction = BattleDirection.Left;
                    rangeGridIndices = leftRange;
                    return true;
                }
            }

            if (rightHasTarget)
            {
                direction = BattleDirection.Right;
                rangeGridIndices = rightRange;
                return true;
            }

            direction = BattleDirection.Left;
            rangeGridIndices = leftRange;
            return true;
        }


        private static void SetFacingForReservedAttack(
            MonsterUnit monsterUnit,
            BattleDirection direction)
        {
            if (monsterUnit == null)
                return;

            BattleUnitFacing facing = monsterUnit.GetComponent<BattleUnitFacing>();
            bool faceRight = direction == BattleDirection.Right;

            if (facing != null)
                facing.FaceRight(faceRight);

            if (monsterUnit.RuntimeData != null)
                monsterUnit.RuntimeData.Direction = direction;
        }

        private static List<int> BuildSweepRange(
            int originGridIndex,
            GridManager gridManager,
            int horizontalSign)
        {
            return BattleRangeCalculator.GetDirectionRangeIndices(
                originGridIndex,
                GetSkillRangeId(AttackSkillId),
                horizontalSign < 0 ? BattleDirection.Left : BattleDirection.Right,
                DataManager.Instance?.RangeDatabase,
                gridManager);
        }

        private static bool ContainsTarget(List<int> range, HashSet<int> targets)
        {
            for (int i = 0; i < range.Count; i++)
            {
                if (targets.Contains(range[i]))
                    return true;
            }

            return false;
        }

        private static int FindNearestTargetDistance(
            int originGridIndex,
            List<int> range,
            HashSet<int> targets,
            GridManager gridManager)
        {
            Vector2Int origin = gridManager.IndexToCoord(originGridIndex);
            int bestDistance = int.MaxValue;

            for (int i = 0; i < range.Count; i++)
            {
                int gridIndex = range[i];

                if (!targets.Contains(gridIndex))
                    continue;

                Vector2Int coord = gridManager.IndexToCoord(gridIndex);
                int distance = Mathf.Abs(coord.x - origin.x) + Mathf.Abs(coord.y - origin.y);
                bestDistance = Mathf.Min(bestDistance, distance);
            }

            return bestDistance;
        }
    }
}
