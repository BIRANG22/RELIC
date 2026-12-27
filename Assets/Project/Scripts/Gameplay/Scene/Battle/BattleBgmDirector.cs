using System;
using System.Collections.Generic;
using UnityEngine;
using Relic.Gameplay.Data;

public static class BattleBgmPolicy
{
    public static BgmState? ResolveFirstConfigured(
        IEnumerable<BgmState> candidates,
        Func<BgmState, bool> isConfigured)
    {
        if (candidates == null || isConfigured == null)
            return null;

        foreach (BgmState candidate in candidates)
        {
            if (isConfigured(candidate))
                return candidate;
        }
        return null;
    }

    public static bool IsLowHealth(int currentHp, int maxHp, float threshold)
    {
        return currentHp > 0 && maxHp > 0 && (float)currentHp / maxHp <= Mathf.Clamp01(threshold);
    }

    public static bool MatchesRoom(
        string bindingStage, string bindingType, BattleBgmRoomVariant variant,
        string stage, string roomType, bool hasBattleMap)
    {
        if (!string.Equals(bindingStage, stage, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(bindingType, roomType, StringComparison.OrdinalIgnoreCase))
            return false;

        return variant == BattleBgmRoomVariant.Any ||
            (variant == BattleBgmRoomVariant.Battle && hasBattleMap) ||
            (variant == BattleBgmRoomVariant.Event && !hasBattleMap);
    }

    public static BgmState? ResolveBattleState(
        bool defeatPlaying,
        bool bossIntroPlaying,
        bool arabellaPhaseTwoPlaying,
        bool partyLowHealth,
        BgmState defeatState,
        BgmState bossIntroState,
        BgmState arabellaPhaseTwoState,
        BgmState lowHealthState,
        BgmState? roomState,
        Func<BgmState, bool> isConfigured)
    {
        List<BgmState> candidates = new();
        if (defeatPlaying) candidates.Add(defeatState);
        if (bossIntroPlaying) candidates.Add(bossIntroState);
        if (arabellaPhaseTwoPlaying) candidates.Add(arabellaPhaseTwoState);
        if (partyLowHealth) candidates.Add(lowHealthState);
        if (roomState.HasValue) candidates.Add(roomState.Value);
        return ResolveFirstConfigured(candidates, isConfigured);
    }
}

public enum BattleBgmRoomVariant
{
    Any,
    Battle,
    Event
}

public class BattleBgmDirector : MonoBehaviour
{
    [Serializable]
    private struct RoomBgmBinding
    {
        public string stage;
        public string roomType;
        public BattleBgmRoomVariant variant;
        public BgmState state;
    }

    [SerializeField, Range(0f, 1f)] private float lowHealthThreshold = 0.3f;
    [SerializeField] private BgmState lowHealthState = BgmState.Stage1LowHealth;
    [SerializeField] private BgmState bossIntroState = BgmState.Stage1BossIntro;
    [SerializeField] private BgmState defeatState = BgmState.Stage1Defeat;
    [Header("Boss Final Victory BGM")]
    [SerializeField] private BgmState bossVictoryState = BgmState.Stage1BossVictory;
    [SerializeField, Min(0f)] private float bossVictoryFadeOutDuration = 0.5f;
    [SerializeField, Min(0f)] private float bossVictoryFadeInDuration = 0.5f;
    [SerializeField] private BgmState arabellaPhaseTwoState = BgmState.ArabellaPhase2;
    [SerializeField, Min(0f)] private float arabellaPhaseTwoFadeOutDuration = 0.5f;
    [SerializeField, Min(0f)] private float arabellaPhaseTwoFadeInDuration = 0.5f;
    [Header("Lycan BGM")]
    [SerializeField] private BgmState lycanPhaseOneState = BgmState.LycanPhase1;
    [SerializeField] private BgmState lycanPhaseTwoState = BgmState.LycanPhase2;
    [SerializeField] private List<RoomBgmBinding> roomBgmBindings = new();

    private string currentStage;
    private string currentRoomType;
    private bool currentIsLycanRoom;
    private bool currentHasBattleMap;
    private bool bossIntroPlaying;
    private bool defeatPlaying;
    private bool arabellaPhaseTwoPlaying;
    private bool victoryFinished;

    private void OnEnable()
    {
        BattleSceneController.BattleRoomSelected += SetRoomType;
        BattleSceneController.BattleRoomIntroStarted += OnRoomIntroStarted;
        BattleSceneController.BattleRoomIntroCompleted += OnRoomIntroCompleted;
        BattleResultChecker.DefeatStarted += OnDefeatStarted;
        BattleResultChecker.BossVictoryStarted += OnBossVictoryStarted;
        BattleResultChecker.BattleFinished += OnBattleFinished;
        BattleEffectUtility.OnPlayerDamaged += OnPlayerDamaged;
        BattleTurnExecutor.PlayerTurnReturned += Refresh;
        BossPhaseTransition.PhaseTwoPresentationStarted += OnArabellaPhaseTwoPresentationStarted;
        BossPhaseTransition.PhaseTwoPresentationCompleted += OnArabellaPhaseTwoPresentationCompleted;
    }

