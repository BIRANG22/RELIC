using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public class BattleActionBatchBuilder
{
    private readonly GridManager gridManager;

    private class ActionInfo
    {
        public string ActorKey;
        public List<int> CurrentCells = new();
        public List<int> MoveTargetCells = new();
        public List<int> EffectTargetCells = new();
        public bool IsMove;
        public bool IsEffect;
    }

    public BattleActionBatchBuilder(GridManager gridManager)
    {
        this.gridManager = gridManager;
    }

    public List<BattleActionBatch> Build(BattleTimelineController timelineController)
    {
        List<BattleActionBatch> batches = new();

        if (timelineController == null)
            return batches;

        for (int slotIndex = 0; slotIndex < timelineController.SlotCount; slotIndex++)
        {
            EnsureBatchExists(batches, slotIndex);

            var playerCommands = timelineController.GetPlayerCommands(slotIndex);
            var monsterCommands = timelineController.GetMonsterCommands(slotIndex);

            int swiftPhaseStartBatchIndex = slotIndex;
            int lastSwiftBatchIndex = -1;

            if (playerCommands != null)
            {
                for (int i = 0; i < playerCommands.Count; i++)
                {
                    PlayerReservedCommand command = playerCommands[i];

                    if (IsDeadPlayerCommand(command))
                        continue;

                    if (BattleActionOrderUtility.HasSwiftForSlot(command, timelineController, slotIndex))
                    {
                        int batchIndex = AddPlayerCommand(
                            batches,
                            command,
                            slotIndex,
                            swiftPhaseStartBatchIndex);
                        lastSwiftBatchIndex = Mathf.Max(lastSwiftBatchIndex, batchIndex);
                    }
                }
            }

            int monsterPhaseStartBatchIndex = GetNextPhaseBatchIndex(
                swiftPhaseStartBatchIndex,
                lastSwiftBatchIndex);
            int lastMonsterBatchIndex = -1;

            if (monsterCommands != null)
            {
                for (int i = 0; i < monsterCommands.Count; i++)
                {
                    int batchIndex = AddMonsterCommand(
                        batches,
                        monsterCommands[i],
                        slotIndex,
                        monsterPhaseStartBatchIndex);
                    lastMonsterBatchIndex = Mathf.Max(lastMonsterBatchIndex, batchIndex);
                }
            }

            int playerPhaseStartBatchIndex = GetNextPhaseBatchIndex(
                monsterPhaseStartBatchIndex,
                lastMonsterBatchIndex);

            if (playerCommands != null)
            {
                for (int i = 0; i < playerCommands.Count; i++)
                {
                    PlayerReservedCommand command = playerCommands[i];

                    if (IsDeadPlayerCommand(command))
                        continue;

                    if (!BattleActionOrderUtility.HasSwiftForSlot(command, timelineController, slotIndex))
                    {
                        AddPlayerCommand(
                            batches,
                            command,
                            slotIndex,
                            playerPhaseStartBatchIndex);
                    }
                }
            }
        }

        RemoveEmptyTailBatches(batches);
        return batches;
    }

    private int AddPlayerCommand(
        List<BattleActionBatch> batches,
        PlayerReservedCommand command,
        int timelineSlotIndex,
        int minBatchIndex)
    {
        if (command == null || IsDeadPlayerCommand(command))
            return -1;

        ActionInfo next = CreatePlayerActionInfo(command);

        EnsureBatchExists(batches, minBatchIndex);
        int actorBatchIndex = FindLastPlayerActorBatchIndex(
            batches,
            next.ActorKey,
            minBatchIndex);
        int searchStartBatchIndex = Mathf.Max(minBatchIndex, actorBatchIndex);
        // Do not fill an earlier gap ahead of a player whose route we cross.
        if (next.IsMove)
        {
            for (int i = batches.Count - 1; i >= searchStartBatchIndex; i--)
            {
                var batch = batches[i];
                if (!CanUseBatchForTimelineSlot(batch, timelineSlotIndex)) continue;
                foreach (var prior in batch.PlayerCommands)
                {
                    var earlier = CreatePlayerActionInfo(prior);
                    if (!earlier.IsMove || !HasMoveConflict(earlier, next)) continue;
                    searchStartBatchIndex = i + 1;
                    break;
                }
            }
        }


        for (int i = searchStartBatchIndex; i < batches.Count; i++)
        {
            if (!CanUseBatchForTimelineSlot(batches[i], timelineSlotIndex))
                continue;

            if (CanAddAction(batches[i], next))
            {
                batches[i].SetTimelineSlotIndexIfNeeded(timelineSlotIndex);
                batches[i].PlayerCommands.Add(command);
                return i;
            }
        }

        BattleActionBatch newBatch = new();
        newBatch.SetTimelineSlotIndexIfNeeded(timelineSlotIndex);
        newBatch.PlayerCommands.Add(command);
        batches.Add(newBatch);
        return batches.Count - 1;
    }

    private int FindLastPlayerActorBatchIndex(
        List<BattleActionBatch> batches,
        string actorKey,
        int minBatchIndex)
    {
        if (batches == null || string.IsNullOrWhiteSpace(actorKey))
            return minBatchIndex;

        int result = minBatchIndex;

        for (int batchIndex = minBatchIndex; batchIndex < batches.Count; batchIndex++)
        {
            BattleActionBatch batch = batches[batchIndex];
            if (batch == null)
                continue;

            for (int commandIndex = 0; commandIndex < batch.PlayerCommands.Count; commandIndex++)
            {
                ActionInfo existing = CreatePlayerActionInfo(batch.PlayerCommands[commandIndex]);
                if (existing.ActorKey == actorKey)
                    result = batchIndex;
            }
        }

        return result;
    }

    private int AddMonsterCommand(
        List<BattleActionBatch> batches,
        MonsterReservedCommand command,
        int timelineSlotIndex,
        int minBatchIndex)
    {
        if (command == null)
            return -1;

        ActionInfo next = CreateMonsterActionInfo(command);

        EnsureBatchExists(batches, minBatchIndex);

        for (int i = minBatchIndex; i < batches.Count; i++)
        {
            if (!CanUseBatchForTimelineSlot(batches[i], timelineSlotIndex))
                continue;

            if (CanAddAction(batches[i], next))
            {
                batches[i].SetTimelineSlotIndexIfNeeded(timelineSlotIndex);
                batches[i].MonsterCommands.Add(command);
                return i;
            }
        }

        BattleActionBatch newBatch = new();
        newBatch.SetTimelineSlotIndexIfNeeded(timelineSlotIndex);
        newBatch.MonsterCommands.Add(command);
        batches.Add(newBatch);
        return batches.Count - 1;
    }

    private int GetNextPhaseBatchIndex(int phaseStartBatchIndex, int lastUsedBatchIndex)
    {
        if (lastUsedBatchIndex < phaseStartBatchIndex)
            return phaseStartBatchIndex;

        return lastUsedBatchIndex + 1;
    }

    private bool CanUseBatchForTimelineSlot(BattleActionBatch batch, int timelineSlotIndex)
    {
        if (batch == null)
            return false;

        return batch.CanAcceptTimelineSlot(timelineSlotIndex);
    }

    private bool CanAddAction(BattleActionBatch batch, ActionInfo next)
    {
        if (batch == null || next == null)
            return false;

        for (int i = 0; i < batch.PlayerCommands.Count; i++)
        {
            if (HasConflict(CreatePlayerActionInfo(batch.PlayerCommands[i]), next))
                return false;
        }

        for (int i = 0; i < batch.MonsterCommands.Count; i++)
        {
            if (HasConflict(CreateMonsterActionInfo(batch.MonsterCommands[i]), next))
                return false;
        }

        return true;
    }

    private bool HasConflict(ActionInfo a, ActionInfo b)
    {
        if (a == null || b == null)
            return false;

        if (!string.IsNullOrWhiteSpace(a.ActorKey) &&
            a.ActorKey == b.ActorKey)
            return true;

        return HasMoveConflict(a, b) || HasEffectConflict(a, b);
    }

    private bool HasMoveConflict(ActionInfo a, ActionInfo b)
    {
        if (a.IsMove)
        {
            if (Intersects(a.MoveTargetCells, b.CurrentCells))
                return true;

            if (Intersects(a.MoveTargetCells, b.MoveTargetCells))
                return true;

            if (Intersects(a.CurrentCells, b.MoveTargetCells))
                return true;
        }

        if (b.IsMove)
        {
            if (Intersects(b.MoveTargetCells, a.CurrentCells))
                return true;

            if (Intersects(b.MoveTargetCells, a.MoveTargetCells))
                return true;

            if (Intersects(b.CurrentCells, a.MoveTargetCells))
                return true;
        }

        return false;
    }

    private bool HasEffectConflict(ActionInfo a, ActionInfo b)
    {
        if (a.IsEffect)
        {
            if (Intersects(a.EffectTargetCells, b.CurrentCells))
                return true;

            if (Intersects(a.EffectTargetCells, b.MoveTargetCells))
                return true;

            if (Intersects(a.EffectTargetCells, b.EffectTargetCells))
                return true;
        }

        if (b.IsEffect)
        {
            if (Intersects(b.EffectTargetCells, a.CurrentCells))
                return true;

            if (Intersects(b.EffectTargetCells, a.MoveTargetCells))
                return true;

            if (Intersects(b.EffectTargetCells, a.EffectTargetCells))
                return true;
        }

        return false;
    }

    private ActionInfo CreatePlayerActionInfo(PlayerReservedCommand command)
    {
        ActionInfo info = new();

        if (command == null)
            return info;

        info.ActorKey = "P:" + command.CharacterId;

        BattleCharacter character = FindPlayer(command.CharacterId);

        if (character != null && character.CurrentGridIndex >= 0)
            info.CurrentCells.Add(character.CurrentGridIndex);

        if (command.IsFacingFlipCommand)
            return info;

        if (command.ReservedMoveGridIndex >= 0)
        {
            info.IsMove = true;

            if (command.EffectiveMoveGridIndex >= 0)
                AddUnique(info.MoveTargetCells, command.EffectiveMoveGridIndex);

            // Include intermediate cells so a follower cannot enter a crossing
            // while the earlier player is still traversing it.
            var steps = command.VisualMoveSteps;
            if (gridManager != null && command.EffectiveVisualMoveGridIndex >= 0 && steps != null && steps.Count > 1)
            {
                Vector2Int cell = gridManager.IndexToCoord(command.EffectiveVisualMoveGridIndex);
                for (int i = steps.Count - 1; i >= 0; i--)
                {
                    if (gridManager.IsValidCoord(cell))
                        AddUnique(info.MoveTargetCells, gridManager.CoordToIndex(cell));
                    cell -= steps[i];
                }
            }
        }
        else
        {
            info.IsEffect = command.TargetGridIndices != null &&
                            command.TargetGridIndices.Count > 0;

            AddUnique(info.EffectTargetCells, command.TargetGridIndices);
        }

        return info;
    }

    private bool IsDeadPlayerCommand(PlayerReservedCommand command)
    {
        return command == null ||
               command.UserRuntime == null ||
               command.UserRuntime.IsDead;
    }

    private ActionInfo CreateMonsterActionInfo(MonsterReservedCommand command)
    {
        ActionInfo info = new();

        if (command == null)
            return info;

        info.ActorKey = "M:" + command.RuntimeId;

        MonsterUnit monster = FindMonster(command.RuntimeId);

        if (monster != null)
            AddUnique(info.CurrentCells, monster.OccupiedGridIndices);

        bool isTimelineMove =
            command.SkillData != null &&
            command.SkillData.TimelineNotation == TimelineActionType.Move;

        bool isDashAttack =
            command.SkillData != null &&
            command.SkillData.SkillId == "S_Monster_12";

        if (isTimelineMove)
        {
            info.IsMove = true;
            // 시뮬레이션 결과가 아닌 확정된 이동 벡터로 행동 간 충돌 가능성을 묶습니다.
            // 실제 점유/충돌은 실행 시점의 ResolveMonsterMove에서 판정합니다.
            Vector2Int batchMoveOffset = command.MoveOffset;
            AddMonsterMoveTargetCells(info, monster, batchMoveOffset);
        }
        else if (isDashAttack)
        {
            info.IsMove = true;
            info.IsEffect = true;

            AddDashMovePathCells(info, monster, command);
            AddUnique(info.EffectTargetCells, command.TargetGridIndices);
        }
        else
        {
            info.IsEffect = command.TargetGridIndices != null &&
                            command.TargetGridIndices.Count > 0;

            AddUnique(info.EffectTargetCells, command.TargetGridIndices);
        }

        return info;
    }

    private void AddMonsterMoveTargetCells(
        ActionInfo info,
        MonsterUnit monster,
        Vector2Int moveOffset)
    {
        if (info == null || monster == null || gridManager == null)
            return;

        if (moveOffset == Vector2Int.zero)
            return;

        for (int i = 0; i < monster.OccupiedGridIndices.Count; i++)
        {
            int currentIndex = monster.OccupiedGridIndices[i];
            Vector2Int currentCoord = gridManager.IndexToCoord(currentIndex);
            Vector2Int targetCoord = currentCoord + moveOffset;

            if (!gridManager.IsValidCoord(targetCoord))
                continue;

            AddUnique(info.MoveTargetCells, gridManager.CoordToIndex(targetCoord));
        }
    }

    private void AddDashMovePathCells(
    ActionInfo info,
    MonsterUnit monster,
    MonsterReservedCommand command)
    {
        if (info == null || monster == null || command == null || command.SkillData == null || gridManager == null)
            return;

        BattleUnitFacing facing = monster.GetComponent<BattleUnitFacing>();
        bool facingRight = facing == null || facing.IsFacingRight;

        int dirX = facingRight ? 1 : -1;
        int maxMove = gridManager.Width;

        for (int step = 1; step <= maxMove; step++)
        {
            Vector2Int offset = new Vector2Int(dirX * step, 0);

            if (!CanDashStepForBatch(monster, offset))
                break;

            for (int i = 0; i < monster.OccupiedGridIndices.Count; i++)
            {
                int currentIndex = monster.OccupiedGridIndices[i];
                Vector2Int currentCoord = gridManager.IndexToCoord(currentIndex);
                Vector2Int targetCoord = currentCoord + offset;

                if (!gridManager.IsValidCoord(targetCoord))
                    continue;

                AddUnique(info.MoveTargetCells, gridManager.CoordToIndex(targetCoord));
            }
        }
    }

    private bool CanDashStepForBatch(MonsterUnit monster, Vector2Int offset)
    {
        if (monster == null || gridManager == null)
            return false;

        for (int i = 0; i < monster.OccupiedGridIndices.Count; i++)
        {
            int currentIndex = monster.OccupiedGridIndices[i];
            Vector2Int currentCoord = gridManager.IndexToCoord(currentIndex);
            Vector2Int targetCoord = currentCoord + offset;

            if (!gridManager.IsValidCoord(targetCoord))
                return false;

            int targetIndex = gridManager.CoordToIndex(targetCoord);

            if (IsPlayerAtGrid(targetIndex))
                return false;

            if (BattleOccupancyService.IsOccupiedByAnyUnit(targetIndex, null, monster))
                return false;
        }

        return true;
    }

    private bool IsPlayerAtGrid(int gridIndex)
    {
        BattleCharacter[] players = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null || players[i].RuntimeData == null)
                continue;

            if (players[i].CurrentGridIndex == gridIndex)
                return true;
        }

        return false;
    }

    private BattleCharacter FindPlayer(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            return null;

        BattleCharacter[] players = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null)
                continue;

            if (players[i].CharacterId == characterId)
                return players[i];
        }

        return null;
    }

    private MonsterUnit FindMonster(string runtimeId)
    {
        if (string.IsNullOrWhiteSpace(runtimeId))
            return null;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] == null || monsters[i].RuntimeData == null)
                continue;

            if (monsters[i].RuntimeData.RuntimeId == runtimeId)
                return monsters[i];
        }

        return null;
    }

    private bool Intersects(List<int> a, List<int> b)
    {
        if (a == null || b == null)
            return false;

        for (int i = 0; i < a.Count; i++)
        {
            if (b.Contains(a[i]))
                return true;
        }

        return false;
    }

    private void AddUnique(List<int> target, IReadOnlyList<int> source)
    {
        if (target == null || source == null)
            return;

        for (int i = 0; i < source.Count; i++)
            AddUnique(target, source[i]);
    }

    private void AddUnique(List<int> target, int value)
    {
        if (target == null)
            return;

        if (!target.Contains(value))
            target.Add(value);
    }

    private void EnsureBatchExists(List<BattleActionBatch> batches, int index)
    {
        while (batches.Count <= index)
            batches.Add(new BattleActionBatch());
    }

    private void RemoveEmptyTailBatches(List<BattleActionBatch> batches)
    {
        if (batches == null)
            return;

        for (int i = batches.Count - 1; i >= 0; i--)
        {
            BattleActionBatch batch = batches[i];

            if (batch == null)
            {
                batches.RemoveAt(i);
                continue;
            }

            bool empty =
                batch.PlayerCommands.Count <= 0 &&
                batch.MonsterCommands.Count <= 0;

            if (empty)
                batches.RemoveAt(i);
            else
                break;
        }
    }
}
