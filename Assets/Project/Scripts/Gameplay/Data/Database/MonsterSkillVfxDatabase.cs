using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Relic/Data/Monster Skill VFX Database")]
    public sealed class MonsterSkillVfxDatabase : ScriptableObject
    {
        [SerializeField] private List<MonsterSkillVfxEntry> entries = new();
        public IReadOnlyList<MonsterSkillVfxEntry> Entries => entries;
        public bool TryGetEntry(string monsterId, string skillId, out MonsterSkillVfxEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            foreach (var candidate in entries)
            {
                if (candidate == null || !MonsterSkillPresentationLookup.Same(candidate.SkillId, skillId)) continue;
                if (!string.IsNullOrWhiteSpace(candidate.MonsterId) && MonsterSkillPresentationLookup.Same(candidate.MonsterId, monsterId))
                { entry = candidate; return true; }
                if (string.IsNullOrWhiteSpace(candidate.MonsterId)) entry ??= candidate;
            }
            return entry != null;
        }
    }

    [Serializable]
    public sealed class MonsterSkillVfxEntry
    {
        [Tooltip("비어 있으면 모든 몬스터에 적용합니다.")] public string MonsterId;
        public string SkillId;
        public BattleVfxEntry prepareVfx = new();
        public BattleVfxEntry vfx = new();
        public bool spawnVfxOnEachTargetGrid;
        public BattleProjectileVfxEntry projectileVfx = new();
    }
}
