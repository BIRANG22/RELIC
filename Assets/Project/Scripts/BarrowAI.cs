using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    /// <summary>
    /// 바로우 AI
    /// - 행동 범위: MonsterMasterData의 AttackRange(Range_20)
    /// - 이동: 공격 후 주변 8칸에 캐릭터가 있거나 기존 행동 범위 조건을 만족하면 최대 2칸 도주를 시도합니다.
    /// - 직사: 같은 가로 라인에 캐릭터가 있으면 정면 일직선으로 공격합니다.
    /// - 곡사: 같은 가로 라인에 캐릭터가 없으면 가장 먼 캐릭터의 위치를 중심으로 게임데이터의 범위를 공격합니다.
    /// </summary>
    public class BarrowAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_18";
        private const string DirectShotSkillId = "S_Monster_19";
        private const string ArcShotSkillId = "S_Monster_20";

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return DirectShotSkillId;
        }

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            MonsterAIPlan plan = new();
            if (monsterUnit == null || monsterUnit.RuntimeData == null || gridManager == null)
                return plan;

            int attackOrigin = monsterUnit.MainGridIndex;
            if (attackOrigin < 0 ||
                !TryBuildShot(monsterUnit, attackOrigin, gridManager, out MonsterAIAction attack))
                return plan;

            MonsterRuntimeData runtime = monsterUnit.RuntimeData;
            BattleCharacter nearest = FindPlayerByDistance(attackOrigin, gridManager);
            if (nearest != null &&
                (runtime.PendingPlayerEffectEscape ||
                 TargetGridDistance(gridManager.IndexToCoord(attackOrigin),
                     gridManager.IndexToCoord(nearest.CurrentGridIndex)) == 1))
            {
                int retreatTarget = nearest.CurrentGridIndex;
                runtime.PendingPlayerEffectEscape = false;
                plan.LinkedMove = new MonsterAILinkedMove(
                    attack.SkillId, MoveSkillId,
                    canUseOffset => FindRetreatMove(monsterUnit, retreatTarget, gridManager,
                        MoveSkillId, 2, canUseOffset),
                    onMoveReserved: null,
                    attackAction: attack);
            }
            else
            {
                plan.Add(attack);
            }

            return plan;
        }

        private bool TryBuildShot(
            MonsterUnit monsterUnit, int origin, GridManager gridManager, out MonsterAIAction attack)
        {
            attack = null;
            string skillId = DirectShotSkillId;
            if (!TryBuildDirectShot(origin, gridManager, out BattleDirection direction, out List<int> range))
            {
                BattleCharacter farthestPlayer = FindFarthestPlayerFromGrid(origin, gridManager);
                if (farthestPlayer == null || farthestPlayer.CurrentGridIndex < 0)
                    return false;

                int targetIndex = farthestPlayer.CurrentGridIndex;
                range = BuildArcShotRange(targetIndex, gridManager);
                if (range.Count == 0)
                    return false;

                int horizontal = gridManager.IndexToCoord(targetIndex).x - gridManager.IndexToCoord(origin).x;
                direction = horizontal < 0 ? BattleDirection.Left
                    : horizontal > 0 ? BattleDirection.Right : GetCurrentFacing(monsterUnit);
                skillId = ArcShotSkillId;
            }

            SetFacingForReservedAttack(monsterUnit, direction);
            attack = new MonsterAIAction(skillId, Vector2Int.zero, MonsterAISlotPreference.Front,
                rangeOriginGridIndex: origin, explicitRangeGridIndices: range);
            return true;
        }

        private bool TryBuildDirectShot(
            int originGridIndex,
            GridManager gridManager,
            out BattleDirection direction,
            out List<int> rangeGridIndices)
        {
            direction = BattleDirection.Right;
            rangeGridIndices = new List<int>();

            if (originGridIndex < 0 || gridManager == null)
                return false;

            BattleCharacter[] players = FindPlayers();
            Vector2Int origin = gridManager.IndexToCoord(originGridIndex);

            BattleCharacter bestTarget = null;
            int bestDistance = int.MaxValue;

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (!IsAlivePlayer(player) || player.CurrentGridIndex < 0)
                    continue;

                Vector2Int playerCoord = gridManager.IndexToCoord(player.CurrentGridIndex);

                if (playerCoord.y != origin.y || playerCoord.x == origin.x)
                    continue;

                int distance = Mathf.Abs(playerCoord.x - origin.x);

                if (distance >= bestDistance)
                    continue;

                bestDistance = distance;
                bestTarget = player;
            }

            if (bestTarget == null)
                return false;

            Vector2Int targetCoord = gridManager.IndexToCoord(bestTarget.CurrentGridIndex);
            int horizontalSign = targetCoord.x > origin.x ? 1 : -1;

            direction = horizontalSign > 0
                ? BattleDirection.Right
                : BattleDirection.Left;

            rangeGridIndices = BuildHorizontalLineToGridEdge(
                originGridIndex,
                gridManager,
                horizontalSign);

            return rangeGridIndices.Count > 0;
        }


        private static BattleDirection GetCurrentFacing(MonsterUnit monsterUnit)
        {
            return monsterUnit != null && monsterUnit.RuntimeData != null &&
                   monsterUnit.RuntimeData.Direction == BattleDirection.Left
                ? BattleDirection.Left
                : BattleDirection.Right;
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

        private static List<int> BuildHorizontalLineToGridEdge(
            int originGridIndex,
            GridManager gridManager,
            int horizontalSign)
        {
            return BattleRangeCalculator.GetDirectionRangeIndices(
                originGridIndex,
                GetSkillRangeId(DirectShotSkillId),
                horizontalSign < 0 ? BattleDirection.Left : BattleDirection.Right,
                DataManager.Instance?.RangeDatabase,
                gridManager);
        }

        private BattleCharacter FindFarthestPlayerFromGrid(int originGridIndex, GridManager gridManager)
        {
            return FindPlayerByDistance(originGridIndex, gridManager, farthest: true);
        }

        private static List<int> BuildArcShotRange(
            int centerGridIndex,
            GridManager gridManager)
        {
            if (centerGridIndex < 0 || gridManager == null)
                return new List<int>();

            // Read the area-of-effect offsets from the game data rather than
            // constructing a fixed 3x3 square.
            RangeDatabase rangeDatabase = DataManager.Instance?.RangeDatabase;
            return BattleRangeCalculator.GetSelectionRangeIndices(
                centerGridIndex,
                GetSkillRangeId(ArcShotSkillId),
                rangeDatabase,
                gridManager);
        }
    }
}
