using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public class MuckAI : MonsterAIBase
    {
        private const string MoveSkillId = "S_Monster_01";
        private const string AttackSkillId = "S_Monster_02";

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return AttackSkillId;
        }

        public override MonsterAIPlan CreatePlan(MonsterUnit monsterUnit, BattleContext context, GridManager gridManager)
        {
            MonsterAIPlan plan = new();
            if (monsterUnit == null || monsterUnit.RuntimeData == null || gridManager == null)
                return plan;

            BattleCharacter nearest = FindNearestPlayer(monsterUnit, gridManager);
            int targetGridIndex = nearest != null ? nearest.CurrentGridIndex : -1;
            if (targetGridIndex < 0)
                return plan;

            BattleGridEffectController gridEffects =
                UnityEngine.Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            Vector2Int moveOffset = FindNonCollisionApproachStep(monsterUnit, gridManager, targetGridIndex, gridEffects, MoveSkillId);
            const int group = 1;

            // Face the reserved target even when no movement is needed.
            // For movement, keep the movement direction as the facing priority.
            // When the target is directly above or below, retain the current facing.
            Vector2Int current = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            Vector2Int target = gridManager.IndexToCoord(targetGridIndex);
            int horizontal = target.x - current.x;
            BattleDirection reservedDirection = monsterUnit.RuntimeData.Direction;
            bool hasReservedDirection = horizontal != 0;
            if (hasReservedDirection)
            {
                reservedDirection = horizontal > 0 ? BattleDirection.Right : BattleDirection.Left;
                SetFacingForReservation(monsterUnit, reservedDirection);
            }

            if (moveOffset != Vector2Int.zero)
            {
                plan.Add(new MonsterAIAction(
                    MoveSkillId, moveOffset, MonsterAISlotPreference.Front, group, 0));
            }

            // The projectile targets the nearest character's tile, regardless of attack range.
            // Keep the attack reserved even when no approach move is possible.
            plan.Add(new MonsterAIAction(
                AttackSkillId,
                Vector2Int.zero,
                MonsterAISlotPreference.SameSlot,
                group,
                1,
                hasForcedDirection: hasReservedDirection,
                forcedDirection: reservedDirection,
                explicitRangeGridIndices: new List<int> { targetGridIndex }));

            return plan;
        }

        private static void SetFacingForReservation(MonsterUnit monsterUnit, BattleDirection direction)
        {
            if (monsterUnit == null)
                return;

            BattleUnitFacing facing = monsterUnit.GetComponentInChildren<BattleUnitFacing>(true);
            if (facing != null)
                facing.FaceRight(direction == BattleDirection.Right);

            if (monsterUnit.RuntimeData != null)
                monsterUnit.RuntimeData.Direction = direction;
        }

    }
}
