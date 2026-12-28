using System;
using System.Threading.Tasks;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using UnityEngine;

public readonly struct LobbyBattleEntryResult
{
    public LobbyBattleEntryResult(bool succeeded, string error)
    {
        Succeeded = succeeded;
        Error = error ?? string.Empty;
    }

    public bool Succeeded { get; }
    public string Error { get; }

    public static LobbyBattleEntryResult Success()
    {
        return new LobbyBattleEntryResult(true, string.Empty);
    }

    public static LobbyBattleEntryResult Fail(string error)
    {
        return new LobbyBattleEntryResult(false, error);
    }
}

public static class LobbyBattleEntryService
{
    public static void CommitRuntimeStateContributorsForBattleStart()
    {
        MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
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
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[LobbyBattleEntryService] Failed to commit runtime state before battle start. {exception}");
            }
        }
    }

    public static bool ApplyBattleStartMapRuntime(
        MapRuntimeStore mapStore,
        LobbyBattleStartCommand command)
    {
        if (mapStore == null ||
            command == null ||
            string.IsNullOrWhiteSpace(command.ChapterId) ||
            string.IsNullOrWhiteSpace(command.StageId))
        {
            return false;
        }

        mapStore.Set(new MapRuntimeData
        {
            HasMapSeed = command.MapSeedId.HasValue || command.HostSteamId != 0,
            MapSeedId = command.MapSeedId ?? command.BattleSeed,
            SelectedChapterId = command.ChapterId.Trim(),
            CurrentStage = command.StageId.Trim(),
            CurrentMapId = string.Empty,
            CurrentSceneName = SceneName.Battle,
            IsRunInitialized = false
        });
        return true;
    }

    private static void RestoreStartingPartyHealth(DataManager dataManager)
    {
        if (dataManager?.PartyRuntimeStore == null || dataManager.CharacterRuntimeStore == null)
            return;

        for (int slot = 0; slot < dataManager.PartyRuntimeStore.MaxPartyCountValue; slot++)
        {
            string characterId = dataManager.PartyRuntimeStore.GetCharacterId(slot);
            if (string.IsNullOrWhiteSpace(characterId))
                continue;

            if (dataManager.CharacterRuntimeStore.TryGet(characterId, out CharacterRuntimeData character) &&
                character != null)
            {
                character.CurrentHP = Mathf.Max(1, character.MaxHP);
            }
        }
    }

    private static bool enteringBattle;

    public static async Task<LobbyBattleEntryResult> EnterBattleAsync(
        LobbyBattleStartCommand command = null)
    {
        if (enteringBattle)
            return LobbyBattleEntryResult.Fail("Battle entry is already in progress.");

        if (DataManager.Instance == null)
            return LobbyBattleEntryResult.Fail("DataManager is missing.");

        var party = DataManager.Instance.PartyRuntimeStore;
        if (party != null)
        {
            for (int i = 0; i < party.MaxPartyCountValue; i++)
                if (LobbyCharacterAccess.IsLocked(party.GetCharacterId(i)))
                    return LobbyBattleEntryResult.Fail(GameLocalization.Get(LocalizationKeys.Warning.SkillLockedLevel));
        }

        if (GameManager.Instance == null || GameManager.Instance.StateMachine == null)
            return LobbyBattleEntryResult.Fail("GameManager state machine is missing.");

        // 로비에서 BattleScene으로 들어가는 흐름은 항상 새 탐사 시작입니다.
        // 이전 이어하기에서 보존한 전투방 1턴 스냅샷을 새 탐사에 가져오지 않습니다.
        SaveSystem.Instance?.ClearBattleRoomResumeState();

        if (command != null)
        {
            if (!ApplyBattleStartMapRuntime(
                    DataManager.Instance.MapRuntimeStore,
                    command))
            {
                return LobbyBattleEntryResult.Fail("Battle start map command is invalid.");
            }

            BattleRandom.SetSeed(command.BattleSeed);
        }
        else
        {
            BattleRandom.ClearSeed();
        }

        LobbyRuntimeData lobbyRuntime =
            DataManager.Instance.LobbyRuntimeStore?.GetOrCreate();
        BattleRuntimeData battleRuntime =
            DataManager.Instance.BattleRuntimeStore?.GetOrCreate();

        if (lobbyRuntime == null || battleRuntime == null)
            return LobbyBattleEntryResult.Fail("Battle or lobby runtime is missing.");

        var flow = SceneFlowManager.Instance;
        bool covered = false;
        enteringBattle = true;
        try
        {
            // Cover the ready panel before Transfer clears the visible lobby loadout.
            if (flow != null)
                covered = await flow.CoverLobbyForBattleAsync();

            return await TransferAndEnterAsync(lobbyRuntime, battleRuntime);
        }
        finally
        {
            enteringBattle = false;
            if (covered && flow != null)
                flow.CancelPendingBattleCover();
        }
    }

    private static async Task<LobbyBattleEntryResult> TransferAndEnterAsync(
        LobbyRuntimeData lobbyRuntime, BattleRuntimeData battleRuntime)
    {
        LobbyBattleRuntimeTransferResult transferResult =
            new LobbyBattleRuntimeTransferService().Transfer(
                lobbyRuntime,
                battleRuntime,
                DataManager.Instance.CharacterRuntimeStore);

        if (!transferResult.Succeeded)
            return LobbyBattleEntryResult.Fail(transferResult.Error);

        DataManager.Instance.BattleRuntimeStore.Set(battleRuntime);

        // 튜토리얼은 Tutorial 시트의 InitialHpPercent로 설정한 생명력을 유지합니다.
        // 일반 탐사를 새로 시작할 때만 파티의 생명력을 최대치로 초기화합니다.
        if (!battleRuntime.IsTutorialBattle)
            RestoreStartingPartyHealth(DataManager.Instance);
        BattleRunAbandonService.CaptureLobbyLoadoutSnapshot(DataManager.Instance);

        // 로비 씬이 사라지기 전에 비활성 카탈로그까지 포함해 실제 아이콘을 캐시합니다.
        ErosionDifficultyCatalogUI.PrepareLoadedCatalogIconCacheForBattleStart();

        await GameManager.Instance.StateMachine.ChangeState(GameStateType.Battle);
        return LobbyBattleEntryResult.Success();
    }
}
