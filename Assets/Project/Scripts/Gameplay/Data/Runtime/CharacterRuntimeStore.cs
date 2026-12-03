using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    public class CharacterRuntimeStore
    {
        private readonly Dictionary<string, CharacterRuntimeData> map = new();

        public void AddOrUpdate(CharacterRuntimeData data)
        {
            RepairMissingExclusiveSkills(data);
            map[data.CharacterId] = data;

            LogCharacterRuntime(data);
        }

        public CharacterRuntimeData Get(string characterId)
        {
            map.TryGetValue(characterId, out var data);
            return data;
        }

        public bool TryGet(string characterId, out CharacterRuntimeData data)
        {
            return map.TryGetValue(characterId, out data);
        }

        public IReadOnlyDictionary<string, CharacterRuntimeData> GetAll()
        {
            return map;
        }

        public void Clear()
        {
            map.Clear();
        }

        public void SetAll(IEnumerable<CharacterRuntimeData> characters)
        {
            Clear();

            if (characters == null)
                return;

            foreach (CharacterRuntimeData character in characters)
            {
                if (character == null || string.IsNullOrWhiteSpace(character.CharacterId))
                    continue;

                RepairMissingExclusiveSkills(character);
                map[character.CharacterId] = character;
            }
        }

        public static void RepairMissingExclusiveSkills(CharacterRuntimeData character)
        {
            DataManager manager = DataManager.Instance;
            if (character == null || string.IsNullOrWhiteSpace(character.CharacterId) || manager == null ||
                !manager.CharacterDatabase.TryGet(character.CharacterId, out CharacterMasterData master))
                return;

            RepairMissingExclusiveSkills(character, master, manager.SkillDatabase);
        }

        // Legacy IDs have been reused across data revisions. Never infer a migration by number alone.
        // Keep valid choices and intentional empty slots; repair only unresolved exclusive skills.
        public static void RepairMissingExclusiveSkills(
            CharacterRuntimeData character, CharacterMasterData master, SkillDatabase skills)
        {
            if (character == null || master == null || skills == null || character.CharacterId != master.CharacterId)
                return;

            string oldUnique = character.UniqueSkillId;
            string oldAbility = character.AbilitySkillId;
            character.PassiveSkillId = Repair(character.PassiveSkillId, master.PassiveSkill1);
            character.UniqueSkillId = Repair(oldUnique, master.UniqueSkill1);
            character.AbilitySkillId = Repair(oldAbility, master.CharacterSkill1);

            // The first two equipment slots mirror the exclusive skills. Free slots are untouched.
            RepairEquipmentSlot(0, oldUnique, character.UniqueSkillId);
            RepairEquipmentSlot(1, oldAbility, character.AbilitySkillId);

            string Repair(string current, string fallback)
            {
                if (string.IsNullOrWhiteSpace(current) || skills.TryGet(current, out _) ||
                    string.IsNullOrWhiteSpace(fallback) || !skills.TryGet(fallback, out _))
                    return current;

                Debug.LogWarning($"[SkillRestore] {character.CharacterId}: missing {current} -> default {fallback}");
                return fallback;
            }

            void RepairEquipmentSlot(int index, string previous, string repaired)
            {
                string[] slots = character.EquippedSkillIds;
                if (slots == null || slots.Length <= index || string.IsNullOrWhiteSpace(repaired) ||
                    !skills.TryGet(repaired, out _))
                    return;

                if ((!string.IsNullOrWhiteSpace(previous) && slots[index] == previous) ||
                    (!string.IsNullOrWhiteSpace(slots[index]) && !skills.TryGet(slots[index], out _)))
                    slots[index] = repaired;
            }
        }

        public void ResetUpgradedSkillVariantsToBase()
        {
            foreach (CharacterRuntimeData data in map.Values)
            {
                if (data == null)
                    continue;

                data.AbilitySkillId = ConvertUpgradeVariantToBase(data.AbilitySkillId);

                if (data.EquippedSkillIds != null)
                {
                    for (int i = 0; i < data.EquippedSkillIds.Length; i++)
                    {
                        if (i == 0)
                            continue;

                        data.EquippedSkillIds[i] = ConvertUpgradeVariantToBase(data.EquippedSkillIds[i]);
                    }
                }
            }
        }

        private static string ConvertUpgradeVariantToBase(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId))
                return skillId;

            string trimmedSkillId = skillId.Trim();

            if (!SkillRarityUtility.IsUpgradeSkillVariant(trimmedSkillId))
                return skillId;

            if (!SkillRarityUtility.TryGetPairedVariantId(trimmedSkillId, out string baseSkillId))
                return skillId;

            return baseSkillId;
        }

        private void LogCharacterRuntime(CharacterRuntimeData data)
        {
            if (data == null)
                return;

            string equippedSkills = data.EquippedSkillIds != null
                ? string.Join(", ", data.EquippedSkillIds)
                : "None";

            string skills =
                $"Move:{data.MoveSkillId}, " +
                $"Passive:{data.PassiveSkillId}, " +
                $"Unique:{data.UniqueSkillId}, " +
                $"Ability:{data.AbilitySkillId}, " +
                $"Equipped:[{equippedSkills}]";

        }
    }
}
