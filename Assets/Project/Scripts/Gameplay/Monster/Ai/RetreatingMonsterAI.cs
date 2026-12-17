using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

namespace Relic.Gameplay.Monster
{
    public abstract class RetreatingMonsterAI : MonsterAIBase
    {
        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context)
        {
            return GetConfiguredSkill(monster, 3);
        }

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monsterUnit,
            BattleContext context,
            GridManager gridManager)
        {
            MonsterAIPlan plan = new();

            if (monsterUnit == null || monsterUnit.RuntimeData == null || gridManager == null)
                return plan;

            MonsterRuntimeData runtime = monsterUnit.RuntimeData;
            string moveSkillId = GetConfiguredSkill(runtime, 1);
            string attackSkillId = GetConfiguredSkill(runtime, 2);
            string areaSkillId = GetConfiguredSkill(runtime, 3);

            int targetGridIndex = FindNearestCharacterTargetGridIndex(monsterUnit, gridManager);
            if (targetGridIndex < 0)
            {
                AddAreaEffectAction(plan, areaSkillId);
                return plan;
            }

            // 플레이어 효과를 받았거나 주변 8칸에 캐릭터가 있으면 공격 후 도주합니다.
            // 주변 8칸은 대각선을 포함하며, 공격 스킬의 사거리와는 별개입니다.
            bool wasAffectedByPlayer = monsterUnit.RuntimeData.PendingPlayerEffectEscape;
            Vector2Int monsterCoord = gridManager.IndexToCoord(monsterUnit.MainGridIndex);
            int adjacentTargetGridIndex = SelectTargetByDistance(
                monsterUnit.MainGridIndex, FindCharacterTargetGridIndices(), gridManager, -1,
                index =>
                {
                    if (index < 0 || gridManager.GetCellByIndex(index) == null)
                        return -1;

                    Vector2Int target = gridManager.IndexToCoord(index);
                    return TargetGridDistance(monsterCoord, target) == 1 ? index : -1;
                },
                useCardinalDistance: true);
            bool hasAdjacentCharacter = adjacentTargetGridIndex >= 0;

            if (!wasAffectedByPlayer && !hasAdjacentCharacter)
            {
                AddAreaEffectAction(plan, areaSkillId);
                return plan;
            }

            AddAreaEffectAction(plan, areaSkillId);
            int retreatTarget = hasAdjacentCharacter ? adjacentTargetGridIndex : targetGridIndex;
            plan.LinkedMove = new MonsterAILinkedMove(
                attackSkillId, moveSkillId,
                canUseOffset => FindRetreatMove(monsterUnit, retreatTarget, gridManager, moveSkillId, 2, canUseOffset),
                () => runtime.PendingPlayerEffectEscape = false);

            return plan;
        }

        private static void AddAreaEffectAction(MonsterAIPlan plan, string areaSkillId)
        {
            if (string.IsNullOrEmpty(areaSkillId))
                return;

            // 현재 바라보는 방향으로 광역 효과를 사용하며 방향을 강제하지 않습니다.
            plan.Add(new MonsterAIAction(
                areaSkillId,
                Vector2Int.zero,
                MonsterAISlotPreference.Back,
                -1,
                10
            ));
        }

    }
}
