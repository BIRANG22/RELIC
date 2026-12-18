using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    /// <summary>
    /// Mort opens with both spells, then alternates them. A close player or health damage
    /// can prompt a one-cell retreat after an attack.
    /// </summary>
    public class MortAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_30";
        internal const string WraithRushSkillId = "S_Monster_31";
        internal const string SpiritExplosionSkillId = "S_Monster_32";
        private const string BloodCurseSkillId = "S_Monster_33";

        private static bool TrackDamageForPlan(MonsterRuntimeData runtime, int battleTurn)
        {
            if (runtime.MortLastPlanTurn != battleTurn)
            {
                runtime.MortLastPlanTurn = battleTurn;
                runtime.MortWasDamaged = false;
            }

            runtime.MortWasDamaged |= runtime.MortTookDamageSincePlan;
            runtime.MortTookDamageSincePlan = false;
            return runtime.MortWasDamaged;
        }

        private static string SelectRotatingSpell(MonsterRuntimeData runtime, int battleTurn, bool receivedDamage)
        {
            if (runtime.MortSpellRotationStartTurn == 0)
            {
                runtime.MortSpellRotationStartTurn = battleTurn;
                runtime.MortStartsWithBloodCurse = receivedDamage;
            }

            bool isEvenRotationTurn = (battleTurn - runtime.MortSpellRotationStartTurn) % 2 == 0;
            return runtime.MortStartsWithBloodCurse == isEvenRotationTurn
                ? BloodCurseSkillId : SpiritExplosionSkillId;
        }

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return WraithRushSkillId;
        }

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            MonsterAIPlan plan = new();

            if (monsterUnit == null ||
                monsterUnit.RuntimeData == null ||
                monsterUnit.RuntimeData.IsDead ||
                monsterUnit.MainGridIndex < 0 ||
                gridManager == null)
            {
                return plan;
            }

            MonsterRuntimeData runtime = monsterUnit.RuntimeData;
            int battleTurn = context != null && context.CurrentTurn > 0
                ? context.CurrentTurn : runtime.TurnCount + 1;
            bool receivedDamage = TrackDamageForPlan(runtime, battleTurn);
            bool isOpeningTurn = battleTurn == 1;
            string rotatingSpell = isOpeningTurn ? null : SelectRotatingSpell(runtime, battleTurn, receivedDamage);

            int origin = monsterUnit.MainGridIndex;
            List<BattleCharacter> targets = FindAlivePlayers();
            if (targets.Count == 0)
                return plan;

            MonsterAIAction rush = BuildAttack(
                WraithRushSkillId, FindNearestSameLineTarget(origin, targets, gridManager),
                origin, runtime.Direction, gridManager, MonsterAISlotPreference.Front);
            MonsterAIAction explosion = null;
            if (isOpeningTurn || rotatingSpell == SpiritExplosionSkillId)
            {
                explosion = BuildAttack(
                    SpiritExplosionSkillId, FindFarthestTarget(origin, targets, gridManager),
                    origin, runtime.Direction, gridManager, MonsterAISlotPreference.Center);
            }

            MonsterAIAction curse = null;
            if (isOpeningTurn || rotatingSpell == BloodCurseSkillId)
            {
                curse = BuildAttack(
                    BloodCurseSkillId, FindNearestTarget(origin, targets, gridManager),
                    origin, runtime.Direction, gridManager, MonsterAISlotPreference.Back);
            }

            BattleCharacter nearest = SelectTargetByDistance(
                origin, targets, gridManager, default(BattleCharacter), target => target.CurrentGridIndex);
            int retreatTarget = nearest.CurrentGridIndex;
            bool isAdjacent = TargetGridDistance(
                gridManager.IndexToCoord(origin), gridManager.IndexToCoord(retreatTarget)) == 1;
            MonsterAIAction linkedAttack = null;
            if (receivedDamage || isAdjacent)
            {
                linkedAttack = rush ?? explosion ?? curse;
                plan.LinkedMove = new MonsterAILinkedMove(
                    linkedAttack.SkillId, MoveSkillId,
                    canUseOffset => FindRetreatMove(monsterUnit, retreatTarget, gridManager, MoveSkillId, 1, canUseOffset),
                    onMoveReserved: null, attackAction: linkedAttack);
            }

            if (rush != linkedAttack) plan.Add(rush);
            if (explosion != linkedAttack) plan.Add(explosion);
            if (curse != linkedAttack) plan.Add(curse);
            return plan;
        }

        private static MonsterAIAction BuildAttack(string skillId, BattleCharacter target,
            int origin, BattleDirection facing, GridManager gridManager, MonsterAISlotPreference slot)
        {
            if (target == null)
                return null;

            int targetIndex = target.CurrentGridIndex;
            int rangeOrigin = skillId == WraithRushSkillId ? origin : targetIndex;
            List<int> explicitRange = skillId == BloodCurseSkillId ? new List<int> { targetIndex } : null;
            return new MonsterAIAction(skillId, Vector2Int.zero, slot,
                rangeOriginGridIndex: rangeOrigin, hasForcedDirection: true,
                forcedDirection: ResolveHorizontalDirection(origin, targetIndex, facing, gridManager),
                explicitRangeGridIndices: explicitRange);
        }

        private List<BattleCharacter> FindAlivePlayers()
        {
            List<BattleCharacter> result = new();
            BattleCharacter[] players = FindPlayers();

            for (int i = 0; i < players.Length; i++)
            {
                BattleCharacter player = players[i];

                if (IsAlivePlayer(player) && player.CurrentGridIndex >= 0)
                    result.Add(player);
            }

            return result;
        }

        private static BattleCharacter FindNearestTarget(
            int originGridIndex,
            List<BattleCharacter> targets,
            GridManager gridManager) =>
            SelectTargetByDistance(
                originGridIndex, targets, gridManager, default(BattleCharacter),
                target => target != null ? target.CurrentGridIndex : -1,
                useCardinalDistance: true);


        private static BattleCharacter FindNearestSameLineTarget(
            int originGridIndex,
            List<BattleCharacter> targets,
            GridManager gridManager) =>
            SelectTargetByDistance(
                originGridIndex, targets, gridManager, default(BattleCharacter),
                target => target != null ? target.CurrentGridIndex : -1,
                useCardinalDistance: true, sameRowOnly: true);

        private BattleCharacter FindFarthestTarget(
            int originGridIndex,
            List<BattleCharacter> targets,
            GridManager gridManager) =>
            SelectTargetByDistance(
                originGridIndex, targets, gridManager, default(BattleCharacter),
                target => IsAlivePlayer(target) ? target.CurrentGridIndex : -1,
                useCardinalDistance: true, farthest: true);

        private static BattleDirection ResolveHorizontalDirection(
            int originGridIndex,
            int targetGridIndex,
            BattleDirection fallbackDirection,
            GridManager gridManager)
        {
            if (originGridIndex < 0 || targetGridIndex < 0 || gridManager == null)
                return fallbackDirection;

            Vector2Int origin = gridManager.IndexToCoord(originGridIndex);
            Vector2Int target = gridManager.IndexToCoord(targetGridIndex);

            if (target.x > origin.x)
                return BattleDirection.Right;

            if (target.x < origin.x)
                return BattleDirection.Left;

            return fallbackDirection;
        }

    }
}
