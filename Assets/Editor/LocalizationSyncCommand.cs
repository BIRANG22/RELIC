using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

public static class LocalizationSyncCommand
{
    private const string WorkbookPath = "Assets/ExcelSource/GameData.xlsx";
    private const string SheetName = "Tutorial";

    public static IReadOnlyList<LocalizationWorkbookEntry> CollectTutorialEntries()
    {
        IReadOnlyList<IReadOnlyList<string>> rows = LocalizationXlsxReader.ReadSheet(WorkbookPath, SheetName);
        if (rows.Count < 2)
            throw new InvalidOperationException("GameData Tutorial 시트의 헤더 또는 스키마 행이 없습니다.");

        IReadOnlyList<string> schema = rows[1];
        int textKey = FindColumn(schema, "TextKey");
        int textKo = FindColumn(schema, "TextKO");
        int completeKey = FindColumn(schema, "CompleteTextKey");
        int completeKo = FindColumn(schema, "CompleteTextKO");
        if (textKey < 0 || textKo < 0 || completeKey < 0 || completeKo < 0)
            throw new InvalidOperationException("Tutorial 시트에서 TextKey/TextKO/CompleteTextKey/CompleteTextKO 열을 찾을 수 없습니다.");

        var entries = new List<LocalizationWorkbookEntry>();
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int rowIndex = 2; rowIndex < rows.Count; rowIndex++)
        {
            IReadOnlyList<string> row = rows[rowIndex];
            AddEntry(row, textKey, textKo, known, entries, rowIndex + 1);
            AddEntry(row, completeKey, completeKo, known, entries, rowIndex + 1);
        }
        return entries;
    }

    // TutorialGuide uses explicit runtime localization keys instead of generated
    // game-data keys. Preserve these keys so the guide UI resolves each translation.
    public static IReadOnlyList<LocalizationWorkbookEntry> CollectTutorialGuideEntries()
    {
        const string guideSheetName = "TutorialGuide";
        IReadOnlyList<IReadOnlyList<string>> rows = LocalizationXlsxReader.ReadSheet(WorkbookPath, guideSheetName);
        if (rows.Count < 2)
            throw new InvalidOperationException("GameData TutorialGuide 시트의 헤더 또는 스키마 행이 없습니다.");

        IReadOnlyList<string> schema = rows[1];
        string[] keys = { "IndexNameKey", "PageNameKey", "ExplanationKey" };
        string[] texts = { "IndexNameKO", "PageNameKO", "ExplanationKO" };
        int[] keyColumns = new int[keys.Length];
        int[] textColumns = new int[texts.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            keyColumns[i] = FindColumn(schema, keys[i]);
            textColumns[i] = FindColumn(schema, texts[i]);
            if (keyColumns[i] < 0 || textColumns[i] < 0)
                throw new InvalidOperationException($"TutorialGuide 시트에서 {keys[i]}/{texts[i]} 열을 찾을 수 없습니다.");
        }

        var entries = new List<LocalizationWorkbookEntry>();
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int rowIndex = 2; rowIndex < rows.Count; rowIndex++)
        {
            IReadOnlyList<string> row = rows[rowIndex];
            for (int i = 0; i < keys.Length; i++)
                AddEntry(row, keyColumns[i], textColumns[i], known, entries, rowIndex + 1);
        }
        return entries;
    }

    private static int FindColumn(IReadOnlyList<string> schema, string name)
    {
        for (int index = 0; index < schema.Count; index++)
            if (string.Equals(schema[index]?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                return index;
        return -1;
    }

    private static void AddEntry(IReadOnlyList<string> row, int keyIndex, int koIndex,
        IDictionary<string, string> known, ICollection<LocalizationWorkbookEntry> entries, int excelRow)
    {
        string key = keyIndex < row.Count ? row[keyIndex]?.Trim() : null;
        string korean = koIndex < row.Count ? row[koIndex]?.Trim() : null;
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(korean))
            return;
        if (known.TryGetValue(key, out string previous))
        {
            if (!string.Equals(previous, korean, StringComparison.Ordinal))
                UnityEngine.Debug.LogWarning($"[Localization Tutorial] {excelRow}행에서 키 '{key}'의 한국어 문구가 이전 행과 다릅니다. 최초 원문을 유지합니다.");
            return;
        }
        known.Add(key, korean);
        entries.Add(new LocalizationWorkbookEntry(key, korean));
    }

    private static readonly string[] LocaleCodes = { "ko", "en", "zh-Hans", "zh-Hant", "ja", "es" };

    [MenuItem("Tools/Localization/고급 기능/도감 번역 동기화 (도감 전용 키 생성)")]
    public static void SyncRecordLocalizationFromMenu()
    {
        LocalizationSyncResult result = SyncRecordLocalization();
        Debug.Log(result.ToLog());
    }

    public static LocalizationSyncResult SyncRecordLocalization()
    {
        return Sync("Record Localization", RecordEntries(), new[]
        {
            LocalizationKeys.Record.UnlockCharacterLevel, LocalizationKeys.Record.UnlockBlueDustium,
            LocalizationKeys.Record.Method, LocalizationKeys.Record.Consumption, LocalizationKeys.Record.Effect,
            LocalizationKeys.Record.UseTarget, LocalizationKeys.Record.UseCount,
        });
    }

    [MenuItem("Tools/Localization/고급 기능/튜토리얼 번역 동기화 (대사·안내 키 생성)")]
    public static void SyncTutorialLocalizationFromMenu()
    {
        LocalizationSyncResult result = SyncTutorialLocalization();
        Debug.Log(result.ToLog());
    }

    public static LocalizationSyncResult SyncTutorialLocalization()
    {
        LocalizationSyncResult result = Sync("Tutorial Localization", CollectTutorialEntries()
            .Concat(CollectTutorialGuideEntries())
            .Concat(TutorialEntries())
            .GroupBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray(), Array.Empty<string>());
        if (result.Success)
        {
            int removed = RemoveRetiredTutorialPromptKeys();
            if (removed > 0)
                LocalizationExcelImporter.Import();
        }
        return result;
    }

    // Only migrate the three prompt keys explicitly replaced by the shared prompt.
    // Other unused localization keys are intentionally left untouched.
    public static int RemoveRetiredTutorialPromptKeys()
    {
        var retiredKeys = new[]
        {
            "tutorial.prompt.select_reward",
            "tutorial.prompt.equip_relic_char01",
            "tutorial.prompt.select_event_choice"
        };
        var activeKeys = CollectTutorialEntries()
            .Select(entry => entry.Key)
            .ToHashSet(StringComparer.Ordinal);

        // Do not remove an old key if the current Tutorial sheet still uses it.
        if (!activeKeys.Contains("tutorial.prompt.continue"))
            return 0;
        string[] obsolete = retiredKeys.Where(key => !activeKeys.Contains(key)).ToArray();
        if (obsolete.Length == 0)
            return 0;
        int removed = LocalizationWorkbookWriter.RemoveEntries(LocalizationExcelImporter.WorkbookPath, obsolete);
        if (removed > 0)
            Debug.Log($"[Localization Tutorial] Removed {removed} retired prompt keys after checking the current Tutorial sheet.");
        return removed;
    }

    [MenuItem("Tools/Localization/고급 기능/스킬 설정 번역 동기화 (스킬 설정 키 생성)")]
    public static void SyncSkillSettingLocalizationFromMenu()
    {
        LocalizationSyncResult result = SyncSkillSettingLocalization();
        Debug.Log(result.ToLog());
    }

    public static LocalizationSyncResult SyncSkillSettingLocalization() =>
        Sync("Skill Setting Localization", SkillSettingEntries(), Array.Empty<string>());

    [MenuItem("Tools/Localization/고급 기능/캐릭터 설정 번역 동기화 (캐릭터 정보 키 생성)")]
    public static void SyncCharacterSettingLocalizationFromMenu()
    {
        LocalizationSyncResult result = SyncCharacterSettingLocalization();
        if (result.Success)
        {
            ApplyCharacterSettingEnglishTranslations();
            // UI hierarchy repair is independent of workbook synchronization.
        }
        Debug.Log(result.ToLog());
    }

    public static LocalizationSyncResult SyncCharacterSettingLocalization() =>
        Sync("Character Setting Localization", CharacterSettingEntries(), Array.Empty<string>());

    [MenuItem("Tools/Localization/고급 기능/유물 상점 레어도 검사 (번역 키 검사·동기화)")]
    public static void ValidateRelicShopRarityLocalizationFromMenu()
    {
        LocalizationSyncResult result = Sync("RelicShop Rarity Localization", RelicRarityEntries(), Array.Empty<string>());
        Debug.Log(result.ToLog());
    }

    [MenuItem("Tools/Localization/고급 기능/룬 장착 번역 동기화 (관련 UI 키 생성)")]
    public static void SyncRuneInstallationLocalizationFromMenu()
    {
        LocalizationSyncResult result = Sync("Rune Installation Localization", RuneInstallationEntries(), Array.Empty<string>());
        if (result.Success)
            StaticLocalizationMigration.MigrateRuneInstallationTexts();
        Debug.Log(result.ToLog());
    }

    private static LocalizationSyncResult Sync(string label, IReadOnlyList<LocalizationWorkbookEntry> entries, IReadOnlyList<string> formatKeys)
    {
        var result = new LocalizationSyncResult { Label = label, Stage = "START" };
        if (File.Exists("Assets/ExcelSource/~$Localization.xlsx"))
        {
            result.Error = "Localization.xlsx가 Excel에서 열려 있습니다. Excel을 닫은 뒤 다시 실행하세요.";
            return result;
        }

        try
        {
            result.ReferencedKeys = entries.Select(entry => entry.Key).Distinct(StringComparer.Ordinal).OrderBy(key => key).ToArray();
            LogStage(label, result, "START");
            var workbookRows = LocalizationXlsxReader.ReadSheet(LocalizationExcelImporter.WorkbookPath, LocalizationExcelImporter.WorksheetName);
            int keyColumn = workbookRows[0].ToList().FindIndex(value => value == "Key");
            var workbookKeys = workbookRows.Skip(1).Where(row => keyColumn >= 0 && keyColumn < row.Count).Select(row => row[keyColumn]).ToHashSet(StringComparer.Ordinal);
            result.ExistingWorkbookKeys = result.ReferencedKeys.Count(workbookKeys.Contains);
            result.Stage = "Workbook Writer";
            LogStage(label, result, result.Stage);
            result.AddedWorkbookKeys = LocalizationWorkbookWriter.MergeNewEntries(LocalizationExcelImporter.WorkbookPath, entries);

            result.Stage = "Workbook Save";
            LogStage(label, result, result.Stage);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            result.Stage = "Importer";
            LogStage(label, result, result.Stage);
            LocalizationExcelImporter.Import();
            result.Stage = "String Table Validation";
            LogStage(label, result, result.Stage);
            EnsureLocaleEntries(result.ReferencedKeys);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateTables(result, formatKeys);
            result.Success = result.WorkbookMissing.Count == 0 && result.LocaleMissingKeys.Values.All(values => values.Count == 0) && result.FormatErrors.Count == 0;
            result.Stage = result.Success ? "SUCCESS" : "FAILED";
            LogStage(label, result, result.Stage);
        }
        catch (Exception exception)
        {
            result.Error = exception.ToString();
            result.Stage = "FAILED";
            Debug.LogError($"[{label} Sync] FAILED\nStage: {result.Stage}\nException:\n{exception}");
        }
        return result;
    }

    private static void LogStage(string label, LocalizationSyncResult result, string stage)
    {
        Debug.Log($"[{label} Sync] {stage}\nReferenced Keys: {result.ReferencedKeys.Count}");
    }

    /// <summary>CSV import omits completely empty locale cells; tables still need stable entries for validation and future translation.</summary>
    private static void EnsureLocaleEntries(IEnumerable<string> keys)
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationExcelImporter.TableCollectionName);
        if (collection == null)
            throw new InvalidOperationException($"String Table Collection '{LocalizationExcelImporter.TableCollectionName}' was not found.");

        foreach (StringTable table in collection.StringTables)
            foreach (string key in keys)
                if (table.GetEntry(key) == null)
                    table.AddEntry(key, string.Empty);
    }

    private static void ApplyCharacterSettingEnglishTranslations()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationExcelImporter.TableCollectionName);
        StringTable table = collection?.StringTables.FirstOrDefault(candidate => candidate.LocaleIdentifier.Code == "en");
        if (table == null)
            throw new InvalidOperationException("English String Table was not found.");

        var translations = new Dictionary<string, string>
        {
            [LocalizationKeys.CharacterSetting.PreviewInfo] = "Fragment/Skill information is displayed.",
            [LocalizationKeys.CharacterSetting.SkillInfoTitle] = "Skill Info",
            [LocalizationKeys.CharacterSetting.SkillInfoEmpty] = "Skill information is displayed.",
            [LocalizationKeys.CharacterSetting.RuneInfoTitle] = "Fragment Info",
            [LocalizationKeys.CharacterSetting.RuneInfoEmpty] = "Fragment information is displayed.",
        };
        foreach ((string key, string value) in translations)
            table.GetEntry(key).Value = value;

        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    private static void ValidateTables(LocalizationSyncResult result, IReadOnlyList<string> formatKeys)
    {
        var rows = LocalizationXlsxReader.ReadSheet(LocalizationExcelImporter.WorkbookPath, LocalizationExcelImporter.WorksheetName);
        int keyColumn = rows[0].ToList().FindIndex(value => value == "Key");
        var workbook = rows.Skip(1).Where(row => keyColumn >= 0 && keyColumn < row.Count).ToDictionary(row => row[keyColumn], row => row, StringComparer.Ordinal);
        result.WorkbookMissing = result.ReferencedKeys.Where(key => !workbook.ContainsKey(key)).ToList();
        var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationExcelImporter.TableCollectionName);
        foreach (string localeCode in LocaleCodes)
        {
            StringTable table = collection?.StringTables.FirstOrDefault(candidate => candidate.LocaleIdentifier.Code == localeCode);
            result.LocaleMissingKeys[localeCode] = result.ReferencedKeys.Where(key => table?.GetEntry(key) == null).ToList();
            result.LocaleMissingTranslations[localeCode] = table == null ? result.ReferencedKeys.ToList() : result.ReferencedKeys.Where(key => string.IsNullOrWhiteSpace(table.GetEntry(key)?.Value)).ToList();
        }
        foreach (string key in formatKeys)
            if (workbook.TryGetValue(key, out var row) && !ContainsPlaceholder(row, rows[0], "{0}")) result.FormatErrors.Add(key);
    }

    private static bool ContainsPlaceholder(IReadOnlyList<string> row, IReadOnlyList<string> headers, string placeholder) => row.Skip(1).Any(value => !string.IsNullOrWhiteSpace(value) && value.Contains(placeholder));

    private static IReadOnlyList<LocalizationWorkbookEntry> RecordEntries() => new[]
    {
        E(LocalizationKeys.Common.None,"없음"), E(LocalizationKeys.Resource.Hp,"생명력"), E(LocalizationKeys.Resource.Mana,"마나"), E(LocalizationKeys.Resource.Karma,"카르마"), E(LocalizationKeys.Resource.Move,"이동"), E(LocalizationKeys.Target.Self,"자신"), E(LocalizationKeys.Target.Grid,"그리드"),
        E(LocalizationKeys.Range.Direction,"시전자 위치"), E(LocalizationKeys.Range.Selection,"그리드 선택"), E(LocalizationKeys.Range.Passive,"카르마 최대 시 지속"),
        E(LocalizationKeys.Record.UnlockCharacterLevel,"획득 조건 : 캐릭터 Lv.{0} 도달"), E(LocalizationKeys.Record.UnlockBlueDustium,"획득 조건 : 블루 더스티움 {0}"), E(LocalizationKeys.Record.Method,"방식 : {0}"), E(LocalizationKeys.Record.Consumption,"소모 : {0}"), E(LocalizationKeys.Record.Effect,"효과 : {0}"), E(LocalizationKeys.Record.UseTarget,"사용 대상 : {0}"), E(LocalizationKeys.Record.UseCount,"사용 가능 횟수 : {0}"), E(LocalizationKeys.Record.NoConsumption,"소모 없음"), E(LocalizationKeys.Record.UnknownDescription,"아직 기록되지 않았습니다"), E(LocalizationKeys.Record.UnknownMethod,"방식 : ???"), E(LocalizationKeys.Record.UnknownConsumption,"소모 : ???"), E(LocalizationKeys.Record.UnknownEffect,"효과 : ???"), E(LocalizationKeys.Record.UnknownUseTarget,"사용 대상 : ???"), E(LocalizationKeys.Record.UnknownUseCount,"사용 가능 횟수 : ???"), E(LocalizationKeys.Record.Undiscovered,"미발견"),
        E(LocalizationKeys.MemoryRarity.Exclusive,"고유 기억"), E(LocalizationKeys.MemoryRarity.Common,"일반 기억"), E(LocalizationKeys.MemoryRarity.Rare,"레어 기억"), E(LocalizationKeys.MemoryRarity.Epic,"에픽 기억"), E(LocalizationKeys.MemoryRarity.Unique,"유니크 기억"), E(LocalizationKeys.FragmentRarity.Exclusive,"고유 파편"), E(LocalizationKeys.FragmentRarity.Common,"각인 파편"), E(LocalizationKeys.FragmentRarity.Rare,"일반 파편"), E(LocalizationKeys.FragmentRarity.Unique,"축복 파편"), E(LocalizationKeys.ItemRarity.Common,"일반 재료"), E(LocalizationKeys.ItemRarity.Rare,"레어 재료"), E(LocalizationKeys.ItemRarity.Epic,"에픽 재료"), E(LocalizationKeys.CompoundRarity.Common,"일반 소모품"), E(LocalizationKeys.CompoundRarity.Rare,"레어 소모품"), E(LocalizationKeys.CompoundRarity.Epic,"에픽 소모품"), E(LocalizationKeys.RelicRarity.Common,"일반 유물"), E(LocalizationKeys.RelicRarity.Rare,"레어 유물"), E(LocalizationKeys.RelicRarity.Epic,"에픽 유물"), E(LocalizationKeys.RelicRarity.Unique,"유니크 유물"),
    };
    private static IReadOnlyList<LocalizationWorkbookEntry> TutorialEntries() => new[]
    {
        E(LocalizationKeys.Tutorial.SpeakerElric, "\uC5D8\uB9AD"),
        E(LocalizationKeys.Tutorial.Intro01, "\uB4DC\uB514\uC5B4 \uBAA8\uB450 \uB3C4\uCC29\uD558\uC168\uAD70\uC694. \uAE30\uB2E4\uB9AC\uACE0 \uC788\uC5C8\uC2B5\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro02, "\uD604\uC7AC \uCE68\uC2DD \uAD6C\uC5ED\uC5D0 \uB300\uD55C \uC870\uC0AC\uAC00 \uD544\uC694\uD55C \uC0C1\uD669\uC785\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro03, "\uC6B0\uC120 \uAC01 \uC9C0\uC5ED\uC744 \uD0D0\uC0AC\uD558\uBA70 \uC6D0\uC778\uC744 \uD30C\uC545\uD560 \uB2E8\uC11C\uB97C \uBAA8\uC544\uC57C \uD569\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro04, "\uD0D0\uC0AC\uC5D0 \uC55E\uC11C \uC5EC\uB7EC\uBD84\uC5D0\uAC8C \uB3C4\uC6C0\uC774 \uB420 \uBB3C\uAC74\uC744 \uC900\uBE44\uD574 \uB450\uC5C8\uC2B5\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro05, "\uC774 \uD30C\uD3B8\uB4E4\uC740 \uAC01\uC790\uC758 \uB2A5\uB825\uC744 \uAC15\uD654\uD558\uB294 \uB370 \uC0AC\uC6A9\uD560 \uC218 \uC788\uC2B5\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro06, "\uC798 \uD65C\uC6A9\uD55C\uB2E4\uBA74 \uC55E\uC73C\uB85C\uC758 \uD0D0\uC0AC\uC5D0 \uD070 \uB3C4\uC6C0\uC774 \uB420 \uAC81\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.Intro07, "\uC900\uBE44\uB97C \uB9C8\uCE5C \uB4A4, \uB2E4\uC2DC \uC800\uC5D0\uAC8C \uB9D0\uC744 \uAC78\uC5B4 \uC8FC\uC138\uC694."),
        E(LocalizationKeys.Tutorial.FirstExpedition01, "\uC900\uBE44\uB97C \uB9C8\uCE58\uC168\uAD70\uC694."),
        E(LocalizationKeys.Tutorial.FirstExpedition02, "\uCCAB \uD0D0\uC0AC\uC9C0\uB294 \uB85C\uB370\uB978 \uD3D0\uD5C8\uC785\uB2C8\uB2E4."),
        E(LocalizationKeys.Tutorial.FirstExpedition03, "\uADF8\uACF3\uC5D0\uC11C \uC5F0\uAD6C\uC5D0 \uD544\uC694\uD55C \uC7AC\uB8CC\uB97C \uD655\uBCF4\uD574 \uC640 \uC8FC\uC138\uC694."),
        E(LocalizationKeys.Tutorial.BattleGuide01, "지도를 확인하고 오른쪽 깃발을 선택해 다음 방으로 이동하세요."),
        E(LocalizationKeys.Tutorial.BattleGuide02, "용병을 선택하고 이동 버튼을 누른 뒤 목적지를 선택하세요."),
        E(LocalizationKeys.Tutorial.BattleGuide03, "기억을 선택하고 대상을 지정하면 타임라인에 행동이 예약됩니다."),
        E(LocalizationKeys.Tutorial.BattleGuide04, "타임라인의 적 행동 아이콘에 마우스를 올려 예정된 행동을 확인하세요."),
        E(LocalizationKeys.Tutorial.BattleGuide05, "유물을 장착할 용병의 빈 슬롯을 선택하세요."),
    }.Concat(LocalizationRuntimeSourceCatalog.AllEntries).ToArray();
    private static IReadOnlyList<LocalizationWorkbookEntry> SkillSettingEntries() => new[]
    {
        E(LocalizationKeys.SkillInfo.Cost, "소모 : {0}"), E(LocalizationKeys.SkillInfo.Type, "방식 : {0}"), E(LocalizationKeys.SkillInfo.Effect, "효과 : {0}"),
        E(LocalizationKeys.SkillInfo.RarityMove, "이동"), E(LocalizationKeys.SkillInfo.RarityMemory, "기억"), E(LocalizationKeys.SkillInfo.RarityCommonMemory, "일반 기억"), E(LocalizationKeys.SkillInfo.RarityRareMemory, "레어 기억"), E(LocalizationKeys.SkillInfo.RarityEpicMemory, "에픽 기억"), E(LocalizationKeys.SkillInfo.RarityUniqueMemory, "유니크 기억"),
        E(LocalizationKeys.SkillInfo.RarityInstinctMemory, "본능 기억"), E(LocalizationKeys.SkillInfo.RarityManifestationMemory, "발현 기억"), E(LocalizationKeys.SkillInfo.RarityImplementationMemory, "구현 기억"),
        E(LocalizationKeys.SkillInfo.RangeDirection, "시전자 위치"), E(LocalizationKeys.SkillInfo.RangeSelection, "그리드 선택"), E(LocalizationKeys.SkillInfo.RangePassive, "{0} 최대 시 지속"), E(LocalizationKeys.SkillInfo.PassiveActivation, "{0} {1} 유지 시 지속"),
    };
    private static IReadOnlyList<LocalizationWorkbookEntry> CharacterSettingEntries() => new[]
    {
        E(LocalizationKeys.CharacterSetting.PreviewInfo, "파편/기억의 정보가 표시된다."),
        E(LocalizationKeys.CharacterSetting.SkillInfoTitle, "기억정보"),
        E(LocalizationKeys.CharacterSetting.SkillInfoEmpty, "기억의 정보가 표시된다."),
        E(LocalizationKeys.CharacterSetting.RuneInfoTitle, "파편정보"),
        E(LocalizationKeys.CharacterSetting.RuneInfoEmpty, "파편의 정보가 표시된다."),
        E(LocalizationKeys.CharacterSetting.CharacterIntro, "카르마 획득 설명 & 스텟설명"),
        E(LocalizationKeys.CharacterSetting.KarmaAcquisitionTitle, "카르마 획득 조건"),
        E(LocalizationKeys.CharacterSetting.KarmaDescription, "각자의 전투 방식에 따라 축적되며, 기억을 발현하는 힘이 된다."),
        E(LocalizationKeys.CharacterSetting.StatMaximumValue, "최대보유량 {0}"),
    };
    private static IReadOnlyList<LocalizationWorkbookEntry> RuneInstallationEntries() => new[]
    {
        E("ui.rune.installation", "장착 중"),
        E(LocalizationKeys.Rune.InfoTitle, "파편 정보"),
        E(LocalizationKeys.Rune.InfoEmptyDescription, "파편을 선택하면 정보가 표시된다."),
        E(LocalizationKeys.Rune.NoEffectDescription, "등록된 효과 설명이 없습니다."),
    };
    private static IReadOnlyList<LocalizationWorkbookEntry> RelicRarityEntries() => new[]
    {
        E(LocalizationKeys.RelicRarity.Common, "일반 유물"), E(LocalizationKeys.RelicRarity.Rare, "레어 유물"),
        E(LocalizationKeys.RelicRarity.Epic, "에픽 유물"), E(LocalizationKeys.RelicRarity.Unique, "유니크 유물"),
    };
    private static LocalizationWorkbookEntry E(string key, string korean) => new(key, korean);
}

