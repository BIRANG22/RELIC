using System.Collections.Generic;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public sealed class LycanAI : MonsterAIBase
    {
        public const string BiteSkill = "S_Monster_43";
        public const string ClawSkill = "S_Monster_44";
        public const string ChargeSkill = "S_Monster_47";
        private const string PhaseOneMoveSkill = "S_Monster_42";
        private const string PhaseTwoMoveSkill = "S_Monster_46";
        internal const int FirstBiteSlotIndex = 1;
        internal const int LastBiteSlotIndex = 3;
        private const string ComboSkill = "S_Monster_45";
        private const string RoarSkill = "S_Monster_48";

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context) => BiteSkill;

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monster, BattleContext context, GridManager grid)
        {
            var plan = new MonsterAIPlan();
            if (monster?.RuntimeData == null || grid == null || monster.MainGridIndex < 0)
                return plan;

            if (monster.RuntimeData.MonsterId == ArabellaPhaseTransition.LycanPhaseTwoMonsterId)
            {
                AddPhaseTwoActions(plan, monster, grid, Mathf.Max(1, context?.CurrentTurn ?? 1));
                return plan;
            }

            BattleCharacter target = FindNearestPlayer(monster, grid);
            if (target == null)
                return plan;

            int origin = monster.MainGridIndex;
            Vector2Int targetCell = grid.IndexToCoord(target.CurrentGridIndex);
            BattleDirection approachDirection = monster.RuntimeData.Direction;
            if (!IsHorizontalNeighbor(grid.IndexToCoord(origin), targetCell))
            {
                Vector2Int offset = GetBestFallbackMoveTowardNearestPlayer(
                    monster, grid, PhaseOneMoveSkill, target.CurrentGridIndex);
                if (offset != Vector2Int.zero)
                {
                    plan.Add(new MonsterAIAction(PhaseOneMoveSkill, offset, MonsterAISlotPreference.Earliest));
                    origin = GetProjectedMainGridIndex(monster, grid, offset);
                    approachDirection = DirectionAfterMove(offset, approachDirection);
                }
            }

            BattleDirection direction = FaceTarget(grid, origin, targetCell, approachDirection);
            AddAttack(plan, BiteSkill, origin, direction);
            AddAttack(plan, HasBleed(target) ? ComboSkill : ClawSkill, origin, direction);
            return plan;
        }

        private void AddPhaseTwoActions(MonsterAIPlan plan, MonsterUnit monster, GridManager grid, int battleTurn)
        {
            MonsterRuntimeData runtime = monster.RuntimeData;
            if (runtime.LycanPhaseTwoStartTurn == 0)
                runtime.LycanPhaseTwoStartTurn = battleTurn;

            BattleCharacter[] characters = FindPlayers();
            List<int> targets = new();
            foreach (BattleCharacter character in characters)
                if (IsAlivePlayer(character) && character.CurrentGridIndex >= 0)
                    targets.Add(character.CurrentGridIndex);
            if (targets.Count == 0)
                return;

            var gridEffects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            int chargeDistance = DataManager.Instance?.MonsterSkillDatabase?.Get(ChargeSkill)?.GridMove ?? 0;
            List<Vector2Int> moves = VespaAI.FindHorizontalChargeApproach(
                monster, grid, gridEffects, characters, GetSkillRangeOffsets(monster, PhaseTwoMoveSkill),
                targets, chargeDistance > 0 ? chargeDistance : grid.Width,
                out int chargeTarget, out Vector2Int attackOrigin);

            int attackIndex = grid.CoordToIndex(attackOrigin);
            int targetIndex = chargeTarget >= 0
                ? chargeTarget
                : FindNearestPlayer(monster, grid)?.CurrentGridIndex ?? targets[0];
            Vector2Int targetCell = grid.IndexToCoord(targetIndex);
            BattleDirection approachDirection = runtime.Direction;
            foreach (Vector2Int move in moves)
                approachDirection = DirectionAfterMove(move, approachDirection);
            BattleDirection direction = FaceTarget(grid, attackIndex, targetCell, approachDirection);

            bool shouldRoar = IsRoarTurn(battleTurn, runtime.LycanPhaseTwoStartTurn);
            int startIndex = monster.MainGridIndex;
            BattleDirection startDirection = FaceTarget(grid, startIndex, targetCell, runtime.Direction);
            bool roarFirst = shouldRoar && ((moves.Count == 0 && chargeTarget < 0) ||
                HasRoarTarget(monster, grid, startIndex, startDirection, targets));
            if (roarFirst)
                AddAttack(plan, RoarSkill, startIndex, startDirection);

            foreach (Vector2Int move in moves)
            {
                plan.Add(new MonsterAIAction(PhaseTwoMoveSkill, move, MonsterAISlotPreference.Earliest,
                    priority: plan.Actions.Count, hasForcedDirection: move.x == 0, forcedDirection: direction));
            }

            bool chargeFirst = chargeTarget >= 0 && moves.Count == 0;
            int biteOrigin = attackIndex;
            if (chargeFirst)
            {
                AddAttack(plan, ChargeSkill, attackIndex, direction);
                Vector2Int stopBeforeTarget = targetCell + (direction == BattleDirection.Right ? Vector2Int.left : Vector2Int.right);
                biteOrigin = grid.CoordToIndex(stopBeforeTarget);
            }

            AddAttack(plan, BiteSkill, biteOrigin, direction);
            if (chargeTarget >= 0 && !chargeFirst)
                AddAttack(plan, ChargeSkill, attackIndex, direction);
            if (shouldRoar && !roarFirst)
                AddAttack(plan, RoarSkill, biteOrigin, direction);
        }

        private static bool HasRoarTarget(MonsterUnit monster, GridManager grid, int origin,
            BattleDirection direction, List<int> targets)
        {
            MonsterSkillData roar = DataManager.Instance?.MonsterSkillDatabase?.Get(RoarSkill);
            List<int> range = MonsterSkillRangeService.BuildRangeGridIndices(
                monster, roar, grid, direction == BattleDirection.Right, origin);
            return targets.Exists(range.Contains);
        }

        internal static bool IsLycan(string monsterId) => monsterId == ArabellaPhaseTransition.LycanPhaseOneMonsterId ||
            monsterId == ArabellaPhaseTransition.LycanPhaseTwoMonsterId;

        internal static BattleDirection ResolveAttackDirection(int column, int width,
            bool hasPlayerLeft, bool hasPlayerRight, BattleDirection contestedDirection, BattleDirection liveDirection)
        {
            BattleDirection direction = liveDirection;
            if (hasPlayerLeft && hasPlayerRight)
                direction = contestedDirection;
            else if (hasPlayerLeft || hasPlayerRight)
                direction = hasPlayerRight ? BattleDirection.Right : BattleDirection.Left;
            return FaceInwardAtEdge(column, width, direction);
        }

        private static BattleDirection DirectionAfterMove(Vector2Int offset, BattleDirection direction) =>
            offset.x == 0 ? direction : offset.x > 0 ? BattleDirection.Right : BattleDirection.Left;

        internal static bool IsRoarTurn(int battleTurn, int phaseTwoStartTurn) =>
            battleTurn >= phaseTwoStartTurn && (battleTurn - phaseTwoStartTurn) % 2 == 0;

        internal static bool IsSkillAllowedInSlot(string skillId, int slotIndex) =>
            skillId != BiteSkill || (slotIndex >= FirstBiteSlotIndex && slotIndex <= LastBiteSlotIndex);

        public static bool HasBleed(BattleCharacter target) =>
            target?.RuntimeData?.StatusEffects?.Exists(status =>
                status != null && status.EffectId == "E_Bleed" && status.Stack > 0) == true;

        internal static BattleDirection FaceInwardAtEdge(int column, int width, BattleDirection direction)
        {
            if (column == 0 && width > 1)
                return BattleDirection.Right;
            return column == width - 1 && width > 1 ? BattleDirection.Left : direction;
        }

        private static BattleDirection FaceTarget(GridManager grid, int origin, Vector2Int target,
            BattleDirection fallback)
        {
            int column = grid.IndexToCoord(origin).x;
            if (target.x != column)
                fallback = target.x > column ? BattleDirection.Right : BattleDirection.Left;
            return FaceInwardAtEdge(column, grid.Width, fallback);
        }

        private static void AddAttack(MonsterAIPlan plan, string skill, int origin,
            BattleDirection direction)
        {
            plan.Add(new MonsterAIAction(skill, Vector2Int.zero, MonsterAISlotPreference.Earliest,
                priority: plan.Actions.Count, rangeOriginGridIndex: origin,
                hasForcedDirection: true, forcedDirection: direction,
                rangeOriginCasterGridIndex: origin));
        }
    }
}
