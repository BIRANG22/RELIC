using Relic.Gameplay.Battle;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public abstract partial class MonsterAIBase
    {
        protected enum ApproachGoal
        {
            Nearby,
            SameRow,
            HorizontalNeighbor
        }

        protected static int DistanceToApproachGoal(Vector2Int position, Vector2Int target, ApproachGoal goal)
        {
            switch (goal)
            {
                case ApproachGoal.SameRow:
                    return DistanceToTargetRow(position, target);
                case ApproachGoal.HorizontalNeighbor:
                    return Mathf.Min(
                        TargetGridDistance(position, target + Vector2Int.left),
                        TargetGridDistance(position, target + Vector2Int.right));
                default:
                    return Mathf.Max(0, TargetGridDistance(position, target) - 1);
            }
        }

        protected Vector2Int FindNonCollisionApproachStep(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            int targetGridIndex,
            BattleGridEffectController gridEffects,
            string moveSkillId,
            ApproachGoal goal = ApproachGoal.Nearby)
        {
            if (monsterUnit.MainGridIndex < 0)
                return Vector2Int.zero;

            Vector2Int origin = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            // Approach the same target cell used by the reserved projectile.
            // Evaluating all characters here could move toward a different
            // character while keeping the projectile aimed at the original one.
            Vector2Int reservedTarget = gridManager.IndexToCoord(targetGridIndex);
            if (!gridManager.IsValidCoord(reservedTarget))
                return Vector2Int.zero;
            if (DistanceToApproachGoal(origin, reservedTarget, goal) == 0)
                return Vector2Int.zero;

            Queue<Vector2Int> queue = new();
            Dictionary<Vector2Int, int> distances = new();
            Dictionary<Vector2Int, Vector2Int> firstSteps = new();
            queue.Enqueue(Vector2Int.zero);
            distances[Vector2Int.zero] = 0;
            firstSteps[Vector2Int.zero] = Vector2Int.zero;

            int bestPathLength = int.MaxValue;
            int bestRisk = int.MaxValue;
            List<Vector2Int> bestSteps = new();
            int bestReachableDistance = int.MaxValue;
            int bestReachablePathLength = int.MaxValue;
            int bestReachableRisk = int.MaxValue;
            List<Vector2Int> fallbackSteps = new();
            List<Vector2Int> moveDirections = GetSkillRangeOffsets(monsterUnit, moveSkillId);

            while (queue.Count > 0)
            {
                Vector2Int offset = queue.Dequeue();
                int length = distances[offset];
                Vector2Int position = origin + offset;
                int nearest = DistanceToApproachGoal(position, reservedTarget, goal);

                if (offset != Vector2Int.zero)
                {
                    Vector2Int step = firstSteps[offset];
                    int firstIndex = gridManager.CoordToIndex(origin + step);
                    int risk = IsRiskyGroundEffect(monsterUnit, firstIndex, gridEffects) ? 1 : 0;
                    if (nearest == 0)
                    {
                        if (length < bestPathLength ||
                            (length == bestPathLength && risk < bestRisk))
                        {
                            bestPathLength = length;
                            bestRisk = risk;
                            bestSteps.Clear();
                        }
                        if (length == bestPathLength && risk == bestRisk &&
                            !bestSteps.Contains(step))
                            bestSteps.Add(step);
                    }
                    else if (nearest < bestReachableDistance ||
                             (nearest == bestReachableDistance && length < bestReachablePathLength) ||
                             (nearest == bestReachableDistance && length == bestReachablePathLength && risk < bestReachableRisk))
                    {
                        bestReachableDistance = nearest;
                        bestReachablePathLength = length;
                        bestReachableRisk = risk;
                        fallbackSteps.Clear();
                        fallbackSteps.Add(step);
                    }
                    else if (nearest == bestReachableDistance &&
                             length == bestReachablePathLength && risk == bestReachableRisk &&
                             !fallbackSteps.Contains(step))
                    {
                        fallbackSteps.Add(step);
                    }
                }

                if (length >= bestPathLength)
                    continue;

                foreach (Vector2Int direction in moveDirections)
                {
                    Vector2Int next = offset + direction;
                    if (distances.ContainsKey(next) ||
                        (offset == Vector2Int.zero && !CanMonsterMove(monsterUnit, gridManager, direction)) ||
                        !CanOccupyAtOffset(monsterUnit, gridManager, next, gridEffects))
                        continue;

                    // 매 이동은 한 칸이므로, 지나가는 첫 칸도 이동 가능해야 합니다.
                    Vector2Int step = offset == Vector2Int.zero ? direction : firstSteps[offset];
                    distances[next] = length + 1;
                    firstSteps[next] = step;
                    queue.Enqueue(next);
                }
            }

            List<Vector2Int> choices = bestSteps.Count > 0 ? bestSteps : fallbackSteps;
            return choices.Count == 0 ? Vector2Int.zero :
                choices[BattleRandom.Range(0, choices.Count)];
        }

        protected static bool IsCharacterCollisionMoveCandidate(
            MonsterUnit monsterUnit,
            int projectedGridIndex,
            int targetGridIndex,
            BattleGridEffectController gridEffectController)
        {
            if (monsterUnit == null || projectedGridIndex < 0 || targetGridIndex < 0)
                return false;

            if (projectedGridIndex != targetGridIndex)
                return false;

            if (gridEffectController != null && gridEffectController.IsBlocked(projectedGridIndex))
                return false;

            if (BattleOccupancyService.IsOccupiedByMonster(projectedGridIndex, monsterUnit))
                return false;

            if (!BattleOccupancyService.TryGetCharacterAtGrid(
                    projectedGridIndex,
                    out BattleCharacter character) ||
                character == null ||
                character.RuntimeData == null ||
                character.RuntimeData.IsDead)
            {
                return false;
            }

            return true;
        }

        protected static bool CanOccupyAtOffset(
            MonsterUnit monsterUnit, GridManager gridManager,
            Vector2Int offset, BattleGridEffectController gridEffects)
        {
            foreach (int occupiedIndex in monsterUnit.OccupiedGridIndices)
            {
                Vector2Int coord = gridManager.IndexToCoord(occupiedIndex) + offset;
                if (!gridManager.IsValidCoord(coord))
                    return false;

                int index = gridManager.CoordToIndex(coord);
                if (BattleOccupancyService.IsOccupiedByAnyUnit(index, null, monsterUnit) ||
                    (gridEffects != null && gridEffects.IsBlocked(index)))
                    return false;
            }
            return true;
        }

        protected Vector2Int FindSafeHorizontalApproachStep(
            MonsterUnit unit, GridManager gridManager, string moveSkillId)
        {
            Vector2Int origin = gridManager.IndexToCoord(unit.MainGridIndex);
            List<int> targets = FindCharacterTargetGridIndices();
            BattleGridEffectController effects =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            List<Vector2Int> moveOffsets = GetSkillRangeOffsets(unit, moveSkillId);
            Vector2Int best = Vector2Int.zero;
            int bestDistance = int.MaxValue;

            foreach (int targetIndex in targets)
            {
                if (targetIndex < 0 || gridManager.GetCellByIndex(targetIndex) == null)
                    continue;
                Vector2Int target = gridManager.IndexToCoord(targetIndex);
                if (DistanceToTargetRow(target, origin) != 0 || Mathf.Abs(target.x - origin.x) <= 1)
                    continue;

                Vector2Int step = target.x < origin.x ? Vector2Int.left : Vector2Int.right;
                if (!moveOffsets.Contains(step) ||
                    !CanMonsterMove(unit, gridManager, step))
                    continue;

                bool blocked = false;
                foreach (int occupiedIndex in unit.OccupiedGridIndices)
                {
                    Vector2Int nextCoord = gridManager.IndexToCoord(occupiedIndex) + step;
                    if (!gridManager.IsValidCoord(nextCoord))
                    {
                        blocked = true;
                        break;
                    }
                    int nextIndex = gridManager.CoordToIndex(nextCoord);
                    if (BattleOccupancyService.IsOccupiedByAnyUnit(nextIndex, null, unit) ||
                        IsRiskyGroundEffect(unit, nextIndex, effects))
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked)
                    continue;

                int remainingDistance = Mathf.Abs(target.x - origin.x - step.x);
                if (remainingDistance < bestDistance)
                {
                    bestDistance = remainingDistance;
                    best = step;
                }
            }
            return best;
        }

        // Exclude the target cell so collision attacks can reach their intended target.
        protected static bool IsHorizontalAttackPathClear(
            GridManager gridManager, Vector2Int origin, Vector2Int target,
            System.Func<int, bool> isBlocked)
        {
            if (gridManager == null || DistanceToTargetRow(origin, target) != 0 ||
                origin.x == target.x || !gridManager.IsValidCoord(target))
                return false;

            int direction = target.x > origin.x ? 1 : -1;
            for (int x = origin.x + direction; x != target.x; x += direction)
            {
                Vector2Int cell = new(x, origin.y);
                if (!gridManager.IsValidCoord(cell) || isBlocked(gridManager.CoordToIndex(cell)))
                    return false;
            }

            return true;
        }

        protected static bool IsRiskyGroundEffect(
            MonsterUnit monsterUnit, int gridIndex, BattleGridEffectController gridEffects)
        {
            return gridIndex >= 0 && gridEffects != null &&
                   gridEffects.CanAffectMonster(gridIndex, monsterUnit?.RuntimeData);
        }

        protected bool CanMonsterMove(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset)
        {
            if (monsterUnit == null || gridManager == null)
                return false;

            if (moveOffset == Vector2Int.zero)
                return false;

            if (moveOffset.x != 0 && moveOffset.y != 0)
            {
                return CanMonsterMoveAxisOrder(monsterUnit, gridManager, moveOffset, true) ||
                       CanMonsterMoveAxisOrder(monsterUnit, gridManager, moveOffset, false);
            }

            return CanMonsterMoveAxisOrder(
                monsterUnit,
                gridManager,
                moveOffset,
                moveOffset.x != 0);
        }

        private bool CanMonsterMoveAxisOrder(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset,
            bool horizontalFirst)
        {
            List<Vector2Int> currentCoords = new();

            for (int i = 0; i < monsterUnit.OccupiedGridIndices.Count; i++)
                currentCoords.Add(gridManager.IndexToCoord(monsterUnit.OccupiedGridIndices[i]));

            var gridEffects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            if (horizontalFirst)
            {
                return TryApplyMonsterMoveAxisSteps(
                           currentCoords,
                           moveOffset.x,
                           true,
                           monsterUnit,
                           gridManager, gridEffects) &&
                       TryApplyMonsterMoveAxisSteps(
                           currentCoords,
                           moveOffset.y,
                           false,
                           monsterUnit,
                           gridManager, gridEffects);
            }

            return TryApplyMonsterMoveAxisSteps(
                       currentCoords,
                       moveOffset.y,
                       false,
                       monsterUnit,
                       gridManager, gridEffects) &&
                   TryApplyMonsterMoveAxisSteps(
                       currentCoords,
                       moveOffset.x,
                       true,
                       monsterUnit,
                       gridManager, gridEffects);
        }

        private bool TryApplyMonsterMoveAxisSteps(
            List<Vector2Int> currentCoords,
            int amount,
            bool horizontal,
            MonsterUnit monsterUnit,
            GridManager gridManager,
            BattleGridEffectController gridEffects)
        {
            int remaining = amount;

            while (remaining != 0)
            {
                int step = remaining > 0 ? 1 : -1;
                List<Vector2Int> nextCoords = new();

                for (int i = 0; i < currentCoords.Count; i++)
                {
                    Vector2Int nextCoord = currentCoords[i] + (horizontal
                        ? new Vector2Int(step, 0)
                        : new Vector2Int(0, step));

                    if (!gridManager.IsValidCoord(nextCoord))
                        return false;

                    int targetIndex = gridManager.CoordToIndex(nextCoord);

                    if (BattleOccupancyService.IsOccupiedByAnyUnit(targetIndex, null, monsterUnit))
                        return false;

                    if (gridEffects != null && gridEffects.IsBlocked(targetIndex))
                        return false;

                    nextCoords.Add(nextCoord);
                }

                currentCoords.Clear();
                currentCoords.AddRange(nextCoords);
                remaining -= step;
            }

            return true;
        }

        protected Vector2Int FindRetreatMove(
            MonsterUnit monsterUnit,
            int targetGridIndex,
            GridManager gridManager,
            string moveSkillId,
            int distance,
            System.Predicate<Vector2Int> canUseOffset)
        {
            if (monsterUnit == null || gridManager == null || monsterUnit.MainGridIndex < 0 ||
                targetGridIndex < 0 || canUseOffset == null)
                return Vector2Int.zero;

            BattleGridEffectController gridEffects =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            return TryFindBestEscapeMove(monsterUnit, targetGridIndex, gridManager, gridEffects,
                moveSkillId, distance, canUseOffset, out Vector2Int bestOffset)
                ? bestOffset : Vector2Int.zero;
        }

        private static bool TryFindBestEscapeMove(
            MonsterUnit monsterUnit,
            int targetGridIndex,
            GridManager gridManager,
            BattleGridEffectController gridEffectController,
            string moveSkillId,
            int moveDistance,
            System.Predicate<Vector2Int> canUseOffset,
            out Vector2Int bestOffset)
        {
            bestOffset = Vector2Int.zero;

            Vector2Int currentCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);

            int currentDistance = CardinalDistance(targetCoord, currentCoord);

            Vector2Int bestSafeEscapeOffset = Vector2Int.zero;
            int bestSafeEscapeDistance = currentDistance;
            int bestSafeEscapeSpaceScore = int.MinValue;
            Vector2Int bestSafeFallbackOffset = Vector2Int.zero;
            int bestSafeFallbackSpaceScore = int.MinValue;

            Vector2Int bestRiskyEscapeOffset = Vector2Int.zero;
            int bestRiskyEscapeDistance = currentDistance;
            int bestRiskyEscapeSpaceScore = int.MinValue;
            Vector2Int bestRiskyFallbackOffset = Vector2Int.zero;
            int bestRiskyFallbackSpaceScore = int.MinValue;

            List<Vector2Int> escapeOffsets = GetSkillRangeOffsetsAtDistance(
                monsterUnit, moveSkillId, moveDistance);
            for (int i = 0; i < escapeOffsets.Count; i++)
            {
                Vector2Int offset = escapeOffsets[i];

                // 맵 밖이나 통과 불가 그리드 효과처럼 실행 전에도 변하지 않는 장애물은 제외합니다.
                if (!CanReserveEscapeMove(
                        monsterUnit,
                        gridManager,
                        offset,
                        gridEffectController))
                {
                    continue;
                }

                if (!canUseOffset(offset))
                    continue;

                Vector2Int movedCoord = currentCoord + offset;
                int distance = CardinalDistance(targetCoord, movedCoord);

                bool isRiskyMove = IsRiskyEscapeMove(
                    monsterUnit,
                    gridManager,
                    offset,
                    gridEffectController);

                int openSpaceScore = GetEscapeOpenSpaceScore(
                    monsterUnit,
                    gridManager,
                    offset,
                    gridEffectController);

                if (!isRiskyMove)
                {
                    if (distance > bestSafeEscapeDistance ||
                        (distance == bestSafeEscapeDistance &&
                         distance > currentDistance &&
                         openSpaceScore > bestSafeEscapeSpaceScore))
                    {
                        bestSafeEscapeDistance = distance;
                        bestSafeEscapeSpaceScore = openSpaceScore;
                        bestSafeEscapeOffset = offset;
                        continue;
                    }

                    if (distance == currentDistance && openSpaceScore > bestSafeFallbackSpaceScore)
                    {
                        bestSafeFallbackSpaceScore = openSpaceScore;
                        bestSafeFallbackOffset = offset;
                    }

                    continue;
                }

                if (distance > bestRiskyEscapeDistance ||
                    (distance == bestRiskyEscapeDistance &&
                     distance > currentDistance &&
                     openSpaceScore > bestRiskyEscapeSpaceScore))
                {
                    bestRiskyEscapeDistance = distance;
                    bestRiskyEscapeSpaceScore = openSpaceScore;
                    bestRiskyEscapeOffset = offset;
                    continue;
                }

                if (distance == currentDistance && openSpaceScore > bestRiskyFallbackSpaceScore)
                {
                    bestRiskyFallbackSpaceScore = openSpaceScore;
                    bestRiskyFallbackOffset = offset;
                }
            }

            if (bestSafeEscapeOffset != Vector2Int.zero)
            {
                bestOffset = bestSafeEscapeOffset;
                return true;
            }

            if (bestSafeFallbackOffset != Vector2Int.zero)
            {
                bestOffset = bestSafeFallbackOffset;
                return true;
            }

            if (bestRiskyEscapeOffset != Vector2Int.zero)
            {
                bestOffset = bestRiskyEscapeOffset;
                return true;
            }

            if (bestRiskyFallbackOffset != Vector2Int.zero)
            {
                bestOffset = bestRiskyFallbackOffset;
                return true;
            }

            return false;
        }

        private static bool CanReserveEscapeMove(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset,
            BattleGridEffectController gridEffectController)
        {
            if (monsterUnit == null ||
                gridManager == null ||
                monsterUnit.MainGridIndex < 0 ||
                moveOffset == Vector2Int.zero)
            {
                return false;
            }

            if (moveOffset.x != 0 && moveOffset.y != 0)
                return false;

            int stepCount = Mathf.Max(Mathf.Abs(moveOffset.x), Mathf.Abs(moveOffset.y));
            Vector2Int step = new(
                moveOffset.x == 0 ? 0 : (moveOffset.x > 0 ? 1 : -1),
                moveOffset.y == 0 ? 0 : (moveOffset.y > 0 ? 1 : -1));

            List<Vector2Int> occupiedCoords = new();

            for (int i = 0; i < monsterUnit.OccupiedGridIndices.Count; i++)
            {
                int gridIndex = monsterUnit.OccupiedGridIndices[i];

                if (gridIndex >= 0)
                    occupiedCoords.Add(gridManager.IndexToCoord(gridIndex));
            }

            if (occupiedCoords.Count == 0)
                occupiedCoords.Add(gridManager.IndexToCoord(monsterUnit.MainGridIndex));

            for (int moveStep = 0; moveStep < stepCount; moveStep++)
            {
                for (int i = 0; i < occupiedCoords.Count; i++)
                {
                    Vector2Int nextCoord = occupiedCoords[i] + step;

                    // 첫 칸이 맵 밖이면 이동할 수 없지만, 두 번째 칸만 맵 밖인 경우에는
                    // 2칸 이동을 예약하고 실제 실행 중 맵 경계에서 멈추게 합니다.
                    if (!gridManager.IsValidCoord(nextCoord))
                        return moveStep > 0;

                    int nextGridIndex = gridManager.CoordToIndex(nextCoord);

                    // 첫 칸의 고정 장애물은 한 칸도 도망갈 수 없으므로 예약 후보에서 제외합니다.
                    // 두 번째 칸의 잔해처럼 막힌 오브젝트는 첫 칸까지 이동한 뒤 충돌할 수 있으므로
                    // 2칸 이동 예약 자체는 유지합니다.
                    if (moveStep == 0 &&
                        gridEffectController != null &&
                        gridEffectController.IsBlocked(nextGridIndex))
                    {
                        return false;
                    }

                    occupiedCoords[i] = nextCoord;
                }
            }

            return true;
        }

        private static int GetEscapeOpenSpaceScore(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset,
            BattleGridEffectController gridEffectController)
        {
            if (monsterUnit == null ||
                gridManager == null ||
                monsterUnit.MainGridIndex < 0 ||
                moveOffset == Vector2Int.zero)
            {
                return -1;
            }

            Vector2Int start = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int destination = start + moveOffset;

            // 경계 밖으로 향하는 2칸 이동은 실행 시 마지막 유효 칸에서 멈춥니다.
            // 경계 밖 좌표 대신 실제 도착 가능한 칸으로 주변 공간을 평가합니다.
            if (!gridManager.IsValidCoord(destination))
            {
                Vector2Int step = new Vector2Int(
                    moveOffset.x == 0 ? 0 : (moveOffset.x > 0 ? 1 : -1),
                    moveOffset.y == 0 ? 0 : (moveOffset.y > 0 ? 1 : -1));
                destination = start + step;
                if (!gridManager.IsValidCoord(destination))
                    return -1;
            }

            Vector2Int[] directions =
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            int score = 0;

            for (int directionIndex = 0; directionIndex < directions.Length; directionIndex++)
            {
                Vector2Int coord = destination;

                // 랜서는 2칸씩 이동하므로 도착 위치에서 각 방향으로 2칸까지
                // 다시 움직일 여유가 있는지를 탈출 공간 점수로 사용합니다.
                for (int step = 0; step < 2; step++)
                {
                    coord += directions[directionIndex];

                    if (!gridManager.IsValidCoord(coord))
                        break;

                    int gridIndex = gridManager.CoordToIndex(coord);

                    // 열린 공간 평가에서도 현재 유닛 위치는 미래에 바뀔 수 있으므로
                    // 장애물로 확정하지 않습니다. 고정 장애물만 공간을 막는 것으로 봅니다.
                    if (gridEffectController != null && gridEffectController.IsBlocked(gridIndex))
                        break;

                    score++;
                }
            }

            return score;
        }

        private static bool IsRiskyEscapeMove(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset,
            BattleGridEffectController gridEffectController)
        {
            if (monsterUnit == null ||
                gridManager == null ||
                gridEffectController == null ||
                monsterUnit.MainGridIndex < 0)
            {
                return false;
            }

            Vector2Int coord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            int stepCount = Mathf.Max(Mathf.Abs(moveOffset.x), Mathf.Abs(moveOffset.y));

            if (stepCount <= 0)
                return false;

            Vector2Int step = new(
                moveOffset.x == 0 ? 0 : (moveOffset.x > 0 ? 1 : -1),
                moveOffset.y == 0 ? 0 : (moveOffset.y > 0 ? 1 : -1));

            for (int i = 0; i < stepCount; i++)
            {
                coord += step;

                if (!gridManager.IsValidCoord(coord))
                    return true;

                int gridIndex = gridManager.CoordToIndex(coord);

                if (IsRiskyGroundEffect(monsterUnit, gridIndex, gridEffectController))
                    return true;
            }

            return false;
        }
    }
}
