using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public abstract partial class MonsterAIBase
    {
        protected static List<Vector2Int> GetSkillRangeOffsets(
            MonsterUnit monsterUnit,
            string skillId)
        {
            MonsterSkillData skillData =
                DataManager.Instance?.MonsterSkillDatabase?.Get(skillId);
            bool facingRight = monsterUnit?.RuntimeData?.Direction == BattleDirection.Right;
            return MonsterSkillRangeService.BuildRangeOffsets(
                skillData,
                facingRight,
                DataManager.Instance?.RangeDatabase);
        }

        protected static string GetSkillRangeId(string skillId)
        {
            return DataManager.Instance?.MonsterSkillDatabase?.Get(skillId)?.RangeId;
        }

        protected static List<Vector2Int> GetSkillRangeOffsetsAtDistance(
            MonsterUnit monsterUnit,
            string skillId,
            int distance)
        {
            List<Vector2Int> source = GetSkillRangeOffsets(monsterUnit, skillId);
            List<Vector2Int> result = new();
            for (int i = 0; i < source.Count; i++)
            {
                Vector2Int offset = source[i];
                if (Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) == distance)
                    result.Add(offset);
            }
            return result;
        }

        // Distance for selecting nearest/farthest targets on the 8-direction grid.
        // This is not a pathfinding cost or a skill range check.
        protected static int CardinalDistance(Vector2Int a, Vector2Int b) =>
            Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        protected static int DistanceToTargetRow(Vector2Int position, Vector2Int target) =>
            Mathf.Abs(position.y - target.y);

        protected static bool IsHorizontalNeighbor(Vector2Int position, Vector2Int target) =>
            DistanceToApproachGoal(position, target, ApproachGoal.HorizontalNeighbor) == 0;

        protected static int TargetGridDistance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        // Compare target distances consistently: 8-direction distance first,
        // then horizontal + vertical distance to resolve equal primary distances.
        // Negative means a is nearer, positive means b is nearer.
        protected static int CompareTargetDistance(Vector2Int origin, Vector2Int a, Vector2Int b)
        {
            int aPrimary = TargetGridDistance(origin, a);
            int bPrimary = TargetGridDistance(origin, b);
            if (aPrimary != bPrimary)
                return aPrimary.CompareTo(bPrimary);

            int aSecondary = CardinalDistance(origin, a);
            int bSecondary = CardinalDistance(origin, b);
            return aSecondary.CompareTo(bSecondary);
        }

        public virtual MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            MonsterAIPlan plan = new();

            if (monsterUnit == null || monsterUnit.RuntimeData == null)
                return plan;

            string skillId = SelectSkill(monsterUnit.RuntimeData, context);

            if (string.IsNullOrWhiteSpace(skillId))
                return plan;

            plan.Add(new MonsterAIAction(
                skillId,
                Vector2Int.zero,
                MonsterAISlotPreference.Front
            ));

            return plan;
        }

        public virtual Vector2Int SelectMoveOffset(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager,
            int moveAmount)
        {
            return GetRandomMoveOffset(moveAmount);
        }

        protected Vector2Int GetRandomMoveOffset(int moveAmount)
        {
            Vector2Int[] directions =
            {
                Vector2Int.left,
                Vector2Int.right,
                Vector2Int.up,
                Vector2Int.down
            };

            return directions[BattleRandom.Range(0, directions.Length)] * moveAmount;
        }

        public abstract string SelectSkill(
            MonsterRuntimeData monster,
            BattleContext context
        );

        protected bool IsFirstTurn(MonsterRuntimeData monster)
        {
            return monster.TurnCount <= 0;
        }

        protected bool IsHPBelow(MonsterRuntimeData monster, float percent)
        {
            return monster.GetHPPercent() <= percent;
        }

        protected string PickWeighted(params (string skillId, int weight)[] candidates)
        {
            int totalWeight = 0;

            for (int i = 0; i < candidates.Length; i++)
                totalWeight += candidates[i].weight;

            if (totalWeight <= 0)
                return candidates.Length > 0 ? candidates[0].skillId : null;

            int random = BattleRandom.Range(0, totalWeight);
            int current = 0;

            for (int i = 0; i < candidates.Length; i++)
            {
                current += candidates[i].weight;

                if (random < current)
                    return candidates[i].skillId;
            }

            return candidates[0].skillId;
        }

        protected BattleCharacter[] FindPlayers() => FindPlayersInStableOrder();

        internal static BattleCharacter[] FindPlayersInStableOrder()
        {
            var players = Object.FindObjectsByType<BattleCharacter>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            // Unity discovery order is not stable across scene loads.
            System.Array.Sort(players, (a, b) => string.CompareOrdinal(a.CharacterId, b.CharacterId));
            return players;
        }

        protected bool IsAlivePlayer(BattleCharacter player)
        {
            return player != null &&
                   player.RuntimeData != null &&
                   !player.RuntimeData.IsDead;
        }

        protected List<int> FindCharacterTargetGridIndices()
        {
            List<int> result = new();
            BattleCharacter[] players = FindPlayers();

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                    continue;

                if (!result.Contains(player.CurrentGridIndex))
                    result.Add(player.CurrentGridIndex);
            }

            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

            if (gridEffectController != null)
            {
                IReadOnlyList<int> gridEffectTargets =
                    gridEffectController.GetCharacterTargetGridIndices();

                for (int i = 0; i < gridEffectTargets.Count; i++)
                {
                    int gridIndex = gridEffectTargets[i];

                    if (gridIndex >= 0 && !result.Contains(gridIndex))
                        result.Add(gridIndex);
                }
            }

            return result;
        }

        protected int FindNearestCharacterTargetGridIndex(
            MonsterUnit monsterUnit, GridManager gridManager)
        {
            if (monsterUnit == null || gridManager == null || monsterUnit.MainGridIndex < 0)
                return -1;

            return SelectTargetByDistance(
                monsterUnit.MainGridIndex, FindCharacterTargetGridIndices(), gridManager, -1,
                index => index >= 0 && gridManager.GetCellByIndex(index) != null ? index : -1,
                farthest: false, randomizeTies: true);
        }

        protected Vector2Int GetMoveTowardNearestPlayer(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            int moveAmount)
        {
            int targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);

            if (targetGridIndex < 0)
                return Vector2Int.zero;

            return GetMoveTowardTarget(monsterUnit.MainGridIndex, targetGridIndex, gridManager, moveAmount);
        }

        protected BattleCharacter FindNearestPlayer(MonsterUnit monsterUnit, GridManager gridManager) =>
            FindPlayerByDistance(monsterUnit != null ? monsterUnit.MainGridIndex : -1, gridManager);

        protected int FindRangedAttackOrigin(
            MonsterUnit monsterUnit,
            int casterGridIndex,
            MonsterSkillData attackSkill,
            string attackRangeId,
            GridManager gridManager)
        {
            if (monsterUnit == null ||
                attackSkill == null ||
                gridManager == null ||
                casterGridIndex < 0 ||
                string.IsNullOrWhiteSpace(attackRangeId) ||
                attackRangeId.Trim() == "0")
            {
                return -1;
            }

            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;

            if (rangeDatabase == null)
                return -1;

            List<int> candidateGridIndices = BattleRangeCalculator.GetSelectionRangeIndices(
                casterGridIndex,
                attackRangeId,
                rangeDatabase,
                gridManager);

            if (candidateGridIndices == null || candidateGridIndices.Count <= 0)
                return -1;

            List<int> validOrigins = new();

            for (int i = 0; i < candidateGridIndices.Count; i++)
            {
                int candidateGridIndex = candidateGridIndices[i];

                if (candidateGridIndex < 0)
                    continue;

                BattleDirection direction = GetDirectionToNearestPlayer(candidateGridIndex, gridManager);

                List<int> attackRange = MonsterSkillRangeService.BuildRangeGridIndices(
                    monsterUnit,
                    attackSkill,
                    gridManager,
                    direction == BattleDirection.Right,
                    candidateGridIndex,
                    rangeDatabase);

                List<int> targetGridIndices = MonsterSkillRangeService.FilterTargetGridIndices(
                    attackSkill,
                    attackRange);

                if (targetGridIndices.Count > 0)
                    validOrigins.Add(candidateGridIndex);
            }

            if (validOrigins.Count <= 0)
                return -1;

            return validOrigins[BattleRandom.Range(0, validOrigins.Count)];
        }

        protected int GetProjectedMainGridIndex(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            Vector2Int moveOffset)
        {
            if (monsterUnit == null || gridManager == null || monsterUnit.MainGridIndex < 0)
                return -1;

            if (moveOffset == Vector2Int.zero)
                return monsterUnit.MainGridIndex;

            Vector2Int currentCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int projectedCoord = currentCoord + moveOffset;

            return gridManager.IsValidCoord(projectedCoord)
                ? gridManager.CoordToIndex(projectedCoord)
                : monsterUnit.MainGridIndex;
        }

        protected BattleDirection GetDirectionToNearestPlayer(
            int originGridIndex,
            GridManager gridManager)
        {
            if (gridManager == null || originGridIndex < 0)
                return BattleDirection.Left;

            List<int> targets = FindCharacterTargetGridIndices();
            Vector2Int originCoord = gridManager.IndexToCoord(originGridIndex);
            int nearestGridIndex = -1;
            int equalDistanceCount = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                int gridIndex = targets[i];

                if (gridIndex < 0)
                    continue;

                Vector2Int targetCandidateCoord = gridManager.IndexToCoord(gridIndex);
                if (nearestGridIndex < 0)
                {
                    nearestGridIndex = gridIndex;
                    equalDistanceCount = 1;
                    continue;
                }

                int comparison = CompareTargetDistance(originCoord, targetCandidateCoord,
                    gridManager.IndexToCoord(nearestGridIndex));
                if (comparison < 0)
                {
                    nearestGridIndex = gridIndex;
                    equalDistanceCount = 1;
                }
                else if (comparison == 0)
                {
                    equalDistanceCount++;
                    if (BattleRandom.Range(0, equalDistanceCount) == 0)
                        nearestGridIndex = gridIndex;
                }
            }

            if (nearestGridIndex < 0)
                return BattleDirection.Left;

            Vector2Int targetCoord = gridManager.IndexToCoord(nearestGridIndex);

            return targetCoord.x >= originCoord.x
                ? BattleDirection.Right
                : BattleDirection.Left;
        }

        protected BattleCharacter FindFarthestPlayer(MonsterUnit monsterUnit, GridManager gridManager) =>
            FindPlayerByDistance(monsterUnit != null ? monsterUnit.MainGridIndex : -1, gridManager, farthest: true);

        protected BattleCharacter FindPlayerByDistance(int originGridIndex, GridManager gridManager, bool farthest = false)
        {
            return SelectTargetByDistance(
                originGridIndex, FindPlayers(), gridManager, default(BattleCharacter),
                player => IsAlivePlayer(player) ? player.CurrentGridIndex : -1,
                farthest, randomizeTies: true);
        }

        protected static T SelectTargetByDistance<T>(
            int originGridIndex, IReadOnlyList<T> targets, GridManager gridManager,
            T noTarget, System.Func<T, int> getGridIndex, bool farthest = false,
            bool useCardinalDistance = false, bool sameRowOnly = false, bool randomizeTies = false)
        {
            if (originGridIndex < 0 || targets == null || gridManager == null)
                return noTarget;

            Vector2Int origin = gridManager.IndexToCoord(originGridIndex);
            Vector2Int bestPosition = default;
            T best = noTarget;
            int tiedCount = 0;
            foreach (T candidate in targets)
            {
                int gridIndex = getGridIndex(candidate);
                if (gridIndex < 0)
                    continue;

                Vector2Int position = gridManager.IndexToCoord(gridIndex);
                if (sameRowOnly && DistanceToTargetRow(position, origin) != 0)
                    continue;

                int comparison = tiedCount == 0 ? -1
                    : useCardinalDistance
                        ? CardinalDistance(origin, position).CompareTo(CardinalDistance(origin, bestPosition))
                        : CompareTargetDistance(origin, position, bestPosition);
                if (tiedCount != 0 && farthest)
                    comparison = -comparison;

                if (comparison > 0)
                    continue;

                if (comparison == 0)
                {
                    if (!randomizeTies || BattleRandom.Range(0, ++tiedCount) != 0)
                        continue;
                }
                else
                {
                    tiedCount = 1;
                }

                best = candidate;
                bestPosition = position;
            }

            return best;
        }

        protected BattleCharacter FindHighestHPPlayer()
        {
            BattleCharacter[] players = FindPlayers();

            BattleCharacter result = null;
            int highestHP = -1;

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (!IsAlivePlayer(player))
                    continue;

                if (player.RuntimeData.CurrentHP > highestHP)
                {
                    highestHP = player.RuntimeData.CurrentHP;
                    result = player;
                }
            }

            return result;
        }

        protected Vector2Int GetMoveTowardTarget(
            int fromIndex,
            int targetIndex,
            GridManager gridManager,
            int moveAmount)
        {
            Vector2Int from = gridManager.IndexToCoord(fromIndex);
            Vector2Int target = gridManager.IndexToCoord(targetIndex);
            Vector2Int diff = target - from;

            if (diff == Vector2Int.zero)
                return Vector2Int.zero;

            if (Mathf.Abs(diff.x) >= Mathf.Abs(diff.y))
                return new Vector2Int(diff.x > 0 ? moveAmount : -moveAmount, 0);

            return new Vector2Int(0, diff.y > 0 ? moveAmount : -moveAmount);
        }

        protected Vector2Int GetDirectionToTarget(
            int fromIndex,
            int targetIndex,
            GridManager gridManager)
        {
            Vector2Int from = gridManager.IndexToCoord(fromIndex);
            Vector2Int target = gridManager.IndexToCoord(targetIndex);
            Vector2Int diff = target - from;

            if (Mathf.Abs(diff.x) >= Mathf.Abs(diff.y))
                return new Vector2Int(diff.x > 0 ? 1 : -1, 0);

            return new Vector2Int(0, diff.y > 0 ? 1 : -1);
        }

        protected Vector2Int GetMoveAwayFromNearestPlayer(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            int moveAmount)
        {
            int targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);

            if (targetGridIndex < 0)
                return Vector2Int.zero;

            Vector2Int toward = GetMoveTowardTarget(
                monsterUnit.MainGridIndex,
                targetGridIndex,
                gridManager,
                moveAmount
            );

            return -toward;
        }

        protected bool HasPlayerAround8(
            MonsterUnit monsterUnit,
            GridManager gridManager)
        {
            List<int> targets = FindCharacterTargetGridIndices();
            Vector2Int monsterCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);

            for (int i = 0; i < targets.Count; i++)
            {
                int gridIndex = targets[i];

                if (gridIndex < 0)
                    continue;

                Vector2Int targetCoord = gridManager.IndexToCoord(gridIndex);
                int dx = Mathf.Abs(targetCoord.x - monsterCoord.x);
                int dy = Mathf.Abs(targetCoord.y - monsterCoord.y);

                if (dx <= 1 && dy <= 1)
                    return true;
            }

            return false;
        }

        protected Vector2Int GetBestFallbackMoveTowardNearestPlayer(
            MonsterUnit monsterUnit,
            GridManager gridManager, string moveSkillId, int targetGridIndex = -1)
        {
            if (monsterUnit == null || gridManager == null)
                return Vector2Int.zero;

            if (targetGridIndex < 0)
                targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);

            if (targetGridIndex < 0)
                return Vector2Int.zero;

            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);
            Vector2Int currentCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int bestOffset = Vector2Int.zero;
            int bestRiskRank = int.MaxValue;
            int bestDistance = int.MaxValue;

            List<Vector2Int> moveOffsets = GetSkillRangeOffsets(monsterUnit, moveSkillId);
            for (int i = 0; i < moveOffsets.Count; i++)
            {
                Vector2Int candidateOffset = moveOffsets[i];

                if (!CanMonsterMove(monsterUnit, gridManager, candidateOffset))
                    continue;

                int candidateGridIndex = GetProjectedMainGridIndex(monsterUnit, gridManager, candidateOffset);
                bool isRisky = IsRiskyGroundEffect(monsterUnit, candidateGridIndex, gridEffectController);
                int riskRank = isRisky ? 1 : 0;
                Vector2Int candidateCoord = currentCoord + candidateOffset;
                int distance =
                    Mathf.Abs(targetCoord.x - candidateCoord.x) +
                    Mathf.Abs(targetCoord.y - candidateCoord.y);

                if (riskRank > bestRiskRank)
                    continue;

                if (riskRank == bestRiskRank && distance >= bestDistance)
                    continue;

                bestRiskRank = riskRank;
                bestDistance = distance;
                bestOffset = candidateOffset;
            }

            return bestOffset;
        }

        protected Vector2Int GetBestMoveTowardNearestPlayer(
    MonsterUnit monsterUnit,
    GridManager gridManager,
    List<Vector2Int> moveOffsets)
        {
            int targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);

            if (targetGridIndex < 0)
                return Vector2Int.zero;

            return GetBestMoveTowardTarget(
                monsterUnit,
                targetGridIndex,
                gridManager,
                moveOffsets
            );
        }

        protected Vector2Int GetBestMoveTowardTarget(
            MonsterUnit monsterUnit,
            int targetGridIndex,
            GridManager gridManager,
            List<Vector2Int> moveOffsets)
        {
            if (monsterUnit == null || gridManager == null || moveOffsets == null)
                return Vector2Int.zero;

            int currentMainIndex = monsterUnit.MainGridIndex;

            if (currentMainIndex < 0)
                return Vector2Int.zero;

            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);
            Vector2Int currentCoord = gridManager.IndexToCoord(currentMainIndex);

            Vector2Int bestOffset = Vector2Int.zero;
            int bestDistance = int.MaxValue;

            for (int i = 0; i < moveOffsets.Count; i++)
            {
                Vector2Int offset = moveOffsets[i];

                if (!CanMonsterMove(monsterUnit, gridManager, offset))
                    continue;

                Vector2Int movedCoord = currentCoord + offset;

                int distance =
                    TargetGridDistance(targetCoord, movedCoord);

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestOffset = offset;
                }
            }

            return bestOffset;
        }

        protected Vector2Int GetBestMoveAwayFromNearestPlayer(
            MonsterUnit monsterUnit,
            GridManager gridManager,
            List<Vector2Int> moveOffsets)
        {
            int targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);

            if (targetGridIndex < 0)
                return Vector2Int.zero;

            return GetBestMoveAwayFromTarget(
                monsterUnit,
                targetGridIndex,
                gridManager,
                moveOffsets
            );
        }

        protected Vector2Int GetBestMoveAwayFromTarget(
            MonsterUnit monsterUnit,
            int targetGridIndex,
            GridManager gridManager,
            List<Vector2Int> moveOffsets)
        {
            if (monsterUnit == null || gridManager == null || moveOffsets == null)
                return Vector2Int.zero;

            int currentMainIndex = monsterUnit.MainGridIndex;

            if (currentMainIndex < 0)
                return Vector2Int.zero;

            Vector2Int targetCoord = gridManager.IndexToCoord(targetGridIndex);
            Vector2Int currentCoord = gridManager.IndexToCoord(currentMainIndex);

            Vector2Int bestOffset = Vector2Int.zero;
            int bestDistance = -1;

            for (int i = 0; i < moveOffsets.Count; i++)
            {
                Vector2Int offset = moveOffsets[i];

                if (!CanMonsterMove(monsterUnit, gridManager, offset))
                    continue;

                Vector2Int movedCoord = currentCoord + offset;

                int distance =
                    TargetGridDistance(targetCoord, movedCoord);

                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    bestOffset = offset;
                }
            }

            return bestOffset;
        }

        protected static string GetConfiguredSkill(MonsterRuntimeData monster, int actionIndex)
        {
            string[] slots = monster?.PossibleSkillIdsByActionIndex;
            return slots != null && actionIndex > 0 && actionIndex <= slots.Length
                ? slots[actionIndex - 1]
                : null;
        }
    }
}