    private void OnDisable()
    {
        BattleSceneController.BattleRoomSelected -= SetRoomType;
        BattleSceneController.BattleRoomIntroStarted -= OnRoomIntroStarted;
        BattleSceneController.BattleRoomIntroCompleted -= OnRoomIntroCompleted;
        BattleResultChecker.DefeatStarted -= OnDefeatStarted;
        BattleResultChecker.BossVictoryStarted -= OnBossVictoryStarted;
        BattleResultChecker.BattleFinished -= OnBattleFinished;
        BattleEffectUtility.OnPlayerDamaged -= OnPlayerDamaged;
        BattleTurnExecutor.PlayerTurnReturned -= Refresh;
        BossPhaseTransition.PhaseTwoPresentationStarted -= OnArabellaPhaseTwoPresentationStarted;
        BossPhaseTransition.PhaseTwoPresentationCompleted -= OnArabellaPhaseTwoPresentationCompleted;
    }

    public void SetRoomType(string stage, string roomType, bool hasBattleMap)
    {
        currentStage = stage;
        currentRoomType = roomType;
        currentHasBattleMap = hasBattleMap;
        currentIsLycanRoom = IsLycanBossRoom(DataManager.Instance?.MapRuntimeStore?.Get());
        bossIntroPlaying = false;
        defeatPlaying = false;
        victoryFinished = false;
        arabellaPhaseTwoPlaying = false;
        if (IsRestoredBossVictory(DataManager.Instance?.MapRuntimeStore?.Get()))
        {
            RestoreBossVictoryBgm();
            return;
        }
        Refresh();
    }

    private void OnRoomIntroStarted() { if (currentRoomType == "Boss") { bossIntroPlaying = true; Refresh(); } }
    private void OnRoomIntroCompleted() { if (bossIntroPlaying) { bossIntroPlaying = false; Refresh(); } }
    private void OnDefeatStarted() { defeatPlaying = true; Refresh(); }
    // Saved boss victories are restored without running BattleResultChecker again.
    // A cleared boss node (or a saved successful result for that boss) must play
    // the victory track, not the room's phase-one track.
    public static bool IsRestoredBossVictory(MapRuntimeData runtime)
    {
        GeneratedMapNodeData node = MapRuntimeProgressUtility.FindCurrentNode(runtime);
        if (node == null || !string.Equals(node.Type, "Boss", StringComparison.OrdinalIgnoreCase))
            return false;

        if (MapRuntimeProgressUtility.IsCurrentNodeCleared(runtime))
            return true;

        SaveSystem save = SaveSystem.Instance;
        return save != null &&
            save.TryGetPendingResumeData(out ResumeData resume) &&
            resume.Phase == ResumePhase.ExplorationResult &&
            !resume.ExplorationResultDefeat;
    }

    // 현재 노드가 라이칸 보스방인지 배치된 몬스터 ID로 판정합니다.
    public static bool IsLycanBossRoom(MapRuntimeData runtime)
    {
        GeneratedMapNodeData node = MapRuntimeProgressUtility.FindCurrentNode(runtime);
        DataManager data = DataManager.Instance;
        if (node == null || data?.MapDatabase == null || data.BattleMapDatabase == null ||
            !string.Equals(node.Type, "Boss", StringComparison.OrdinalIgnoreCase) ||
            !data.MapDatabase.TryGet(node.MapId, out MapData map) ||
            string.IsNullOrWhiteSpace(map?.BattleMapId))
            return false;

        foreach (BattleMapData spawn in data.BattleMapDatabase.GetSpawns(map.BattleMapId))
        {
            if (spawn?.MonsterId?.Trim() == BossPhaseTransition.LycanPhaseOneMonsterId)
                return true;
        }
        return false;
    }

    public void RestoreBossVictoryBgm()
    {
        victoryFinished = true;
        bossIntroPlaying = false;
        defeatPlaying = false;
        arabellaPhaseTwoPlaying = false;
        AudioManager audio = AudioManager.Instance;
        if (audio != null && audio.IsBgmConfigured(bossVictoryState))
            audio.PlayBgm(bossVictoryState, bossVictoryFadeOutDuration, bossVictoryFadeInDuration);
        else
        {
            Debug.LogWarning($"[BattleBgmDirector] Boss victory BGM is not configured: {bossVictoryState}");
            audio?.FadeOutBgm(0.5f);
        }
    }

