using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class BattleMonsterSpawner : MonoBehaviour
{
    private readonly Dictionary<string, int> displayNameSuffixCounters = new();

    [Header("Grid Root")]
    [SerializeField] private Transform gridRoot;
    [SerializeField] private GridManager gridManager;

    [Header("Spawn Root")]
    [SerializeField] private Transform monsterRoot;

    [Header("Spawn Setting")]
    [SerializeField] private string gridNamePrefix = "Grid_";
    [SerializeField] private string spawnPointName = "Point";
    [SerializeField] private float unitSpawnZOffset = 0.01f;

    [Header("Display Name Suffix")]
    [Tooltip("같은 몬스터가 여러 마리일 때 이름 뒤에 _A, _B를 붙일지 정합니다. BattleRoomLoader의 이름 정리도 이 값을 따릅니다.")]
    [SerializeField] private bool useMonsterNameSuffix = false;

    public bool UseMonsterNameSuffix => useMonsterNameSuffix;

    public SpawnedMonsterResult Spawn(BattleMapData spawnData)
    {
        if (spawnData == null)
            return null;

        var dm = DataManager.Instance;

        MonsterMasterData monsterData = dm.MonsterDatabase.Get(spawnData.MonsterId);

        if (monsterData == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] MonsterData 없음: {spawnData.MonsterId}");
            return null;
        }

        if (monsterData.BattlePrefab == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] BattlePrefab 없음: {spawnData.MonsterId}");
            return null;
        }

        var cells = spawnData.GetOccupiedCells();

        if (cells == null || cells.Count <= 0)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] 점유칸 없음: {spawnData.MonsterId}");
            return null;
        }

        int mainCell = cells[0];

        Transform spawnGrid = FindGridByIndex(mainCell);

        if (spawnGrid == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] Grid 오브젝트 없음: Grid_{mainCell:00}");
            return null;
        }

        Transform spawnPoint = FindSpawnPoint(spawnGrid);

        Vector3 spawnPosition = spawnPoint != null
            ? spawnPoint.position
            : spawnGrid.position;

        if (gridManager != null && gridManager.UsesPlaneBoard)
            spawnPosition = gridManager.GetWorldPositionByIndex(mainCell);
        else
            spawnPosition.z += unitSpawnZOffset;

        GameObject monster = Instantiate(
            monsterData.BattlePrefab,
            spawnPosition,
            Quaternion.identity,
            monsterRoot
        );

        gridManager?.BoardPresentation?.ConfigureUnit(monster);
        SetMonsterInitialFacingLeft(monster);

        string runtimeId = MonsterRuntimeIdGenerator.Create();

        MonsterRuntimeData runtimeData =
            new MonsterRuntimeData(runtimeId, monsterData);
        ApplyDisplayNameSuffix(runtimeData);

        MonsterUnit monsterUnit = monster.GetComponent<MonsterUnit>();

        if (monsterUnit == null)
        {
            Debug.LogError($"[BattleMonsterSpawner] MonsterUnit 없음: {monster.name}");
            Destroy(monster);
            return null;
        }

        monsterUnit.Initialize(runtimeData);
        monsterUnit.SetOccupiedCells(cells);

        return new SpawnedMonsterResult
        {
            RuntimeData = runtimeData,
            MonsterTransform = monster.transform
        };
    }

    private Transform FindGridByIndex(int gridIndex)
    {
        if (gridManager != null && gridManager.UsesPlaneBoard)
            return gridManager.GetCellByIndex(gridIndex)?.transform;

        if (gridRoot == null)
        {
            Debug.LogError("[BattleMonsterSpawner] gridRoot가 연결되지 않았습니다.");
            return null;
        }

        string gridName = $"{gridNamePrefix}{gridIndex:00}";

        Transform child = gridRoot.Find(gridName);

        if (child != null)
            return child;

        foreach (Transform t in gridRoot.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == gridName)
                return t;
        }

        return null;
    }

    private Transform FindSpawnPoint(Transform grid)
    {
        if (gridManager != null && gridManager.UsesPlaneBoard) return grid;
        Transform point = grid.Find(spawnPointName);

        if (point != null)
            return point;

        Debug.LogWarning($"[BattleMonsterSpawner] {grid.name} 안에 {spawnPointName} 오브젝트가 없습니다. Grid 위치를 대신 사용합니다.");
        return null;
    }

    public SpawnedMonsterResult SpawnRuntimeMonster(string monsterId, List<int> cells)
    {
        if (string.IsNullOrWhiteSpace(monsterId))
            return null;

        if (cells == null || cells.Count <= 0)
            return null;

        var dm = DataManager.Instance;

        if (dm == null || dm.MonsterDatabase == null)
            return null;

        MonsterMasterData monsterData = dm.MonsterDatabase.Get(monsterId);

        if (monsterData == null || monsterData.BattlePrefab == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] MonsterData 또는 BattlePrefab 없음: {monsterId}");
            return null;
        }

        int mainCell = cells[0];

        Transform spawnGrid = FindGridByIndex(mainCell);

        if (spawnGrid == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] Grid 오브젝트 없음: Grid_{mainCell:00}");
            return null;
        }

        Transform spawnPoint = FindSpawnPoint(spawnGrid);

        Vector3 spawnPosition = spawnPoint != null
            ? spawnPoint.position
            : spawnGrid.position;

        if (gridManager != null && gridManager.UsesPlaneBoard)
            spawnPosition = gridManager.GetWorldPositionByIndex(mainCell);
        else
            spawnPosition.z += unitSpawnZOffset;

        GameObject monster = Instantiate(
            monsterData.BattlePrefab,
            spawnPosition,
            Quaternion.identity,
            monsterRoot
        );

        gridManager?.BoardPresentation?.ConfigureUnit(monster);
        SetMonsterInitialFacingLeft(monster);

        string runtimeId = MonsterRuntimeIdGenerator.Create();
        MonsterRuntimeData runtimeData = new MonsterRuntimeData(runtimeId, monsterData);
        ApplyDisplayNameSuffix(runtimeData);

        MonsterUnit monsterUnit = monster.GetComponent<MonsterUnit>();

        if (monsterUnit == null)
        {
            Debug.LogError($"[BattleMonsterSpawner] MonsterUnit 없음: {monster.name}");
            Destroy(monster);
            return null;
        }

        monsterUnit.Initialize(runtimeData);
        monsterUnit.SetOccupiedCells(cells);

        return new SpawnedMonsterResult
        {
            RuntimeData = runtimeData,
            MonsterTransform = monster.transform
        };
    }


    public void ResetDisplayNameSuffixes()
    {
        displayNameSuffixCounters.Clear();
    }

    private void ApplyDisplayNameSuffix(MonsterRuntimeData runtimeData)
    {
        if (runtimeData == null || string.IsNullOrWhiteSpace(runtimeData.MonsterId))
            return;

        // 꺼져 있으면 _A, _B 없이 원래 이름만 씁니다.
        if (!useMonsterNameSuffix)
        {
            runtimeData.SetDisplaySuffix(string.Empty);
            return;
        }

        string monsterId = runtimeData.MonsterId.Trim();
        displayNameSuffixCounters.TryGetValue(monsterId, out int currentCount);
        displayNameSuffixCounters[monsterId] = currentCount + 1;

        runtimeData.SetDisplaySuffix(ToAlphabeticSuffix(currentCount));
    }

    private static string ToAlphabeticSuffix(int index)
    {
        index = Mathf.Max(0, index);
        string result = string.Empty;

        do
        {
            int letterIndex = index % 26;
            result = (char)('A' + letterIndex) + result;
            index = (index / 26) - 1;
        }
        while (index >= 0);

        return result;
    }

    private void SetMonsterInitialFacingLeft(GameObject monster)
    {
        if (monster == null)
            return;

        BattleUnitFacing facing = monster.GetComponent<BattleUnitFacing>();

        if (facing == null)
        {
            Debug.LogWarning($"[BattleMonsterSpawner] BattleUnitFacing 없음: {monster.name}");
            return;
        }

        facing.InitializeIfNeeded();
        facing.FaceRight(false);

        RelicTrace.Log($"[BattleMonsterSpawner] Spawn Facing Left / {monster.name} / IsFacingRight:{facing.IsFacingRight}");
    }
}

