using System;
using Relic.Gameplay.Data;

namespace Relic.Gameplay.Battle
{
    public static class BattleGainRules
    {
        public static int Multiply(int value, int multiplier) =>
            (int)Math.Min(int.MaxValue, (long)Math.Max(0, value) * Math.Max(0, multiplier));

        public static int Armor(int value, int delta, int percent)
        {
            int sum = RuneEffectRules.SaturatingAdd(Math.Max(0, value), delta);
            if (percent == 0) return sum;
            // Retain the existing float rounding for ordinary values, clamp before conversion.
            double scaled = (double)(sum * (1f + percent / 100f));
            return scaled >= int.MaxValue ? int.MaxValue : (int)Math.Max(0, Math.Ceiling(scaled));
        }

        public static int AddShield(CharacterRuntimeData target, int amount)
        {
            if (target == null || target.IsDead || amount <= 0) return 0;
            int before = Math.Max(0, target.CurrentShield);
            target.CurrentShield = RuneEffectRules.SaturatingAdd(before, amount);
            return target.CurrentShield - before;
        }

        public static int AvailableShieldGain(CharacterRuntimeData target, int amount) =>
            target == null || target.IsDead ? 0 : Math.Min(Math.Max(0, amount), int.MaxValue - Math.Max(0, target.CurrentShield));
    }

    public readonly struct FortressResult
    {
        public readonly string RuntimeId;
        public readonly int ArmorAdded;
        public readonly bool Applied;
        public FortressResult(string id, int amount, bool applied)
        { RuntimeId = id; ArmorAdded = amount; Applied = applied; }
    }

    public static class BattleFortressService
    {
        public static FortressResult Execute(MonsterRuntimeData target, string runtimeId)
        {
            if (target == null || target.IsDead || target.RuntimeId != runtimeId || string.IsNullOrEmpty(runtimeId))
                return new FortressResult(runtimeId, 0, false);
            bool found = target.StatusEffects?.Exists(s => s != null && s.IsMonsterInnateTrait && s.EffectId == "E_Fortress") == true;
            if (!found) return new FortressResult(runtimeId, 0, false);
            int before = target.CurrentShield;
            target.AddTemporaryShield(10);
            return new FortressResult(runtimeId, target.CurrentShield - before, true);
        }
    }
}
