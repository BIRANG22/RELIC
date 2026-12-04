using System.Collections.Generic;
using System.Linq;

namespace Relic.Gameplay.Data
{
    public static class EffectCsvLoader
    {
        public static List<EffectMasterData> Load(
            Dictionary<string, List<Dictionary<string, string>>> workbook)
        {
            var rows = ExcelSheetSelector.GetSheet(
                workbook,
                "EffectMasterData",
                "EffectMaster",
                "Effect"
            );

            var list = DataRowMapper.MapList<EffectMasterData>(rows);

            foreach (EffectMasterData effect in list)
                ApplyConfiguredDamage(effect);

            return list
                .Where(x => !string.IsNullOrWhiteSpace(x.EffectId))
                .ToList();
        }

        private static void ApplyConfiguredDamage(EffectMasterData effect)
        {
            if (effect.DamageModifier != DamageModifierType.None)
                return;

            switch (effect.EffectId)
            {
                case "E_Blindside":
                    effect.DamageModifier = DamageModifierType.RearOutgoingPercent;
                    effect.DamageModifierValue = 30;
                    break;
                case "E_Ambush":
                    effect.DamageModifier = DamageModifierType.RearOutgoingPercent;
                    effect.DamageModifierValue = 50;
                    break;
                case "E_Strength":
                    effect.DamageModifier = DamageModifierType.OutgoingPercent;
                    effect.DamageModifierValue = 100;
                    break;
                case "E_Hardening":
                    effect.DamageModifier = DamageModifierType.IncomingPercent;
                    effect.DamageModifierValue = -50;
                    break;
                case "E_Invulnerable":
                    effect.DamageModifier = DamageModifierType.FixedIncomingDamage;
                    effect.DamageModifierValue = 1;
                    break;
            }
        }
    }
}