    private void OnBossVictoryStarted()
    {
        RestoreBossVictoryBgm();
    }
    private void OnBattleFinished()
    {
        // DefeatStarted is raised before BattleFinished on a defeat.
        // Keep defeat music changes, but freeze the current BGM after victory.
        if (!defeatPlaying)
            victoryFinished = true;
    }
    private void OnPlayerDamaged(BattleCharacter _) => Refresh();
    private void OnArabellaPhaseTwoPresentationStarted()
    {
        // 아라벨라와 라이칸 모두 연출 시작에 곡을 끄고, 연출이 끝나면 2페이즈 곡을 재생합니다.
        AudioManager.Instance?.FadeOutBgm(arabellaPhaseTwoFadeOutDuration);
    }

    private void OnArabellaPhaseTwoPresentationCompleted()
    {
        arabellaPhaseTwoPlaying = true;
        Refresh(0f, arabellaPhaseTwoFadeInDuration);
    }

    // The Start room can be selected only after its position-panel presentation.
    public bool HasSelectedRoom => !string.IsNullOrWhiteSpace(currentRoomType);

    // Re-assert the selected room's BGM after scene loading completes. This is
    // important when returning from Title via an exploration checkpoint.
    public void EnsureRoomBgmAfterSceneLoad()
    {
        if (IsRestoredBossVictory(DataManager.Instance?.MapRuntimeStore?.Get()))
        {
            RestoreBossVictoryBgm();
            return;
        }
        if (!string.IsNullOrWhiteSpace(currentRoomType))
            Refresh();
    }

    private void Refresh()
    {
        Refresh(null, null);
    }

    private void Refresh(float? fadeOutDuration, float? fadeInDuration)
    {
        if (victoryFinished)
            return;

        AudioManager audio = AudioManager.Instance;
        if (audio == null)
            return;

        BgmState? roomState = TryGetRoomState(
            currentStage, currentRoomType, currentHasBattleMap, out BgmState configuredRoomState)
            ? configuredRoomState
            : null;
        if (currentIsLycanRoom && audio.IsBgmConfigured(lycanPhaseOneState))
            roomState = lycanPhaseOneState;
        BgmState? resolved = BattleBgmPolicy.ResolveBattleState(
            defeatPlaying,
            bossIntroPlaying,
            arabellaPhaseTwoPlaying,
            IsPartyLowHealth(),
            defeatState,
            bossIntroState,
            BossPhaseTransition.IsLycanPhaseTwoPresentation ? lycanPhaseTwoState : arabellaPhaseTwoState,
            lowHealthState,
            roomState,
            audio.IsBgmConfigured);
        if (!resolved.HasValue)
        {
            // Do not preserve TitleMain when an optional room-specific BGM
            // has no playable clip configured in the SoundDatabase.
            BgmState? fallback = BattleBgmPolicy.ResolveFirstConfigured(
                new[] { BgmState.Stage1Common, BgmState.Stage1Special },
                audio.IsBgmConfigured);
            if (!fallback.HasValue)
            {
                audio.FadeOutBgm(0.5f);
                return;
            }
            resolved = fallback;
        }
        if (fadeOutDuration.HasValue && fadeInDuration.HasValue)
            audio.PlayBgm(resolved.Value, fadeOutDuration.Value, fadeInDuration.Value);
        else
            audio.PlayBgm(resolved.Value);
    }

    private bool IsPartyLowHealth()
    {
        BattleCharacter[] characters = FindObjectsByType<BattleCharacter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < characters.Length; i++)
        {
            var data = characters[i]?.RuntimeData;
            if (data != null && BattleBgmPolicy.IsLowHealth(data.CurrentHP, data.MaxHP, lowHealthThreshold))
                return true;
        }
        return false;
    }

    private bool TryGetRoomState(string stage, string roomType, bool hasBattleMap, out BgmState state)
    {
        for (int i = 0; i < roomBgmBindings.Count; i++)
        {
            RoomBgmBinding binding = roomBgmBindings[i];
            if (BattleBgmPolicy.MatchesRoom(
                binding.stage, binding.roomType, binding.variant,
                stage, roomType, hasBattleMap))
            {
                state = binding.state;
                return true;
            }
        }
        // A resumed room must never leave TitleMain playing just because its
        // serialized room binding is missing or does not match the saved stage.
        // Explicit inspector bindings above always take priority.
        switch (roomType?.Trim().ToLowerInvariant())
        {
            case "boss": state = BgmState.Stage1Boss; return true;
            case "elite": state = BgmState.Stage1Elite; return true;
            case "common":
                state = BgmState.Stage1Common;
                return true;
            case "rest": state = BgmState.Stage1Rest; return true;
            case "shop": state = BgmState.Stage1Shop; return true;
            case "event":
            case "special": state = BgmState.Stage1Special; return true;
            case "start": state = BgmState.Stage1Start; return true;
        }
        if (hasBattleMap)
        {
            state = BgmState.Stage1Common;
            return true;
        }
        state = default;
        return false;
    }
}
