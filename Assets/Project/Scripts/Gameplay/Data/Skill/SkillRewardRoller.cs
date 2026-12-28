using System;
using System.Collections.Generic;
using Relic.Gameplay.Battle;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    public interface ISkillRewardRandom
    {
        float Value();
        int Range(int minInclusive, int maxExclusive);
    }

    public sealed class UnitySkillRewardRandom : ISkillRewardRandom
    {
        public float Value()
        {
            return Relic.Gameplay.Battle.BattleRandom.Value();
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            return Relic.Gameplay.Battle.BattleRandom.Range(minInclusive, maxExclusive);
        }
    }

    public sealed class BattleSkillRewardRandom : ISkillRewardRandom
    {
        private readonly BattleRandomState state;

        public BattleSkillRewardRandom(BattleRandomState state = null) => this.state = state;

        public float Value() => state?.Value() ?? BattleRandom.Value();

        public int Range(int minInclusive, int maxExclusive) =>
            state?.Range(minInclusive, maxExclusive) ?? BattleRandom.Range(minInclusive, maxExclusive);
    }

    public static class SkillRewardRoller
    {
        internal static bool PrepareBattleSkillReward(BattleRewardData rewardData)
        {
            if (rewardData == null || rewardData.Type != BattleRewardType.Skill ||
                string.IsNullOrWhiteSpace(rewardData.RewardId) ||
                string.IsNullOrWhiteSpace(rewardData.SourceKey) ||
                !rewardData.SourceKey.StartsWith("Skill|", StringComparison.OrdinalIgnoreCase) ||
                rewardData.SourceKey.IndexOf("|BattleOffers=", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            DataManager dm = DataManager.Instance;
            if (dm?.SkillDatabase == null || dm.PartyRuntimeStore == null ||
                !dm.SkillDatabase.TryGet(rewardData.RewardId, out SkillMasterData skill) || skill == null)
                return false;

            List<SkillMasterData> offers = RollPartyOffers(dm, skill, rewardData, out string owner);
            if (offers.Count == 0 || string.IsNullOrWhiteSpace(owner))
                return false;

            rewardData.SourceKey += "|BattleOwner=" + owner + "|BattleOffers=" +
                string.Join(",", offers.ConvertAll(offer => offer.SkillId));
            return true;
        }

        public static void PrepareEventOffers(BattleRewardData reward, MapRuntimeData map)
        {
            if (reward?.Type == BattleRewardType.Skill)
                PrepareRoomOffers(reward, map?.GetEventRandom()?.Rewards);
        }

        public static void PrepareRoomOffers(BattleRewardData reward, BattleRandomState random)
        {
            if (random == null || reward?.Type != BattleRewardType.Skill ||
                string.IsNullOrEmpty(reward.SourceKey) || reward.SourceKey.Contains("|EventOffers="))
                return;

            DataManager dm = DataManager.Instance;
            if (dm?.SkillDatabase == null || dm.PartyRuntimeStore == null ||
                !dm.SkillDatabase.TryGet(reward.RewardId, out SkillMasterData skill) || skill == null)
                return;

            var offers = RollPartyOffers(dm, skill, reward, out string owner, random);
            reward.SourceKey += "|BattleOwner=" + owner + "|EventOffers=" +
                string.Join(",", offers.ConvertAll(offer => offer.SkillId)) + "|";
        }

        internal static List<SkillMasterData> RollPartyOffers(DataManager dm, SkillMasterData rewardSkill,
            BattleRewardData rewardData, out string battleOfferCharacterId, BattleRandomState random = null)
        {
            var offers = new List<SkillMasterData>();
            battleOfferCharacterId = null;
            HashSet<string> party = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < 3; i++)
            {
                string id = dm.PartyRuntimeStore.GetCharacterId(i)?.Trim();
                if (!string.IsNullOrWhiteSpace(id) && dm.CharacterRuntimeStore != null &&
                    dm.CharacterRuntimeStore.TryGet(id, out CharacterRuntimeData character) && character != null)
                    party.Add(id);
            }
            if (party.Count == 0) return offers;

            // Favor party members with fewer equipped core memories.
            // Slot 0 is the default skill and does not count as an acquired memory.
            // The selected character will own all three offered memories.
            List<string> eligibleOwners = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                string id = dm.PartyRuntimeStore.GetCharacterId(i)?.Trim();
                if (!string.IsNullOrWhiteSpace(id) && party.Contains(id) && !eligibleOwners.Contains(id))
                    eligibleOwners.Add(id);
            }
            if (eligibleOwners.Count == 0) return offers;

            // Battle drops draw from the character's full memory catalogue.  Inventory
            // history must not accidentally narrow the pool to a single rarity.
            // Exclude already owned memories (equipped, acquired, or in inventory).
            string source = rewardData?.SourceKey ?? string.Empty;
            bool isBattleDrop = source.StartsWith("Skill|", StringComparison.OrdinalIgnoreCase);
            HashSet<string> acquired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            BattleRuntimeData runtime = dm.BattleRuntimeStore?.GetOrCreate();
            if (runtime?.AcquiredSkillIds != null)
                foreach (string id in runtime.AcquiredSkillIds) BlockSkillAndVariant(acquired, id);
            if (runtime?.SkillInventoryIds != null)
                foreach (string id in runtime.SkillInventoryIds) BlockSkillAndVariant(acquired, id);
            if (dm.CharacterRuntimeStore != null)
                foreach (CharacterRuntimeData character in dm.CharacterRuntimeStore.GetAll().Values)
                {
                    if (character == null) continue;
                    if (character.EquippedSkillIds != null)
                        foreach (string id in character.EquippedSkillIds)
                            BlockSkillAndVariant(acquired, id);
                }

            // Battle drops roll from all available rarities; the map percentages are
            // per-memory selection weights rather than a preselected rarity restriction.
            bool allRarities = isBattleDrop || source.Contains("|AnyRarity|") || source.Contains("|Attack|") ||
                source.Contains("|Buff|") || source.Contains("|Debuff|");
            bool commonRare = source.Contains("|CommonToRare|");
            SkillType? typeFilter = source.Contains("|Attack|") ? SkillType.Attack :
                source.Contains("|Buff|") ? SkillType.Buff :
                source.Contains("|Debuff|") ? SkillType.Debuff : (SkillType?)null;

            // Build a separate pool per character before making the weighted roll.
            // This avoids selecting a character who cannot receive any memory.
            Dictionary<string, List<SkillMasterData>> pools = new Dictionary<string, List<SkillMasterData>>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in eligibleOwners)
                pools[id] = new List<SkillMasterData>();
            foreach (SkillMasterData skill in dm.SkillDatabase.GetAll())
            {
                if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId) || skill.Category != Category.Core ||
                    !SkillRarityUtility.IsCoreDropRarity(skill.Rarity) ||
                    !SkillRarityUtility.IsBaseSkillVariant(skill.SkillId) ||
                    acquired.Contains(skill.SkillId.Trim())) continue;
                if (typeFilter.HasValue && skill.SkillType != typeFilter.Value) continue;
                if (commonRare)
                {
                    if (skill.Rarity != SkillRarity.Common && skill.Rarity != SkillRarity.Rare) continue;
                }
                else if (!allRarities && skill.Rarity != rewardSkill.Rarity) continue;

                foreach (string id in eligibleOwners)
                    if (SkillOwnershipPolicy.CanEquip(skill, id))
                        pools[id].Add(skill);
            }

            // Prefer characters with at least three obtainable memories when possible.
            // A battle drop considers all eligible rarities while excluding memories
            // already owned by the party.
            bool hasFullOfferPool = eligibleOwners.Exists(id => pools[id].Count >= 3);
            float totalWeight = 0f;
            foreach (string id in eligibleOwners)
            {
                if (pools[id].Count == 0 || (hasFullOfferPool && pools[id].Count < 3)) continue;
                CharacterRuntimeData character;
                if (!dm.CharacterRuntimeStore.TryGet(id, out character) || character == null) continue;
                int equippedMemoryCount = 0;
                if (character.EquippedSkillIds != null)
                    for (int slot = 1; slot < character.EquippedSkillIds.Length; slot++)
                        if (!string.IsNullOrWhiteSpace(character.EquippedSkillIds[slot])) equippedMemoryCount++;
                // 0 / 1 / 2 / 3 equipped memories => weights 1 / 0.5 / 0.333 / 0.25.
                totalWeight += 1f / (1f + equippedMemoryCount);
            }
            if (totalWeight <= 0f) return offers;
            float roll = (random?.Value() ?? BattleRandom.Value()) * totalWeight;
            foreach (string id in eligibleOwners)
            {
                if (pools[id].Count == 0 || (hasFullOfferPool && pools[id].Count < 3)) continue;
                CharacterRuntimeData character;
                if (!dm.CharacterRuntimeStore.TryGet(id, out character) || character == null) continue;
                int count = 0;
                if (character.EquippedSkillIds != null)
                    for (int slot = 1; slot < character.EquippedSkillIds.Length; slot++)
                        if (!string.IsNullOrWhiteSpace(character.EquippedSkillIds[slot])) count++;
                roll -= 1f / (1f + count);
                battleOfferCharacterId = id;
                if (roll <= 0f) break;
            }
            if (string.IsNullOrWhiteSpace(battleOfferCharacterId)) return offers;
            List<SkillMasterData> candidates = pools[battleOfferCharacterId];
            if (isBattleDrop && candidates.Count < 3)
                Debug.LogWarning($"[SkillRewardRoller] Only {candidates.Count} eligible core memories found for {battleOfferCharacterId}; cannot show three unique cards without enough candidates.");
            BattleMapData dropSettings = null;
            if (isBattleDrop && dm.BattleMapDatabase != null)
            {
                string[] sourceParts = source.Split('|');
                if (sourceParts.Length > 1 && !string.IsNullOrWhiteSpace(sourceParts[1]))
                    dropSettings = dm.BattleMapDatabase.GetDropSettings(sourceParts[1]);
            }
            if (isBattleDrop && dropSettings != null)
            {
                offers.AddRange(SkillRewardRoller.RollOffersWithoutReplacement(
                    dropSettings,
                    candidates,
                    3,
                    new BattleSkillRewardRandom()));
            }
            else
            {
                while (offers.Count < 3 && candidates.Count > 0)
                {
                    int index = random?.Range(0, candidates.Count) ?? BattleRandom.Range(0, candidates.Count);
                    offers.Add(candidates[index]);
                    candidates.RemoveAt(index);
                }
            }
            return offers;
        }

        private static void BlockSkillAndVariant(HashSet<string> blocked, string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return;
            string id = skillId.Trim();
            blocked.Add(id);
            if (SkillRarityUtility.TryGetPairedVariantId(id, out string paired)) blocked.Add(paired);
        }

        public static List<SkillMasterData> RollOffersWithoutReplacement(
            BattleMapData mapData,
            IReadOnlyList<SkillMasterData> candidates,
            int count,
            ISkillRewardRandom random)
        {
            List<SkillMasterData> remaining = candidates != null
                ? new List<SkillMasterData>(candidates)
                : new List<SkillMasterData>();
            List<SkillMasterData> offers = new();

            if (mapData == null || random == null || count <= 0)
                return offers;

            // Each card is rolled independently against the map rarity weights.
            // Once an exact memory is offered it is removed, but other rarities
            // remain eligible for the next card. Never lock all cards to one rarity.
            while (offers.Count < count && remaining.Count > 0)
            {
                float totalRarityWeight = 0f;
                foreach (SkillRarity rarity in CoreDropRarities)
                {
                    if (HasCandidateOfRarity(remaining, rarity))
                        totalRarityWeight += GetRarityWeight(mapData, rarity);
                }

                // A map can set a rarity weight to zero. If every remaining
                // candidate has zero weight, still fill the requested cards
                // rather than returning an incomplete reward selection.
                int selectedIndex;
                if (totalRarityWeight <= 0f)
                {
                    selectedIndex = random.Range(0, remaining.Count);
                }
                else
                {
                    float rarityRoll = random.Value() * totalRarityWeight;
                    SkillRarity selectedRarity = SkillRarity.Common;
                    bool chosen = false;
                    foreach (SkillRarity rarity in CoreDropRarities)
                    {
                        if (!HasCandidateOfRarity(remaining, rarity))
                            continue;

                        float weight = GetRarityWeight(mapData, rarity);
                        if (weight <= 0f)
                            continue;

                        selectedRarity = rarity;
                        rarityRoll -= weight;
                        if (rarityRoll <= 0f)
                        {
                            chosen = true;
                            break;
                        }
                    }
                    // In floating point edge cases, choose the last positive
                    // rarity encountered rather than implicitly selecting Common.
                    if (!chosen && !HasCandidateOfRarity(remaining, selectedRarity))
                    {
                        selectedIndex = random.Range(0, remaining.Count);
                    }
                    else
                    {
                        List<int> matchingIndices = new();
                        for (int i = 0; i < remaining.Count; i++)
                        {
                            if (remaining[i] != null && remaining[i].Rarity == selectedRarity)
                                matchingIndices.Add(i);
                        }
                        selectedIndex = matchingIndices.Count > 0
                            ? matchingIndices[random.Range(0, matchingIndices.Count)]
                            : random.Range(0, remaining.Count);
                    }
                }

                offers.Add(remaining[selectedIndex]);
                remaining.RemoveAt(selectedIndex);
            }

            return offers;
        }

        private static readonly SkillRarity[] CoreDropRarities =
        {
            SkillRarity.Common,
            SkillRarity.Rare,
            SkillRarity.Epic,
            SkillRarity.Unique
        };

        private static bool HasCandidateOfRarity(
            IReadOnlyList<SkillMasterData> candidates,
            SkillRarity rarity)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] != null && candidates[i].Rarity == rarity)
                    return true;
            }

            return false;
        }

        public static bool TryRoll(
            BattleMapData mapData,
            IReadOnlyList<SkillMasterData> allSkills,
            IEnumerable<string> partyCharacterIds,
            ISkillRewardRandom random,
            out SkillMasterData reward)
        {
            reward = null;

            if (mapData == null || allSkills == null || random == null)
                return false;

            if (!IsChanceSuccess(mapData.MemoryDropChance, random))
                return false;

            // Draw from individual obtainable memories, rather than rolling a rarity first.
            // This also avoids losing a successful memory drop when a rolled rarity
            // has no remaining eligible skills.
            List<SkillMasterData> candidates = new();
            List<float> weights = new();
            float totalWeight = 0f;

            for (int i = 0; i < allSkills.Count; i++)
            {
                SkillMasterData skill = allSkills[i];
                if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId) ||
                    skill.Category != Category.Core ||
                    !SkillRarityUtility.IsCoreDropRarity(skill.Rarity) ||
                    !SkillOwnershipPolicy.CanRewardToParty(skill, partyCharacterIds))
                    continue;

                float weight = GetRarityWeight(mapData, skill.Rarity);
                if (weight <= 0f)
                    continue;

                candidates.Add(skill);
                weights.Add(weight);
                totalWeight += weight;
            }

            if (totalWeight <= 0f)
                return false;

            float roll = random.Value() * totalWeight;
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f)
                {
                    reward = candidates[i];
                    return true;
                }
            }

            reward = candidates[candidates.Count - 1];
            return true;
        }

        private static bool IsChanceSuccess(float chance, ISkillRewardRandom random)
        {
            chance = NormalizeChance(chance);

            if (chance <= 0f)
                return false;

            return random.Value() <= chance;
        }

        private static float GetRarityWeight(BattleMapData mapData, SkillRarity rarity)
        {
            switch (rarity)
            {
                case SkillRarity.Common: return Mathf.Max(0f, mapData.MemoryCommonChance);
                case SkillRarity.Rare: return Mathf.Max(0f, mapData.MemoryRareChance);
                case SkillRarity.Epic: return Mathf.Max(0f, mapData.MemoryEpicChance);
                case SkillRarity.Unique: return Mathf.Max(0f, mapData.MemoryUniqueChance);
                default: return 0f;
            }
        }

        public static List<SkillMasterData> GetCandidates(
            IReadOnlyList<SkillMasterData> allSkills,
            SkillRarity rarity,
            IEnumerable<string> partyCharacterIds)
        {
            List<SkillMasterData> candidates = new();

            if (allSkills == null || !SkillRarityUtility.IsCoreDropRarity(rarity))
                return candidates;

            for (int i = 0; i < allSkills.Count; i++)
            {
                SkillMasterData skill = allSkills[i];

                if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId))
                    continue;

                if (skill.Category != Category.Core || skill.Rarity != rarity)
                    continue;

                if (!SkillOwnershipPolicy.CanRewardToParty(skill, partyCharacterIds))
                    continue;

                candidates.Add(skill);
            }

            return candidates;
        }

        private static float NormalizeChance(float chance)
        {
            if (chance > 1f)
                chance *= 0.01f;

            return Mathf.Clamp01(chance);
        }
    }
}
