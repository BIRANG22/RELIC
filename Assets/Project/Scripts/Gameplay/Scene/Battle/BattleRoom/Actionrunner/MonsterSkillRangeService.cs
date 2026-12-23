using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public static class MonsterSkillRangeService
{
    // Keep the impact shape intact before clipping it to the board. Never read the chosen target.
    public static List<int> BuildForwardPreview(MonsterUnit monster, MonsterSkillData skill,
        GridManager grid, bool facingRight)
    {
        RangeDatabase database = DataManager.Instance?.RangeDatabase;
        var offsets = database?.Get(skill.RangeId)?.Positions;
        if (offsets == null || offsets.Count == 0)
            return new List<int>();

        int minX = offsets[0].x;
        foreach (Vector2Int offset in offsets)
            minX = Mathf.Min(minX, offset.x);

        Vector2Int center = grid.IndexToCoord(monster.MainGridIndex);
        center.x += (facingRight ? 1 : -1) * (1 - minX);
        List<int> cells = new();
        foreach (Vector2Int offset in offsets)
        {
            Vector2Int cell = center + new Vector2Int(facingRight ? offset.x : -offset.x, offset.y);
            if (grid.IsValidCoord(cell))
                cells.Add(grid.CoordToIndex(cell));
        }
        return cells;
    }

    public static List<int> BuildMoveRange(
        MonsterUnit monster,
        MonsterReservedCommand command, GridManager gridManager)
    {
        List<int> range = new();

        if (monster == null || command == null || gridManager == null)
            return range;

        Vector2Int moveOffset = command.MoveOffset;

        if (moveOffset == Vector2Int.zero)
            return range;

        for (int i = 0; i < monster.OccupiedGridIndices.Count; i++)
        {
            Vector2Int currentCoord = gridManager.IndexToCoord(monster.OccupiedGridIndices[i]);
            Vector2Int movedCoord = currentCoord + moveOffset;

            if (!gridManager.IsValidCoord(movedCoord))
                continue;

            int index = gridManager.CoordToIndex(movedCoord);
            if (!range.Contains(index))
                range.Add(index);
        }

        return range;
    }

    public static List<Vector2Int> BuildRangeOffsets(
        MonsterSkillData skillData,
        bool facingRight,
        RangeDatabase rangeDatabase = null)
    {
        List<Vector2Int> result = new();
        if (skillData == null || string.IsNullOrWhiteSpace(skillData.RangeId))
            return result;

        RangeDatabase resolvedRangeDatabase = rangeDatabase ?? DataManager.Instance?.RangeDatabase;
        SkillRangeData rangeData = resolvedRangeDatabase?.Get(skillData.RangeId);
        if (rangeData?.Positions == null)
            return result;

        for (int i = 0; i < rangeData.Positions.Count; i++)
        {
            Vector2Int offset = rangeData.Positions[i];
            if (offset == Vector2Int.zero)
                continue;
            if (!facingRight)
                offset = new Vector2Int(-offset.x, offset.y);
            if (!result.Contains(offset))
                result.Add(offset);
        }

        return result;
    }

    public static List<int> BuildRangeGridIndices(
        MonsterUnit monster,
        MonsterSkillData skillData,
        GridManager gridManager,
        bool facingRight)
    {
        return BuildRangeGridIndices(monster, skillData, gridManager, facingRight, -1);
    }

    public static List<int> BuildRangeGridIndices(
        MonsterUnit monster,
        MonsterSkillData skillData,
        GridManager gridManager,
        bool facingRight,
        int explicitOriginGridIndex,
        RangeDatabase rangeDatabase = null)
    {
        List<int> result = new();

        if (monster == null || skillData == null || gridManager == null)
            return result;

        if (skillData.RangeId == "Range_All")
            return GetAllTargetGridIndices(skillData.Target);

        return BuildRangeGridIndices(
            monster,
            skillData.RangeId,
            gridManager,
            facingRight,
            explicitOriginGridIndex,
            rangeDatabase);
    }

    public static List<int> BuildRangeGridIndices(
        MonsterUnit monster,
        string rangeId,
        GridManager gridManager,
        bool facingRight,
        int explicitOriginGridIndex = -1,
        RangeDatabase rangeDatabase = null)
    {
        List<int> result = new();

        if (monster == null || string.IsNullOrWhiteSpace(rangeId) || gridManager == null)
            return result;

        RangeDatabase resolvedRangeDatabase = rangeDatabase ?? DataManager.Instance?.RangeDatabase;

        if (rangeId == "Range_X-axis")
            return GetXAxisRange(GetOriginGridIndex(monster, explicitOriginGridIndex), gridManager, facingRight);

        SkillRangeData rangeData = resolvedRangeDatabase?.Get(rangeId);

        if (rangeData == null || rangeData.Positions == null)
            return result;

        int originIndex = GetOriginGridIndex(monster, explicitOriginGridIndex);

        if (originIndex < 0)
            return result;

        Vector2Int origin = gridManager.IndexToCoord(originIndex);

        for (int i = 0; i < rangeData.Positions.Count; i++)
        {
            Vector2Int offset = rangeData.Positions[i];

            if (!facingRight)
                offset = new Vector2Int(-offset.x, offset.y);

            Vector2Int coord = origin + offset;

            if (!gridManager.IsValidCoord(coord))
                continue;

            result.Add(gridManager.CoordToIndex(coord));
        }

        return result;
    }

    public static List<int> FilterTargetGridIndices(
        MonsterSkillData skillData,
        List<int> rangeGridIndices)
    {
        if (skillData != null && skillData.RangeId == "Range_All")
            return new List<int>(rangeGridIndices);

        List<int> result = new();

        if (skillData == null || rangeGridIndices == null)
            return result;

        for (int i = 0; i < rangeGridIndices.Count; i++)
        {
            int gridIndex = rangeGridIndices[i];

            if (HasTargetOnGrid(skillData.Target, gridIndex))
                result.Add(gridIndex);
        }

        return result;
    }

    private static bool HasTargetOnGrid(TargetType target, int gridIndex)
    {
        if (target == TargetType.PlayerParty)
        {
            BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

            for (int i = 0; i < characters.Length; i++)
            {
                if (characters[i] == null || characters[i].RuntimeData == null)
                    continue;

                if (characters[i].RuntimeData.IsDead)
                    continue;

                if (characters[i].CurrentGridIndex == gridIndex)
                    return true;
            }

            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

            return gridEffectController != null &&
                   gridEffectController.IsCharacterTargetEffect(gridIndex);
        }

        if (target == TargetType.EnemyParty)
        {
            MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

            for (int i = 0; i < monsters.Length; i++)
            {
                if (monsters[i] == null || monsters[i].RuntimeData == null)
                    continue;

                if (monsters[i].RuntimeData.IsDead)
                    continue;

                if (monsters[i].ContainsGridIndex(gridIndex))
                    return true;
            }

            return false;
        }

        if (target == TargetType.Self)
            return true;

        return false;
    }

    private static List<int> GetAllTargetGridIndices(TargetType target)
    {
        List<int> result = new();

        if (target == TargetType.PlayerParty)
        {
            BattleCharacter[] players = Object.FindObjectsByType<BattleCharacter>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null || players[i].RuntimeData == null)
                    continue;

                if (players[i].RuntimeData.CurrentHP <= 0)
                    continue;

                if (players[i].CurrentGridIndex >= 0 && !result.Contains(players[i].CurrentGridIndex))
                    result.Add(players[i].CurrentGridIndex);
            }

            BattleGridEffectController gridEffectController =
                Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

            if (gridEffectController != null)
            {
                IReadOnlyList<int> characterTargets = gridEffectController.GetCharacterTargetGridIndices();

                for (int i = 0; i < characterTargets.Count; i++)
                {
                    if (!result.Contains(characterTargets[i]))
                        result.Add(characterTargets[i]);
                }
            }
        }
        else if (target == TargetType.EnemyParty)
        {
            MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

            for (int i = 0; i < monsters.Length; i++)
            {
                MonsterUnit monster = monsters[i];

                if (monster == null || monster.RuntimeData == null)
                    continue;

                if (monster.RuntimeData.IsDead)
                    continue;

                for (int j = 0; j < monster.OccupiedGridIndices.Count; j++)
                    result.Add(monster.OccupiedGridIndices[j]);
            }
        }

        return result;
    }

    private static int GetOriginGridIndex(MonsterUnit monster, int explicitOriginGridIndex)
    {
        if (explicitOriginGridIndex >= 0)
            return explicitOriginGridIndex;

        return monster != null ? monster.MainGridIndex : -1;
    }

    private static List<int> GetXAxisRange(
        int originIndex,
        GridManager gridManager,
        bool facingRight)
    {
        List<int> result = new();

        if (originIndex < 0)
            return result;

        Vector2Int origin = gridManager.IndexToCoord(originIndex);
        int dir = facingRight ? 1 : -1;

        for (int x = origin.x + dir; ; x += dir)
        {
            Vector2Int coord = new Vector2Int(x, origin.y);

            if (!gridManager.IsValidCoord(coord))
                break;

            result.Add(gridManager.CoordToIndex(coord));
        }

        return result;
    }
}
