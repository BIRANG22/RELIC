using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

// Configuration stays in Effect/Relic. Mutable history belongs to the character snapshot.
public static partial class BattleEquipmentEffectService
{
    public static void PublishRelicResult(CharacterRuntimeData owner, string sourceId, string effectId,
        int amount, string targetId = null, bool enemy = false, int sourceContribution = -1)
    {
        if (owner == null || amount == 0 || string.IsNullOrEmpty(sourceId) ||
            IsAlwaysAppliedRelicModifier(sourceId) || IsAlwaysAppliedRelicModifier(effectId))
            return;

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
                targetId ?? owner.CharacterId, effectId, amount, enemy, owner.CharacterId, sourceContribution));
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
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (command == null) return;
        var results = costs ? command.CostRelicResults : command.PendingRelicResults;
        foreach (var result in results)
            if (!IsAlwaysAppliedRelicModifier(result.EffectId) &&
                command.PresentedRelicResults.Add(result.RelicId + "|" + result.EffectId))
                BattleRelicEffectEvents.Publish(result);
        results.Clear();
    }

    // These rules modify a stat, cost, or outcome continuously while equipped.
    // Keep the calculation, but omit the activation notification.
    private static bool IsAlwaysAppliedRelicModifier(string effectId) =>
        effectId is MaxHpEffectId or MaxCostEffectId or MoveValueEffectId or CostRecoveryDeltaEffectId or
            RangeDeltaEffectId or AttackValueDeltaEffectId or AttackCountDeltaEffectId or
            AttackResourceCostDeltaEffectId or "E_Attack_Cost_Delta" or
            BuffValueDeltaEffectId or DebuffValueDeltaEffectId or BuffCostDeltaEffectId or DebuffCostDeltaEffectId or
            MoveCostDeltaEffectId or MoveCostZeroEffectId or ExclusiveFreeMove or
            ArmorGainDeltaEffectId or ArmorGainPercentEffectId or FlatDamageReduction or
            ForcedMoveImmuneEffectId or CrashDamageImmuneEffectId or GridEffectImmuneEffectId or HealingBlockedEffectId;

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
            BattleDamageTextPopupUI.ShowCostRecovery(runtime.CharacterId, gained);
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
    public const string PreviousSlotValue = "E_Previous_Turn_Memory_Slot_Damage_Delta";
    public const string AllySlotArmor = "E_Ally_Same_Slot_Memory_Armor";
    public const string StartHalfKarma = "E_Battle_Start_Karma_Recovery";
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
        if (IsPlayerDamageEffect(e.EffectId) && RelicEffectRules.WasSlotUsed(runtime.RelicPreviousMemorySlotMask, c.TimelineSlotIndex))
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
        if (!IsRelicMemory(c)) return 1;
        int repeats = c.TimelineSlotIndex == 2 && c.RelicFirstMemoryInSlot
            ? Mathf.Max(0, SumConfiguredEffectValues(c.UserRuntime, Slot3Repeat)) : 0;
        if (UsesUniqueResource(c.SkillData))
            repeats = RuneEffectRules.SaturatingAdd(repeats,
                Mathf.Max(0, SumConfiguredEffectValues(c.UserRuntime, UniqueSkillCountDeltaEffectId)));
        return RuneEffectRules.SaturatingAdd(1, repeats);
    }

    public static int ModifyFirstMemoryArmor(BattleEffectContext context, CharacterRuntimeData target, int value)
    {
        if (target == null || value <= 0 || !IsRelicMemory(context?.PlayerCommand) || target.RelicMemoryArmorGained) return value;
        target.RelicMemoryArmorGained = true;
        int result = RelicEffectRules.ApplyFirstArmor(value, SumConfiguredEffectValues(target, FirstArmorMultiplier), false);
        PublishRelicResult(target, FirstArmorMultiplier, "E_Armor",
            Relic.Gameplay.Battle.BattleGainRules.AvailableShieldGain(target, result) -
            Relic.Gameplay.Battle.BattleGainRules.AvailableShieldGain(target, value));
        return result;
    }

    private static void BeginRelicTurn(CharacterRuntimeData runtime)
    {
        if (!runtime.IsDead && runtime.RelicPendingSwift > 0)
            AddTemporaryStatus(runtime, "E_Swift", runtime.RelicPendingSwift, NoMoveSwift);
        runtime.RelicPendingSwift = 0;
        runtime.RelicMovedThisTurn = false;
        runtime.RelicMemoryUsedThisTurn = false;
        runtime.RelicFirstAllyBoostApplied = false;
        runtime.RelicFirstQualifyingAllyBoostApplied = false;
        runtime.RelicPartyArmorSlotMask = 0;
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
        {
            runtime.RelicTurnEndMana = Mathf.Max(0, runtime.CurrentCost);
            runtime.RelicHadBoostAtTurnEnd = GetStatusStack(runtime, "E_Boost") > 0;
        }
    }

    private static void EndRelicTurn(CharacterRuntimeData runtime)
    {
        if (runtime.IsDead) { runtime.RelicPendingArmor = 0; return; }
        runtime.RelicPendingSwift = runtime.RelicMovedThisTurn ? 0 : SumConfiguredEffectValues(runtime, NoMoveSwift);
        if (runtime.RelicHadBoostAtTurnEnd) RecoverRelicMana(runtime, EndBoostMana);
        runtime.RelicHadBoostAtTurnEnd = false;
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
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (!IsRelicMemory(command) || command.UserRuntime == null || command.RelicExecutionRecorded) return;
        command.RelicExecutionRecorded = true;
        int repeats = RelicEffectRepeatCount(command) - 1;
        PublishRelicResult(command.UserRuntime, Slot3Repeat, Slot3Repeat, repeats);
        var owner = command.UserRuntime;
        owner.RelicMemoryUsedThisTurn = true;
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
        AwardAllPartySlotArmor(party, slot);
    }

    public static void HandleRelicMemoryCost(PlayerReservedCommand command, int hpPaid, int manaPaid,
        int resourceInternalPaid, int shieldPaid, System.Action<Relic.Gameplay.Monster.MonsterUnit> onKilled = null)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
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
            BattleEffectUtility.DamageMonster(enemy, damage, showDamagePopup: false);
            PublishRelicResult(runtime, HpCostDamage, "E_Strike",
                before - enemy.RuntimeData.CurrentHP - enemy.RuntimeData.CurrentShield, enemy.RuntimeData.RuntimeId, true);
            if (enemy.RuntimeData.CurrentHP + enemy.RuntimeData.CurrentShield < before) runtime.RelicDealtDamage = true;
            if (enemy.RuntimeData.IsDead)
            {
                BattleEffectUtility.HandleRelicKill(runtime, enemy);
                onKilled?.Invoke(enemy);
            }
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

    public const string SoloFirstSlotDamage = "E_Slot1_Only_Self_Memory_Damage_Delta";
    public const string PartySlotArmor = "E_All_Allies_Same_Slot_Memory_Party_Armor";
    public const string FirstMoveFree = "E_First_Move_Cost_Zero";
    public const string NoMoveSwift = "E_No_Move_Previous_Turn_Swift";
    public const string KnockbackVulnerable = "E_Knockback_Enemy_Vulnerable";
    public const string GrabArmor = "E_Grab_Enemy_Armor";
    public const string LowAllyHeal = "E_Low_HP_Ally_Memory_Heal_Delta";
    public const string LowAllyHealThreshold = "E_Ally_Heal_HP_Threshold_Percent";
    public const string InjuredAllyHeal = "E_HP_Lost_This_Turn_Ally_Heal_Delta";
    public const string PoisonedKillPoison = "E_Kill_Poisoned_All_Enemy_Poison";
    public const string BleedingKillHeal = "E_Kill_Bleeding_Heal";
    public const string FirstVulnerableMultiplier = "E_First_Memory_Vulnerable_Multiplier";
    public const string WeakenedDamageReduction = "E_Weakened_Enemy_Damage_Reduction";
    public const string SmiteArmor = "E_Smite_Consumed_Armor";
    public const string EndBoostMana = "E_End_Turn_Has_Boost_Mana_Recovery";
    public const string FirstAllyBoostDelta = "E_First_Ally_Boost_Per_Turn_Value_Delta";
    public const string FirstAllyBoostCharge = "E_First_Ally_Boost_Threshold_Per_Turn_Charge";
    public const string KillMana = "E_Kill_Enemy_Mana_Recovery";
    public const string PoisonApplyDelta = "E_Poison_Apply_Value_Delta";
    public const string KnockbackBleed = "E_Knockback_Bleeding_Enemy_Bleed";
    public const string HealAllyMana = "E_Heal_Other_Ally_Mana_Recovery";
    public const string HighHpFirstMemoryCost = "E_High_HP_First_Memory_Per_Turn_Cost_Delta";

    public static CharacterRuntimeData FindRelicOwner(string characterId)
    {
        if (string.IsNullOrEmpty(characterId)) return null;
        var store = DataManager.Instance?.CharacterRuntimeStore;
        return store != null && store.TryGet(characterId, out var runtime) ? runtime : null;
    }

    public static bool MeetsRelicHealthThreshold(int hp, int maxHp, int threshold) =>
        hp > 0 && maxHp > 0 && threshold > 0 && (long)hp * 100 <= (long)maxHp * threshold;

    public static bool CanApplySoloSlotDamage(PlayerReservedCommand command) =>
        IsRelicMemory(command) && command.TimelineSlotIndex == 0 && !command.RelicHasOtherAllyReservation;

    public static int ResolveRelicAllyBoostCharge(int appliedBoost, int threshold, int charge, bool alreadyApplied) =>
        !alreadyApplied && appliedBoost >= System.Math.Max(1, threshold) ? System.Math.Max(0, charge) : 0;

    public static bool TryRecordRelicKill(CharacterRuntimeData owner, MonsterRuntimeData victim)
    {
        if (owner == null || owner.IsDead || victim == null || !victim.IsDead ||
            string.IsNullOrEmpty(owner.CharacterId) || string.IsNullOrEmpty(victim.RuntimeId) ||
            !string.IsNullOrEmpty(victim.RelicDefeatedByCharacterId)) return false;
        victim.RelicDefeatedByCharacterId = owner.CharacterId;
        return true;
    }

    public static bool AllLivingAlliesUsedSlot(IReadOnlyList<CharacterRuntimeData> party, int slot)
    {
        if (party == null || slot < 0 || slot >= 5) return false;
        bool any = false;
        foreach (var ally in party)
        {
            if (ally == null || ally.IsDead) continue;
            any = true;
            if (!RelicEffectRules.WasSlotUsed(ally.RelicUsedMemorySlotMask, slot)) return false;
        }
        return any;
    }

    private static void AwardAllPartySlotArmor(IReadOnlyList<CharacterRuntimeData> party, int slot)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (!AllLivingAlliesUsedSlot(party, slot)) return;
        foreach (var owner in party)
        {
            if (owner == null || owner.IsDead || (owner.RelicPartyArmorSlotMask & (1 << slot)) != 0) continue;
            int armor = SumConfiguredEffectValues(owner, PartySlotArmor);
            if (armor <= 0) continue;
            owner.RelicPartyArmorSlotMask |= 1 << slot;
            foreach (var ally in party)
            {
                if (ally == null || ally.IsDead) continue;
                int gained = ModifyArmorGainForPlayer(ally, armor);
                gained = Relic.Gameplay.Battle.BattleGainRules.AddShield(ally, gained);
                PublishRelicResult(owner, PartySlotArmor, "E_Armor", gained, ally.CharacterId);
            }
        }
    }

    public static int ModifyRelicPoisonApplication(CharacterRuntimeData owner, int total)
    {
        if (owner == null || owner.IsDead || total <= 0) return total;
        return RuneEffectRules.SaturatingAdd(total, Mathf.Max(0, SumConfiguredEffectValues(owner, PoisonApplyDelta)));
    }

    public static int ModifyRelicVulnerableApplication(BattleEffectContext context, int value)
    {
        var owner = context?.PlayerCaster?.RuntimeData;
        if (owner == null || value <= 0 || context.Count <= 0 || context.MonsterTarget?.RuntimeData == null ||
            context.MonsterTarget.RuntimeData.IsDead || context.EffectId != "E_Vulnerable" ||
            !IsRelicMemory(context.PlayerCommand) || owner.RelicFirstVulnerableApplied) return value;
        int multiplier = SumConfiguredEffectValues(owner, FirstVulnerableMultiplier);
        return multiplier > 1 ? value * multiplier : value;
    }

    // Called only after an application succeeds. Preview never consumes the flags.
    public static void RecordRelicVulnerableApplication(BattleEffectContext context, int before)
    {
        var owner = context?.PlayerCaster?.RuntimeData;
        if (owner == null || context.EffectId != "E_Vulnerable" || !IsRelicMemory(context.PlayerCommand) ||
            owner.RelicFirstVulnerableApplied || context.MonsterTarget?.RuntimeData == null) return;
        int after = RelicStatusStack(context.MonsterTarget.RuntimeData.StatusEffects, "E_Vulnerable");
        if (after <= before) return;
        owner.RelicFirstVulnerableApplied = true;
        PublishRelicResult(owner, FirstVulnerableMultiplier, "E_Vulnerable", after - before,
            context.MonsterTarget.RuntimeData.RuntimeId, true);
    }

    public static int RelicStatusStack(List<StatusEffectRuntimeData> statuses, string id)
    {
        int total = 0;
        if (statuses != null) foreach (var status in statuses)
            if (status != null && status.EffectId == id) total = RuneEffectRules.SaturatingAdd(total, Mathf.Max(0, status.Stack));
        return total;
    }

    public static int ModifyRelicAllyBoost(CharacterRuntimeData owner, CharacterRuntimeData target, int total)
    {
        if (owner == null || target == null || owner.IsDead || target.IsDead || total <= 0 ||
            owner.CharacterId == target.CharacterId || owner.RelicFirstAllyBoostApplied) return total;
        return total + Mathf.Max(0, SumConfiguredEffectValues(owner, FirstAllyBoostDelta));
    }

    public static void RecordRelicAllyBoost(CharacterRuntimeData owner, CharacterRuntimeData target, int original, int actual)
    {
        if (owner == null || target == null || owner.IsDead || owner.CharacterId == target.CharacterId || actual <= 0) return;
        if (!owner.RelicFirstAllyBoostApplied)
        {
            owner.RelicFirstAllyBoostApplied = true;
            PublishRelicResult(owner, FirstAllyBoostDelta, "E_Boost", actual - original, target.CharacterId);
        }
        if (owner.RelicFirstQualifyingAllyBoostApplied) return;
        foreach (var effect in CollectConfiguredEquipmentEffects(owner))
        {
            if (effect.Entry.EffectId != FirstAllyBoostCharge) continue;
            int charge = ResolveRelicAllyBoostCharge(actual, effect.Entry.CountAmount, effect.Entry.ValueAmount, false);
            if (charge <= 0) continue;
            owner.RelicFirstQualifyingAllyBoostApplied = true;
            AddTemporaryStatus(target, "E_Charge", charge, effect.SourceId, owner);
        }
    }

    public static int ModifyRelicHealing(CharacterRuntimeData owner, CharacterRuntimeData target, int value, bool memory)
    {
        if (owner == null || target == null || owner.IsDead || target.IsDead || value <= 0) return value;
        int result = value;
        if (memory && MeetsRelicHealthThreshold(target.CurrentHP, target.MaxHP, SumConfiguredEffectValues(owner, LowAllyHealThreshold)))
            result = RuneEffectRules.SaturatingAdd(result, Mathf.Max(0, SumConfiguredEffectValues(owner, LowAllyHeal)));
        if (target.RelicLostHP) result = RuneEffectRules.SaturatingAdd(result, Mathf.Max(0, SumConfiguredEffectValues(owner, InjuredAllyHeal)));
        return result;
    }

    public static void HandleRelicHealing(CharacterRuntimeData owner, CharacterRuntimeData target, int hpBefore,
        int baseHeal = 0, bool memory = false)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (owner == null || target == null || owner.IsDead || target.CurrentHP <= hpBefore) return;
        HandleSelfHealing(owner, target, hpBefore, target.CurrentHP - hpBefore);
        int bonus = Mathf.Max(0, target.CurrentHP - hpBefore - baseHeal);
        if (memory && MeetsRelicHealthThreshold(hpBefore, target.MaxHP, SumConfiguredEffectValues(owner, LowAllyHealThreshold)))
        {
            int amount = Mathf.Min(bonus, Mathf.Max(0, SumConfiguredEffectValues(owner, LowAllyHeal)));
            PublishRelicResult(owner, LowAllyHeal, "E_Cure", amount, target.CharacterId);
            bonus -= amount;
        }
        if (target.RelicLostHP)
            PublishRelicResult(owner, InjuredAllyHeal, "E_Cure",
                Mathf.Min(bonus, Mathf.Max(0, SumConfiguredEffectValues(owner, InjuredAllyHeal))), target.CharacterId);
        if (owner.CharacterId != target.CharacterId) RecoverRelicMana(owner, HealAllyMana);
    }

    public static int ReduceWeakenedEnemyDamage(BattleEffectContext context, int damage)
    {
        var target = context?.PlayerTarget?.RuntimeData;
        if (target == null || !HasStatus(context.MonsterCaster?.RuntimeData?.StatusEffects, "E_Weaken")) return damage;
        int reduced = Mathf.Max(0, damage - SumConfiguredEffectValues(target, WeakenedDamageReduction));
        if (context.IsApplyingEffect) PublishRelicResult(target, WeakenedDamageReduction, WeakenedDamageReduction, damage - reduced);
        return reduced;
    }

    public static void HandleRelicForcedMove(BattleEffectContext context)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        var owner = context?.PlayerCaster?.RuntimeData;
        var enemy = context?.MonsterTarget;
        if (owner == null || owner.IsDead || enemy?.RuntimeData == null || enemy.RuntimeData.IsDead) return;
        if (context.EffectId == "E_Grab") ApplyTurnStartArmor(owner, SumConfiguredEffectValues(owner, GrabArmor), GrabArmor);
        if (context.EffectId != "E_Knockback") return;
        ApplyRelicEnemyStatus(owner, enemy, "E_Vulnerable", SumConfiguredEffectValues(owner, KnockbackVulnerable), KnockbackVulnerable);
        if (HasStatus(enemy.RuntimeData.StatusEffects, "E_Bleed"))
            ApplyRelicEnemyStatus(owner, enemy, "E_Bleed", SumConfiguredEffectValues(owner, KnockbackBleed), KnockbackBleed);
    }

    private static void ApplyRelicEnemyStatus(CharacterRuntimeData owner, Relic.Gameplay.Monster.MonsterUnit target,
        string status, int amount, string source)
    {
        if (target?.RuntimeData == null || amount <= 0) return;
        int before = RelicStatusStack(target.RuntimeData.StatusEffects, status);
        if (BattleEffectUtility.AddStatusToMonster(target, status, amount, 1, owner))
            PublishRelicResult(owner, source, status, RelicStatusStack(target.RuntimeData.StatusEffects, status) - before, target.RuntimeData.RuntimeId, true);
    }

    public static bool HandleRelicKill(CharacterRuntimeData owner, MonsterRuntimeData victim,
        IReadOnlyList<MonsterRuntimeData> enemies, bool wasBleeding = false)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (!TryRecordRelicKill(owner, victim)) return false;
        owner.RelicDealtDamage = true;
        RecoverUniqueResource(owner, Mathf.Max(0, SumConfiguredEffectValues(owner, RuneKillUniqueResourceEffectId)));
        RecoverRelicMana(owner, KillMana);
        if (wasBleeding || HasStatus(victim.StatusEffects, "E_Bleed"))
        {
            int heal = Mathf.Max(0, SumConfiguredEffectValues(owner, BleedingKillHeal));
            heal = ModifyRelicHealing(owner, owner, heal, false);
            if (heal > 0 && !ShouldBlockPlayerHealing(owner))
            {
                int armor = GetOverhealArmorAmount(owner, heal);
                if (armor > 0) ApplyTurnStartArmor(owner, armor, BleedingKillHeal);
                else
                {
                    int before = owner.CurrentHP;
                    owner.CurrentHP = Mathf.Min(owner.MaxHP, RuneEffectRules.SaturatingAdd(owner.CurrentHP, heal));
                    HandleSelfHealing(owner, owner, before, owner.CurrentHP - before);
                    PublishRelicResult(owner, BleedingKillHeal, "E_Cure", owner.CurrentHP - before);
                }
            }
        }
        int poison = HasStatus(victim.StatusEffects, "E_Poison") ? SumConfiguredEffectValues(owner, PoisonedKillPoison) : 0;
        if (poison <= 0 || enemies == null) return true;

        foreach (var enemy in enemies)
        {
            if (enemy == null || enemy.IsDead || string.IsNullOrEmpty(enemy.RuntimeId)) continue;
            var application = ApplyPoisonState(owner, enemy, poison);
            if (!application.Applied) continue;
            int total = application.ActualAmount;
            HandlePoisonApplied(owner, total);
            BattleDamageTextPopupUI.ShowMonsterStatusChange(enemy.RuntimeId, "E_Poison", total);
            PublishRelicResult(owner, PoisonedKillPoison, "E_Poison", total, enemy.RuntimeId, true, application.BaseAmount);
            PublishRelicResult(owner, PoisonApplyDelta, "E_Poison", application.RelicAmount, enemy.RuntimeId, true);
        }
        return true;
    }
}
