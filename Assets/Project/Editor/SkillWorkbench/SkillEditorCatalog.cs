using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Relic.Gameplay.Data;
using UnityEditor;
using UnityEngine;
using AssetDatabase = UnityEditor.AssetDatabase;

namespace Relic.Editor.SkillWorkbench
{
    public enum SkillKind { Character, Monster }

    public sealed class SkillRecord
    {
        public SkillKind Kind;
        public string Id;
        public string Name;
        public SkillMasterData Player;
        public MonsterSkillData Monster;
        public bool SourceMissing;
        public bool HasDatabaseConnection;
        public readonly List<string> DatabaseOwners = new();
        public string Key => Kind + ":" + Id;
        public string IconKey => Monster != null ? Monster.SkillIcon : Id;
    }

    // Source workbooks are read through a shared, read-only stream. Never use an importer here.
    public sealed class SkillEditorCatalog
    {
        public const string SourcePath = "Assets/ExcelSource/GameData.xlsx";
        public const string RuntimePath = "Assets/Resources/Data/GameDataRuntime.csv";
        public readonly List<SkillRecord> Skills = new();
        public readonly List<string> Issues = new();
        public List<CharacterMasterData> Characters = new();
        public List<MonsterMasterData> Monsters = new();
        public Dictionary<string, List<Dictionary<string, string>>> Workbook;
        public string SourceHash;

        public static byte[] ReadShared(string path)
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }

        public static string Hash(string path)
        {
            if (!File.Exists(path)) return "missing";
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(ReadShared(path)));
        }

        public void Load()
        {
            Skills.Clear(); Issues.Clear();
            if (!File.Exists(SourcePath))
                throw new FileNotFoundException("엑셀 원본을 찾을 수 없습니다. 조회 기준을 임의로 변경하지 않습니다.", SourcePath);
            Workbook = ExcelWorkbookReader.Read(ReadShared(SourcePath));
            SourceHash = Hash(SourcePath);
            AddRows(SkillKind.Character, ExcelSheetSelector.GetSheet(Workbook, "Skill", "SkillMaster", "SkillMasterData"));
            AddRows(SkillKind.Monster, ExcelSheetSelector.GetSheet(Workbook, "MonsterSkillData", "MonsterSkill", "MonsterSkills"));
            Characters = CharacterCsvLoader.Load(Workbook);
            Monsters = MonsterCsvLoader.Load(Workbook).Where(m => !string.IsNullOrWhiteSpace(m.MonsterId)).ToList();
            foreach (var duplicate in Skills.GroupBy(s => s.Key).Where(g => g.Count() > 1))
                Issues.Add("중복 스킬 ID: " + duplicate.Key);
            IncludeDatabaseIds();
            IncludeSoundIds();
            Skills.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        }

        void AddRows(SkillKind kind, IReadOnlyList<Dictionary<string, string>> rows)
        {
            foreach (var row in rows)
            {
                string id = Get(row, "SkillId");
                if (string.IsNullOrWhiteSpace(id)) continue;
                var record = new SkillRecord { Kind = kind, Id = id, Name = Get(row, "Name") };
                // Only identity/presentation routing metadata. Numeric/effect formulas are never parsed.
                if (kind == SkillKind.Character)
                {
                    Enum.TryParse(Get(row, "Category"), true, out Category category);
                    Enum.TryParse(Get(row, "SkillType").Replace("Fast", ""), true, out SkillType type);
                    record.Player = new SkillMasterData { SkillId = id, Name = record.Name,
                        CharacterId = Get(row, "CharacterID"), Category = category, SkillType = type, RangeId = Get(row, "RangeId") };
                }
                else
                {
                    Enum.TryParse(Get(row, "TimelineNotation"), true, out TimelineActionType notation);
                    record.Monster = new MonsterSkillData { SkillId = id, Name = record.Name,
                        SkillIcon = Get(row, "SkillIcon"), RangeId = Get(row, "RangeId"), TimelineNotation = notation,
                        EffectIds = Get(row, "EffectIds") }; // Legacy move-slot compatibility only.
                }
                Skills.Add(record);
            }
        }

        void IncludeDatabaseIds()
        {
            foreach (var definition in new[] {
                (SkillKind.Character, "SkillIconDatabase", "entries", "SkillId"),
                (SkillKind.Character, "SkillVfxDatabase", "entries", "SkillId"),
                (SkillKind.Character, "SkillAttackOverrideDatabase", "entries", "SkillId"),
                (SkillKind.Monster, "MonsterSkillIconDatabase", "skillOverrides", "skillId"),
                (SkillKind.Monster, "MonsterSkillVfxDatabase", "entries", "SkillId"),
                (SkillKind.Monster, "MonsterSkillAttackOverrideDatabase", "entries", "SkillId") })
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/DB/" + definition.Item2 + ".asset");
                if (asset == null) continue;
                using var so = new SerializedObject(asset);
                var array = so.FindProperty(definition.Item3);
                if (array == null) continue;
                for (int i = 0; i < array.arraySize; i++)
                {
                    string id = array.GetArrayElementAtIndex(i).FindPropertyRelative(definition.Item4)?.stringValue?.Trim();
                    if (string.IsNullOrEmpty(id)) continue;
                    var existing = Skills.FirstOrDefault(s => s.Kind == definition.Item1 && s.Id == id);
                    string dbOwner = array.GetArrayElementAtIndex(i).FindPropertyRelative("MonsterId")?.stringValue ?? array.GetArrayElementAtIndex(i).FindPropertyRelative("CharacterId")?.stringValue;
                    if (existing != null)
                    {
                        existing.HasDatabaseConnection = true;
                        if (!string.IsNullOrWhiteSpace(dbOwner) && !existing.DatabaseOwners.Contains(dbOwner)) existing.DatabaseOwners.Add(dbOwner);
                        continue;
                    }
                    var missing = new SkillRecord { Kind = definition.Item1, Id = id, Name = "원본 ID 없음", SourceMissing = true,
                        Player = definition.Item1 == SkillKind.Character ? new SkillMasterData { SkillId = id } : null,
                        Monster = definition.Item1 == SkillKind.Monster ? new MonsterSkillData { SkillId = id } : null, HasDatabaseConnection = true };
                    if (!string.IsNullOrWhiteSpace(dbOwner)) missing.DatabaseOwners.Add(dbOwner);
                    Skills.Add(missing);
                }
            }
        }

        void IncludeSoundIds()
        {
            var asset = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset");
            if (asset == null) return;
            using var so = new SerializedObject(asset);
            var array = so.FindProperty("skillSfxList");
            if (array == null) return;
            for (int i = 0; i < array.arraySize; i++)
            {
                string key = array.GetArrayElementAtIndex(i).FindPropertyRelative("key").stringValue;
                int separator = key.IndexOf(':');
                if (separator < 0 || !Enum.TryParse(key.Substring(0, separator), out SkillKind kind)) continue;
                string id = key.Substring(separator + 1).Trim();
                if (id.Length == 0) continue;
                var existing = Skills.FirstOrDefault(s => s.Kind == kind && s.Id == id);
                if (existing != null) { existing.HasDatabaseConnection = true; continue; }
                Skills.Add(new SkillRecord { Kind = kind, Id = id, Name = "원본 ID 없음", SourceMissing = true, HasDatabaseConnection = true,
                    Player = kind == SkillKind.Character ? new SkillMasterData { SkillId = id } : null,
                    Monster = kind == SkillKind.Monster ? new MonsterSkillData { SkillId = id } : null });
            }
        }

        public string OwnerName(SkillKind kind, string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "미연결";
            return kind == SkillKind.Character ? Characters.FirstOrDefault(c => c.CharacterId == id)?.Name ?? id
                : Monsters.FirstOrDefault(m => m.MonsterId == id)?.Name ?? id;
        }

        public static string GradeName(string grade) => grade?.Trim().ToLowerInvariant() switch
        { "boss" => "보스", "elite" => "엘리트", "common" or "normal" => "노말", _ => "미분류" };

        public static string Get(Dictionary<string, string> row, string key) => row?
            .FirstOrDefault(kv => string.Equals(kv.Key.Replace("_", "").Trim(), key.Replace("_", ""), StringComparison.OrdinalIgnoreCase)).Value?.Trim() ?? "";

        public string[] Owners(SkillRecord skill)
        {
            if (skill.Kind == SkillKind.Monster)
                return Monsters.Where(m => m.GetPossibleSkillIds().Contains(skill.Id)).Select(m => m.MonsterId).Concat(skill.DatabaseOwners).Distinct().ToArray();
            return string.Equals(skill.Player?.CharacterId, "ALL", StringComparison.OrdinalIgnoreCase)
                ? Characters.Select(c => c.CharacterId).ToArray() : new[] { skill.Player?.CharacterId }.Concat(skill.DatabaseOwners).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        }

        public static bool IsMove(MonsterSkillData skill) => skill != null &&
            (skill.TimelineNotation == TimelineActionType.Move ||
             (skill.TimelineNotation != TimelineActionType.Attack &&
              (skill.EffectIds ?? "").Split(',', ';').Any(id => id.Trim() == "E_Move")));

        public int MonsterSlot(string owner, string id)
        {
            var monster = Monsters.FirstOrDefault(m => m.MonsterId == owner);
            if (monster == null) return 0;
            int slot = 0;
            foreach (string candidate in monster.GetPossibleSkillIdSlots())
            {
                var skill = Skills.FirstOrDefault(s => s.Kind == SkillKind.Monster && s.Id == candidate)?.Monster;
                if (skill != null && !IsMove(skill)) slot++;
                if (candidate == id) return IsMove(skill) ? 0 : slot;
            }
            return 0;
        }
    }

    public static class SkillEditorProperties
    {
        public static SerializedProperty Find(SerializedProperty array, string key, string value)
        {
            if (array == null || !array.isArray) return null;
            for (int i = 0; i < array.arraySize; i++)
            {
                var entry = array.GetArrayElementAtIndex(i);
                var id = entry.FindPropertyRelative(key);
                var comparison = key == "iconId" || key == "monsterSkillId" || key == "skillId" ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (id != null && string.Equals(id.stringValue?.Trim(), value?.Trim(), comparison)) return entry;
            }
            return null;
        }

        // Unity duplicates the last array element on insertion. Reset every leaf before assigning a new key.
        public static SerializedProperty Append(SerializedProperty array)
        {
            int index = array.arraySize;
            array.InsertArrayElementAtIndex(index);
            var entry = array.GetArrayElementAtIndex(index);
            Reset(entry);
            return entry;
        }

        public static void Reset(SerializedProperty property)
        {
            if (property.isArray && property.propertyType != SerializedPropertyType.String)
            { property.ClearArray(); return; }
            switch (property.propertyType)
            {
                case SerializedPropertyType.String: property.stringValue = ""; return;
                case SerializedPropertyType.Boolean: property.boolValue = false; return;
                case SerializedPropertyType.Integer: property.longValue = 0; return;
                case SerializedPropertyType.Enum: property.enumValueIndex = 0; return;
                case SerializedPropertyType.Float: property.doubleValue = 0; return;
                case SerializedPropertyType.ObjectReference: property.objectReferenceValue = null; return;
                case SerializedPropertyType.Vector2: property.vector2Value = Vector2.zero; return;
                case SerializedPropertyType.Vector3: property.vector3Value = Vector3.zero; return;
                case SerializedPropertyType.Color: property.colorValue = Color.white; return;
            }
            var iterator = property.Copy(); var end = property.GetEndProperty();
            bool enter = true;
            while (iterator.Next(enter) && !SerializedProperty.EqualContents(iterator, end))
            { Reset(iterator); enter = false; }
        }

        public static void Defaults(SerializedProperty entry)
        {
            var iterator = entry.Copy(); var end = entry.GetEndProperty();
            bool enter = true;
            while (iterator.NextVisible(enter) && !SerializedProperty.EqualContents(iterator, end))
            {
                enter = true;
                if (iterator.propertyType == SerializedPropertyType.Float)
                {
                    if (iterator.name == "volume" || iterator.name == "pitch" || iterator.name == "randomPitchMin" || iterator.name == "randomPitchMax") iterator.floatValue = 1;
                    if (iterator.name == "prepareDuration") iterator.floatValue = .15f;
                    if (iterator.name == "travelDuration") iterator.floatValue = .25f;
                    if (iterator.name == "arrivalDistance") iterator.floatValue = .05f;
                    if (iterator.name == "impactLifeTime") iterator.floatValue = 2;
                    if (iterator.name == "loopDuration") iterator.floatValue = 2;
                    if (iterator.name == "renderCameraOrthographicSize") iterator.floatValue = 5;
                    if (iterator.name == "proxyWorldHeight") iterator.floatValue = 10;
                    if (iterator.name == "proxyYMultiplier") iterator.floatValue = 100;
                }
                if (iterator.name == "renderTextureWidth" || iterator.name == "renderTextureHeight") iterator.intValue = 512;
                if (iterator.name == "proxySortingLayerName") iterator.stringValue = "Unit";
            }
        }

        public static IEnumerable<UnityEngine.Object> References(SerializedProperty property)
        {
            if (property == null) yield break;
            var iterator = property.Copy(); var end = property.GetEndProperty();
            if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue != null)
                yield return iterator.objectReferenceValue;
            while (iterator.NextVisible(true) && !SerializedProperty.EqualContents(iterator, end))
                if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue != null)
                    yield return iterator.objectReferenceValue;
        }
    }
}
