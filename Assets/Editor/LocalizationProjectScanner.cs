using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public static class LocalizationProjectScanner
{
    private static readonly Regex NonKeyCharacters = new("[^a-z0-9]+", RegexOptions.Compiled);
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

    public static string BuildSuggestedKey(string assetPath, string objectName)
    {
        return BuildSuggestedKey(assetPath, objectName, string.Empty);
    }

    /// <summary>
    /// 신규 정적 UI 키만 짧게 생성합니다. 기존에 저장된 키는 Manager/Repair에서 우선 재사용합니다.
    /// 같은 이름의 여러 UI가 겹치지 않도록 전체 위치를 이용한 짧은 식별자를 덧붙입니다.
    /// 기존 String Table의 Key/Id는 여기서 변경하지 않습니다.
    /// </summary>
    public static string BuildSuggestedKey(string assetPath, string objectName, string koreanSource)
    {
        string path = (assetPath ?? string.Empty).Replace('\\', '/');
        string hierarchy = (objectName ?? string.Empty).Replace('\\', '/');
        string[] pathParts = path.Split('/');
        string[] hierarchyParts = hierarchy.Split('/');

        string screen = string.Empty;
        foreach (string part in hierarchyParts)
        {
            string normalized = NormalizeKeyPart(part);
            if (normalized.EndsWith("panel", StringComparison.Ordinal) ||
                normalized.EndsWith("canvas", StringComparison.Ordinal) ||
                normalized.EndsWith("window", StringComparison.Ordinal))
                screen = normalized;
        }
        if (string.IsNullOrEmpty(screen))
        {
            string assetName = Path.GetFileNameWithoutExtension(path);
            screen = NormalizeKeyPart(assetName);
        }
        if (string.IsNullOrEmpty(screen))
            screen = "general";

        string element = hierarchyParts.Length == 0 ? "text" : NormalizeKeyPart(hierarchyParts[hierarchyParts.Length - 1]);
        if (string.IsNullOrEmpty(element))
            element = "text";
        // Path + hierarchy + source로 만들어 동일 이름 UI의 키 충돌을 방지합니다.
        string identity = path + "|" + hierarchy + "|" + (koreanSource ?? string.Empty);
        return "ui." + screen + "." + element + "." + BuildStableSuffix(identity);
    }

    private static string NormalizeKeyPart(string value)
    {
        return NonKeyCharacters.Replace((value ?? string.Empty).ToLowerInvariant(), "_").Trim('_');
    }

    public static bool IsLocalizableKoreanText(string value)
    {
        return LocalizationTextRules.IsKoreanPlayerText(value);
    }

    public static IReadOnlyList<LocalizationSourceEntry> FindExplicitLocalizationSources(string source)
    {
        string code = RemoveComments(source ?? string.Empty);
        var results = new List<LocalizationSourceEntry>();
        const string literal = "\"(?<value>(?:\\\\.|[^\"\\\\])*)\"";
        var koreanOnly = new Regex(
            @"GameLocalization\.(?:Get|FormatWithFallback)\s*\(\s*" + literal.Replace("value", "key") +
            @"\s*,\s*" + literal.Replace("value", "korean"),
            RegexOptions.Multiline);
        foreach (Match match in koreanOnly.Matches(code))
            results.Add(new LocalizationSourceEntry(
                DecodeCSharpLiteral(match.Groups["key"].Value),
                DecodeCSharpLiteral(match.Groups["korean"].Value)));

        return results
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Key))
            .GroupBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
    }

    /// <summary>
    /// 번역 키 없이 동적 출력 API에 직접 전달된 한국어 리터럴을 찾습니다.
    /// 일반 로그/내부 문자열은 자동 등록하지 않습니다.
    /// </summary>
    public static IReadOnlyList<string> FindDynamicDisplayLiterals(string source)
    {
        string code = RemoveComments(source ?? string.Empty);
        const string literal = "\"(?<value>(?:\\\\.|[^\"\\\\])*)\"";
        var sinkCall = new Regex(
            @"(?:BattleWarningUI\.ShowMessage|SettingWarningUI\.ShowMessage|ShowBattleWarning|ShowWarning|[A-Za-z_]\w*\.Show|BattleMapIntroText\.ShowMessage(?:AndWait)?)\s*\(\s*" + literal,
            RegexOptions.Multiline);

        var directTmpWriter = new Regex(
            @"(?:\b\w+\.text\s*=|\b\w+\.SetText\s*\()\s*\$?" + literal,
            RegexOptions.Multiline);

        var formattedReturn = new Regex(
            @"\breturn\s+string\.Format\s*\(\s*" + literal,
            RegexOptions.Multiline);

        var interpolatedResultAssignment = new Regex(
            @"\b(?:resultMessage|displayText|message)\s*=\s*\$" + literal,
            RegexOptions.Multiline);

        var interpolatedReturn = new Regex(
            @"\breturn\s+\$" + literal,
            RegexOptions.Multiline);

        return sinkCall.Matches(code)
            .Cast<Match>()
            .Concat(directTmpWriter.Matches(code).Cast<Match>())
            .Concat(formattedReturn.Matches(code).Cast<Match>())
            .Concat(interpolatedResultAssignment.Matches(code).Cast<Match>())
            .Concat(interpolatedReturn.Matches(code).Cast<Match>())
            .Select(match => DecodeCSharpLiteral(match.Groups["value"].Value))
            .Where(IsLocalizableKoreanText)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// UI 표시 함수의 첫 인자로 전달되는 한글 리터럴을 별도로 수집합니다.
    /// 출력 경로가 확인된 문자열이지만, 런타임 번역 호출로 교체하기 전에는 검토 대상입니다.
    /// </summary>
    public static IReadOnlyList<string> FindWarningUiLiterals(string source)
    {
        string code = RemoveComments(source ?? string.Empty);
        const string literal = "\"(?<value>(?:\\\\.|[^\"\\\\])*)\"";
        var calls = new Regex(
            @"\b(?:BattleWarningUI|SettingWarningUI|WarningUI|WarningPanel|NotificationUI|NotificationPanel|ToastUI|ToastPanel)\s*\.\s*(?:ShowMessage|ShowWarning|ShowNotification|ShowToast|Show)\s*\(\s*\$?" + literal +
            @"|\b(?:ShowBattleWarning|ShowWarning|ShowWarningMessage|ShowNotification|ShowToast|ShowErrorMessage)\s*\(\s*\$?" + literal,
            RegexOptions.Multiline);
        return calls.Matches(code).Cast<Match>()
            .Select(match => match.Groups["value"].Success ? DecodeCSharpLiteral(match.Groups["value"].Value) : string.Empty)
            .Where(IsLocalizableKoreanText).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <summary>인스펙터에 직렬화되어 플레이어에게 표시되는 한국어 기본값을 찾습니다.</summary>
    public static IReadOnlyList<string> FindSerializedPlayerTextLiterals(string source)
    {
        string code = RemoveComments(source ?? string.Empty);
        const string literal = "\"(?<value>(?:\\\\.|[^\"\\\\])*)\"";
        var serializedPlayerText = new Regex(
            @"\[SerializeField[^\]]*\][^;\r\n]*\b(?:\w*(?:Text|Message|Title|Label|Description|DisplayName|DisplayNames))\b\s*=\s*" + literal,
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

        return serializedPlayerText.Matches(code)
            .Cast<Match>()
            .Select(match => DecodeCSharpLiteral(match.Groups["value"].Value))
            .Where(IsLocalizableKoreanText)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public static IReadOnlyList<string> FindUnityYamlTmpTexts(string source)
    {
        return Regex.Matches(
                source ?? string.Empty,
                "(?ms)^[ \\t]*m_text:[ \\t]*(?<value>\\\"(?:\\\\.|[^\\\"\\\\])*\\\"|[^\\r\\n]*)")
            .Cast<Match>()
            .Select(match => Regex.Replace(match.Groups["value"].Value.Trim(), @"\r?\n\s+", " "))
            .Select(DecodeUnityYamlText)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToArray();
    }

    public static IReadOnlyList<string> FindUnityYamlPlayerTextFields(string source)
    {
        return Regex.Matches(
                source ?? string.Empty,
                @"(?m)^\s*(?:displayName):\s*(?<value>.*)$")
            .Cast<Match>()
            .Select(match => DecodeUnityYamlText(match.Groups["value"].Value))
            .Where(IsLocalizableKoreanText)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string DecodeCSharpLiteral(string value)
    {
        try { return Regex.Unescape(value ?? string.Empty); }
        catch (ArgumentException) { return value ?? string.Empty; }
    }

    /// <summary>Unity YAML에 직렬화된 TMP 문자열을 스캔용 원문으로 복원합니다.</summary>
    public static string DecodeUnityYamlText(string serializedValue)
    {
        if (string.IsNullOrWhiteSpace(serializedValue))
            return string.Empty;

        string value = serializedValue.Trim();
        if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            value = value.Substring(1, value.Length - 2);

        try
        {
            return NormalizeKnownXmlControls(Regex.Unescape(value));
        }
        catch (ArgumentException)
        {
            // 손상된 YAML 이스케이프는 원문 그대로 두어 스캔 실패가 예외로 번지지 않게 합니다.
            return value;
        }
    }

    /// <summary>
    /// 코드 리터럴은 실제 표시 대상인지 안전하게 판별할 수 없습니다.
    /// 자동 키 추가는 프리팹/씬/게임데이터의 명시적인 원문에만 허용합니다.
    /// </summary>
    public static bool IsAutomaticScriptLiteralCandidate(string value)
    {
        return false;
    }

    public static bool IsPlayerFacingGameDataColumn(string header)
    {
        return IsPlayerFacingGameDataColumn(string.Empty, header);
    }

    private static bool IsEffectTrigger(string sheet, string header) =>
        string.Equals(sheet, "Effect", StringComparison.OrdinalIgnoreCase) &&
        (header == "감소조건" || string.Equals(header, "Trigger", StringComparison.OrdinalIgnoreCase));

    public static bool IsPlayerFacingGameDataColumn(string sheetName, string header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return false;

        string compactHeader = header.Replace(" ", string.Empty).Replace("\t", string.Empty);
        if (IsEffectTrigger(sheetName, compactHeader)) return true;
        if (string.Equals(sheetName, "Event", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(compactHeader, "이벤트본문", StringComparison.Ordinal) ||
             string.Equals(compactHeader, "Detail", StringComparison.OrdinalIgnoreCase)))
            return true;

        if (string.Equals(sheetName, "SkillMaster", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(compactHeader, "효과", StringComparison.Ordinal) ||
             string.Equals(compactHeader, "Details", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return header.Contains("이름", StringComparison.Ordinal) ||
               header.Contains("제목", StringComparison.Ordinal) ||
               header.Contains("설명", StringComparison.Ordinal) ||
               header.Contains("툴팁", StringComparison.Ordinal) ||
               header.Contains("소개", StringComparison.Ordinal) ||
               header.Contains("레어도", StringComparison.Ordinal) ||
               header.Contains("타임라인표기", StringComparison.Ordinal) ||
               header.Contains("특수행동", StringComparison.Ordinal) ||
               header.Contains("선택지", StringComparison.Ordinal) ||
               compactHeader.Contains("선택불가", StringComparison.Ordinal) ||
               header.Contains("실패결과", StringComparison.Ordinal);
    }

    public static bool ShouldCollectGameDataLocalizationValue(string sheetName, string header, string value)
    {
        if (!IsPlayerFacingGameDataColumn(sheetName, header) || string.IsNullOrWhiteSpace(value))
            return false;

        string trimmed = value.Trim();
        if (trimmed == "-")
            return false;
        if (IsLocalizableKoreanText(trimmed))
            return true;

        string compactHeader = header.Replace(" ", string.Empty).Replace("\t", string.Empty);
        return string.Equals(sheetName, "SkillMaster", StringComparison.OrdinalIgnoreCase) &&
               (string.Equals(compactHeader, "효과", StringComparison.Ordinal) ||
                string.Equals(compactHeader, "Details", StringComparison.OrdinalIgnoreCase)) &&
               Regex.IsMatch(trimmed, @"\{(?:E_[A-Za-z0-9_]+|ValueRate\d+)\}");
    }

    public static string BuildGameDataKey(string sheetName, string stableId, string header)
    {
        return GameLocalization.BuildDataKey(
            sheetName,
            stableId,
            GetDataFieldName(sheetName, header));
    }

    /// <summary>게임데이터에서 실제로 사용하는 공통 번역 키를 반환합니다.</summary>
    public static string GetSharedGameDataKey(string sheetName, string stableId, string header, string koreanSource)
    {
        if (string.Equals(sheetName, "MonsterSkill", StringComparison.OrdinalIgnoreCase))
        {
            string fieldKey = BuildGameDataKey(sheetName, stableId, header);
            if (fieldKey.EndsWith(".name", StringComparison.Ordinal))
                return MonsterSkillSharedLocalizationKeys.NameKey(stableId, koreanSource);
            if (fieldKey.EndsWith(".type", StringComparison.Ordinal))
                return MonsterSkillSharedLocalizationKeys.TypeKey(koreanSource);
            if (fieldKey.EndsWith(".effect_description", StringComparison.Ordinal))
                return MonsterSkillSharedLocalizationKeys.DescriptionKey(stableId, koreanSource);
        }
        // 실제 의미가 동일한 '이동' 스킬/효과 이름만 공통화합니다.
        if ((string.Equals(sheetName, "Effect", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(sheetName, "SkillMaster", StringComparison.OrdinalIgnoreCase)) &&
            string.Equals(koreanSource?.Trim(), "이동", StringComparison.Ordinal) &&
            BuildGameDataKey(sheetName, stableId, header).EndsWith(".name", StringComparison.Ordinal))
            return "common.move";
        return null;
    }

    public static string BuildUniqueGameDataKey(string sheetName, string stableId, string header, string koreanSource)
    {
        return BuildGameDataKey(sheetName, stableId, header) + "." + BuildStableSuffix(koreanSource);
    }

    /// <summary>Event 시트의 반복 선택지를 EventId와 선택 순서로 구분하는 런타임 키입니다.</summary>
    public static string BuildEventChoiceKey(string eventId, int choiceOrder, string header)
    {
        string field = GetDataFieldName("Event", header);
        if (!field.StartsWith("choice_", StringComparison.Ordinal) &&
            field != "disabled_choice_description" &&
            field != "failure_description")
        {
            return BuildGameDataKey("Event", eventId, header);
        }

        int normalizedOrder = Math.Max(0, choiceOrder);
        string choiceField = field switch
        {
            "choice_name" => $"choice_{normalizedOrder}_name",
            "choice_description" => $"choice_{normalizedOrder}_description",
            "disabled_choice_description" => $"choice_{normalizedOrder}_disabled_description",
            "failure_description" => $"choice_{normalizedOrder}_failure_description",
            _ => field,
        };
        return GameLocalization.BuildDataKey("Event", eventId, choiceField);
    }

    public static bool IsEventChoiceField(string header)
    {
        string field = GetDataFieldName("Event", header);
        return field == "choice_name" ||
               field == "choice_description" ||
               field == "disabled_choice_description" ||
               field == "failure_description";
    }

    private static string GetDataFieldName(string sheetName, string header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return "text";

        string compactHeader = header.Replace(" ", string.Empty).Replace("\t", string.Empty);
        if (IsEffectTrigger(sheetName, compactHeader)) return "trigger";
        if (string.Equals(sheetName, "Event", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(compactHeader, "이벤트본문", StringComparison.Ordinal) ||
             string.Equals(compactHeader, "Detail", StringComparison.OrdinalIgnoreCase)))
            return "detail";
        if (string.Equals(sheetName, "SkillMaster", StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(compactHeader, "효과", StringComparison.Ordinal) ||
             string.Equals(compactHeader, "Details", StringComparison.OrdinalIgnoreCase)))
        {
            return "details";
        }
        if (compactHeader.Contains("선택지이름", StringComparison.Ordinal))
            return "choice_name";
        if (compactHeader.Contains("선택지내용", StringComparison.Ordinal) ||
            compactHeader.Contains("선택지설명", StringComparison.Ordinal))
            return "choice_description";
        if (compactHeader.Contains("선택불가", StringComparison.Ordinal))
            return "disabled_choice_description";
        if (compactHeader.Contains("실패결과", StringComparison.Ordinal))
            return "failure_description";
        if (compactHeader.Contains("이름", StringComparison.Ordinal))
            return "name";
        if (compactHeader.Contains("제목", StringComparison.Ordinal))
            return "description";
        if (compactHeader.Contains("소개", StringComparison.Ordinal))
            return "introduction";
        if (compactHeader.Contains("Regeneration", StringComparison.OrdinalIgnoreCase) ||
            compactHeader.Contains("카르마획득", StringComparison.Ordinal))
            return "regeneration";
        if (compactHeader.Contains("효과설명", StringComparison.Ordinal))
            return "effect_description";
        if (compactHeader.Contains("툴팁", StringComparison.Ordinal))
            return "tooltip";
        if (compactHeader.Contains("레어도", StringComparison.Ordinal))
            return "rarity";
        if (compactHeader.Contains("특수행동", StringComparison.Ordinal))
            return "special_action";
        if (compactHeader.Contains("타임라인", StringComparison.Ordinal))
            return "timeline_label";
        if (compactHeader == "타입")
            return "type";
        return "description";
    }

    public static string ReadScriptText(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            // 프로젝트의 기존 CP949 소스는 Unity에서 정상 지원합니다.
            return Encoding.GetEncoding(949).GetString(bytes);
        }
    }

    private static string BuildStableSuffix(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char character in value)
            {
                hash ^= character;
                hash *= 16777619;
            }
            return hash.ToString("x8");
        }
    }

    /// <summary>문자열 리터럴은 보존하고 C# 한 줄/블록 주석만 제거합니다.</summary>
    public static string RemoveComments(string source)
    {
        if (string.IsNullOrEmpty(source))
            return string.Empty;

        var result = new StringBuilder(source.Length);
        bool inString = false;
        bool inLineComment = false;
        bool inBlockComment = false;
        bool escaped = false;
        for (int index = 0; index < source.Length; index++)
        {
            char current = source[index];
            char next = index + 1 < source.Length ? source[index + 1] : '\0';
            if (inLineComment)
            {
                if (current == '\n') { inLineComment = false; result.Append(current); }
                continue;
            }
            if (inBlockComment)
            {
                if (current == '*' && next == '/') { inBlockComment = false; index++; }
                continue;
            }
            if (!inString && current == '/' && next == '/') { inLineComment = true; index++; continue; }
            if (!inString && current == '/' && next == '*') { inBlockComment = true; index++; continue; }
            result.Append(current);
            if (current == '"' && !escaped) inString = !inString;
            escaped = current == '\\' && !escaped;
            if (current != '\\') escaped = false;
        }
        return result.ToString();
    }

    public static string NormalizeKnownXmlControls(string value)
    {
        return (value ?? string.Empty).Replace('\v', '\n');
    }
}

public sealed class LocalizationSourceEntry
{
    public string Key { get; }
    public string Korean { get; }

    public LocalizationSourceEntry(string key, string korean)
    {
        Key = key ?? string.Empty;
        Korean = korean ?? string.Empty;
    }
}

public static class LocalizationRuntimeSourceCatalog
{
    public static IReadOnlyList<LocalizationWorkbookEntry> BattleFirstTutorialEntries { get; } = new[]
    {
        Entry(LocalizationKeys.Tutorial.Battle1MonsterInfo, "변이체를 클릭하여 정보를 파악할 수 있습니다."),
        Entry(LocalizationKeys.Tutorial.Battle1Move, "클릭하거나 A를 눌러 이동을 선택합니다."),
        Entry(LocalizationKeys.Tutorial.Battle1MoveGrid, "그리드를 클릭하여 이동을 진행합니다."),
        Entry(LocalizationKeys.Tutorial.Battle1Skill01, "클릭하거나 Q를 사용하여 공격을 예약합니다."),
        Entry(LocalizationKeys.Tutorial.Battle1Timeline, "예약한 행동은 타임라인에 등록됩니다."),
        Entry(LocalizationKeys.Tutorial.Battle1EndTurn, "턴 엔드 버튼 또는 Space를 눌러 예약을 종료합니다."),
        Entry(LocalizationKeys.Tutorial.Battle1Skill01Repeat, "같은 공격을 연속으로 예약할 수 있습니다. 공격을 두 번 예약해 보세요."),
        Entry(LocalizationKeys.Tutorial.Battle1Skill01RepeatAgain, "같은 공격을 한 번 더 예약해 보세요."),
        Entry(LocalizationKeys.Tutorial.Battle1EndTurnRepeat, "턴 엔드 버튼 또는 Space를 눌러 예약을 종료합니다."),
    };

    // Keys read by runtime UI controllers must be explicit sources: script scans cannot
    // infer the Korean fallback from a separate GameLocalization.Get(key, fallback) call.
    // Adding entries here makes Full Scan & Apply register them before synchronization.
    public static IReadOnlyList<LocalizationWorkbookEntry> RuntimeUiEntries { get; } = new[]
    {
        Entry("ui.lobby.label.e8826a87", "성장"),
        Entry("ui.info_panel.playtext.15409097", "전체 해제"),
        Entry("lobby.character.unlock", "해금"),
        Entry("lobby.character.unlock_level", "용병 {0}명이 레벨 {1} 달성 ({2}/{0})"),
        Entry("lobby.erosion.current_level", "현재 침식도"),
        Entry("battle.erosion.no_active_effects", "적용 중인 침식 효과가 없습니다."),
        Entry("ui.battle.text2.22e0e76c", "전리품"),
        Entry("ui.mainpanel.text1.a983bea1", "소모품"),
        Entry("battle.log.first_move_free", "첫 이동 마나 소모 없음"),
        Entry("battle.log.free_move", "이동 마나 소모 없음"),
        Entry("battle.log.damage_reduced", "받는 피해 감소"),
        Entry("battle.log.repeat", "추가 발동"),
        Entry("battle.log.triggered", "발동"),
        Entry("battle.log.all_allies", "모든 아군"),
        Entry("battle.log.karma", "카르마"),
        Entry("battle.log.damage", "피해"),
        Entry("battle.log.heal", "회복"),
        Entry("battle.log.bonus_damage", "추가 피해"),
        Entry("battle.log.all_enemies", "모든 적"),
        Entry("battle.log.no_target", "대상 없음"),
        Entry("battle.log.used", "사용"),
        Entry("battle.log.slot_locked", "{0}번 슬롯 잠금"),
        // BossSpawnPresentation dialogue entries store the localization key and Korean
        // fallback in separate serialized fields, so script-literal scanning misses them.
        Entry("ui.option.display_mode.windowed", "창화면"),
        Entry("ui.option.display_mode.borderless", "테두리 없는 화면"),
        Entry("ui.option.display_mode.fullscreen", "전체화면"),
        Entry("battle.boss.raikan.appear.01", "낯선 피냄새가 나는군."),
        Entry("battle.boss.raikan.appear.02", "살아 나갈 생각은 마라. 사냥을 시작하지."),
        Entry("battle.boss.arabella.appear.01", "들리시나요? 이토록 아름다운 기도가..."),
        Entry("battle.boss.arabella.appear.02", "고통은 잠시뿐입니다. 구원은 영원하니까요."),
        // Battle warnings are runtime strings, not static prefab TMP labels.
        Entry("warning.timeline.slot_action_limit", "슬롯 행동 제한을 초과했습니다."),
        Entry("warning.timeline.combined_action_limit", "해당 슬롯에 남은 칸이 부족합니다."),
        Entry("warning.battle.mana_insufficient", "마나가 부족합니다."),
        Entry("warning.battle.karma_insufficient", "카르마가 부족합니다."),
        Entry("battle.resource.shortage", "{0}가 부족합니다. (필요 {1} / 보유 {2})"),
        Entry("lobby.quest.setup", "탐사 준비"),
        Entry("lobby.quest.first_expedition", "각성핵 회수 ({Current}/{Target})"),
        Entry("battle.intro.enter_battle_area", "전투 구역"),
        Entry("battle.intro.battle_start", "전투 시작"),
        Entry("battle.intro.rest_area", "휴식 구역"),
        // Passive skill type uses this key in battle, reward, and lobby skill tooltips.
        Entry("common.passive", "패시브"),
        // Fast skill type labels used by battle, lobby, and reward tooltips.
        // Event dice result texts are produced at runtime, not by prefab TMP labels.
        Entry("event.dice.success", "성공"),
        Entry("event.dice.failure", "실패"),
        Entry("event.dice.judgement_success", "판정 성공"),
        Entry("event.dice.judgement_failure", "판정 실패"),
        Entry("event.result.hp_recovery_amount", "생명력 {0} 회복"),
        Entry("event.result.max_hp_increase_amount", "최대 생명력 {0} 증가"),
        Entry(LocalizationKeys.Lobby.PlayReady, "정비"),
        Entry(LocalizationKeys.Lobby.PanelErosion, "침식"),
        Entry(LocalizationKeys.Lobby.PanelCrafting, "제작"),
        Entry("ui.exploration.result.monster_kills", "변이체 처치"),
        Entry("ui.gamepad.switch_tab", "탭 전환"),
        Entry("ui.gamepad.target", "대상 선택"),
        Entry("ui.gamepad.setup", "세팅"),
        Entry("ui.gamepad.hold_end_turn", "홀드 턴 종료"),
        Entry("ui.gamepad.exit", "나가기"),
        Entry("ui.gamepad.effects_off", "효과 끄기"),
        Entry("ui.gamepad.effects_on", "효과 보기"),
        Entry("ui.gamepad.menu", "메뉴"),
        Entry("ui.gamepad.use", "사용"),
        Entry("ui.gamepad.change", "변경"),
        Entry("ui.gamepad.deselect", "해제"),
        Entry("ui.gamepad.undo", "예약 취소"),
        Entry("ui.gamepad.scroll_map", "지도 이동"),
        Entry("ui.gamepad.move_node", "노드 선택"),
        Entry("ui.gamepad.erosion", "침식도 보기"),
        Entry("ui.gamepad.map", "지도 보기"),
        Entry("ui.gamepad.move_character", "캐릭터 이동"),
        Entry("ui.gamepad.move_relic", "유물 이동"),
        Entry("ui.gamepad.switch", "전환"),
        Entry("ui.gamepad.switch_area", "영역 전환"),
        Entry("ui.gamepad.panel", "패널"),
        Entry("ui.gamepad.move_slot", "슬롯 이동"),
        Entry("ui.gamepad.back", "돌아가기"),
        Entry("ui.gamepad.hold_status", "상태 효과"),
        Entry("ui.gamepad.end_trade", "거래 종료"),
        Entry("ui.gamepad.reset", "기본값 초기화"),
        Entry("ui.gamepad.skip", "넘기기"),
        Entry("ui.gamepad.extract", "추출"),
        Entry("ui.gamepad.depart", "출정"),
        Entry("ui.gamepad.skip_question", "선택을 건너뛸까요?"),
        Entry("ui.gamepad.action_question", "{0}을 진행할까요?"),
        Entry("common.replace", "교체"),
        Entry("ui.record.fragment.exclusive", "고유파편"),
        Entry("ui.record.fragment.shared", "공용파편"),
        Entry("warning.rune.not_selected", "선택한 파편이 없습니다."),
        Entry("warning.rune.not_available", "사용할 수 없는 파편입니다."),
        Entry("warning.rune.no_empty_slot", "비어있는 파편 슬롯이 없습니다."),
        Entry("warning.rune.shared_level_required", "해당 파편을 사용하기 위한 레벨이 부족합니다."),
        Entry("warning.rune.character_unlock_level", "레벨 {0}부터 파편 슬롯이 해금됩니다."),
        Entry("warning.rune.none_to_unequip", "해제할 파편이 없습니다."),
        Entry("warning.rune.not_equipped", "장착된 파편이 아닙니다."),
        Entry("warning.rune.slot_not_connected", "파편 슬롯이 연결되지 않았습니다."),
        Entry("warning.rune.slot_locked", "잠긴 파편 슬롯입니다."),
        Entry("warning.rune.slot_unlock_level", "레벨 {0}부터 파편 슬롯을 사용할 수 있습니다."),
        Entry("warning.rune.shared_locked", "잠긴 파편입니다."),
        Entry("warning.rune.equipped_by_other_character", "다른 캐릭터가 장착 중인 파편입니다."),
        Entry(LocalizationKeys.Warning.CompoundInvalidRecipe, "조합이 올바르지 않습니다."),
        // These dynamic confirmation messages are supplied by UIManager and other
        // controllers. They do not exist as literal TMP text in prefab assets.
        // Register them explicitly so Full Scan & Apply can create their workbook keys.
        Entry(LocalizationKeys.Dialog.QuitConfirm, "게임을 종료하시겠습니까?"),
        Entry(LocalizationKeys.Dialog.AbandonConfirm, "탐사를 포기하시겠습니까?"),
        Entry(LocalizationKeys.Dialog.PurchaseConfirm, "구매하시겠습니까?"),
        Entry(LocalizationKeys.Dialog.RelicPurchaseConfirm, "유물을 구매하시겠습니까?"),
        Entry(LocalizationKeys.Dialog.RuneActivateConfirm, "파편을 활성화하시겠습니까?"),
    };

    public static IReadOnlyList<LocalizationWorkbookEntry> AllEntries { get; } =
        BattleFirstTutorialEntries.Concat(RuntimeUiEntries).ToArray();

    private static LocalizationWorkbookEntry Entry(string key, string korean) => new(key, korean);
}
