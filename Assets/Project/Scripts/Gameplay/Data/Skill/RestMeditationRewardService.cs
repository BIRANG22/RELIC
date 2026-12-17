using System;
using System.Collections.Generic;
namespace Relic.Gameplay.Data
{
    public static class RestMeditationRewardService
    {
        public static bool TryRoll(IReadOnlyList<CharacterRuntimeData> party, IReadOnlyList<SkillMasterData> skills,
            ISkillRewardRandom random, out List<SkillMasterData> offers)
        {
            offers = new();
            if (party == null || party.Count != 3 || skills == null || random == null) return false;
            var pools = new List<List<SkillMasterData>>();
            foreach (var character in party)
            {
                if (character == null || string.IsNullOrWhiteSpace(character.CharacterId)) return false;
                var equipped = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in character.EquippedSkillIds ?? Array.Empty<string>())
                    if (!string.IsNullOrWhiteSpace(id)) equipped.Add(id.Trim());
                var pool = new List<SkillMasterData>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var skill in skills)
                    if (skill != null && skill.Category == Category.Core &&
                        SkillRarityUtility.IsCoreDropRarity(skill.Rarity) && SkillRarityUtility.IsBaseSkillVariant(skill.SkillId) &&
                        !equipped.Contains(skill.SkillId) && SkillOwnershipPolicy.CanEquip(skill, character.CharacterId) && seen.Add(skill.SkillId))
                        pool.Add(skill);
                if (pool.Count == 0) return false;
                pool.Sort((a,b) => string.CompareOrdinal(a.SkillId,b.SkillId));
                pools.Add(pool);
            }
            // Validate all three pools before consuming any random state.
            var weights = new BattleMapData { MemoryCommonChance=30, MemoryRareChance=30, MemoryEpicChance=30, MemoryUniqueChance=10 };
            foreach (var pool in pools) offers.AddRange(SkillRewardRoller.RollOffersWithoutReplacement(weights,pool,1,random));
            return offers.Count == 3;
        }
    }
}
