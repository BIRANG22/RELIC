using System;
using System.Collections.Generic;
using System.IO;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SaveSystem : Singleton<SaveSystem>
{
    private const int CurrentSaveVersion = 4;
    private const string SaveFileName = "relic-save.json";
    private const string MonsterDiscoveryFileName = "relic-monster-discoveries.json";
    private const string SaveBackupExtension = ".bak";
    private const string SaveTemporaryExtension = ".tmp";
    private const int EquippedSkillSlotCount = 4;
    private const int EquippedRuneSlotCount = 6;
    private const int EquippedRelicSlotCount = 7;

    private GameSaveData battleRoomEntryCheckpoint;
    private int battleRoomEntryCheckpointNodeIndex = -1;
    private string battleRoomEntryCheckpointMapId = string.Empty;
    private bool hasPendingResolvedBattleRoomEntryState;
    private bool suppressCheckpointAutosave;
    private List<BattleRoomGridEffectSaveData> pendingBattleRoomGridEffects = new();
    private List<BattleRoomMonsterCommandSaveData> pendingBattleRoomMonsterCommands = new();
    // 탐사 진행으로 읽은 저장본을 BattleScene 초기화가 끝날 때까지 유지합니다.
    // 런타임 데이터 Apply 후에도 전투방 1턴의 확정 결과(장애물/몬스터 예약)는 이 스냅샷에서 복구합니다.
    private GameSaveData pendingBattleContinueSaveData;
    private ResumeData pendingResumeData;
    private bool monsterDiscoverySavePending;
    // A result checkpoint remains authoritative until the player confirms it.
    private bool explorationResultConfirmedForSave;

    public void MarkExplorationResultConfirmedForSave()
    {
        explorationResultConfirmedForSave = true;
    }

    public void MarkExplorationResultAwaitingConfirmation()
    {
        explorationResultConfirmedForSave = false;
    }

    private bool ProtectUnconfirmedExplorationResult(ResumeData replacement)
    {
        if (explorationResultConfirmedForSave ||
            (replacement != null && replacement.Phase == ResumePhase.ExplorationResult))
            return false;

        GameSaveData existing = ReadSaveData();
        if (existing?.Resume?.Phase != ResumePhase.ExplorationResult ||
            !CanContinueBattle(existing))
            return false;

        RelicTrace.Log("[SaveSystem] Preserved unconfirmed exploration result checkpoint.");
        return true;
    }


    public string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);
    private string MonsterDiscoveryFilePath => Path.Combine(Application.persistentDataPath, MonsterDiscoveryFileName);

    public void Initialize()
    {
        EnsureSaveDirectory();
    }

    public bool HasSaveFile()
    {
        return File.Exists(SaveFilePath) || File.Exists(SaveFilePath + SaveBackupExtension);
    }

    /// <summary>
    /// 저장 파일을 삭제합니다. 언어와 음량 같은 PlayerPrefs 설정값은 건드리지 않습니다.
    /// </summary>
    public bool DeleteSaveFile(bool deleteMonsterDiscoveries = false)
    {
        if (!deleteMonsterDiscoveries)
            SaveMonsterDiscoveries(true);
        explorationResultConfirmedForSave = false;
        ClearBattleRoomEntryCheckpoint();
        ClearPendingResolvedBattleRoomEntryState();
        pendingBattleContinueSaveData = null;
        pendingResumeData = null;
        if (deleteMonsterDiscoveries)
            monsterDiscoverySavePending = false;

        try
        {
            DeleteProgressFiles(SaveFilePath, MonsterDiscoveryFilePath, deleteMonsterDiscoveries);

            Debug.Log($"[SaveSystem] Save file deleted: {SaveFilePath}");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveSystem] Failed to delete save file. {ex}");
            return false;
        }
    }

    public static void DeleteProgressFiles(string saveFilePath, string discoveryFilePath, bool deleteMonsterDiscoveries)
    {
        DeleteSaveFiles(saveFilePath);
        if (deleteMonsterDiscoveries)
            DeleteSaveFiles(discoveryFilePath);
    }

    private static void DeleteSaveFiles(string filePath)
    {
        if (File.Exists(filePath))
            File.Delete(filePath);
        if (File.Exists(filePath + SaveBackupExtension))
            File.Delete(filePath + SaveBackupExtension);
        if (File.Exists(filePath + SaveTemporaryExtension))
            File.Delete(filePath + SaveTemporaryExtension);
    }

    public bool HasBattleContinueSave()
    {
        if (!HasSaveFile())
            return false;

        return CanContinueBattle(ReadSaveData());
    }

    public bool SaveCurrentProgress()
    {
        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[SaveSystem] DataManager is not ready. Progress was not saved.");
            return false;
        }

        if (ProtectUnconfirmedExplorationResult(null))
            return true;

        if (TryCreateBattleRoomEntryCheckpointSave(out GameSaveData checkpointSave))
        {
            if (CanContinueBattle(checkpointSave))
                return WriteSaveData(checkpointSave);

            Debug.LogWarning("[SaveSystem] Battle room entry checkpoint is not a valid continue save. Falling back to the current runtime snapshot.");
        }

        CommitRuntimeStateContributorsForSave();
        CaptureLobbyCharacterLoadoutsFromCurrentRuntime();
        RecordDiscoveryService.BackfillFromCurrentState(DataManager.Instance);

        GameSaveData saveData = CreateSaveData();
        // 결과 보고 중 옵션 등의 수동 저장은 결과 이어하기 단계까지 보존합니다.
        if (string.Equals(SceneManager.GetActiveScene().name, SceneName.Battle, StringComparison.OrdinalIgnoreCase))
        {
            ExplorationResultPanelUI report = UnityEngine.Object.FindFirstObjectByType<ExplorationResultPanelUI>(FindObjectsInactive.Exclude);
            if (!explorationResultConfirmedForSave && report != null && report.isActiveAndEnabled && CanContinueBattle(saveData))
            {
                GameSaveData previous = ReadSaveData();
                if (previous?.Resume != null && previous.Resume.Phase == ResumePhase.ExplorationResult)
                    saveData.Resume = CloneSerializable(previous.Resume);
            }
        }
        return WriteSaveData(saveData);
    }

    public bool SaveCheckpoint()
    {
        return SaveCheckpoint(null);
    }

    public bool SaveCheckpoint(ResumeData resumeData)
    {
        if (ProtectUnconfirmedExplorationResult(resumeData))
            return true;

        if (suppressCheckpointAutosave)
        {
            RelicTrace.Log("[SaveSystem] Checkpoint autosave suppressed while Continue is restoring.");
            return false;
        }

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[SaveSystem] DataManager is not ready. Checkpoint was not saved.");
            return false;
        }

        CommitRuntimeStateContributorsForSave();
        CaptureLobbyCharacterLoadoutsFromCurrentRuntime();
        RecordDiscoveryService.BackfillFromCurrentState(DataManager.Instance);
        GameSaveData saveData = CreateSaveData();
        saveData.Resume = CloneSerializable(resumeData);
        // Keep the one-time boss introduction flag when a later room checkpoint is written.
        ResumeData priorBoss = battleRoomEntryCheckpoint?.Resume;
        if (saveData.Resume != null && priorBoss != null && priorBoss.BossIntroStarted &&
            priorBoss.NodeIndex == saveData.Resume.NodeIndex &&
            string.Equals(priorBoss.MapId, saveData.Resume.MapId, StringComparison.Ordinal))
        {
            saveData.Resume.BossIntroStarted = true;
        }

        // 전투 시작 상태를 별도로 확정해 둔 경우 일반 체크포인트에도 보존합니다.
        // 그렇지 않으면 이후 이어하기에서 장애물을 다시 무작위 생성할 수 있습니다.
        MapRuntimeData currentMap = DataManager.Instance.MapRuntimeStore?.Get();
        if (battleRoomEntryCheckpoint != null &&
            battleRoomEntryCheckpoint.HasResolvedBattleRoomEntryState &&
            currentMap != null &&
            currentMap.CurrentNodeIndex == battleRoomEntryCheckpointNodeIndex &&
            string.Equals(currentMap.CurrentMapId ?? string.Empty,
                battleRoomEntryCheckpointMapId, StringComparison.Ordinal))
        {
            saveData.HasResolvedBattleRoomEntryState = true;
            saveData.BattleRoomGridEffects = CloneGridEffectSaves(battleRoomEntryCheckpoint.BattleRoomGridEffects);
            saveData.BattleRoomMonsterCommands = CloneMonsterCommandSaves(battleRoomEntryCheckpoint.BattleRoomMonsterCommands);
        }
        // A battle-entry resume restarts combat, so preserve the entry consumable state.
        // Reward/result checkpoints intentionally retain the actual consumption.
        if (saveData.Resume?.Phase == ResumePhase.BattleEntry &&
            battleRoomEntryCheckpoint?.Battle != null && saveData.Battle != null &&
            currentMap != null && currentMap.CurrentNodeIndex == battleRoomEntryCheckpointNodeIndex &&
            string.Equals(currentMap.CurrentMapId ?? string.Empty, battleRoomEntryCheckpointMapId, StringComparison.Ordinal))
        {
            saveData.Battle.ConsumableSlots = CloneSerializable(battleRoomEntryCheckpoint.Battle).ConsumableSlots;
            saveData.Battle.ConsumablesSettled = battleRoomEntryCheckpoint.Battle.ConsumablesSettled;
        }
        return WriteSaveData(saveData);
    }

    // The boss intro flag must survive resume-data consumption and room-entry recapture.
    // 이전 탐사의 저장 파일은 새 탐사의 보스 등장 여부를 판단하는 데 사용하지 않습니다.
    // 실제 이어하기로 불러온 스냅샷만 현재 방의 컷신 생략 근거가 됩니다.
    public bool WasBossIntroStartedForNode(int nodeIndex, string mapId)
    {
        bool Matches(ResumeData value) => value != null && value.BossIntroStarted &&
            value.NodeIndex == nodeIndex &&
            string.Equals(value.MapId, mapId, StringComparison.Ordinal);

        return Matches(pendingResumeData) ||
               Matches(pendingBattleContinueSaveData?.Resume);
    }

    public void CaptureBattleRoomEntryCheckpoint()
    {
        if (DataManager.Instance == null)
            return;

        MapRuntimeData map = DataManager.Instance.MapRuntimeStore?.Get();
        if (!MapRuntimeProgressUtility.HasUnclearedCurrentNode(map))
        {
            ClearBattleRoomEntryCheckpoint();
            return;
        }

        RecordDiscoveryService.BackfillFromCurrentState(DataManager.Instance);

        bool bossIntroAlreadyStarted = WasBossIntroStartedForNode(map.CurrentNodeIndex, map.CurrentMapId);
        battleRoomEntryCheckpoint = CreateSaveData();
        if (bossIntroAlreadyStarted)
        {
            battleRoomEntryCheckpoint.Resume ??= new ResumeData();
            battleRoomEntryCheckpoint.Resume.Phase = ResumePhase.BattleEntry;
            battleRoomEntryCheckpoint.Resume.NodeIndex = map.CurrentNodeIndex;
            battleRoomEntryCheckpoint.Resume.MapId = map.CurrentMapId;
            battleRoomEntryCheckpoint.Resume.BossIntroStarted = true;
        }
        battleRoomEntryCheckpointNodeIndex = map.CurrentNodeIndex;
        battleRoomEntryCheckpointMapId = map.CurrentMapId ?? string.Empty;

        // 이어하기로 같은 전투방에 재진입하면 BattleSceneController가 체크포인트를 다시 잡습니다.
        // 이때 저장 파일에 있던 확정 1턴 상태를 잃지 않도록 새 체크포인트에 즉시 병합합니다.
        MergeResolvedBattleRoomEntryStateIntoCheckpoint(map);
    }

    // Persist the one-time boss introduction immediately upon entering the room.
    // This also updates the entry snapshot used by SaveCurrentProgress on a force quit.
    public void MarkCurrentBossIntroStarted()
    {
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        if (map == null || !MapRuntimeProgressUtility.HasUnclearedCurrentNode(map))
            return;

        // A room resumed via a different entry path may not have a checkpoint yet.
        // Without it, the intro flag never reaches disk and the cutscene repeats.
        if (battleRoomEntryCheckpoint == null ||
            map.CurrentNodeIndex != battleRoomEntryCheckpointNodeIndex ||
            !string.Equals(map.CurrentMapId ?? string.Empty, battleRoomEntryCheckpointMapId, StringComparison.Ordinal))
            CaptureBattleRoomEntryCheckpoint();

        if (battleRoomEntryCheckpoint == null)
            return;

        ResumeData resume = battleRoomEntryCheckpoint.Resume ?? new ResumeData();
        resume.Phase = ResumePhase.BattleEntry;
        resume.NodeIndex = map.CurrentNodeIndex;
        resume.MapId = map.CurrentMapId;
        resume.BossIntroStarted = true;
        battleRoomEntryCheckpoint.Resume = resume;

        // Explicit checkpoint save is needed for abrupt process termination.
        SaveCheckpoint(resume);
    }

    public void ClearBattleRoomEntryCheckpoint()
    {
        battleRoomEntryCheckpoint = null;
        battleRoomEntryCheckpointNodeIndex = -1;
        battleRoomEntryCheckpointMapId = string.Empty;
    }

    /// <summary>
    /// 이어하기 전용 전투방 1턴 스냅샷과 체크포인트 캐시를 모두 비웁니다.
    /// 전투 포기 또는 새 탐사를 시작할 때 호출해 이전 탐사의 장애물/몬스터 예약이 재사용되지 않게 합니다.
    /// </summary>
    public void ClearBattleRoomResumeState()
    {
        ClearBattleRoomEntryCheckpoint();
        ClearPendingResolvedBattleRoomEntryState();
        pendingBattleContinueSaveData = null;
        pendingResumeData = null;
    }

    private bool TryCreateBattleRoomEntryCheckpointSave(out GameSaveData saveData)
    {
        saveData = null;

        if (battleRoomEntryCheckpoint == null || DataManager.Instance == null)
            return false;

        if (!string.Equals(SceneManager.GetActiveScene().name, SceneName.Battle, StringComparison.OrdinalIgnoreCase))
            return false;

        MapRuntimeData currentMap = DataManager.Instance.MapRuntimeStore?.Get();
        if (!MapRuntimeProgressUtility.HasUnclearedCurrentNode(currentMap))
            return false;

        if (currentMap.CurrentNodeIndex != battleRoomEntryCheckpointNodeIndex)
            return false;

        if (!string.Equals(currentMap.CurrentMapId ?? string.Empty, battleRoomEntryCheckpointMapId, StringComparison.Ordinal))
            return false;

        saveData = CloneSerializable(battleRoomEntryCheckpoint);
        if (saveData == null)
            return false;

        RecordDiscoveryService.MergeMonsterDiscoveries(
            saveData.Player,
            DataManager.Instance.PlayerRuntimeStore?.Data?.DiscoveredMonsterIds);
        saveData.SavedAtUtc = DateTime.UtcNow.ToString("O");
        saveData.ActiveSceneName = SceneName.Battle;
        return true;
    }

    public bool TryLoadProgress()
    {
        ClearPendingResolvedBattleRoomEntryState();
        pendingBattleContinueSaveData = null;
        pendingResumeData = null;

        GameSaveData saveData = ReadSaveData();
        if (saveData == null)
        {
            RestoreMonsterDiscoveries(MonsterDiscoveryFilePath, DataManager.Instance?.PlayerRuntimeStore?.Data);
            return false;
        }

        ApplySaveData(saveData);
        if (ShouldDiscardInvalidBattleState(saveData))
        {
            BattleRunAbandonService.AbandonCurrentRun(DataManager.Instance,
                preserveLobbyRelics: IsLobbyPreparationSave(saveData.ActiveSceneName));
            SaveCurrentProgress();
        }
        return true;
    }

    public static bool ShouldDiscardInvalidBattleState(GameSaveData saveData)
    {
        if (saveData == null || CanContinueBattle(saveData))
            return false;

        if (string.Equals(saveData.ActiveSceneName, SceneName.Battle, StringComparison.OrdinalIgnoreCase) ||
            saveData.Resume != null ||
               (saveData.Map != null && saveData.Map.IsRunInitialized) ||
               (saveData.Battle != null &&
                (saveData.Battle.IsBattleRunInitialized ||
                 saveData.Battle.OwnedRelicIds?.Count > 0 ||
                 saveData.Battle.BagItemIds?.Count > 0 ||
                 saveData.Battle.SkillInventoryIds?.Count > 0 ||
                 saveData.Battle.AcquiredSkillIds?.Count > 0 ||
                 saveData.Battle.LobbyLoadoutSnapshots?.Count > 0)))
            return true;

        if (saveData.Characters == null)
            return false;

        bool isLobbySave = IsLobbyPreparationSave(saveData.ActiveSceneName);
        for (int i = 0; i < saveData.Characters.Count; i++)
        {
            CharacterRuntimeData character = saveData.Characters[i];
            if (character == null)
                continue;

            if (character.CurrentShield != 0 ||
                character.StatusEffects?.Count > 0 ||
                character.AppliedBattleEquipmentEffectIds?.Count > 0 ||
                (!isLobbySave && HasAnyId(character.EquippedRelicIds)))
                return true;
        }

        return false;
    }

    private static bool IsLobbyPreparationSave(string sceneName) =>
        string.Equals(sceneName, SceneName.Lobby, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sceneName, SceneName.Title, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sceneName, SceneName.DemoTitle, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sceneName, SceneName.Bootstrap, StringComparison.OrdinalIgnoreCase);

    private static bool HasAnyId(string[] ids)
    {
        if (ids == null)
            return false;

        for (int i = 0; i < ids.Length; i++)
            if (!string.IsNullOrWhiteSpace(ids[i]))
                return true;
        return false;
    }

    public bool TryLoadBattleContinueProgress()
    {
        if (!HasSaveFile())
            return false;

        GameSaveData saveData = ReadSaveData();
        if (!CanContinueBattle(saveData))
            return false;

        // ApplySaveData는 커스텀 전투방 체크포인트 필드를 런타임 Store로 옮기지 않으므로
        // 원본 저장 스냅샷을 별도로 보관합니다.
        pendingBattleContinueSaveData = CloneSerializable(saveData);
        pendingResumeData = CloneSerializable(saveData.Resume);
        PreparePendingResolvedBattleRoomEntryState(saveData);
        suppressCheckpointAutosave = true;
        ApplySaveData(saveData);
        return true;
    }

    public void UpdateBattleRoomEntryCheckpointResolvedState(
        List<BattleRoomGridEffectSaveData> gridEffects,
        List<BattleRoomMonsterCommandSaveData> monsterCommands)
    {
        if (battleRoomEntryCheckpoint == null)
            return;

        battleRoomEntryCheckpoint.RandomState = Relic.Gameplay.Battle.BattleRandom.Capture();
        battleRoomEntryCheckpoint.HasResolvedBattleRoomEntryState = true;
        battleRoomEntryCheckpoint.BattleRoomGridEffects = CloneGridEffectSaves(gridEffects);
        battleRoomEntryCheckpoint.BattleRoomMonsterCommands = CloneMonsterCommandSaves(monsterCommands);

        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        SaveCheckpoint(new ResumeData
        {
            Phase = ResumePhase.BattleEntry,
            NodeIndex = map != null ? map.CurrentNodeIndex : -1,
            MapId = map?.CurrentMapId,
            BossIntroStarted = battleRoomEntryCheckpoint.Resume != null &&
                               battleRoomEntryCheckpoint.Resume.BossIntroStarted,
            InitialGridEffects = CloneGridEffectSaves(gridEffects),
            InitialMonsterCommands = CloneMonsterCommandSaves(monsterCommands)
        });
    }

    public bool TryGetPendingResolvedBattleRoomEntryState(
        out IReadOnlyList<BattleRoomGridEffectSaveData> gridEffects,
        out IReadOnlyList<BattleRoomMonsterCommandSaveData> monsterCommands)
    {
        return TryGetResolvedBattleRoomEntryState(out gridEffects, out monsterCommands);
    }

    /// <summary>
    /// 탐사진행으로 읽은 저장본에서 현재 전투방의 확정된 1턴 시작 상태를 반환합니다.
    /// pending 리스트가 이미 소비됐더라도 저장 스냅샷을 통해 다시 얻을 수 있습니다.
    /// </summary>
    public bool TryGetResolvedBattleRoomEntryState(
        out IReadOnlyList<BattleRoomGridEffectSaveData> gridEffects,
        out IReadOnlyList<BattleRoomMonsterCommandSaveData> monsterCommands)
    {
        if (hasPendingResolvedBattleRoomEntryState)
        {
            gridEffects = pendingBattleRoomGridEffects;
            monsterCommands = pendingBattleRoomMonsterCommands;
            return true;
        }

        MapRuntimeData currentMap = DataManager.Instance?.MapRuntimeStore?.Get();
        if (HasMatchingResolvedBattleRoomEntryState(pendingBattleContinueSaveData, currentMap))
        {
            gridEffects = CloneGridEffectSaves(pendingBattleContinueSaveData.BattleRoomGridEffects);
            monsterCommands = CloneMonsterCommandSaves(pendingBattleContinueSaveData.BattleRoomMonsterCommands);
            return true;
        }

        gridEffects = Array.Empty<BattleRoomGridEffectSaveData>();
        monsterCommands = Array.Empty<BattleRoomMonsterCommandSaveData>();
        return false;
    }

    private void MergeResolvedBattleRoomEntryStateIntoCheckpoint(MapRuntimeData currentMap)
    {
        if (battleRoomEntryCheckpoint == null || currentMap == null)
            return;

        GameSaveData source = null;
        if (HasMatchingResolvedBattleRoomEntryState(pendingBattleContinueSaveData, currentMap))
            source = pendingBattleContinueSaveData;

        if (source == null)
            return;

        battleRoomEntryCheckpoint.HasResolvedBattleRoomEntryState = true;
        battleRoomEntryCheckpoint.BattleRoomGridEffects = CloneGridEffectSaves(source.BattleRoomGridEffects);
        battleRoomEntryCheckpoint.BattleRoomMonsterCommands = CloneMonsterCommandSaves(source.BattleRoomMonsterCommands);
    }

    private static bool HasMatchingResolvedBattleRoomEntryState(GameSaveData saveData, MapRuntimeData currentMap)
    {
        if (saveData == null || !saveData.HasResolvedBattleRoomEntryState || saveData.Map == null || currentMap == null)
            return false;

        return saveData.Map.CurrentNodeIndex == currentMap.CurrentNodeIndex &&
               string.Equals(saveData.Map.CurrentMapId ?? string.Empty,
                   currentMap.CurrentMapId ?? string.Empty,
                   StringComparison.Ordinal);
    }

    public bool TryGetPendingResumeData(out ResumeData resumeData)
    {
        resumeData = CloneSerializable(pendingResumeData);
        return resumeData != null && resumeData.Phase != ResumePhase.None;
    }

    public void ClearPendingResumeData()
    {
        pendingResumeData = null;
    }

    public void CompleteCheckpointAutosaveRestore()
    {
        suppressCheckpointAutosave = false;
    }

    public void ConsumePendingResolvedBattleRoomEntryState()
    {
        ClearPendingResolvedBattleRoomEntryState();
        suppressCheckpointAutosave = false;
    }

    private void PreparePendingResolvedBattleRoomEntryState(GameSaveData saveData)
    {
        ClearPendingResolvedBattleRoomEntryState();

        if (saveData == null)
            return;

        if (saveData.HasResolvedBattleRoomEntryState)
        {
            hasPendingResolvedBattleRoomEntryState = true;
            pendingBattleRoomGridEffects = CloneGridEffectSaves(saveData.BattleRoomGridEffects);
            pendingBattleRoomMonsterCommands = CloneMonsterCommandSaves(saveData.BattleRoomMonsterCommands);
            return;
        }

        // 이전 형식에서는 확정 배치가 Resume.BattleEntry에만 들어있을 수 있습니다.
        ResumeData resume = saveData.Resume;
        if (resume == null || resume.Phase != ResumePhase.BattleEntry || saveData.Map == null ||
            resume.NodeIndex != saveData.Map.CurrentNodeIndex ||
            !string.Equals(resume.MapId ?? string.Empty, saveData.Map.CurrentMapId ?? string.Empty,
                StringComparison.Ordinal) || resume.InitialGridEffects == null)
            return;

        hasPendingResolvedBattleRoomEntryState = true;
        pendingBattleRoomGridEffects = CloneGridEffectSaves(resume.InitialGridEffects);
        pendingBattleRoomMonsterCommands = CloneMonsterCommandSaves(resume.InitialMonsterCommands);
    }

    private void ClearPendingResolvedBattleRoomEntryState()
    {
        hasPendingResolvedBattleRoomEntryState = false;
        pendingBattleRoomGridEffects = new List<BattleRoomGridEffectSaveData>();
        pendingBattleRoomMonsterCommands = new List<BattleRoomMonsterCommandSaveData>();
    }

    private static List<BattleRoomGridEffectSaveData> CloneGridEffectSaves(
        IEnumerable<BattleRoomGridEffectSaveData> source)
    {
        var result = new List<BattleRoomGridEffectSaveData>();
        if (source == null)
            return result;

        foreach (BattleRoomGridEffectSaveData item in source)
        {
            if (item == null)
                continue;

            result.Add(new BattleRoomGridEffectSaveData
            {
                GridIndex = item.GridIndex,
                GridEffectId = item.GridEffectId,
                RemainingDuration = item.RemainingDuration,
                HitPoints = item.HitPoints,
                OwnerRuntimeId = item.OwnerRuntimeId,
                OwnerMonsterId = item.OwnerMonsterId
            });
        }

        return result;
    }

    private static List<BattleRoomMonsterCommandSaveData> CloneMonsterCommandSaves(
        IEnumerable<BattleRoomMonsterCommandSaveData> source)
    {
        var result = new List<BattleRoomMonsterCommandSaveData>();
        if (source == null)
            return result;

        foreach (BattleRoomMonsterCommandSaveData item in source)
        {
            if (item == null)
                continue;

            result.Add(new BattleRoomMonsterCommandSaveData
            {
                SlotIndex = item.SlotIndex,
                RuntimeId = item.RuntimeId,
                MonsterId = item.MonsterId,
                MonsterGridIndex = item.MonsterGridIndex,
                MonsterSpawnOrder = item.MonsterSpawnOrder,
                SkillId = item.SkillId,
                MoveX = item.MoveX,
                MoveY = item.MoveY,
                ReservedDamage = item.ReservedDamage,
                ActionIndex = item.ActionIndex,
                RangeOriginGridIndex = item.RangeOriginGridIndex,
                RangeOriginCasterGridIndex = item.RangeOriginCasterGridIndex,
                HasForcedDirection = item.HasForcedDirection,
                ForcedDirection = item.ForcedDirection,
                FlipBeforeAction = item.FlipBeforeAction,
                IsPortalMove = item.IsPortalMove,
                HasExplicitRangeResult = item.HasExplicitRangeResult,
                AttackSpatialPolicy = item.AttackSpatialPolicy,
                RangeGridIndices = item.RangeGridIndices != null ? new List<int>(item.RangeGridIndices) : new List<int>(),
                TargetGridIndices = item.TargetGridIndices != null ? new List<int>(item.TargetGridIndices) : new List<int>(),
                HasSimulatedResult = item.HasSimulatedResult,
                IsSimulatedMoveBlocked = item.IsSimulatedMoveBlocked,
                SimulatedMoveX = item.SimulatedMoveX,
                SimulatedMoveY = item.SimulatedMoveY,
                UseRequestedMoveOffsetForExecution = item.UseRequestedMoveOffsetForExecution
            });
        }

        return result;
    }

    public GameSaveData ReadSaveData()
    {
        if (!TryReadJsonWithBackup(
                SaveFilePath,
                value => TryDeserializeSaveData(value, out _),
                out string json,
                out bool usedBackup))
            return null;

        if (!TryDeserializeSaveData(json, out GameSaveData saveData))
            return null;

        if (usedBackup)
        {
            Debug.LogWarning($"[SaveSystem] Primary save was invalid. Loaded backup: {SaveFilePath}{SaveBackupExtension}");
            TryRestorePrimaryFromBackup(SaveFilePath, json, out _);
        }

        NormalizeSaveData(saveData, saveData.ActiveSceneName);
        RestoreMonsterDiscoveries(MonsterDiscoveryFilePath, saveData.Player);
        return saveData;
    }

    public void SaveMonsterDiscoveries(bool hasNewDiscovery)
    {
        monsterDiscoverySavePending |= hasNewDiscovery;
        if (!monsterDiscoverySavePending)
            return;

        List<string> monsterIds = DataManager.Instance?.PlayerRuntimeStore?.Data?.DiscoveredMonsterIds;
        if (monsterIds == null)
            return;

        try
        {
            if (TryWriteMonsterDiscoveries(MonsterDiscoveryFilePath, monsterIds, out Exception error))
                monsterDiscoverySavePending = false;
            else
                Debug.LogError($"[SaveSystem] Failed to save monster discoveries. {error}");
        }
        catch (Exception error)
        {
            Debug.LogError($"[SaveSystem] Failed to save monster discoveries. {error}");
        }
    }

    public static bool TryWriteMonsterDiscoveries(string filePath, IEnumerable<string> monsterIds, out Exception error)
    {
        var player = new PlayerRuntimeData();
        RestoreMonsterDiscoveries(filePath, player);

        error = null;
        if (!RecordDiscoveryService.MergeMonsterDiscoveries(player, monsterIds))
            return true;

        var discoveries = new MonsterDiscoverySaveData { MonsterIds = player.DiscoveredMonsterIds };
        return TryWriteJsonAtomically(filePath, JsonUtility.ToJson(discoveries), out error);
    }

    public static void RestoreMonsterDiscoveries(string filePath, PlayerRuntimeData player)
    {
        if (player == null)
            return;

        MonsterDiscoverySaveData discoveries = null;
        if (!TryReadJsonWithBackup(
                filePath,
                json =>
                {
                    discoveries = JsonUtility.FromJson<MonsterDiscoverySaveData>(json);
                    return discoveries?.MonsterIds != null;
                },
                out string savedJson,
                out bool usedBackup))
            return;

        if (usedBackup)
            TryRestorePrimaryFromBackup(filePath, savedJson, out _);

        RecordDiscoveryService.MergeMonsterDiscoveries(player, discoveries.MonsterIds);
    }

    [Serializable]
    private sealed class MonsterDiscoverySaveData
    {
        public List<string> MonsterIds;
    }

    public static bool IsSupportedSaveVersion(int version) => version >= 1 && version <= CurrentSaveVersion;

    private static bool TryDeserializeSaveData(string json, out GameSaveData saveData)
    {
        saveData = null;
        if (string.IsNullOrWhiteSpace(json))
            return false;

        try
        {
            saveData = JsonUtility.FromJson<GameSaveData>(json);
            return saveData != null && IsSupportedSaveVersion(saveData.Version);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private GameSaveData CreateSaveData()
    {
        DataManager dataManager = DataManager.Instance;

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            dataManager.CharacterRuntimeStore?.GetAll();
        IReadOnlyDictionary<string, SkillRuntimeData> skills =
            dataManager.SkillRuntimeStore?.GetAll();

        return CreateSaveDataSnapshot(
            dataManager.PlayerRuntimeStore?.Data,
            dataManager.PartyRuntimeStore,
            characters?.Values,
            skills?.Values,
            dataManager.MapRuntimeStore?.Get(),
            dataManager.BattleRuntimeStore?.Get(),
            SceneManager.GetActiveScene().name,
            GameManager.Instance != null && GameManager.Instance.Context != null
                ? GameManager.Instance.Context.SelectedGameMode
                : GameMode.None,
            dataManager.LobbyRuntimeStore?.GetOrCreate());
    }

    public static GameSaveData CreateSaveDataSnapshot(
        PlayerRuntimeData player,
        PartyRuntimeStore partyStore,
        IEnumerable<CharacterRuntimeData> characters,
        IEnumerable<SkillRuntimeData> skills,
        MapRuntimeData map,
        BattleRuntimeData battle,
        string activeSceneName,
        GameMode selectedGameMode,
        LobbyRuntimeData lobby = null)
    {
        var saveData = new GameSaveData
        {
            RandomState = Relic.Gameplay.Battle.BattleRandom.Capture(),
            Version = CurrentSaveVersion,
            SavedAtUtc = DateTime.UtcNow.ToString("O"),
            ActiveSceneName = activeSceneName,
            SelectedGameMode = selectedGameMode,
            Player = CloneSerializable(player),
            Party = BuildPartyRuntimeData(partyStore),
            Map = CloneSerializable(map),
            Battle = CloneSerializable(battle),
            Lobby = CloneSerializable(lobby)
        };

        AddCharacters(saveData, characters);
        AddSkills(saveData, skills);
        NormalizeSaveData(saveData, activeSceneName);

        return saveData;
    }

    public static bool CanContinueBattle(GameSaveData saveData)
    {
        if (saveData == null)
            return false;

        MapRuntimeData map = saveData.Map;
        BattleRuntimeData battle = saveData.Battle;

        if (map == null || battle == null || battle.IsTutorialBattle)
            return false;

        if (!map.IsRunInitialized || !battle.IsBattleRunInitialized)
            return false;

        if (string.IsNullOrWhiteSpace(map.SelectedChapterId) ||
            string.IsNullOrWhiteSpace(map.CurrentStage))
        {
            return false;
        }

        return true;
    }

    private bool WriteSaveData(GameSaveData saveData)
    {
        try
        {
            EnsureSaveDirectory();

            NormalizeSaveData(saveData, saveData?.ActiveSceneName);
            string json = JsonUtility.ToJson(saveData, true);
            if (!TryWriteJsonAtomically(SaveFilePath, json, out Exception writeError))
                throw writeError ?? new IOException("Atomic save failed.");

            RelicTrace.Log($"[SaveSystem] Progress saved: {SaveFilePath}");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveSystem] Failed to save progress. {ex}");
            return false;
        }
    }

    public static bool TryReadJsonWithBackup(
        string targetPath,
        Func<string, bool> validator,
        out string json,
        out bool usedBackup)
    {
        json = null;
        usedBackup = false;
        if (string.IsNullOrWhiteSpace(targetPath) || validator == null)
            return false;

        if (TryReadValidJson(targetPath, validator, out json))
            return true;

        if (!TryReadValidJson(targetPath + SaveBackupExtension, validator, out json))
            return false;

        usedBackup = true;
        return true;
    }

    private static bool TryReadValidJson(string path, Func<string, bool> validator, out string json)
    {
        json = null;
        try
        {
            if (!File.Exists(path))
                return false;

            string candidate = File.ReadAllText(path);
            if (!validator(candidate))
                return false;

            json = candidate;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool TryWriteJsonAtomically(string targetPath, string json, out Exception error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            error = new ArgumentException("Target path is required.", nameof(targetPath));
            return false;
        }

        string temporaryPath = targetPath + SaveTemporaryExtension;
        string backupPath = targetPath + SaveBackupExtension;
        try
        {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json ?? string.Empty);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(targetPath))
                File.Replace(temporaryPath, targetPath, backupPath, true);
            else
                File.Move(temporaryPath, targetPath);

            return true;
        }
        catch (Exception ex)
        {
            error = ex;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception)
            {
                // Temp files are never read as saves and are overwritten on the next attempt.
            }
        }
    }

    public static bool TryRestorePrimaryFromBackup(string targetPath, string json, out Exception error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            error = new ArgumentException("Target path is required.", nameof(targetPath));
            return false;
        }

        string temporaryPath = targetPath + SaveTemporaryExtension;
        try
        {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json ?? string.Empty);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(targetPath))
                File.Replace(temporaryPath, targetPath, null, true);
            else
                File.Move(temporaryPath, targetPath);
            return true;
        }
        catch (Exception ex)
        {
            error = ex;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception)
            {
            }
        }
    }

    private void ApplySaveData(GameSaveData saveData)
    {
        ClearBattleRoomEntryCheckpoint();

        if (saveData == null)
            return;

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[SaveSystem] DataManager is not ready. Progress was not loaded.");
            return;
        }

        DataManager dataManager = DataManager.Instance;

        Relic.Gameplay.Battle.BattleRandom.Restore(saveData.RandomState);
        dataManager.PlayerRuntimeStore?.SetData(saveData.Player);
        ApplyPartyData(dataManager.PartyRuntimeStore, saveData.Party);
        dataManager.CharacterRuntimeStore?.SetAll(saveData.Characters);
        dataManager.SkillRuntimeStore?.SetAll(saveData.Skills);
        dataManager.MapRuntimeStore?.Set(saveData.Map);
        dataManager.BattleRuntimeStore?.Set(saveData.Battle);
        dataManager.LobbyRuntimeStore?.Set(saveData.Lobby);

        if (GameManager.Instance != null && GameManager.Instance.Context != null)
            GameManager.Instance.Context.SelectedGameMode = saveData.SelectedGameMode;

        RecordDiscoveryService.BackfillFromCurrentState(dataManager);
        RelicTrace.Log($"[SaveSystem] Progress loaded: {SaveFilePath}");
    }

    private void EnsureSaveDirectory()
    {
        string directory = Path.GetDirectoryName(SaveFilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            Directory.CreateDirectory(directory);
    }

    /// <summary>
    /// 로비에서 저장할 때 현재 캐릭터 런타임의 장착 상태를 로비 로드아웃에 먼저 반영합니다.
    /// 이렇게 해야 재실행 시 오래된 CharacterLoadouts가 방금 장착한 유물/연성제를 덮어쓰지 않습니다.
    /// 배틀 중 획득한 임시 장착물이 로비 저장에 섞이지 않도록 Lobby 씬에서만 실행합니다.
    /// </summary>
    private static void CaptureLobbyCharacterLoadoutsFromCurrentRuntime()
    {
        if (DataManager.Instance == null ||
            !string.Equals(SceneManager.GetActiveScene().name, SceneName.Lobby, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        LobbyRuntimeData lobby = DataManager.Instance.LobbyRuntimeStore?.GetOrCreate();
        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;
        CharacterRuntimeStore characterStore = DataManager.Instance.CharacterRuntimeStore;
        if (lobby == null || partyStore == null || characterStore == null)
            return;

        lobby.CharacterLoadouts ??= new List<LobbyCharacterLoadoutData>();
        lobby.CharacterLoadouts.Clear();

        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            string characterId = partyStore.GetCharacterId(i);
            if (string.IsNullOrWhiteSpace(characterId) ||
                !characterStore.TryGet(characterId, out CharacterRuntimeData character) ||
                character == null)
            {
                continue;
            }

            lobby.CharacterLoadouts.Add(new LobbyCharacterLoadoutData
            {
                CharacterId = string.IsNullOrWhiteSpace(character.CharacterId)
                    ? characterId.Trim()
                    : character.CharacterId.Trim(),
                EquippedRelicIds = CopyStringArrayForLobbySave(character.EquippedRelicIds, EquippedRelicSlotCount),
                EquippedSkillIds = CopyStringArrayForLobbySave(character.EquippedSkillIds, EquippedSkillSlotCount)
            });
        }
    }

    private static string[] CopyStringArrayForLobbySave(string[] source, int length)
    {
        var result = new string[length];
        if (source != null)
            Array.Copy(source, result, Math.Min(source.Length, length));
        return result;
    }

    private static void CommitRuntimeStateContributorsForSave()
    {
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is not IRuntimeSaveStateContributor contributor)
                continue;

            try
            {
                contributor.CommitRuntimeStateForSave();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Failed to commit runtime save state from {behaviours[i].GetType().Name}. {ex}");
            }
        }
    }

    private static PartyRuntimeData BuildPartyRuntimeData(PartyRuntimeStore partyStore)
    {
        var partyData = new PartyRuntimeData();

        if (partyStore == null)
            return partyData;

        partyData.Slots.Clear();

        IReadOnlyList<PartySlotRuntimeData> slots = partyStore.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            PartySlotRuntimeData slot = slots[i];
            partyData.Slots.Add(new PartySlotRuntimeData
            {
                CharacterId = slot.CharacterId,
                SpawnGridIndex = slot.SpawnGridIndex,
                CurrentGridIndex = slot.CurrentGridIndex
            });
        }

        return partyData;
    }

    private static void AddCharacters(GameSaveData saveData, IEnumerable<CharacterRuntimeData> characters)
    {
        saveData.Characters.Clear();

        if (characters == null)
            return;

        foreach (CharacterRuntimeData character in characters)
        {
            CharacterRuntimeData snapshot = CloneSerializable(character);
            if (snapshot == null)
                continue;

            NormalizeCharacter(snapshot);
            saveData.Characters.Add(snapshot);
        }
    }

    private static void AddSkills(GameSaveData saveData, IEnumerable<SkillRuntimeData> skills)
    {
        saveData.Skills.Clear();

        if (skills == null)
            return;

        foreach (SkillRuntimeData skill in skills)
        {
            SkillRuntimeData snapshot = CloneSerializable(skill);
            if (snapshot != null)
                saveData.Skills.Add(snapshot);
        }
    }

    private static void ApplyPartyData(PartyRuntimeStore partyStore, PartyRuntimeData partyData)
    {
        if (partyStore == null)
            return;

        partyStore.Clear();

        if (partyData == null || partyData.Slots == null)
            return;

        int count = Mathf.Min(partyStore.MaxPartyCountValue, partyData.Slots.Count);
        for (int i = 0; i < count; i++)
        {
            PartySlotRuntimeData slot = partyData.Slots[i];
            if (slot == null || string.IsNullOrWhiteSpace(slot.CharacterId))
                continue;

            partyStore.SetCharacter(i, slot.CharacterId);

            if (IsValidBattleGridIndex(slot.SpawnGridIndex))
                partyStore.SetSpawnGridIndex(i, slot.SpawnGridIndex);

            if (IsValidBattleGridIndex(slot.CurrentGridIndex))
                partyStore.SetCurrentGridIndex(i, slot.CurrentGridIndex);
        }
    }

    private static bool IsValidBattleGridIndex(int gridIndex)
    {
        return gridIndex >= 0 && gridIndex < 35;
    }

    private static T CloneSerializable<T>(T source) where T : class
    {
        if (source == null)
            return null;

        string json = JsonUtility.ToJson(source);
        return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<T>(json);
    }

    private static void NormalizeSaveData(GameSaveData saveData, string activeSceneName)
    {
        if (saveData == null)
            return;

        saveData.Characters ??= new List<CharacterRuntimeData>();
        if (saveData.Version == 1 || saveData.Version == 2)
        {
            foreach (var character in saveData.Characters)
                BattleStageClearExperienceService.MigrateLegacyExperience(character, saveData.Version);
            saveData.Version = 3;
        }
        saveData.Skills ??= new List<SkillRuntimeData>();
        saveData.BattleRoomGridEffects ??= new List<BattleRoomGridEffectSaveData>();
        saveData.BattleRoomMonsterCommands ??= new List<BattleRoomMonsterCommandSaveData>();
        saveData.Player ??= new PlayerRuntimeData();
        RecordDiscoveryService.Normalize(saveData.Player);
        saveData.Party ??= new PartyRuntimeData();
        saveData.Party.Slots ??= new List<PartySlotRuntimeData>();
        saveData.Lobby ??= new LobbyRuntimeData();

        NormalizeLobby(saveData.Lobby);

        NormalizeMap(saveData.Map, activeSceneName);
        if (saveData.Resume != null)
            saveData.Resume.MapId = MigrateLegacyMapId(saveData.Resume.MapId);

        // First normalize two-digit legacy IDs, then shift the pre-v4 combat block once.
        if (saveData.Version == 3)
        {
            if (saveData.Map != null)
            {
                saveData.Map.CurrentMapId = ShiftCombatMapId(saveData.Map.CurrentMapId);
                foreach (var node in saveData.Map.GeneratedNodes)
                    if (node != null) node.MapId = ShiftCombatMapId(node.MapId);
            }
            if (saveData.Resume != null)
                saveData.Resume.MapId = ShiftCombatMapId(saveData.Resume.MapId);
            saveData.Version = 4;
        }

        NormalizeBattle(saveData.Battle);

        for (int i = 0; i < saveData.Characters.Count; i++)
            NormalizeCharacter(saveData.Characters[i]);

        PartyConsumableRuntime.MigrateCharacterCompounds(
            saveData.Lobby,
            saveData.Characters);
    }

    private static void NormalizeMap(MapRuntimeData map, string activeSceneName)
    {
        if (map == null)
            return;

        if (string.IsNullOrWhiteSpace(map.CurrentSceneName))
            map.CurrentSceneName = activeSceneName;

        map.CurrentMapId = MigrateLegacyMapId(map.CurrentMapId);
        map.ClearedMapIds ??= new List<string>();
        map.VisitedMapIds ??= new List<string>();
        map.GeneratedNodes ??= new List<GeneratedMapNodeData>();

        for (int i = 0; i < map.GeneratedNodes.Count; i++)
        {
            GeneratedMapNodeData node = map.GeneratedNodes[i];
            if (node == null)
                continue;

            node.MapId = MigrateLegacyMapId(node.MapId);
            node.NextNodeIndices ??= new List<int>();
        }
    }

    private static string ShiftCombatMapId(string mapId)
    {
        // The removed Map_101 falls back to the new first Weak encounter.
        if (mapId == null || mapId.Length != 7 || !mapId.StartsWith("Map_1", StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(mapId.Substring(4), out int id) || id < 102 || id > 119)
            return mapId;
        return $"Map_{id - 1:D3}";
    }

    private static string MigrateLegacyMapId(string mapId)
    {
        if (mapId == null || mapId.Length != 6 ||
            !mapId.StartsWith("Map_", StringComparison.OrdinalIgnoreCase) ||
            mapId[4] < '0' || mapId[4] > '9' || mapId[5] < '0' || mapId[5] > '9')
            return mapId;

        int oldNumber = (mapId[4] - '0') * 10 + (mapId[5] - '0');
        int newNumber = oldNumber switch
        {
            >= 1 and <= 8 => 100 + oldNumber,
            >= 9 and <= 15 => 104 + oldNumber,
            16 => 201,
            17 => 202,
            18 => 211,
            >= 19 and <= 26 => 184 + oldNumber,
            >= 27 and <= 31 => oldNumber - 26,
            _ => 0
        };

        return newNumber == 0 ? mapId : $"Map_{newNumber:D3}";
    }

    private static void NormalizeBattle(BattleRuntimeData battle)
    {
        if (battle == null)
            return;

        battle.OwnedRelicIds ??= new List<string>();
        battle.BagItemIds ??= new List<string>();
        battle.SkillInventoryIds ??= new List<string>();
        battle.StartingSkillInventoryIds ??= new List<string>();
        battle.AcquiredSkillIds ??= new List<string>();
        battle.CharacterStatistics ??= new List<BattleRunCharacterStatisticsData>();
        battle.LobbyLoadoutSnapshots ??= new List<BattleLobbyLoadoutSnapshotData>();
        PartyConsumableRuntime.NormalizeBattle(battle);
        CultureTankBattleStartEffectService.Normalize(battle);

        for (int i = 0; i < battle.LobbyLoadoutSnapshots.Count; i++)
            NormalizeLobbyLoadoutSnapshot(battle.LobbyLoadoutSnapshots[i]);
    }

    private static void NormalizeLobby(LobbyRuntimeData lobby)
    {
        if (lobby == null)
            return;

        lobby.OwnedRelicIds ??= new List<string>();
        lobby.SkillInventoryIds ??= new List<string>();
        lobby.BagItemIds ??= new List<string>();
        lobby.StoredCompoundIds ??= new List<string>();
        lobby.CharacterLoadouts ??= new List<LobbyCharacterLoadoutData>();
        lobby.RelicOfferIds ??= new List<string>();
        lobby.RelicRefreshCounts ??= new List<int>();
        while (lobby.RelicRefreshCounts.Count < 3)
            lobby.RelicRefreshCounts.Add(0);
        CultureTankResearchService.Normalize(lobby);

        if (!lobby.HasPendingResearchResult || lobby.PendingResearchResult == null)
        {
            lobby.HasPendingResearchResult = false;
            lobby.PendingResearchResult = null;
        }

        for (int i = 0; i < lobby.CharacterLoadouts.Count; i++)
        {
            LobbyCharacterLoadoutData loadout = lobby.CharacterLoadouts[i];
            if (loadout == null)
                continue;

            loadout.EquippedRelicIds = NormalizeStringArray(loadout.EquippedRelicIds, EquippedRelicSlotCount);
            loadout.EquippedSkillIds = NormalizeStringArray(loadout.EquippedSkillIds, EquippedSkillSlotCount);
        }
    }

    private static void NormalizeLobbyLoadoutSnapshot(BattleLobbyLoadoutSnapshotData snapshot)
    {
        if (snapshot == null)
            return;

        snapshot.EquippedSkillIds = NormalizeStringArray(snapshot.EquippedSkillIds, EquippedSkillSlotCount);
        snapshot.EquippedRuneIds = NormalizeStringArray(snapshot.EquippedRuneIds, EquippedRuneSlotCount);
        snapshot.EquippedRelicIds = NormalizeStringArray(snapshot.EquippedRelicIds, EquippedRelicSlotCount);
    }

    private static void NormalizeCharacter(CharacterRuntimeData character)
    {
        if (character == null)
            return;

        character.StatusEffects ??= new List<StatusEffectRuntimeData>();
        character.EquippedSkillIds = NormalizeStringArray(character.EquippedSkillIds, EquippedSkillSlotCount);
        character.EquippedRuneIds = NormalizeStringArray(character.EquippedRuneIds, EquippedRuneSlotCount);
        character.EquippedRelicIds = NormalizeStringArray(character.EquippedRelicIds, EquippedRelicSlotCount);
        ActiveRelicRuntimeUtility.NormalizeUseEntries(character);
        character.AppliedBattleEquipmentEffectIds ??= new List<string>();
    }

    private static string[] NormalizeStringArray(string[] source, int length)
    {
        var normalized = new string[length];

        if (source == null)
            return normalized;

        Array.Copy(source, normalized, Mathf.Min(source.Length, length));
        return normalized;
    }
}

