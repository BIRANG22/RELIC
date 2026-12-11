using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

// Configuration stays in Effect/Relic. Mutable history belongs to the character snapshot.
public static partial class BattleEquipmentEffectService
{
    public static void PublishRelicResult(CharacterRuntimeData owner, string sourceId, string effectId,
        int amount, string targetId = null, bool enemy = false)
    {
        if (owner == null || amount == 0 || string.IsNullOrEmpty(sourceId)) return;
        var effects = new List<EquipmentEffectEntry>();
        AddConfiguredRelicEffects(effects, owner);
        var published = new HashSet<string>();
        foreach (var effect in effects)
        {
            bool queuedAlias = (sourceId == TurnStartSmiteIfSlotsEmptyMaskEffectId && effect.Entry.EffectId == OddEmptySmite)
                || (sourceId == TurnStartBoostIfSlotsEmptyMaskEffectId && effect.Entry.EffectId == EvenEmptyBoost);
            if (effect.SourceId != sourceId && effect.Entry.EffectId != sourceId && !queuedAlias) continue;
            if (!published.Add(effect.SourceId)) continue;
            BattleRelicEffectEvents.Publish(new BattleRelicEffectResult(effect.SourceId,
                targetId ?? owner.CharacterId, effectId, amount, enemy));
        }
    }

    private static void CollectRelicResult(List<BattleRelicEffectResult> results, CharacterRuntimeData runtime,
        string relicId, string effectId, int amount)
    {
        if (results != null && runtime != null && amount != 0)
            results.Add(new BattleRelicEffectResult(relicId, runtime.CharacterId, effectId, amount));
    }

    public static void PublishCommandRelicResults(PlayerReservedCommand command, bool costs = false)
    {
        if (command == null) return;
        var results = costs ? command.CostRelicResults : command.PendingRelicResults;
        foreach (var result in results)
            if (command.PresentedRelicResults.Add(result.RelicId + "|" + result.EffectId))
                BattleRelicEffectEvents.Publish(result);
        results.Clear();
    }

    public static int RecoverRelicMana(CharacterRuntimeData runtime, string sourceEffectId)
    {
        if (runtime == null || runtime.IsDead) return 0;
        int total = 0;
        foreach (var effect in CollectConfiguredEquipmentEffects(runtime))
        {
            if (effect.Entry.EffectId != sourceEffectId) continue;
            int before = runtime.CurrentCost;
            runtime.CurrentCost = RelicEffectRules.RecoverMana(before, runtime.MaxCost, GetRepeatedEntryValue(effect.Entry));
            int gained = System.Math.Max(0, runtime.CurrentCost - before);
            total += gained;
            PublishRelicResult(runtime, effect.SourceId, "ManaRecovery", gained);
        }
        return total;
    }

    public const string Slot3Repeat = "E_Slot3_First_Memory_Repeat";
    public const string Slot3Debuff = "E_Slot3_Debuff_Value_Delta";
    public const string ExclusiveFreeMove = "E_Free_Move_Exclusive_Memory_Slot";
    public const string AloneDamage = "E_Alone_Slot_Damage_Delta";
    public const string OddEmptySmite = "E_Odd_Memory_Slots_Empty_Next_Smite";
    public const string EvenEmptyBoost = "E_Even_Memory_Slots_Empty_Next_Boost";
    public const string OddBuffCost = "E_Odd_Slot_Buff_Mana_Delta";
    public const string EvenDamageCost = "E_Even_Slot_Damage_Mana_Delta";
    public const string AllSlotsCharge = "E_All_Slots_Memory_Party_Charge";
    public const string PreviousSlotValue = "E_Previous_Turn_Memory_Slot_Value_Delta";
    public const string AllySlotArmor = "E_Ally_Same_Slot_Memory_Armor";
    public const string StartHalfKarma = "E_Battle_Start_Karma_Half";
    public const string NoDamageDealtArmor = "E_No_Damage_Dealt_Next_Armor";
    public const string HpLostArmor = "E_HP_Lost_Next_Armor";
    public const string HpCostDamage = "E_Memory_HP_Cost_All_Enemy_Damage";
    public const string EndManaArmor = "E_End_Turn_Remaining_Mana_Armor";
    public const string RestFlatHeal = "E_Rest_Heal_Flat";
    public const string FlatDamageReduction = "E_All_Damage_Flat_Reduction";
    public const string ResourceArmorThreshold = "E_Memory_Resource_Armor_Threshold";
    public const string ResourceArmorAmount = "E_Memory_Resource_Armor_Amount";
    public const string FirstArmorMultiplier = "E_First_Memory_Armor_Multiplier";
    public const string MinimumMemoryDamage = "E_Memory_Minimum_Damage";
    public const string FillEmptyRelics = "E_Equip_Fill_Empty_Relic_Slots";
    public const string KarmaCostArmor = "E_Karma_Cost_Armor_Multiplier";

