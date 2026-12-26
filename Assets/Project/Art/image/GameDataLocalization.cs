using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Relic.Gameplay.Data
{
    public static class GameDataLocalization
    {
        private static readonly Regex DescriptionToken = new(
            @"\{(?<id>(?:E_|GR_)[A-Za-z0-9_]+|(?:ValueRate|CountRate|ScalingValue)[0-9]*|ResourceCostValue|Duration)\}", RegexOptions.Compiled);

        private static string EffectDescriptionTemplate(string source, string localized)
        {
            string locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
            string template = SelectEffectTemplate(source, localized, locale);
            GridEffectDatabase gridEffects = DataManager.Instance?.GridEffectDatabase;
            if (gridEffects == null || !template.Contains("{GR_"))
                return template;

            return DescriptionToken.Replace(template, match =>
            {
                string id = match.Groups["id"].Value;
                if (!id.StartsWith("GR_", StringComparison.Ordinal) ||
                    !gridEffects.TryGet(id, out GridEffectData effect) || effect == null)
                    return match.Value;

                return $"<link=\"gridicon:{id}\"><u><color=#FFFFFF>{GridEffectName(effect)}</color></u></link>";
            });
        }

        internal static string SelectEffectTemplate(string source, string localized, string locale)
        {
            source ??= string.Empty;
            localized ??= string.Empty;
            if (string.Equals(source, localized, StringComparison.Ordinal))
                return source;

            var remaining = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match match in DescriptionToken.Matches(source))
            {
                remaining.TryGetValue(match.Value, out int count);
                remaining[match.Value] = count + 1;
            }

            bool hasExtraToken = false;
            string template = DescriptionToken.Replace(localized, match =>
            {
                if (remaining.TryGetValue(match.Value, out int count))
                {
                    if (count == 1)
                        remaining.Remove(match.Value);
                    else
                        remaining[match.Value] = count - 1;
                    return match.Value;
                }

                hasExtraToken = true;
                // Keep the literal visible without passing an unauthored token to the formatters.
                return "{<noparse>" + match.Groups["id"].Value + "</noparse>}";
            });

            bool useSourceLanguage = string.IsNullOrEmpty(locale) || locale.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
            return useSourceLanguage && (hasExtraToken || remaining.Count > 0) ? source : template;
        }

        public static string CharacterName(CharacterMasterData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Character", data.CharacterId, "name", data.Name);

        public static string CharacterIntroduction(CharacterMasterData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Character", data.CharacterId, "introduction", data.Introduction);

        public static string CharacterRegeneration(CharacterMasterData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Character", data.CharacterId, "regeneration", data.Regeneration);

        public static string MonsterName(string monsterId, string fallback) =>
            GameLocalization.GetData("Monster", monsterId, "name", fallback);

        public static string MonsterSpecialAction(string monsterId, int index, string fallback) =>
            GameLocalization.GetData("Monster", monsterId, $"special_action_{index}", fallback);

        public static string EventTitle(EventDefinition data, string fallback) =>
            data == null ? fallback ?? string.Empty : GameLocalization.GetData("Event", data.EventId, "description", fallback);

        public static string EventName(EventDefinition data) =>
            data == null
                ? string.Empty
                : GameLocalization.GetData("Event", data.EventId, "name", data.EventName);

        public static string EventChoiceName(EventData data) =>
            EventChoiceText(data, "name", data?.ChoiceName);

        public static string EventChoiceDescription(EventData data) =>
            EventChoiceText(data, "description", data?.ChoiceDesc);

        public static string EventUnavailableChoiceDescription(EventData data) =>
            EventChoiceText(data, "disabled_description", data?.UnavailableChoiceDesc);

        public static string EventChoiceKey(EventData data, string field)
        {
            if (data == null)
                return string.Empty;

            string eventId = ResolveEventChoiceLocalizationId(data);
            return GameLocalization.BuildDataKey(
                "Event",
                eventId,
                $"choice_{data.ChoiceOrder}_{field}");
        }

        public static string SkillName(SkillMasterData data) =>
            data == null ? string.Empty : ResolveLocalizedOrSource(
                GameLocalization.GetData("SkillMaster", data.SkillId, "name", data.Name), data.Name);

        public static string SkillDetails(SkillMasterData data)
        {
            return SkillDescriptionFormatter.Format(SkillDetailsTemplate(data), data);
        }

        /// <summary>Returns the locale-specific template before UI-owned token and RichText formatting.</summary>
        public static string SkillDetailsTemplate(SkillMasterData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.Details, ResolveLocalizedOrSource(
                GameLocalization.GetData("SkillMaster", data.SkillId, "details", data.Details), data.Details));

        public static string ResolveLocalizedOrSource(string localized, string source)
        {
            return ResolveLocalizedOrSource(
                localized,
                source,
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code);
        }

        public static string ResolveLocalizedOrSource(string localized, string source, string localeCode)
        {
            if (!LocalizationTextRules.IsMissingTranslationMarker(localized) &&
                !string.IsNullOrWhiteSpace(localized))
            {
                return localized;
            }

            bool useKoreanSource = string.IsNullOrWhiteSpace(localeCode) ||
                                   localeCode.StartsWith(
                                       "ko",
                                       System.StringComparison.OrdinalIgnoreCase);
            return useKoreanSource
                ? source ?? string.Empty
                : localized ?? string.Empty;
        }

        public static string MonsterSkillName(MonsterSkillData data)
        {
            if (data == null)
                return string.Empty;
            return ResolveLocalizedOrSource(
                GameLocalization.Get(MonsterSkillSharedLocalizationKeys.NameKey(data.SkillId, data.Name), data.Name), data.Name);
        }

        public static string MonsterSkillDescription(MonsterSkillData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.EffectDesc, ResolveLocalizedOrSource(
                GameLocalization.Get(MonsterSkillSharedLocalizationKeys.DescriptionKey(data.SkillId, data.EffectDesc), data.EffectDesc), data.EffectDesc));

        public static string MonsterSkillType(MonsterSkillData data) =>
            data == null ? string.Empty : GameLocalization.Get(
                MonsterSkillSharedLocalizationKeys.TypeKey(data.SkillType) ??
                GameLocalization.BuildDataKey("MonsterSkill", data.SkillId, "type"), data.SkillType);

        public static string MonsterPatternDescription(MonsterPatternInfoData data) =>
            data == null ? string.Empty : GameLocalization.GetData("MonsterPatternInfo", data.PatternId, "pattern_description", data.Description);

        public static string MonsterPatternSkillDescription(MonsterPatternInfoData data) =>
            data == null ? string.Empty : GameLocalization.GetData("MonsterPatternInfo", data.PatternId, "skill_description", data.SkillInfo);

        public static string RuneName(RuneData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Rune", data.RuneId, "name", data.Name);

        public static string RuneDescription(RuneData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.EffectDesc, GameLocalization.GetData("Rune", data.RuneId, "effect_description", data.EffectDesc));

        public static string RuneEffectDescription(RuneData data) =>
            data == null ? string.Empty : SkillDescriptionFormatter.FormatRuneDescription(RuneDescription(data), data.ValueRate, data.CountRate);

        public static string RelicName(RelicData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Relic", data.FragmentId, "name", data.Name);

        public static string RelicDescription(RelicData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.EffectDesc, GameLocalization.GetData("Relic", data.FragmentId, "effect_description", data.EffectDesc));

        /// <summary>
        /// 유물 효과 설명은 Localization 설명문이 아니라 GameData Relic.EffectDesc를 원본으로 사용합니다.
        /// ValueRate/CountRate 자리표시자는 실제 데이터 값으로 치환합니다.
        /// </summary>
        public static string RelicEffectDescription(RelicData data)
        {
            return FormatRelicEffectDescription(data, recordEffectTokensOnly: false);
        }

        internal static string RecordRelicEffectDescription(RelicData data)
        {
            return FormatRelicEffectDescription(data, recordEffectTokensOnly: true);
        }

        private static string FormatRelicEffectDescription(RelicData data, bool recordEffectTokensOnly)
        {
            if (data == null || string.IsNullOrWhiteSpace(data.EffectDesc))
                return string.Empty;

            string result = RelicDescription(data);

            result = ReplaceRelicIndexedValues(result, "ValueRate", data.ValueRate);
            result = ReplaceRelicIndexedValues(result, "CountRate", data.CountRate);
            result = ReplaceRelicValue(result, "{ValueRate}", data.ValueRate);
            result = ReplaceRelicValue(result, "{CountRate}", data.CountRate);
            return RelicDescriptionFormatter.Format(result, recordEffectTokensOnly ? null : data.EffectIds);
        }

        private static string ReplaceRelicIndexedValues(string source, string tokenName, string values)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrWhiteSpace(tokenName))
                return source;

            string[] splitValues = string.IsNullOrWhiteSpace(values)
                ? System.Array.Empty<string>()
                : values.Split(';');

            for (int i = 0; i < splitValues.Length; i++)
            {
                string token = $"{{{tokenName}{i + 1}}}";
                if (source.Contains(token))
                    source = source.Replace(token, SkillDescriptionFormatter.FormatDisplayNumbers(GetRelicDisplayRateValue(splitValues[i])));
            }

            return source;
        }

        private static string ReplaceRelicValue(string source, string token, string value)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(token) || !source.Contains(token))
                return source;

            return source.Replace(token, SkillDescriptionFormatter.FormatDisplayNumbers(GetRelicDisplayRateValue(value)));
        }

        private static string GetRelicDisplayRateValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "?";

            string displayValue = value.Trim();
            if (displayValue.Length > 1 &&
                displayValue[0] == '-' &&
                float.TryParse(
                    displayValue.Substring(1),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out _))
            {
                return displayValue.Substring(1);
            }

            return displayValue;
        }

        public static string RelicRarity(RelicData data) =>
            data == null ? string.Empty : RelicRarityUtility.GetDisplayName(data.Rarity);

        public static string ItemName(ItemData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Item", data.ItemId, "name", data.Name);

        public static string ItemDescription(ItemData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Item", data.ItemId, "description", data.Desc);

        public static string CompoundName(CompoundData data) =>
            data == null ? string.Empty : GameLocalization.GetData("Compound", data.CompoundId, "name", data.Name);

        public static string CompoundDescription(CompoundData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.EffectDesc, GameLocalization.GetData("Compound", data.CompoundId, "effect_description", data.EffectDesc));

        public static string CompoundEffectDescription(CompoundData data) =>
            data == null ? string.Empty : SkillDescriptionFormatter.Format(CompoundDescription(data), data.ValueRate, data.CountRate);

        public static string GridEffectName(GridEffectData data) =>
            data == null ? string.Empty : GameLocalization.GetData("GridEffect", data.GridEffectID, "name", data.Name);

        public static string GridEffectTooltip(GridEffectData data) =>
            data == null ? string.Empty : EffectDescriptionTemplate(data.ToolTip, GameLocalization.GetData("GridEffect", data.GridEffectID, "tooltip", data.ToolTip));

        public static string EffectName(EffectMasterData data) =>
            data == null
                ? string.Empty
                : ResolveLocalizedOrSource(
                    GameLocalization.GetData("Effect", data.EffectId, "name", data.Name), data.Name);

        public static string EffectTrigger(EffectMasterData data)
        {
            string trigger = data?.Trigger?.Trim();
            if (string.IsNullOrEmpty(trigger) || trigger == "0" || trigger == "-")
                return string.Empty;
            return GameLocalization.GetData("Effect", data.EffectId, "trigger", trigger);
        }

        public static string EffectTooltip(EffectMasterData data)
        {
            if (data == null) return string.Empty;
            string body = EffectDescriptionTemplate(data.ToolTip,
                GameLocalization.GetData("Effect", data.EffectId, "tooltip", data.ToolTip));
            string trigger = EffectTrigger(data);
            if (string.IsNullOrWhiteSpace(trigger)) return body;
            string locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code;
            return locale?.StartsWith("zh") == true || locale?.StartsWith("ja") == true
                ? $"{body}（{trigger}）"
                : $"{body} ({trigger})";
        }

        public static string ErosionName(ErosionData data) =>
            data == null
                ? string.Empty
                : GameLocalization.GetData("Erosion", data.DifficultyId, "name", data.ErosionName);

        public static string ErosionDescription(ErosionData data) =>
            data == null
                ? string.Empty
                : GameLocalization.GetData("Erosion", data.DifficultyId, "description", data.Description);

        private static string EventChoiceText(EventData data, string field, string fallback)
        {
            if (data == null)
                return fallback ?? string.Empty;

            return GameLocalization.Get(EventChoiceKey(data, field), fallback);
        }

        private static string ResolveEventChoiceLocalizationId(EventData data)
        {
            if (data.ChoiceOrder != 3)
                return data.EventId;

            string eventId = EventIdUtility.Normalize(data.EventId);
            return eventId == "Event_05_A" || eventId == "Event_05_B"
                ? "Event_05"
                : data.EventId;
        }
    }
}
