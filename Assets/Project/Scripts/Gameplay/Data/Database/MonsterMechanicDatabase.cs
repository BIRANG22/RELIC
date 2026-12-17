using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    [Serializable]
    public sealed class MonsterMechanicParameter
    {
        public string Key;
        public int Value;
    }

    [Serializable]
    public sealed class MonsterMechanicEntry
    {
        public string MechanicId;
        public string Name;
        public string[] MonsterIds = Array.Empty<string>();
        [TextArea] public string Trigger;
        [TextArea] public string Description;
        public string[] EffectIds = Array.Empty<string>();
        public string[] SkillIds = Array.Empty<string>();
        public UnityEngine.Object Implementation;
        public GameObject SourcePrefab;
        public string ComponentType;
        public string[] PropertyPaths = Array.Empty<string>();
        public List<MonsterMechanicParameter> Parameters = new();
    }

    // Definitions and explicit source links only. Never stores per-battle mutable state.
    [CreateAssetMenu(menuName = "Relic/Monster Mechanic Database")]
    public sealed class MonsterMechanicDatabase : ScriptableObject
    {
        public List<MonsterMechanicEntry> Entries = new();

        public MonsterMechanicEntry Find(string monsterId, string mechanicId)
        {
            if (Entries == null || string.IsNullOrWhiteSpace(monsterId) || string.IsNullOrWhiteSpace(mechanicId)) return null;
            return Entries.Find(e => e != null && e.MechanicId == mechanicId &&
                e.MonsterIds != null && Array.IndexOf(e.MonsterIds, monsterId) >= 0);
        }

        public int GetInt(string monsterId, string mechanicId, string parameter, int fallback)
        {
            var value = Find(monsterId, mechanicId)?.Parameters?.Find(p => p != null && p.Key == parameter);
            return value != null ? value.Value : fallback;
        }

        public IEnumerable<string> ValidateDefinitions()
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in Entries ?? new List<MonsterMechanicEntry>())
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.MechanicId))
                { yield return "기믹 ID가 비어 있습니다."; continue; }
                if (entry.MonsterIds == null || entry.MonsterIds.Length == 0)
                    yield return entry.MechanicId + ": 적용 몬스터가 없습니다.";
                foreach (string monster in entry.MonsterIds ?? Array.Empty<string>())
                    if (string.IsNullOrWhiteSpace(monster) || !keys.Add(monster + "/" + entry.MechanicId))
                        yield return entry.MechanicId + ": 빈 몬스터 ID 또는 중복 연결 " + monster;
                var parameters = new HashSet<string>(StringComparer.Ordinal);
                foreach (var parameter in entry.Parameters ?? new List<MonsterMechanicParameter>())
                    if (parameter == null || string.IsNullOrWhiteSpace(parameter.Key) || !parameters.Add(parameter.Key) || parameter.Value < 0)
                        yield return entry.MechanicId + ": 잘못된 수치 설정";
            }
        }
    }
}
