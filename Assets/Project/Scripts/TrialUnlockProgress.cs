using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

/// <summary>
/// �÷� �ر� ���൵�� �����ϰ� �ر� ���θ� �����մϴ�.
/// </summary>
public static class TrialUnlockProgress
{
    private const string Stage3ClearKey = "TrialUnlock.Stage3ClearCount";
    private const string NocturnKillKey = "TrialUnlock.NocturnKillCount";
    private const string TwoTrialStage3ClearKey = "TrialUnlock.TwoTrialStage3ClearCount";

    private const string FirstAreaStageId = "Stage1";
    internal const string AwakeningCoreItemId = "Item_101";
    internal const string ResearchRecordItemId = "Item_102";

    internal static bool IsResearchRecordBoss(MapRuntimeData runtime)
    {
        if (runtime?.ExpeditionRoute == null || runtime.ExpeditionRoute.FirstRecovery)
            return false;
        var node = MapRuntimeProgressUtility.FindCurrentNode(runtime);
        return node?.StageId == "Stage2" && node.Type == "Boss";
    }
    private const string LegacyAwakeningCoreQuestRewardId = "Item_013";
    private const int RequiredNocturnKills = 3;

    internal static string ResolveQuestRewardItemId(string itemId)
    {
        return string.Equals(itemId, LegacyAwakeningCoreQuestRewardId, StringComparison.OrdinalIgnoreCase)
            ? AwakeningCoreItemId
            : itemId;
    }

    private static readonly string[] UnlockRequirementKeys =
    {
        "lobby.trial.unlock.stage3_clear",
        "lobby.trial.unlock.nocturne_kill",
        "lobby.trial.unlock.two_trials_clear",
    };

    private static readonly string[] UnlockRequirementFallbacks =
    {
        "�ر� : 3���� 1ȸ Ŭ����",
        "�ر� : ���� 3ȸ óġ",
        "�ر� : 2���� �÷��� ���� �� Ŭ����",
    };

    public static event Action ProgressChanged;

    public static int Stage3ClearCount => CloudPreferences.Profile.GetInt(Stage3ClearKey, 0);
    public static bool HasFirstStageAwakeningCore => Stage3ClearCount > 0;
    public static int NocturnKillCount => CloudPreferences.Profile.GetInt(NocturnKillKey, 0);
    public static int TwoTrialStage3ClearCount => CloudPreferences.Profile.GetInt(TwoTrialStage3ClearKey, 0);

    public static bool IsUnlocked(int trialIndex)
    {
        switch (trialIndex)
        {
            case 0:
                return Stage3ClearCount >= 1;

            case 1:
                return NocturnKillCount >= RequiredNocturnKills;

            case 2:
                return TwoTrialStage3ClearCount >= 1;

            default:
                return false;
        }
    }

    public static string GetUnlockRequirementText(int trialIndex)
    {
        string fallback = GetUnlockRequirementFallbackText(trialIndex);
        string key = GetUnlockRequirementKey(trialIndex);
        return string.IsNullOrWhiteSpace(key)
            ? fallback
            : GameLocalization.Get(key, fallback);
    }

    public static string GetUnlockRequirementKey(int trialIndex)
    {
        return IsValidTrialIndex(trialIndex)
            ? UnlockRequirementKeys[trialIndex]
            : string.Empty;
    }

    public static string GetUnlockRequirementFallbackText(int trialIndex)
    {
        return IsValidTrialIndex(trialIndex)
            ? UnlockRequirementFallbacks[trialIndex]
            : string.Empty;
    }

    private static bool IsValidTrialIndex(int trialIndex)
    {
        return trialIndex >= 0 && trialIndex < UnlockRequirementKeys.Length;
    }

    /// <summary>
    /// ���� �¸� �� óġ�� ���� ���� �����մϴ�.
    /// </summary>
    public static void RecordDefeatedMonsters(IReadOnlyList<MonsterRuntimeData> monsters)
    {
        if (monsters == null || monsters.Count == 0)
            return;

        int addedNocturnKills = 0;

        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterRuntimeData monster = monsters[i];
            if (IsNocturn(monster))
                addedNocturnKills++;
        }