    public static bool IsRelicMemory(PlayerReservedCommand c) => c?.SkillData != null &&
        !c.IsFacingFlipCommand && !IsMoveCommand(c) && c.SkillData.Category != Category.Passive;

    private static bool MemoryHasDamage(PlayerReservedCommand c)
    {
        if (!IsRelicMemory(c) || c.SkillData.EffectEntries == null) return false;
        foreach (var e in c.SkillData.EffectEntries)
            if (e != null && IsPlayerDamageEffect(e.EffectId)) return true;
        return false;
    }

    private static bool MemoryHasBuff(PlayerReservedCommand c)
    {
        if (!IsRelicMemory(c)) return false;
        if (c.SkillData.SkillType == SkillType.Buff) return true;
        if (c.SkillData.EffectEntries == null) return false;
        foreach (var e in c.SkillData.EffectEntries)
            if (e != null && DataManager.Instance?.EffectDatabase?.Get(e.EffectId)?.EffectType == EffectType.Beneficial)
                return true;
        return false;
    }

    public static bool ConflictsWithRelicMoveSlot(PlayerReservedCommand command,
        IReadOnlyList<PlayerReservedCommand> existing)
    {
        if (command?.UserRuntime == null || existing == null ||
            SumConfiguredEffectValues(command.UserRuntime, ExclusiveFreeMove) <= 0) return false;
        foreach (var other in existing)
            if (other != null && other != command && other.CharacterId == command.CharacterId &&
                ((IsMoveCommand(command) && IsRelicMemory(other)) ||
                 (IsRelicMemory(command) && IsMoveCommand(other)))) return true;
        return false;
    }

    public static void PrepareRelicSlot(IReadOnlyList<PlayerReservedCommand> commands)
    {
        if (commands == null) return;
        var seen = new HashSet<string>();
        foreach (var c in commands)
        {
            if (c == null) continue;
            c.RelicFirstMemoryInSlot = IsRelicMemory(c) && seen.Add(c.CharacterId);
            c.RelicHasOtherAllyReservation = false;
            foreach (var other in commands)
                if (other != null && other.CharacterId != c.CharacterId && !other.IsFacingFlipCommand)
                    c.RelicHasOtherAllyReservation = true;
        }
    }

    public static void PrepareRelicTurn(BattleTimelineController timeline, int turn)
    {
        if (timeline == null) return;
        RefreshRelicMemoryCounts(timeline);
        foreach (var runtime in GetCurrentPartyRuntimeData())
        {
            int mask = 0;
            for (int slot = 0; slot < 5; slot++)
            {
                var commands = timeline.GetPlayerCommands(slot);
                PrepareRelicSlot(commands);
                if (commands == null) continue;
                foreach (var c in commands)
                    if (c?.CharacterId == runtime.CharacterId && IsRelicMemory(c)) mask |= 1 << slot;
            }
            if (RelicEffectRules.AreOddSlotsEmpty(mask))
                QueueNextTurnSmite(runtime, OddEmptySmite, SumConfiguredEffectValues(runtime, OddEmptySmite), turn + 1);
            if (RelicEffectRules.AreEvenSlotsEmpty(mask))
                QueueNextTurnBoost(runtime, EvenEmptyBoost, SumConfiguredEffectValues(runtime, EvenEmptyBoost), turn + 1);
        }
    }

