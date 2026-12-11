using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

[CreateAssetMenu(menuName = "Relic/Skill Effect Targeting Database")]
public sealed class SkillEffectTargetingDatabase : ScriptableObject
{
    [Serializable]
    public sealed class Rule
    {
        public string SkillId;
        public string EffectId;
        public bool RangeEndOnly;
    }

    public List<Rule> Rules = new();

    public bool RequiresRangeEnd(string skillId, string effectId)
    {
        foreach (var rule in Rules)
            if (rule != null && rule.SkillId == skillId && rule.EffectId == effectId)
                return rule.RangeEndOnly;
        return false;
    }

    public static bool IsRangeEnd(IReadOnlyList<Vector2Int> offsets, Vector2Int targetOffset)
    {
        if (offsets == null || offsets.Count == 0) return false;
        int maxDistance = 0;
        bool contains = false;
        foreach (var offset in offsets)
        {
            maxDistance = Math.Max(maxDistance, offset.sqrMagnitude);
            contains |= offset == targetOffset;
        }
        return contains && targetOffset.sqrMagnitude == maxDistance;
    }

    public static bool AcceptsTarget(string effectId, BattleEffectContext context)
    {
        if (context?.PlayerSkillData == null) return true;
        var database = Resources.Load<SkillEffectTargetingDatabase>("Data/SkillEffectTargetingDatabase");
        if (database == null || !database.RequiresRangeEnd(context.PlayerSkillData.SkillId, effectId))
            return true;
        if (context.PlayerCaster == null || context.GridManager == null) return false;
        int target = context.MonsterTarget != null ? context.MonsterTarget.MainGridIndex
            : context.PlayerTarget != null ? context.PlayerTarget.CurrentGridIndex : -1;
        if (target < 0) return false;
        var ranges = DataManager.Instance?.RangeDatabase;
        string rangeId = BattleEquipmentEffectService.GetEffectiveRangeId(
            context.PlayerCaster.RuntimeData, context.PlayerSkillData);
        if (ranges == null || !ranges.TryGet(rangeId, out SkillRangeData range)) return false;
        Vector2Int offset = context.GridManager.IndexToCoord(target)
            - context.GridManager.IndexToCoord(context.PlayerCaster.CurrentGridIndex);
        // Horizontal reflection is its own inverse. Use authored offsets so an off-board
        // endpoint never turns an inner cell into the endpoint.
        offset = BattleDirectionUtility.RotateOffset(offset, context.Direction);
        if (context.MonsterTarget != null)
        {
            foreach (int occupied in context.MonsterTarget.OccupiedGridIndices)
            {
                Vector2Int occupiedOffset = context.GridManager.IndexToCoord(occupied)
                    - context.GridManager.IndexToCoord(context.PlayerCaster.CurrentGridIndex);
                if (IsRangeEnd(range.Positions, BattleDirectionUtility.RotateOffset(occupiedOffset, context.Direction)))
                    return true;
            }
            return false;
        }
        return IsRangeEnd(range.Positions, offset);
    }
}