        if (addedNocturnKills <= 0)
            return;

        CloudPreferences.Profile.SetInt(NocturnKillKey, NocturnKillCount + addedNocturnKills);
        SaveAndNotify();
    }

    /// <summary>
    /// ���� ��带 Ŭ�������� �� ���� �� ���� �÷� ���� ���� ���൵�� ����մϴ�.
    /// </summary>
    public static void RecordBossClear(MapRuntimeData runtime, int selectedTrialMask)
    {
        bool isFirstAreaBoss = runtime?.ExpeditionRoute != null
            ? MapRuntimeProgressUtility.FindCurrentNode(runtime)?.LayerIndex == runtime.ExpeditionRoute.FirstBossLayer
            : IsFirstArea(runtime);
        bool researchBoss = IsResearchRecordBoss(runtime);
        if (!isFirstAreaBoss && !researchBoss)
            return;

        // ù Ŭ���� ������ ����/�κ� ������ �ƴ� Ž�� ���� ��Ͽ� �����մϴ�.
        bool recoverQuestItem = runtime.ExpeditionRoute != null
            ? MapRuntimeProgressUtility.IsPendingExpeditionRecovery(runtime)
            : Stage3ClearCount == 0;
        if (researchBoss)
            recoverQuestItem = DataManager.Instance?.LobbyRuntimeStore?.Get()?.BagItemIds?.Contains(ResearchRecordItemId) == false;
        if (recoverQuestItem)
        {
            BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
            string itemId = researchBoss ? ResearchRecordItemId : runtime.ExpeditionRoute?.RecoveryItemId ?? AwakeningCoreItemId;
            if (battle != null && !string.IsNullOrWhiteSpace(itemId))
            {
                battle.QuestRewardItemIds ??= new List<string>();
                if (!battle.QuestRewardItemIds.Contains(itemId))
                    battle.QuestRewardItemIds.Add(itemId);
                DataManager.Instance.BattleRuntimeStore.Set(battle);
            }
        }
        if (researchBoss) return;
        CloudPreferences.Profile.SetInt(Stage3ClearKey, Stage3ClearCount + 1);

        if (CountSelectedTrials(selectedTrialMask) >= 2)
        {
            CloudPreferences.Profile.SetInt(
                TwoTrialStage3ClearKey,
                TwoTrialStage3ClearCount + 1);
        }

        SaveAndNotify();
    }

    public static int CountSelectedTrials(int mask)
    {
        int count = 0;
        int validMask = mask & ((1 << TrialSelectionState.TrialCount) - 1);

        while (validMask != 0)
        {
            count += validMask & 1;
            validMask >>= 1;
        }

        return count;
    }

    private static bool IsFirstArea(MapRuntimeData runtime)
    {
        if (runtime == null)
            return false;

        return string.Equals(
            runtime.CurrentStage,
            FirstAreaStageId,
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNocturn(MonsterRuntimeData monster)
    {
        if (monster == null)
            return false;

        return ContainsNocturn(monster.MonsterId) ||
               ContainsNocturn(monster.Name) ||
               ContainsNocturn(monster.DisplayName);
    }

    private static bool ContainsNocturn(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return value.IndexOf("Nocturn", StringComparison.OrdinalIgnoreCase) >= 0 ||
               value.IndexOf("����", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// ��� �÷� �ر� ���൵�� �ʱ�ȭ�մϴ�.
    /// </summary>
    public static void ResetProgress()
    {
        CloudPreferences.Profile.DeleteKey(Stage3ClearKey);
        CloudPreferences.Profile.DeleteKey(NocturnKillKey);
        CloudPreferences.Profile.DeleteKey(TwoTrialStage3ClearKey);
        CloudPreferences.Profile.Save();

        ProgressChanged?.Invoke();
    }

    private static void SaveAndNotify()
    {
        CloudPreferences.Profile.Save();
        ProgressChanged?.Invoke();
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Dustium/Trial Unlock/Reset Progress")]
    private static void ResetProgressFromEditor()
    {
        ResetProgress();
        Debug.Log("[TrialUnlockProgress] �÷� �ر� ���൵�� �ʱ�ȭ�߽��ϴ�.");
    }
#endif
}