    public static void RefreshRelicMemoryCounts(BattleTimelineController timeline, PlayerReservedCommand preview = null)
    {
        if (timeline == null) return;
        var commands = new List<PlayerReservedCommand>();
        for (int slot = 0; slot < 5; slot++)
        {
            var items = timeline.GetPlayerCommands(slot);
            if (items != null) commands.AddRange(items);
        }
        if (preview != null && !commands.Contains(preview)) commands.Add(preview);
        foreach (var command in commands)
        {
            if (command == null) continue;
            int count = CountReservedRelicMemories(commands, command.CharacterId);
            if (preview == null || command == preview) command.RelicReservedMemoryCount = count;
        }
    }

    public static int CountReservedRelicMemories(IEnumerable<PlayerReservedCommand> commands, string characterId)
    {
        var reservations = new HashSet<string>(System.StringComparer.Ordinal);
        if (commands == null) return 0;
        foreach (var command in commands)
            if (command?.CharacterId == characterId && IsRelicMemory(command))
                reservations.Add(command.ReservationId);
        return reservations.Count;
    }

    private static int RelicMemoryCostDelta(PlayerReservedCommand command, int slot)
    {
        if (!IsRelicMemory(command) || slot < 0) return 0;
        int result = 0;
        if (slot % 2 == 0 && MemoryHasBuff(command))
            result += SumConfiguredEffectValues(command.UserRuntime, OddBuffCost, command.CostRelicResults);
        if (slot % 2 == 1 && MemoryHasDamage(command))
            result += SumConfiguredEffectValues(command.UserRuntime, EvenDamageCost, command.CostRelicResults);
        return result;
    }

    private static int RelicMemoryValueDelta(CharacterRuntimeData runtime, PlayerReservedCommand c, SkillEffectEntry e, List<BattleRelicEffectResult> results = null)
    {
        if (!IsRelicMemory(c)) return 0;
        int delta = 0;
        if (RelicEffectRules.WasSlotUsed(runtime.RelicPreviousMemorySlotMask, c.TimelineSlotIndex))
            delta += SumConfiguredEffectValues(runtime, PreviousSlotValue, results);
        if (c.TimelineSlotIndex == 2 &&
            DataManager.Instance?.EffectDatabase?.Get(e.EffectId)?.EffectType == EffectType.Harmful)
            delta += SumConfiguredEffectValues(runtime, Slot3Debuff, results);
        if (IsPlayerDamageEffect(e.EffectId) && !c.RelicHasOtherAllyReservation)
            delta += SumConfiguredEffectValues(runtime, AloneDamage, results);
        return delta;
    }

    public static int RelicEffectRepeatCount(PlayerReservedCommand c)
    {
        return IsRelicMemory(c) && c.TimelineSlotIndex == 2 && c.RelicFirstMemoryInSlot
            ? 1 + Mathf.Max(0, SumConfiguredEffectValues(c.UserRuntime, Slot3Repeat)) : 1;
    }

    public static int ModifyFirstMemoryArmor(BattleEffectContext context, CharacterRuntimeData target, int value)
    {
        if (target == null || value <= 0 || !IsRelicMemory(context?.PlayerCommand) || target.RelicMemoryArmorGained) return value;
        target.RelicMemoryArmorGained = true;
        int result = RelicEffectRules.ApplyFirstArmor(value, SumConfiguredEffectValues(target, FirstArmorMultiplier), false);
        PublishRelicResult(target, FirstArmorMultiplier, "E_Armor", result - value);
        return result;
    }

