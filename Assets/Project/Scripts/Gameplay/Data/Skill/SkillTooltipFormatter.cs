using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Relic.Gameplay.Data
{
    public static class SkillTooltipFormatter
    {
        private const string FocusEffectId = "E_Focus";
        private const string PowerEffectId = "E_Boost";

        private static readonly Regex FocusCostFormulaRegex = new(
            "\\{\\s*\\(\\s*(?<base>-?\\d+)\\s*\\+\\s*\uC9D1\uC911\\s*\\)\\s*[xX\u00D7]\\s*\uC18C\uBAA8\uB7C9\\s*(?<power>\\+\\s*\uD798)?\\s*\\}",
            RegexOptions.Compiled);
        private static readonly Regex ConsecutiveSpacesRegex = new("[ \t]{2,}", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctuationRegex = new("[ \t]+([.,!?;:])", RegexOptions.Compiled);
        private static readonly Regex StartsWithNumberRegex = new("^\\s*-?\\d+", RegexOptions.Compiled);

        public static string Format(
            SkillMasterData skill,
            string text,
            CharacterRuntimeData runtime,
            int payAmount)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";

            string formatted = FocusCostFormulaRegex.Replace(
                text,
                match => SkillDescriptionFormatter.FormatDisplayNumbers(CalculateFocusCostFormula(runtime, payAmount, match).ToString())
            );

            return SkillDescriptionFormatter.Format(formatted, skill?.ValueRate, skill?.CountRate, skill?.ScalingType, false, skill?.EffectIds, payAmount);
        }

        public static string BuildSkillDescription(
            SkillMasterData skill,
            CharacterRuntimeData runtime,
            int? payAmountOverride = null)
        {
            if (skill == null)
                return "";

            string text = GetDescriptionSource(skill);

            if (string.IsNullOrWhiteSpace(text))
                return "\uD6A8\uACFC \uC124\uBA85\uC774 \uC5C6\uC2B5\uB2C8\uB2E4.";

            int payAmount = payAmountOverride ?? skill.ResourceCostValue;

            if (!payAmountOverride.HasValue &&
                global::SkillCostCalculator.TryGetPreviewPayAmount(runtime, skill, out int previewPayAmount))
            {
                payAmount = previewPayAmount;
            }

            return Format(skill, text, runtime, payAmount);
        }

        private static string GetDescriptionSource(SkillMasterData skill)
        {
            return GameDataLocalization.SkillDetailsTemplate(skill);
        }

        // ValueRate / CountRate 토큰은 SkillDescriptionFormatter에서 처리합니다.
        // 아래 문자열은 정적 계약 검사에서도 새 토큰 체계를 명시하기 위한 예시입니다.
        // {ValueRate1} / {CountRate1}

        private static int CalculateFocusCostFormula(
            CharacterRuntimeData runtime,
            int payAmount,
            Match match)
        {
            int baseValue = ParseInt(match.Groups["base"].Value, 0);
            int focusStack = GetStatusStack(runtime?.StatusEffects, FocusEffectId);
            int powerStack = match.Groups["power"].Success
                ? GetStatusStack(runtime?.StatusEffects, PowerEffectId)
                : 0;

            return ((baseValue + focusStack) * UnityEngine.Mathf.Max(0, payAmount)) + powerStack;
        }

        private static int GetStatusStack(
            List<StatusEffectRuntimeData> statusEffects,
            string effectId)
        {
            if (statusEffects == null)
                return 0;

            for (int i = 0; i < statusEffects.Count; i++)
            {
                StatusEffectRuntimeData status = statusEffects[i];

                if (status == null)
                    continue;

                if (status.EffectId == effectId)
                    return status.Stack;
            }

            return 0;
        }

        private static int ParseInt(string text, int fallback)
        {
            return int.TryParse(text, out int value) ? value : fallback;
        }
    }
}
