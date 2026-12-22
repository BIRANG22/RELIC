using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    [Serializable]
    public sealed class BattleRunCharacterStatisticsData
    {
        public string CharacterId;
        public int DamageDealt;
        public int DamageTaken;
        public int BuffApplied;
        public int DeathCount;
        public int KillCount;
    }

    [Serializable]
    public sealed class ExplorationResultData
    {
        public int Remnant;
        public List<string> RelicIds = new();
        public List<string> NewSkillIds = new();
        public List<string> BagItemIds = new();
        public List<string> QuestRewardItemIds = new();
        public List<BattleRunCharacterStatisticsData> CharacterStatistics = new();
    }

    public readonly struct ExplorationNodeVisitSummary
    {
        public int NormalBattleCount { get; }
        public int EliteBattleCount { get; }
        public int EventCount { get; }

        private ExplorationNodeVisitSummary(
            int normalBattleCount,
            int eliteBattleCount,
            int eventCount)
        {
            NormalBattleCount = normalBattleCount;
            EliteBattleCount = eliteBattleCount;
            EventCount = eventCount;
        }

        public static ExplorationNodeVisitSummary Count(MapRuntimeData runtime)
        {
            if (runtime?.VisitedMapIds == null || runtime.GeneratedNodes == null)
                return default;

            HashSet<string> visitedNodeIds = new(StringComparer.Ordinal);
            for (int i = 0; i < runtime.VisitedMapIds.Count; i++)
            {
                string nodeId = runtime.VisitedMapIds[i]?.Trim();
                if (!string.IsNullOrWhiteSpace(nodeId))
                    visitedNodeIds.Add(nodeId);
            }

            int normalBattleCount = 0;
            int eliteBattleCount = 0;
            int eventCount = 0;

            for (int i = 0; i < runtime.GeneratedNodes.Count; i++)
            {
                GeneratedMapNodeData node = runtime.GeneratedNodes[i];
                if (node == null || !visitedNodeIds.Contains(node.NodeIndex.ToString()))
                    continue;

                switch (node.Type?.Trim())
                {
                    case "Common":
                    case "Battle":
                        normalBattleCount++;
                        break;
                    case "Elite":
                        eliteBattleCount++;
                        break;
                    case "Special":
                    case "Event":
                        eventCount++;
                        break;
                }
            }

            return new ExplorationNodeVisitSummary(
                normalBattleCount,
                eliteBattleCount,
                eventCount);
        }
    }

    [Serializable]
    public sealed class PendingResearchResultData
    {
        public ExplorationResultData ExplorationResult = new();
        public int RemnantBlue;
        public int RelicBlue;
        public int SkillBlue;
        public int TotalBlue;
        public bool IsApplied;
    }

    public static class BattleRunStatisticsService
    {
        public static void RecordDamageDealt(BattleRuntimeData runtime, string characterId, int value)
        {
            GetOrCreate(runtime, characterId).DamageDealt += Mathf.Max(0, value);
        }

        public static void RecordDamageTaken(BattleRuntimeData runtime, string characterId, int value)
        {
            GetOrCreate(runtime, characterId).DamageTaken += Mathf.Max(0, value);
        }

        public static void RecordBuffApplied(BattleRuntimeData runtime, string characterId, int value)
        {
            GetOrCreate(runtime, characterId).BuffApplied += Mathf.Max(0, value);
        }

        public static void RecordDeath(BattleRuntimeData runtime, string characterId)
        {
            GetOrCreate(runtime, characterId).DeathCount++;
        }

        public static void RecordKill(BattleRuntimeData runtime, string characterId)
        {
            GetOrCreate(runtime, characterId).KillCount++;
        }

        private static BattleRunCharacterStatisticsData GetOrCreate(
            BattleRuntimeData runtime,
            string characterId)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));
            if (string.IsNullOrWhiteSpace(characterId))
                throw new ArgumentException("CharacterId is required.", nameof(characterId));

            runtime.CharacterStatistics ??= new List<BattleRunCharacterStatisticsData>();
            string id = characterId.Trim();
            BattleRunCharacterStatisticsData stats = runtime.CharacterStatistics.Find(item =>
                item != null && string.Equals(item.CharacterId, id, StringComparison.Ordinal));

            if (stats != null)
                return stats;

            stats = new BattleRunCharacterStatisticsData { CharacterId = id };
            runtime.CharacterStatistics.Add(stats);
            return stats;
        }
    }

    public static class ExplorationResultBuilder
    {
        public static ExplorationResultData Build(BattleRuntimeData runtime)
        {
            ExplorationResultData result = new();
            if (runtime == null)
                return result;

            result.Remnant = Mathf.Max(0, runtime.Remnant);
            CopyUnique(runtime.OwnedRelicIds, result.RelicIds, null);

            HashSet<string> startingSkills = ToSet(runtime.StartingSkillInventoryIds);
            CopyUnique(runtime.SkillInventoryIds, result.NewSkillIds, startingSkills);
            CopyUnique(runtime.AcquiredSkillIds, result.NewSkillIds, startingSkills);
            CopyAll(runtime.BagItemIds, result.BagItemIds);
            CopyUnique(runtime.QuestRewardItemIds, result.QuestRewardItemIds, null);

            Dictionary<string, BattleRunCharacterStatisticsData> statisticsByCharacterId =
                new(StringComparer.Ordinal);
            SeedSnapshotStatistics(
                result.CharacterStatistics,
                statisticsByCharacterId,
                runtime.LobbyLoadoutSnapshots);
            MergeRuntimeStatistics(
                result.CharacterStatistics,
                statisticsByCharacterId,
                runtime.CharacterStatistics);

            return result;
        }

        private static HashSet<string> ToSet(List<string> source)
        {
            HashSet<string> result = new(StringComparer.Ordinal);
            if (source == null)
                return result;

            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(source[i]))
                    result.Add(source[i].Trim());
            }

            return result;
        }

        private static void CopyUnique(List<string> source, List<string> destination, HashSet<string> excluded)
        {
            if (source == null)
                return;

            HashSet<string> added = new(destination, StringComparer.Ordinal);
            for (int i = 0; i < source.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(source[i]))
                    continue;

                string id = source[i].Trim();
                if ((excluded == null || !excluded.Contains(id)) && added.Add(id))
                    destination.Add(id);
            }
        }

        private static void CopyAll(List<string> source, List<string> destination)
        {
            if (source == null || destination == null)
                return;

            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(source[i]))
                    destination.Add(source[i].Trim());
            }
        }

        private static void SeedSnapshotStatistics(
            List<BattleRunCharacterStatisticsData> destination,
            Dictionary<string, BattleRunCharacterStatisticsData> statisticsByCharacterId,
            List<BattleLobbyLoadoutSnapshotData> snapshots)
        {
            if (destination == null ||
                statisticsByCharacterId == null ||
                snapshots == null)
            {
                return;
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                string id = NormalizeCharacterId(snapshots[i]?.CharacterId);
                if (id == null || statisticsByCharacterId.ContainsKey(id))
                    continue;

                BattleRunCharacterStatisticsData statistics = new()
                {
                    CharacterId = id
                };
                statisticsByCharacterId.Add(id, statistics);
                destination.Add(statistics);
            }
        }

        private static void MergeRuntimeStatistics(
            List<BattleRunCharacterStatisticsData> destination,
            Dictionary<string, BattleRunCharacterStatisticsData> statisticsByCharacterId,
            List<BattleRunCharacterStatisticsData> sourceStatistics)
        {
            if (destination == null ||
                statisticsByCharacterId == null ||
                sourceStatistics == null)
            {
                return;
            }

            for (int i = 0; i < sourceStatistics.Count; i++)
            {
                BattleRunCharacterStatisticsData source = sourceStatistics[i];
                string id = NormalizeCharacterId(source?.CharacterId);
                if (id == null)
                    continue;

                if (!statisticsByCharacterId.TryGetValue(id, out BattleRunCharacterStatisticsData target))
                {
                    target = new BattleRunCharacterStatisticsData { CharacterId = id };
                    statisticsByCharacterId.Add(id, target);
                    destination.Add(target);
                }

                target.DamageDealt += Mathf.Max(0, source.DamageDealt);
                target.DamageTaken += Mathf.Max(0, source.DamageTaken);
                target.BuffApplied += Mathf.Max(0, source.BuffApplied);
                target.DeathCount += Mathf.Max(0, source.DeathCount);
                target.KillCount += Mathf.Max(0, source.KillCount);
            }
        }

        private static string NormalizeCharacterId(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return null;

            return characterId.Trim();
        }
    }

    public readonly struct BattleStageClearExperiencePreview
    {
        public string CharacterId { get; }
        public int ExperienceGained { get; }
        public int LevelBefore { get; }
        public int LevelAfter { get; }
        public int ExperienceAfter { get; }
        public int RequiredExperienceAfter { get; }

        public bool LeveledUp => LevelAfter > LevelBefore;
        public float ProgressAfter01 => RequiredExperienceAfter > 0
            ? Mathf.Clamp01(
                (float)(ExperienceAfter -
                    BattleStageClearExperienceService.GetCumulativeExperienceForLevel(LevelAfter)) /
                RequiredExperienceAfter)
            : 1f;

        public BattleStageClearExperiencePreview(
            string characterId,
            int experienceGained,
            int levelBefore,
            int levelAfter,
            int experienceAfter,
            int requiredExperienceAfter)
        {
            CharacterId = characterId;
            ExperienceGained = experienceGained;
            LevelBefore = levelBefore;
            LevelAfter = levelAfter;
            ExperienceAfter = experienceAfter;
            RequiredExperienceAfter = requiredExperienceAfter;
        }
    }

    public static class ErosionRewardBonus
    {
        public static int CurrencyPercent(int score) => Mathf.Max(0, score);
        public static int ExperiencePercent(int score) => Mathf.Max(0, score) * 2;

        public static int Apply(int amount, int percent)
        {
            long total = (long)Mathf.Max(0, amount) * (100L + percent) / 100L;
            return (int)Math.Min(total, int.MaxValue);
        }
    }

    public readonly struct BattleStageClearExperienceContext
    {
        public static BattleStageClearExperienceContext Empty => new(0, 0, 0, 0);

        public int NormalBattleClearCount { get; }
        public int EliteBattleClearCount { get; }
        public int BossBattleClearCount { get; }
        public int EventClearCount { get; }
        public int ErosionScore { get; }

        public BattleStageClearExperienceContext(
            int normalBattleClearCount,
            int eliteBattleClearCount,
            int bossBattleClearCount,
            int eventClearCount,
            int erosionScore = 0)
        {
            NormalBattleClearCount = Mathf.Max(0, normalBattleClearCount);
            EliteBattleClearCount = Mathf.Max(0, eliteBattleClearCount);
            BossBattleClearCount = Mathf.Max(0, bossBattleClearCount);
            EventClearCount = Mathf.Max(0, eventClearCount);
            ErosionScore = erosionScore;
        }
    }

    public static class BattleStageClearExperienceService
    {
        private const int EarlyExperiencePerLevel = 500;
        private const int StandardCostLevel = 10;
        public const int ExperiencePerLevel = 1000;
        private const int HigherCostLevel = 20;
        private const int HigherExperiencePerLevel = 1500;
        public const int NormalBattleSurvivorExperience = 90;
        public const int EliteBattleSurvivorExperience = 160;
        public const int BossBattleSurvivorExperience = 350;
        public const int NormalBattleIncapacitatedExperience = 45;
        public const int EliteBattleIncapacitatedExperience = 80;
        public const int BossBattleIncapacitatedExperience = 175;
        public const int EventRoomClearExperience = 100;
        public const int KillExperience = 12;
        public const int DamageDealtExperiencePerFive = 5;
        public const int DamageTakenExperiencePerFive = 2;
        public const int BuffAppliedExperiencePerFive = 3;

        private const int MinCharacterLevel = 1;
        private const int MaxCharacterLevel = 30;
        private const int StatExperienceUnit = 5;

        public static IReadOnlyDictionary<string, BattleStageClearExperiencePreview> Preview(
            CharacterRuntimeStore characterStore,
            IEnumerable<BattleRunCharacterStatisticsData> characterStatistics,
            BattleStageClearExperienceContext context,
            int? fixedExperiencePerCharacter = null)
        {
            return Build(characterStore, characterStatistics, context, false, fixedExperiencePerCharacter);
        }

        public static IReadOnlyDictionary<string, BattleStageClearExperiencePreview> Apply(
            CharacterRuntimeStore characterStore,
            IEnumerable<BattleRunCharacterStatisticsData> characterStatistics,
            BattleStageClearExperienceContext context,
            int? fixedExperiencePerCharacter = null)
        {
            return Build(characterStore, characterStatistics, context, true, fixedExperiencePerCharacter);
        }

        internal static int GetGrowthCost(CharacterRuntimeData character)
        {
            if (character == null || character.Level < MinCharacterLevel || character.Level >= MaxCharacterLevel)
                return 0;

            int remaining = GetCumulativeExperienceForLevel(character.Level + 1)
                - NormalizeStoredCumulativeExperience(character, character.Level);
            const int experiencePerDustium = 4;
            return remaining <= 0 ? 0 : (remaining + experiencePerDustium - 1) / experiencePerDustium;
        }

        public static int GetRequiredExperienceForNextLevel(int level)
        {
            if (level >= MaxCharacterLevel)
                return 0;

            if (level < StandardCostLevel) return EarlyExperiencePerLevel;
            return level >= HigherCostLevel ? HigherExperiencePerLevel : ExperiencePerLevel;
        }

        public static int GetCumulativeExperienceForLevel(int level)
        {
            int safeLevel = Math.Clamp(level, MinCharacterLevel, MaxCharacterLevel);
            int early = Math.Min(safeLevel, StandardCostLevel) - MinCharacterLevel;
            int standard = Math.Max(0, Math.Min(safeLevel, HigherCostLevel) - StandardCostLevel);
            int higher = Math.Max(0, safeLevel - HigherCostLevel);
            return early * EarlyExperiencePerLevel + standard * ExperiencePerLevel + higher * HigherExperiencePerLevel;
        }

        public static BattleStageClearExperienceContext BuildContext(
            MapRuntimeData runtime,
            GeneratedMapNodeData currentNode,
            bool defeat,
            int erosionScore = 0)
        {
            if (runtime?.GeneratedNodes == null)
                return new BattleStageClearExperienceContext(0, 0, 0, 0, erosionScore);

            HashSet<string> clearedNodeKeys = new(StringComparer.Ordinal);
            if (runtime.ClearedMapIds != null)
            {
                for (int i = 0; i < runtime.ClearedMapIds.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(runtime.ClearedMapIds[i]))
                        clearedNodeKeys.Add(runtime.ClearedMapIds[i].Trim());
                }
            }

            if (!defeat && currentNode != null)
                clearedNodeKeys.Add(currentNode.NodeIndex.ToString());

            int normalBattleClearCount = 0;
            int eliteBattleClearCount = 0;
            int bossBattleClearCount = 0;
            int eventClearCount = 0;

            for (int i = 0; i < runtime.GeneratedNodes.Count; i++)
            {
                GeneratedMapNodeData node = runtime.GeneratedNodes[i];
                if (node == null || !clearedNodeKeys.Contains(node.NodeIndex.ToString()))
                    continue;

                switch (NormalizeNodeType(node.Type))
                {
                    case "Common":
                    case "Battle":
                        normalBattleClearCount++;
                        break;
                    case "Elite":
                        eliteBattleClearCount++;
                        break;
                    case "Boss":
                        bossBattleClearCount++;
                        break;
                    case "Special":
                    case "Event":
                        eventClearCount++;
                        break;
                }
            }

            return new BattleStageClearExperienceContext(
                normalBattleClearCount,
                eliteBattleClearCount,
                bossBattleClearCount,
                eventClearCount,
                erosionScore);
        }

        public static int CalculateRewardExperience(
            BattleRunCharacterStatisticsData statistics,
            BattleStageClearExperienceContext context)
        {
            if (statistics == null)
                return 0;

            bool incapacitated = Mathf.Max(0, statistics.DeathCount) > 0;
            int reward = 0;

            reward += context.NormalBattleClearCount *
                (incapacitated ? NormalBattleIncapacitatedExperience : NormalBattleSurvivorExperience);
            reward += context.EliteBattleClearCount *
                (incapacitated ? EliteBattleIncapacitatedExperience : EliteBattleSurvivorExperience);
            reward += context.BossBattleClearCount *
                (incapacitated ? BossBattleIncapacitatedExperience : BossBattleSurvivorExperience);
            reward += context.EventClearCount * EventRoomClearExperience;
            reward += Mathf.Max(0, statistics.KillCount) * KillExperience;
            reward += GetStatExperience(statistics.DamageDealt, DamageDealtExperiencePerFive);
            reward += GetStatExperience(statistics.DamageTaken, DamageTakenExperiencePerFive);
            reward += GetStatExperience(statistics.BuffApplied, BuffAppliedExperiencePerFive);

            return ErosionRewardBonus.Apply(reward, ErosionRewardBonus.ExperiencePercent(context.ErosionScore));
        }

        private static Dictionary<string, BattleStageClearExperiencePreview> Build(
            CharacterRuntimeStore characterStore,
            IEnumerable<BattleRunCharacterStatisticsData> characterStatistics,
            BattleStageClearExperienceContext context,
            bool apply,
            int? fixedExperiencePerCharacter)
        {
            Dictionary<string, BattleStageClearExperiencePreview> result =
                new(StringComparer.Ordinal);

            if (characterStatistics == null)
                return result;

            foreach (BattleRunCharacterStatisticsData statistics in characterStatistics)
            {
                string characterId = NormalizeCharacterId(statistics?.CharacterId);
                if (characterId == null || result.ContainsKey(characterId))
                    continue;

                CharacterRuntimeData character = ResolveCharacter(characterStore, characterId);
                // Tutorial first-completion EXP is a bonus, not a replacement for
                // each character's expedition and combat performance EXP.
                int rewardExperience = CalculateRewardExperience(statistics, context);
                if (fixedExperiencePerCharacter.HasValue)
                    rewardExperience += Mathf.Max(0, fixedExperiencePerCharacter.Value);
                BattleStageClearExperiencePreview preview =
                    Calculate(characterId, character, rewardExperience);

                result.Add(characterId, preview);

                if (!apply || character == null)
                    continue;

                character.Level = preview.LevelAfter;
                character.Exp = preview.ExperienceAfter;
                characterStore.AddOrUpdate(character);
            }

            return result;
        }

        private static int GetStatExperience(int value, int rewardPerFive)
        {
            return (Mathf.Max(0, value) / StatExperienceUnit) * Mathf.Max(0, rewardPerFive);
        }

        private static CharacterRuntimeData ResolveCharacter(
            CharacterRuntimeStore characterStore,
            string characterId)
        {
            if (characterStore == null || characterId == null)
                return null;

            return characterStore.TryGet(characterId, out CharacterRuntimeData character)
                ? character
                : null;
        }

        private static BattleStageClearExperiencePreview Calculate(
            string characterId,
            CharacterRuntimeData character,
            int rewardExperience)
        {
            int storedLevel = Mathf.Clamp(
                character?.Level ?? MinCharacterLevel,
                MinCharacterLevel,
                MaxCharacterLevel);
            int experienceBefore = NormalizeStoredCumulativeExperience(character, storedLevel);
            int levelBefore = Mathf.Max(
                storedLevel,
                CalculateLevelFromCumulativeExperience(experienceBefore));
            int gained = levelBefore >= MaxCharacterLevel
                ? 0
                : Mathf.Max(0, rewardExperience);
            int experienceAfter = levelBefore >= MaxCharacterLevel
                ? GetCumulativeExperienceForLevel(MaxCharacterLevel)
                : Mathf.Max(0, experienceBefore + gained);
            int levelAfter = CalculateLevelFromCumulativeExperience(experienceAfter);

            if (levelAfter >= MaxCharacterLevel)
                experienceAfter = GetCumulativeExperienceForLevel(MaxCharacterLevel);

            return new BattleStageClearExperiencePreview(
                characterId,
                gained,
                levelBefore,
                levelAfter,
                experienceAfter,
                GetRequiredExperienceForNextLevel(levelAfter));
        }

        internal static void MigrateLegacyExperience(CharacterRuntimeData character, int version)
        {
            if (character == null || (version != 1 && version != 2)) return;

            int level = Math.Clamp(character.Level, MinCharacterLevel, MaxCharacterLevel);
            int start = GetCumulativeExperienceForLevel(level);
            if (level == MaxCharacterLevel)
            {
                character.Exp = start;
                return;
            }

            // V1 used 1000 throughout. V2 raised the cost from level 20.
            int oldStart = (level - MinCharacterLevel) * 1000;
            if (version == 2) oldStart += Math.Max(0, level - 20) * 500;
            int oldCost = version == 2 && level >= 20 ? 1500 : 1000;
            int progress = character.Exp >= oldStart ? character.Exp - oldStart : character.Exp;
            progress = Math.Clamp(progress, 0, oldCost - 1);
            character.Exp = start + progress * GetRequiredExperienceForNextLevel(level) / oldCost;
        }

        internal static int NormalizeStoredCumulativeExperience(
            CharacterRuntimeData character,
            int currentLevel)
        {
            int levelStartExperience = GetCumulativeExperienceForLevel(currentLevel);
            int storedExperience = Math.Max(0, character?.Exp ?? levelStartExperience);
            if (currentLevel > MinCharacterLevel && storedExperience < levelStartExperience)
                return levelStartExperience + storedExperience;

            return storedExperience;
        }

        internal static int CalculateLevelFromCumulativeExperience(int cumulativeExperience)
        {
            int experience = Math.Max(0, cumulativeExperience);
            int standardStart = GetCumulativeExperienceForLevel(StandardCostLevel);
            if (experience < standardStart)
                return MinCharacterLevel + experience / EarlyExperiencePerLevel;

            int higherStart = GetCumulativeExperienceForLevel(HigherCostLevel);
            if (experience < higherStart)
                return StandardCostLevel + (experience - standardStart) / ExperiencePerLevel;

            return Math.Min(MaxCharacterLevel, HigherCostLevel + (experience - higherStart) / HigherExperiencePerLevel);
        }

        private static string NormalizeCharacterId(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return null;

            return characterId.Trim();
        }

        private static string NormalizeNodeType(string nodeType)
        {
            if (string.IsNullOrWhiteSpace(nodeType))
                return string.Empty;

            return nodeType.Trim();
        }
    }

    public static class PendingResearchSettlementService
    {
        public static bool HasPending(LobbyRuntimeData lobby)
        {
            return lobby != null &&
                   lobby.HasPendingResearchResult &&
                   lobby.PendingResearchResult != null;
        }

        public static PendingResearchSettlementResult ApplyOnceWithResult(
            LobbyRuntimeData lobby)
        {
            int blueBefore = Mathf.Max(0, lobby?.BlueDustium ?? 0);
            if (!HasPending(lobby))
                return PendingResearchSettlementResult.NotApplied(blueBefore);

            PendingResearchResultData pending = lobby.PendingResearchResult;
            if (pending.IsApplied)
                return PendingResearchSettlementResult.NotApplied(blueBefore);

            int convertedRedDustium = Mathf.Max(
                0,
                pending.ExplorationResult?.Remnant ?? 0);
            lobby.BlueDustium = blueBefore + convertedRedDustium;
            lobby.BagItemIds ??= new List<string>();
            CopyAll(pending.ExplorationResult?.BagItemIds, lobby.BagItemIds);
            pending.IsApplied = true;
            return new PendingResearchSettlementResult(
                true,
                blueBefore,
                lobby.BlueDustium,
                convertedRedDustium);
        }

        public static bool ApplyOnce(LobbyRuntimeData lobby)
        {
            return ApplyOnceWithResult(lobby).Applied;
        }

        public static void Clear(LobbyRuntimeData lobby)
        {
            if (lobby == null)
                return;

            lobby.HasPendingResearchResult = false;
            lobby.PendingResearchResult = null;
        }

        private static void CopyAll(List<string> source, List<string> destination)
        {
            if (source == null || destination == null)
                return;

            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(source[i]))
                    destination.Add(source[i].Trim());
            }
        }
    }

    public readonly struct PendingResearchSettlementResult
    {
        public bool Applied { get; }
        public int BlueBefore { get; }
        public int BlueAfter { get; }
        public int ConvertedRedDustium { get; }

        public PendingResearchSettlementResult(
            bool applied,
            int blueBefore,
            int blueAfter,
            int convertedRedDustium)
        {
            Applied = applied;
            BlueBefore = Mathf.Max(0, blueBefore);
            BlueAfter = Mathf.Max(0, blueAfter);
            ConvertedRedDustium = Mathf.Max(0, convertedRedDustium);
        }

        public static PendingResearchSettlementResult NotApplied(int blueDustium)
        {
            int value = Mathf.Max(0, blueDustium);
            return new PendingResearchSettlementResult(false, value, value, 0);
        }
    }
}