    private static void BeginRelicTurn(CharacterRuntimeData runtime)
    {
        if (!runtime.IsDead && runtime.RelicPendingArmor > 0)
        {
            ApplyTurnStartArmor(runtime, runtime.RelicPendingArmor);
            if (!runtime.RelicDealtDamage)
                PublishRelicResult(runtime, NoDamageDealtArmor, "E_Armor", SumConfiguredEffectValues(runtime, NoDamageDealtArmor));
            if (runtime.RelicLostHP)
                PublishRelicResult(runtime, HpLostArmor, "E_Armor", SumConfiguredEffectValues(runtime, HpLostArmor));
        }
        runtime.RelicPendingArmor = 0;
        runtime.RelicPreviousMemorySlotMask = runtime.RelicUsedMemorySlotMask;
        runtime.RelicUsedMemorySlotMask = 0;
        runtime.RelicMemoryUseCounts = new int[5];
        runtime.RelicAllyArmorAwardCounts = new int[5];
        runtime.RelicDealtDamage = false;
        runtime.RelicLostHP = false;
        runtime.RelicMemoryArmorGained = false;
    }

    public static void CaptureRelicTurnEndMana()
    {
        foreach (var runtime in GetCurrentPartyRuntimeData())
            runtime.RelicTurnEndMana = Mathf.Max(0, runtime.CurrentCost);
    }

    private static void EndRelicTurn(CharacterRuntimeData runtime)
    {
        if (runtime.IsDead) { runtime.RelicPendingArmor = 0; return; }
        runtime.RelicPendingArmor = (!runtime.RelicDealtDamage ? SumConfiguredEffectValues(runtime, NoDamageDealtArmor) : 0)
            + (runtime.RelicLostHP ? SumConfiguredEffectValues(runtime, HpLostArmor) : 0);
        ApplyTurnStartArmor(runtime, Mathf.Max(0, runtime.CurrentCost - runtime.ReservedCost)
            * SumConfiguredEffectValues(runtime, EndManaArmor), EndManaArmor);
        int charge = SumConfiguredEffectValues(runtime, AllSlotsCharge);
        if (charge <= 0) return;
        var party = GetCurrentPartyRuntimeData();
        int mask = 0;
        foreach (var ally in party) mask |= ally.RelicUsedMemorySlotMask;
        if (!RelicEffectRules.AllSlotsUsed(mask)) return;
        foreach (var ally in party)
            if (!ally.IsDead) AddTemporaryStatus(ally, "E_Charge", charge, AllSlotsCharge, runtime);
    }

    public static void HandleRelicMemoryExecuted(PlayerReservedCommand command)
    {
        if (!IsRelicMemory(command) || command.UserRuntime == null || command.RelicExecutionRecorded) return;
        command.RelicExecutionRecorded = true;
        int repeats = RelicEffectRepeatCount(command) - 1;
        PublishRelicResult(command.UserRuntime, Slot3Repeat, Slot3Repeat, repeats);
        var owner = command.UserRuntime;
        int slot = command.TimelineSlotIndex;
        if (slot < 0 || slot >= 5) return;
        owner.RelicUsedMemorySlotMask |= 1 << slot;
        owner.RelicMemoryUseCounts[slot]++;
        var party = GetCurrentPartyRuntimeData();
        foreach (var ally in party)
        {
            if (ally.IsDead || ally.RelicMemoryUseCounts[slot] == 0) continue;
            bool shared = false;
            foreach (var other in party)
                if (other.CharacterId != ally.CharacterId && other.RelicMemoryUseCounts[slot] > 0) shared = true;
            if (!shared) continue;
            int count = ally.RelicMemoryUseCounts[slot] - ally.RelicAllyArmorAwardCounts[slot];
            ally.RelicAllyArmorAwardCounts[slot] = ally.RelicMemoryUseCounts[slot];
            ApplyTurnStartArmor(ally, count * SumConfiguredEffectValues(ally, AllySlotArmor), AllySlotArmor);
        }
    }

