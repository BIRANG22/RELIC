using System;

// Pure rules shared by runtime and boundary tests; timeline indices are zero-based.
public static class RelicEffectRules
{
    public static string ResolveDamageEffectId(string effectId, int slotIndex, bool isAttack, bool hasObsidianEffect) =>
        effectId == "E_Strike" && slotIndex == 4 && isAttack && hasObsidianEffect ? "E_Pierce" : effectId;

    public static int RecoverMana(int current, int maximum, int amount) =>
        Math.Max(current, Math.Min(Math.Max(0, maximum), RuneEffectRules.SaturatingAdd(Math.Max(0, current), Math.Max(0, amount))));

    public static int ResolveTurnEndMana(int captured, int current, int reserved) =>
        captured >= 0 ? captured : Math.Max(0, current - reserved);

    public static int ReservedMemoryDamageBonus(string effectId, int memoryCount, int value, int threshold)
    {
        if (effectId == "E_Turn_Start_Boost_If_One_Attack_Command" && memoryCount == 1)
            return Math.Max(0, value);
        if (effectId == "E_Turn_Start_Boost_If_Attack_Command_Count_At_Least" && memoryCount >= Math.Max(1, threshold))
            return Math.Max(0, value);
        return 0;
    }

    public static bool AreOddSlotsEmpty(int mask) => (mask & 0b10101) == 0;
    public static bool AreEvenSlotsEmpty(int mask) => (mask & 0b01010) == 0;
    public static bool AllSlotsUsed(int mask) => (mask & 0b11111) == 0b11111;
    public static bool WasSlotUsed(int mask, int slot) => slot >= 0 && slot < 5 && (mask & (1 << slot)) != 0;
    public static int ReduceDamage(int damage, int reduction) => Math.Max(0, damage - Math.Max(0, reduction));
    public static int ApplyFirstArmor(int value, int multiplier, bool alreadyGained) =>
        (int)Math.Min(int.MaxValue, (long)Math.Max(0, value) * (alreadyGained ? 1 : Math.Max(1, multiplier)));
    public static bool MeetsResourceThreshold(int threshold, int hp, int mana, int resource, int shield) =>
        threshold > 0 && (long)Math.Max(0, hp) + Math.Max(0, mana) + Math.Max(0, resource) + Math.Max(0, shield) >= threshold;
    // Karma is stored in half units; apply the multiplier before converting back.
    public static int KarmaArmor(int halfUnitsSpent, int multiplier) =>
        (int)Math.Min(int.MaxValue, (long)Math.Max(0, halfUnitsSpent) * Math.Max(0, multiplier) / 2);
}
