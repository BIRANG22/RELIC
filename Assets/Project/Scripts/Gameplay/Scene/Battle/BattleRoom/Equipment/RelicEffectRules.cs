using System;

// Pure rules shared by runtime and boundary tests; timeline indices are zero-based.
public static class RelicEffectRules
{
    public static bool AreOddSlotsEmpty(int mask) => (mask & 0b10101) == 0;
    public static bool AreEvenSlotsEmpty(int mask) => (mask & 0b01010) == 0;
    public static bool AllSlotsUsed(int mask) => (mask & 0b11111) == 0b11111;
    public static bool WasSlotUsed(int mask, int slot) => slot >= 0 && slot < 5 && (mask & (1 << slot)) != 0;
    public static int ReduceDamage(int damage, int reduction) => Math.Max(0, damage - Math.Max(0, reduction));
    public static int ApplyFirstArmor(int value, int multiplier, bool alreadyGained) =>
        Math.Max(0, value) * (alreadyGained ? 1 : Math.Max(1, multiplier));
    public static bool MeetsResourceThreshold(int threshold, int hp, int mana, int resource, int shield) =>
        threshold > 0 && Math.Max(0, hp) + Math.Max(0, mana) + Math.Max(0, resource) + Math.Max(0, shield) >= threshold;
    // Karma is stored in half units; apply the multiplier before converting back.
    public static int KarmaArmor(int halfUnitsSpent, int multiplier) =>
        Math.Max(0, halfUnitsSpent) * Math.Max(0, multiplier) / 2;
}
