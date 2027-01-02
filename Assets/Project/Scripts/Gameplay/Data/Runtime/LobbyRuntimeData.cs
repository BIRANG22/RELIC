using System;
using System.Collections.Generic;

namespace Relic.Gameplay.Data
{
    public enum LobbyTutorialProgress
    {
        NotStarted = 0,
        WaitingForSetup = 1,
        FirstExpeditionAssigned = 2,
        Completed = 3
    }

    [Serializable]
    public sealed class LobbyRuntimeData : UnityEngine.ISerializationCallbackReceiver
    {
        public int BlueDustium = LobbyRuntimeStore.StartingBlueDustium;
        public LobbyTutorialProgress TutorialProgress = LobbyTutorialProgress.NotStarted;
        public int LobbySkillUpgradeCount;
        public bool IsExpeditionCraftingUnlocked;
        public bool IsResonanceUnlocked;
        public bool IsErosionUnlocked;
        public bool IsFirstExpeditionBossCleared;
        // Full homecoming dialogue after the run that unlocked crafting.
        public bool PendingCoreDebrief;
        // Single workbench line, used when that run ended in defeat.
        public bool PendingCraftingNotice;
        public bool PendingDemoEnding;
        public int UnlockSchemaVersion;

        public bool CompleteCoreDebrief()
        {
            if (!PendingCoreDebrief && !PendingCraftingNotice)
                return false;

            PendingCoreDebrief = false;
            PendingCraftingNotice = false;
            TutorialProgress = LobbyTutorialProgress.Completed;
            return true;
        }

        public void OnBeforeSerialize()
        {
            UnlockSchemaVersion = 1;
        }

        public void OnAfterDeserialize()
        {
            int removed = BagItemIds?.RemoveAll(IsRemovedCore) ?? 0;
            removed += PendingResearchResult?.ExplorationResult?.BagItemIds?.RemoveAll(IsRemovedCore) ?? 0;

            if (UnlockSchemaVersion >= 1)
                return;

            // Older saves unlocked crafting with the first boss, so that flag also meant the boss was cleared.
            UnlockSchemaVersion = 1;
            IsFirstExpeditionBossCleared |= IsExpeditionCraftingUnlocked;
            if (PendingCoreDebrief && removed > 0)
                PendingDemoEnding = true;
        }

        private static bool IsRemovedCore(string itemId) =>
            string.Equals(itemId?.Trim(), TrialUnlockProgress.RemovedAwakeningCoreItemId, StringComparison.OrdinalIgnoreCase);

        public List<string> OwnedRelicIds = new();
        public List<string> SkillInventoryIds = new();
        public List<string> BagItemIds = new();
        public List<string> StoredCompoundIds = new();
        public string[] EquippedConsumableIds = new string[4];
        public int ConsumableSchemaVersion;
        public List<string> SelectedErosionDifficultyIds = new();
        public List<LobbyCharacterLoadoutData> CharacterLoadouts = new();
        public List<LobbySkillUpgradeRecordData> CharacterSkillUpgrades = new();
        public int RelicOfferSeed;
        // 유물 상점 공용 리롤 횟수입니다. 리롤 가격은 이 값에 따라 증가합니다.
        public int RelicRefreshCount;
        // 이전 슬롯별 리롤 저장 데이터 호환용입니다. 현재 리롤 가격 계산에는 사용하지 않습니다.
        public List<int> RelicRefreshCounts = new() { 0, 0, 0 };
        public List<string> RelicOfferIds = new();
        public bool RelicShopPurchaseLocked;
        public int CultureTankCombinationSchemaVersion;
        public List<CultureTankResearchRuntimeData> CultureTankResearches = new();
        public string CompletedCultureTankCombinationId;
        public List<CultureTankBattleStartEffectRuntimeData> PendingCultureTankBattleStartEffects = new();
        public bool HasPendingResearchResult;
        public PendingResearchResultData PendingResearchResult;
    }

    [Serializable]
    public sealed class LobbyCharacterLoadoutData
    {
        public string CharacterId;
        public string[] EquippedRelicIds = new string[7];
        public string[] EquippedSkillIds = new string[4];
    }

    [Serializable]
    public sealed class LobbySkillUpgradeRecordData
    {
        public string CharacterId;
        public int SlotType;
        public int SlotIndex;
        public string SkillId;
    }
}
