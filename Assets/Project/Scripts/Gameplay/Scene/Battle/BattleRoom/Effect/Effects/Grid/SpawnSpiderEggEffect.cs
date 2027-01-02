using Relic.Gameplay.Data;
using UnityEngine;

public class SpawnSpiderEggEffect : BattleEffectBase
{
    private const string SpiderEggGridEffectId = "GR_spider_egg";

    public override string EffectId => "E_Spawn_Spider_Egg";

    protected override void Apply(BattleEffectContext context)
    {
        if (context?.MonsterCommand?.HasFinalPlacementGridIndex == true)
            return;

        int requestedGridIndex = ResolveTargetGridIndex(context);
        BattleGridEffectController controller =
            Object.FindFirstObjectByType<BattleGridEffectController>(FindObjectsInactive.Include);

        if (requestedGridIndex < 0 || controller == null || context?.GridManager == null)
            return;

        int placementIndex = FindAvailableEggGrid(context, controller, requestedGridIndex);
        if (placementIndex < 0 || !controller.TryPlaceEffect(
                placementIndex, SpiderEggGridEffectId,
                context.MonsterCaster?.RuntimeData?.RuntimeId,
                context.MonsterCaster?.RuntimeData?.MonsterId))
            return;

        if (context.MonsterCommand != null)
        {
            context.MonsterCommand.SetFinalPlacementGridIndex(placementIndex);
            var placementCells = new System.Collections.Generic.List<int> { placementIndex };
            context.MonsterCommand.SetRangeResult(placementCells, placementCells);
        }
    }

    private static int FindAvailableEggGrid(
        BattleEffectContext context,
        BattleGridEffectController controller,
        int requestedGridIndex)
    {
        GridManager grid = context.GridManager;
        if (context.MonsterCaster == null || context.MonsterCaster.OccupiedGridIndices == null)
            return IsFreeEggGrid(requestedGridIndex, grid, controller) ? requestedGridIndex : -1;

        Vector2Int requestedCoord = grid.IndexToCoord(requestedGridIndex);
        int bestGridIndex = -1;
        int bestDistance = int.MaxValue;
        System.Collections.Generic.HashSet<int> visited = new();

        foreach (int occupiedIndex in context.MonsterCaster.OccupiedGridIndices)
        {
            if (occupiedIndex < 0)
                continue;

            Vector2Int origin = grid.IndexToCoord(occupiedIndex);
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0)
                        continue;

                    Vector2Int candidate = origin + new Vector2Int(x, y);
                    if (!grid.IsValidCoord(candidate))
                        continue;

                    int index = grid.CoordToIndex(candidate);
                    if (!visited.Add(index) || !IsFreeEggGrid(index, grid, controller))
                        continue;

                    int distance = Mathf.Abs(candidate.x - requestedCoord.x) +
                                   Mathf.Abs(candidate.y - requestedCoord.y);
                    if (distance < bestDistance || (distance == bestDistance && index < bestGridIndex))
                    {
                        bestDistance = distance;
                        bestGridIndex = index;
                    }
                }
            }
        }

        return bestGridIndex;
    }

    private static bool IsFreeEggGrid(int gridIndex, GridManager grid, BattleGridEffectController controller)
    {
        return gridIndex >= 0 && grid.GetCellByIndex(gridIndex) != null &&
               !BattleOccupancyService.IsOccupiedByAnyUnit(gridIndex) &&
               !controller.HasEffect(gridIndex) && !controller.IsBlocked(gridIndex);
    }

    private static int ResolveTargetGridIndex(BattleEffectContext context)
    {
        if (context?.MonsterCommand != null)
            return context.MonsterCommand.RangeOriginGridIndex;

        if (context?.PlayerCommand != null)
            return context.PlayerCommand.SelectedGridIndex;

        return -1;
    }

    private static void UpdatePartyGridIndex(string characterId, int gridIndex)
    {
        if (DataManager.Instance == null ||
            DataManager.Instance.PartyRuntimeStore == null ||
            string.IsNullOrWhiteSpace(characterId))
        {
            return;
        }

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            if (partyStore.GetCharacterId(i) != characterId)
                continue;

            partyStore.SetCurrentGridIndex(i, gridIndex);
            return;
        }
    }

}