    public static void HandleRelicMemoryCost(PlayerReservedCommand command, int hpPaid, int manaPaid,
        int resourceInternalPaid, int shieldPaid, System.Action<Relic.Gameplay.Monster.MonsterUnit> onKilled = null)
    {
        if (command?.UserRuntime == null) return;
        PublishCommandRelicResults(command, true);
        if (!IsRelicMemory(command)) return;
        var runtime = command.UserRuntime;
        if (hpPaid > 0) runtime.RelicLostHP = true;
        bool karma = UniqueResourceRuntimeUtility.IsKarma(runtime);
        int resourcePaid = karma ? resourceInternalPaid / KarmaFixedPoint.UnitsPerDisplayValue : resourceInternalPaid;
        int threshold = SumConfiguredEffectValues(runtime, ResourceArmorThreshold);
        if (RelicEffectRules.MeetsResourceThreshold(threshold, hpPaid, manaPaid, resourcePaid, shieldPaid))
            ApplyTurnStartArmor(runtime, SumConfiguredEffectValues(runtime, ResourceArmorAmount), ResourceArmorAmount);
        if (karma && resourceInternalPaid > 0)
            ApplyTurnStartArmor(runtime, RelicEffectRules.KarmaArmor(resourceInternalPaid,
                SumConfiguredEffectValues(runtime, KarmaCostArmor)), KarmaCostArmor);
        int damage = hpPaid > 0 ? SumConfiguredEffectValues(runtime, HpCostDamage) : 0;
        if (damage <= 0) return;
        var enemies = Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsSortMode.None);
        System.Array.Sort(enemies, (a, b) => string.CompareOrdinal(a.RuntimeData?.RuntimeId, b.RuntimeData?.RuntimeId));
        foreach (var enemy in enemies)
        {
            if (enemy.RuntimeData == null || enemy.RuntimeData.IsDead) continue;
            int before = enemy.RuntimeData.CurrentHP + enemy.RuntimeData.CurrentShield;
            BattleEffectUtility.DamageMonster(enemy, damage);
            PublishRelicResult(runtime, HpCostDamage, "E_Strike",
                before - enemy.RuntimeData.CurrentHP - enemy.RuntimeData.CurrentShield, enemy.RuntimeData.RuntimeId, true);
            if (enemy.RuntimeData.CurrentHP + enemy.RuntimeData.CurrentShield < before) runtime.RelicDealtDamage = true;
            if (enemy.RuntimeData.IsDead) onKilled?.Invoke(enemy);
        }
    }

    public static int ReduceAllRelicDamage(CharacterRuntimeData runtime, int damage)
    {
        int result = RelicEffectRules.ReduceDamage(damage, SumConfiguredEffectValues(runtime, FlatDamageReduction));
        PublishRelicResult(runtime, FlatDamageReduction, FlatDamageReduction, damage - result);
        return result;
    }

    public static void PublishRelicManaRegeneration(CharacterRuntimeData runtime, int actualRecovery)
    {
        int remaining = Mathf.Max(0, actualRecovery);
        foreach (var effect in CollectConfiguredEquipmentEffects(runtime))
        {
            if (effect.Entry.EffectId != CostRecoveryDeltaEffectId &&
                !(effect.Entry.EffectId == HighHpCostRecoveryDeltaEffectId && ShouldApplyHighHp(runtime))) continue;
            int amount = Mathf.Min(remaining, Mathf.Max(0, GetRepeatedEntryValue(effect.Entry)));
            PublishRelicResult(runtime, effect.SourceId, "ManaRecovery", amount);
            remaining -= amount;
        }
    }

    public static int GetRelicRestFlatHeal(CharacterRuntimeData runtime) =>
        Mathf.Max(0, SumConfiguredEffectValues(runtime, RestFlatHeal));
}
