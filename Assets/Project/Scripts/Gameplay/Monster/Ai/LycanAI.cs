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
        private const string ComboSkill = "S_Monster_45";
        private const string RoarSkill = "S_Monster_48";

        public override string SelectSkill(MonsterRuntimeData monster, BattleContext context) => BiteSkill;

        public override MonsterAIPlan CreatePlan(
            MonsterUnit monster, BattleContext context, GridManager grid)
        {
            var plan = new MonsterAIPlan();
            if (monster?.RuntimeData == null || grid == null || monster.MainGridIndex < 0)
                return plan;

            BattleCharacter target = FindNearestPlayer(monster, grid);
            if (target == null)
                return plan;

            bool beast = monster.RuntimeData.MonsterId == ArabellaPhaseTransition.LycanPhaseTwoMonsterId;
            int origin = monster.MainGridIndex;
            Vector2Int targetCell = grid.IndexToCoord(target.CurrentGridIndex);
            var direction = FacingToward(grid.IndexToCoord(origin), targetCell, monster.RuntimeData.Direction);
            if (beast)
            {
                // Vertical steps align the horizontal lane before the charge.
                Vector2Int current = grid.IndexToCoord(origin);
                for (int i = 0; i < 2 && current.y != targetCell.y; i++)
                {
                    int delta = targetCell.y - current.y;
                    Vector2Int offset = Vector2Int.zero;
                    for (int length = Mathf.Min(2, Mathf.Abs(delta)); length > 0; length--)
                    {
                        var candidate = new Vector2Int(0, (delta > 0 ? 1 : -1) * length);
                        if (IsClearLine(monster, grid, current, candidate))
                        {
                            offset = candidate;
                            break;
                        }
                    }
                    if (offset == Vector2Int.zero)
                        break;
                    current += offset;
                    origin = grid.CoordToIndex(current);
                    plan.Add(new MonsterAIAction("S_Monster_46", offset,
                        MonsterAISlotPreference.Earliest, priority: i));
                }
            }
            else if (!HitsTarget(monster, grid, BiteSkill, origin, target.CurrentGridIndex, direction))
            {
                Vector2Int offset = GetMoveTowardTarget(origin, target.CurrentGridIndex, grid, 1);
                if (offset != Vector2Int.zero && CanMonsterMove(monster, grid, offset))
                {
                    plan.Add(new MonsterAIAction("S_Monster_42", offset, MonsterAISlotPreference.Earliest));
                    origin = GetProjectedMainGridIndex(monster, grid, offset);
                }
            }

            Vector2Int projected = grid.IndexToCoord(origin);
            direction = FacingToward(projected, targetCell, direction);
            AddAttack(plan, BiteSkill, origin, direction);
            if (beast)
            {
                bool canCharge = projected.y == targetCell.y && projected.x != targetCell.x &&
                    Mathf.Abs(projected.x - targetCell.x) <= 6;
                AddAttack(plan, canCharge ? ChargeSkill : RoarSkill, origin, direction);
            }
            else
            {
                string followUp = HasBleed(target) ? ComboSkill : ClawSkill;
                int followUpOrigin = origin;
                if (followUp == ClawSkill)
                {
                    Vector2Int step = direction == BattleDirection.Right ? Vector2Int.right : Vector2Int.left;
                    if (IsClearLine(monster, grid, projected, step))
                        followUpOrigin = grid.CoordToIndex(projected + step);
                }
                AddAttack(plan, followUp, followUpOrigin, direction, origin);
            }

            return plan;
        }

        public static bool HasBleed(BattleCharacter target) =>
            target?.RuntimeData?.StatusEffects?.Exists(status =>
                status != null && status.EffectId == "E_Bleed" && status.Stack > 0) == true;

        private static bool IsClearLine(MonsterUnit monster, GridManager grid, Vector2Int start, Vector2Int offset)
        {
            int length = Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
            if (length == 0)
                return false;

            var step = new Vector2Int(offset.x / length, offset.y / length);
            var effects = Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);
            for (int i = 1; i <= length; i++)
            {
                Vector2Int cell = start + step * i;
                if (!grid.IsValidCoord(cell))
                    return false;
                int index = grid.CoordToIndex(cell);
                if (BattleOccupancyService.IsOccupiedByAnyUnit(index, null, monster) ||
                    effects?.IsBlocked(index) == true)
                    return false;
            }
            return true;
        }

        private static bool HitsTarget(MonsterUnit monster, GridManager grid, string skillId,
            int origin, int target, BattleDirection direction)
        {
            var manager = DataManager.Instance;
            var skill = manager?.MonsterSkillDatabase?.Get(skillId);
            return skill != null && manager.RangeDatabase != null &&
                MonsterSkillRangeService.BuildRangeGridIndices(
                    monster, skill, grid, direction == BattleDirection.Right, origin, manager.RangeDatabase)
                    .Contains(target);
        }

        private static BattleDirection FacingToward(Vector2Int origin, Vector2Int target, BattleDirection fallback)
        {
            if (target.x == origin.x)
                return fallback;
            return target.x > origin.x ? BattleDirection.Right : BattleDirection.Left;
        }

        private static void AddAttack(MonsterAIPlan plan, string skill, int origin,
            BattleDirection direction, int casterOrigin = -1)
        {
            plan.Add(new MonsterAIAction(skill, Vector2Int.zero, MonsterAISlotPreference.Earliest,
                priority: plan.Actions.Count, rangeOriginGridIndex: origin,
                hasForcedDirection: true, forcedDirection: direction,
                rangeOriginCasterGridIndex: casterOrigin >= 0 ? casterOrigin : origin));
        }
    }
}
