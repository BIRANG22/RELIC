using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Relic/Data/Monster Skill Attack Override Database")]
    public sealed class MonsterSkillAttackOverrideDatabase : ScriptableObject
    {
        [SerializeField] private List<MonsterSkillAnimationEntry> entries = new();
        public IReadOnlyList<MonsterSkillAnimationEntry> Entries => entries;
        public bool TryGetEntry(string monsterId, string skillId, out MonsterSkillAnimationEntry entry)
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
    public sealed class MonsterSkillAnimationEntry
    {
        [Tooltip("비어 있으면 모든 몬스터에 적용합니다.")] public string MonsterId;
        public string SkillId;
        public string prepareStateName;
        [Min(0)] public float prepareDuration = .15f;
        public string stateName;
    }

    public static class MonsterSkillPresentationLookup
    {
        public static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

        // Construct a playback value; never mutate database entries or gameplay state.
        public static bool TryResolve(MonsterSkillAttackOverrideDatabase animationDb, MonsterSkillVfxDatabase vfxDb,
            string monsterId, string skillId, BattleUnitActionPresentation legacy, out BattleUnitActionPresentation result)
        {
            MonsterSkillAnimationEntry animation = null;
            MonsterSkillVfxEntry effects = null;
            bool hasAnimation = animationDb != null && animationDb.TryGetEntry(monsterId, skillId, out animation);
            bool hasVfx = vfxDb != null && vfxDb.TryGetEntry(monsterId, skillId, out effects);
            result = legacy;
            if (!hasAnimation && !hasVfx) return false;
            result = new BattleUnitActionPresentation
            {
                monsterSkillId = skillId,
                prepareStateName = hasAnimation ? animation.prepareStateName : legacy?.prepareStateName,
                prepareDuration = hasAnimation ? animation.prepareDuration : legacy?.prepareDuration ?? 0,
                stateName = hasAnimation ? animation.stateName : legacy?.stateName,
                prepareVfx = hasVfx ? effects.prepareVfx : legacy?.prepareVfx,
                vfx = hasVfx ? effects.vfx : legacy?.vfx,
                projectileVfx = hasVfx ? effects.projectileVfx : legacy?.projectileVfx,
                spawnVfxOnEachTargetGrid = hasVfx ? effects.spawnVfxOnEachTargetGrid : legacy?.spawnVfxOnEachTargetGrid ?? false
            };
            return true;
        }
    }
}