[Serializable]
public class GameSaveData
{
    public Relic.Gameplay.Battle.BattleRandomState RandomState;
    public int Version;
    public string SavedAtUtc;
    public string ActiveSceneName;
    public GameMode SelectedGameMode;

    public PlayerRuntimeData Player;
    public PartyRuntimeData Party;
    public MapRuntimeData Map;
    public BattleRuntimeData Battle;
    public LobbyRuntimeData Lobby;
    public ResumeData Resume;

    public List<CharacterRuntimeData> Characters = new();
    public List<SkillRuntimeData> Skills = new();

    public bool HasResolvedBattleRoomEntryState;
    public List<BattleRoomGridEffectSaveData> BattleRoomGridEffects = new();
    public List<BattleRoomMonsterCommandSaveData> BattleRoomMonsterCommands = new();
}

[Serializable]
public class BattleRoomGridEffectSaveData
{
    public int GridIndex;
    public string GridEffectId;
    public int RemainingDuration;
    public int HitPoints;
    public string OwnerRuntimeId;
    public string OwnerMonsterId;
}

[Serializable]
public class BattleRoomMonsterCommandSaveData
{
    public int SlotIndex;
    public string RuntimeId;
    public string MonsterId;
    public int MonsterGridIndex = -1;
    // 전투방에서 생성된 몬스터 목록의 고정 순번입니다. RuntimeId 재발급과 동종 몬스터 중복을 구분합니다.
    public int MonsterSpawnOrder = -1;
    public string SkillId;
    public int MoveX;
    public int MoveY;
    public int ReservedDamage;
    public int ActionIndex;
    public int RangeOriginGridIndex = -1;
    public int RangeOriginCasterGridIndex = -1;
    public bool HasForcedDirection;
    public int ForcedDirection;
    public bool FlipBeforeAction;
    public bool IsPortalMove;
    public bool HasExplicitRangeResult;
    public int AttackSpatialPolicy;
    public List<int> RangeGridIndices = new();
    public List<int> TargetGridIndices = new();
    public bool HasSimulatedResult;
    public bool IsSimulatedMoveBlocked;
    public int SimulatedMoveX;
    public int SimulatedMoveY;
    public bool UseRequestedMoveOffsetForExecution;
}

public interface IRuntimeSaveStateContributor
{
    void CommitRuntimeStateForSave();
}
