using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    public class DataBootstrap
    {
        private TextAsset excelWorkbook;
        private string resourcesWorkbookPath = "Data/GameDataRuntime";

        private CharacterPrefabDatabase characterPrefabDatabase;
        private SkillIconDatabase skillIconDatabase;
        private MonsterPrefabDatabase monsterPrefabDatabase;
        private CharacterIconDatabase characterIconDatabase;
        private MapNodeIconDatabase mapNodeIconDatabase;
        private SkillRangeIconDatabase skillRangeIconDatabase;
        public CharacterDatabase CharacterDatabase { get; } = new();
        public MonsterDatabase MonsterDatabase { get; } = new();
        public SkillDatabase SkillDatabase { get; } = new();
        public EffectDatabase EffectDatabase { get; } = new();
        public RelicDatabase RelicDatabase { get; } = new();
        public CompoundDatabase CompoundDatabase { get; } = new();
        public RangeDatabase RangeDatabase { get; } = new();
        public AssetDatabase AssetDatabase { get; } = new();
        public EventDatabase EventDatabase { get; } = new();
        public RewardTableDatabase RewardTableDatabase { get; } = new();
        public ItemDatabase ItemDatabase { get; } = new();
        public MapDatabase MapDatabase { get; } = new();
        public GridEffectDatabase GridEffectDatabase { get; } = new();
        public BattleMapDatabase BattleMapDatabase { get; } = new();
        public MonsterSkillDatabase MonsterSkillDatabase { get; } = new();
        public MonsterPatternInfoDatabase MonsterPatternInfoDatabase { get; } = new();
        public RuneDatabase RuneDatabase { get; } = new();
        public ErosionDatabase ErosionDatabase { get; } = new();
        public IReadOnlyList<ElricDialogueData> ElricDialogue { get; private set; } = Array.Empty<ElricDialogueData>();
        public IReadOnlyList<GuidePageData> GuidePages { get; private set; } = Array.Empty<GuidePageData>();
        public TutorialDatabase TutorialDatabase { get; } = new();

        public void SetCharacterPrefabDatabase(CharacterPrefabDatabase db)
        {
            characterPrefabDatabase = db;
        }

        public void SetSkillIconDatabase(SkillIconDatabase db)
        {
            skillIconDatabase = db;
        }

        public void SetMonsterPrefabDatabase(MonsterPrefabDatabase db)
        {
            monsterPrefabDatabase = db;
        }

        public void SetCharacterIconDatabase(CharacterIconDatabase db)
        {
            characterIconDatabase = db;
        }

        public void SetMapNodeIconDatabase(MapNodeIconDatabase db)
        {
            mapNodeIconDatabase = db;
        }
        public void SetSkillRangeIconDatabase(SkillRangeIconDatabase db)
        {
            skillRangeIconDatabase = db;
        }
        public void LoadAllData()
        {
            if (excelWorkbook == null && !string.IsNullOrWhiteSpace(resourcesWorkbookPath))
                excelWorkbook = Resources.Load<TextAsset>(resourcesWorkbookPath);

            if (excelWorkbook == null)
            {
                Debug.LogError("[DataBootstrap] GameData가 비어 있습니다. Resources/Data/GameDataRuntime.csv 경로를 확인하세요.");
                return;
            }

            Dictionary<string, List<Dictionary<string, string>>> workbook;

            try
            {
                workbook = ExcelWorkbookReader.Read(excelWorkbook.bytes);
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[DataBootstrap] GameData 파싱 실패: {ex.Message}");
                return;
            }

            var characters = CharacterCsvLoader.Load(workbook);
            var monsters = MonsterCsvLoader.Load(workbook);
            var skills = SkillCsvLoader.LoadSkills(workbook);

            // 이동 스킬은 S_Move_1만 사용한다.
            // 오래된 GameDataRuntime에 S_Move_2가 남아 있어도 런타임 데이터에는 포함하지 않는다.
            skills.RemoveAll(skill =>
                skill != null &&
                string.Equals(skill.SkillId, "S_Move_2", System.StringComparison.Ordinal));

            var effects = EffectCsvLoader.Load(workbook);
            var relics = RelicCsvLoader.Load(workbook);
            var compounds = CompoundCsvLoader.Load(workbook);
            var ranges = RangeCsvLoader.Load(workbook);
            var assets = AssetCsvLoader.Load(workbook);
            var events = EventCsvLoader.Load(workbook);
            var rewardTables = RewardTableCsvLoader.Load(workbook);
            var items = ItemCsvLoader.Load(workbook);
            var maps = MapCsvLoader.Load(workbook);
            var gridEffects = GridEffectCsvLoader.Load(workbook);
            var battleMapDataList = BattleMapCsvLoader.Load(workbook);
            var monsterSkills = MonsterSkillCsvLoader.Load(workbook);
            var runes = RuneCsvLoader.Load(workbook);
            var erosions = ErosionCsvLoader.Load(workbook);
            GuidePages = GuidePageData.Load(workbook);
            ElricDialogue = ElricDialogueData.Load(workbook);
            var tutorials = TutorialCsvLoader.Load(workbook);

            InjectCharacterPrefabs(characters);
            InjectCharacterIcons(characters);
            InjectSkillIcons(skills);
            InjectSkillRangeIcons(ranges);
            InjectMonsterPrefabs(monsters);

            CharacterDatabase.Initialize(characters);
            MonsterDatabase.Initialize(monsters);
            EffectDatabase.Initialize(effects);

            foreach (var skill in skills)
                skill.EffectEntries = SkillEffectParser.Parse(skill, EffectDatabase);

            foreach (var range in ranges)
                RangeParser.Parse(range);

            foreach (var monsterSkill in monsterSkills)
                monsterSkill.EffectEntries = SkillEffectParser.Parse(monsterSkill, EffectDatabase);

            foreach (var rune in runes)
                rune.EffectEntries = SkillEffectParser.Parse(rune, EffectDatabase);

            foreach (var relic in relics)
                relic.EffectEntries = SkillEffectParser.Parse(relic, EffectDatabase);

            foreach (var compound in compounds)
                compound.EffectEntries = SkillEffectParser.Parse(compound, EffectDatabase);

            RelicDatabase.Initialize(relics);
            CompoundDatabase.Initialize(compounds);
            SkillDatabase.Initialize(skills);
            RangeDatabase.Initialize(ranges);
            MonsterSkillDatabase.Initialize(monsterSkills);
            RuneDatabase.Initialize(runes);
            AssetDatabase.Initialize(assets);
            EventDatabase.Initialize(events);
            RewardTableDatabase.Initialize(rewardTables);
            ItemDatabase.Initialize(items);
            MapDatabase.Initialize(maps);
            GridEffectDatabase.Initialize(gridEffects);
            BattleMapDatabase.Initialize(battleMapDataList);
            ErosionDatabase.Initialize(erosions);
            TutorialDatabase.Initialize(tutorials);
        }

        private void InjectCharacterPrefabs(List<CharacterMasterData> characters)
        {
            if (characterPrefabDatabase == null)
            {
                Debug.LogWarning("[DataBootstrap] CharacterPrefabDatabase가 연결되지 않았습니다.");
                return;
            }

            characterPrefabDatabase.Initialize();

            foreach (var character in characters)
            {
                if (characterPrefabDatabase.TryGetPrefab(character.CharacterId, out GameObject prefab))
                    character.BattlePrefab = prefab;
                else if (!((character.CharacterId is "Char_05" or "Char_06") &&
                           string.IsNullOrWhiteSpace(character.Name) && character.MaxHP <= 0))
                    Debug.LogWarning($"[DataBootstrap] BattlePrefab 없음: {character.CharacterId}");
            }
        }

        private void InjectSkillIcons(List<SkillMasterData> skills)
        {
            if (skillIconDatabase == null)
            {
                Debug.LogWarning("[DataBootstrap] SkillIconDatabase가 연결되지 않았습니다.");
                return;
            }

            skillIconDatabase.Initialize();

            foreach (var skill in skills)
            {
                if (skillIconDatabase.TryGetIcon(skill.SkillId, out Sprite icon))
                    skill.Icon = icon;
                else
                    Debug.LogWarning($"[DataBootstrap] SkillIcon 없음: {skill.SkillId}");
            }
        }

        private void InjectSkillRangeIcons(List<SkillRangeData> ranges)
        {
            if (skillRangeIconDatabase == null)
            {
                Debug.LogWarning("[DataBootstrap] SkillRangeIconDatabase가 연결되지 않았습니다.");
                return;
            }

            skillRangeIconDatabase.Initialize();

            foreach (var range in ranges)
            {
                if (skillRangeIconDatabase.TryGetIcon(range.RangeId, out Sprite icon))
                    range.Icon = icon;
                else
                    Debug.LogWarning($"[DataBootstrap] SkillRangeIcon 없음: {range.RangeId}");
            }
        }

        private void InjectMonsterPrefabs(List<MonsterMasterData> monsters)
        {
            if (monsterPrefabDatabase == null)
            {
                Debug.LogWarning("[DataBootstrap] MonsterPrefabDatabase가 연결되지 않았습니다.");
                return;
            }

            monsterPrefabDatabase.Initialize();

            foreach (var monster in monsters)
            {
                if (monsterPrefabDatabase.TryGetPrefab(monster.MonsterId, out GameObject prefab))
                    monster.BattlePrefab = prefab;
                else
                    Debug.LogWarning($"[DataBootstrap] MonsterPrefab 없음: {monster.MonsterId}");
            }
        }

        private void InjectCharacterIcons(List<CharacterMasterData> characters)
        {
            if (characterIconDatabase == null)
            {
                Debug.LogWarning("[DataBootstrap] CharacterIconDatabase가 연결되지 않았습니다.");
                return;
            }

            characterIconDatabase.Initialize();

            foreach (var character in characters)
            {
                if (characterIconDatabase.TryGetIcon(character.CharacterId, out Sprite icon))
                {
                    character.Icon = icon;
                    continue;
                }

                // Char_05부터는 현재 제작/해금 예정 캐릭터가 포함될 수 있으므로
                // 아이콘이 아직 등록되지 않은 상태 자체를 오류성 경고로 취급하지 않습니다.
                // 기본 제공 캐릭터(Char_01~Char_04)의 누락은 기존처럼 경고합니다.
                if (!IsOptionalCharacterIcon(character.CharacterId))
                    Debug.LogWarning($"[DataBootstrap] CharacterIcon 없음: {character.CharacterId}");
            }
        }

        private static bool IsOptionalCharacterIcon(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId))
                return false;

            const string prefix = "Char_";
            if (!characterId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            string numberText = characterId.Substring(prefix.Length);
            return int.TryParse(numberText, out int characterNumber) && characterNumber >= 5;
        }
    }
}