public sealed class LocalizationSyncResult
{
    public string Label; public string Stage; public IReadOnlyList<string> ReferencedKeys = Array.Empty<string>(); public int ExistingWorkbookKeys; public int AddedWorkbookKeys; public List<string> WorkbookMissing = new(); public Dictionary<string, List<string>> LocaleMissingKeys = new(); public Dictionary<string, List<string>> LocaleMissingTranslations = new(); public List<string> FormatErrors = new(); public string Error; public bool Success;
    public string ToLog() => string.IsNullOrWhiteSpace(Error) ? $"[{Label} Sync]\nStage: {Stage}\nReferenced Keys: {ReferencedKeys.Count}\nExisting Workbook Keys: {ExistingWorkbookKeys}\nAdded Workbook Keys: {AddedWorkbookKeys}\nWorkbook Missing: {WorkbookMissing.Count}\n" + string.Join("\n", LocaleMissingKeys.Select(pair => $"{pair.Key} MissingKey: {pair.Value.Count}, MissingTranslation: {LocaleMissingTranslations[pair.Key].Count}")) + $"\nFormat Errors: {FormatErrors.Count}\nResult: {(Success ? "SUCCESS" : "FAILED")}" : $"[{Label} Sync] FAILED\nStage: {Stage}\nException:\n{Error}";
}
