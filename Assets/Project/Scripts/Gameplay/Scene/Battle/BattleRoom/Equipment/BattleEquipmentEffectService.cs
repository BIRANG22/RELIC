using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using UnityEngine;

public static partial class BattleEquipmentEffectService
{
    private const int LastTimelineSlotIndex = 4;
    private const string MoveSkillLevelOneId = "S_Move_1";
    private const string Relic06Turn2ArmorAppliedId = "Relic_06_Turn2Armor";
    private const string MaxHpEffectId = "E_Max_HP";
    private const string MaxCostEffectId = "E_Max_Cost";
    private const string MoveValueEffectId = "E_Move_Value";
    private const string CostRecoveryDeltaEffectId = "E_Cost_Recovery_Delta";
    private const string BattleStartCostEffectId = "E_Battle_Start_Cost";
    private const string BattleStartUniqueResourceEffectId = "E_Battle_Start_UniqueResource";
    private const string UniqueResourceGainIfEmptyDeltaEffectId = "E_UniqueResource_Gain_If_Empty_Delta";
    private const string UniqueResourceMinUseDeltaEffectId = "E_UniqueResource_Min_Use_Delta";
    private const string UniqueResourceOverflowToCostEffectId = "E_UniqueResource_Overflow_To_Cost";
    private const string UniqueResourceMaxSkillCostDeltaEffectId = "E_UniqueResource_Max_Skill_Cost_Delta";
    private const string UniqueResource3TurnStartAimingEffectId = "E_UniqueResource3_Turn_Start_Aiming";
    private const string UniqueResource3TurnStartArmorEffectId = "E_UniqueResource3_Turn_Start_Armor";
    private const string UniqueResource3TurnStartBoostEffectId = "E_UniqueResource3_Turn_Start_Boost";
    private const string UniqueResource5TurnStartBoostEffectId = "E_UniqueResource5_Turn_Start_Boost";
    private const string RangeDeltaEffectId = "E_Range_Delta";
    private const string FirstMoveCostDeltaEffectId = "E_First_Move_Cost_Delta";
    private const string MoveCostDeltaEffectId = "E_Move_Cost_Delta";
    private const string ArmorGainDeltaEffectId = "E_Armor_Gain_Delta";
    private const string ArmorGainPercentEffectId = "E_Armor_Gain_Percent";
    private const string AttackResourceCostDeltaEffectId = "E_Attack_Resource_Cost_Delta";
    private const string BuffCostDeltaEffectId = "E_Buff_Cost_Delta";
    private const string DebuffCostDeltaEffectId = "E_Debuff_Cost_Delta";
    private const string MoveCostZeroEffectId = "E_Move_Cost_Zero";
    private const string BlockedSlotMaskEffectId = "E_Blocked_Slot_Mask";
    private const string MaxRegistrableSlotCountEffectId = "E_Max_Registrable_Slot_Count";
    private const string NoMoveInSlotBuffCostDeltaEffectId = "E_No_Move_In_Slot_Buff_Cost_Delta";
    private const string AfterMoveDebuffCostDeltaEffectId = "E_After_Move_Debuff_Cost_Delta";
    private const string Slot1SkillCostDeltaEffectId = "E_Slot1_Skill_Cost_Delta";
    private const string Slot1FirstSkillCostDeltaEffectId = "E_Slot1_First_Skill_Cost_Delta";
    private const string Slot5SkillCostDeltaEffectId = "E_Slot5_Skill_Cost_Delta";
    private const string LastSlotDuplicateCostIgnoreEffectId = "E_Last_Slot_Duplicate_Cost_Ignore";
    private const string LowHpSkillCostDeltaEffectId = "E_Low_HP_Skill_Cost_Delta";
    private const string HighHpCostRecoveryDeltaEffectId = "E_High_HP_Cost_Recovery_Delta";
    private const string HighHpBuffCostDeltaEffectId = "E_High_HP_Buff_Cost_Delta";
    private const string AttackValueDeltaEffectId = "E_Attack_Value_Delta";
    private const string AttackCountDeltaEffectId = "E_Attack_Count_Delta";
    private const string RandomAttackCountDeltaEffectId = "E_Random_Attack_Count_Delta";
    private const string BuffValueDeltaEffectId = "E_Buff_Value_Delta";
    private const string DebuffValueDeltaEffectId = "E_Debuff_Value_Delta";
    private const string AfterMoveDebuffValueDeltaEffectId = "E_After_Move_Debuff_Value_Delta";
    private const string AfterMoveAttackValuePerCostEffectId = "E_After_Move_Attack_Value_Per_Cost";
    private const string Slot1AttackValueDeltaEffectId = "E_Slot1_Attack_Value_Delta";
    private const string Slot1BuffValueDeltaEffectId = "E_Slot1_Buff_Value_Delta";
    private const string Slot1DebuffValueDeltaEffectId = "E_Slot1_Debuff_Value_Delta";
    private const string Slot5AttackValueDeltaEffectId = "E_Slot5_Attack_Value_Delta";
    private const string LowHpAttackValueDeltaEffectId = "E_Low_HP_Attack_Value_Delta";
    private const string SelfBuffBlockedBuffValueDeltaEffectId = "E_Self_Buff_Blocked_Buff_Value_Delta";
    private const string FullHpBuffValueDeltaEffectId = "E_Full_HP_Buff_Value_Delta";
    private const string UniqueSkillValuePercentEffectId = "E_Unique_Skill_Value_Percent";
    private const string UniqueSkillCountDeltaEffectId = "E_Unique_Skill_Count_Delta";
    private const string Slot5AttackPierceEffectId = "E_Slot5_Attack_Pierce";
    private const string Slot1AttackKillFocusEffectId = "E_Slot1_Attack_Kill_Focus";
    private const string Slot5AttackKillCostRefundEffectId = "E_Slot5_Attack_Kill_Cost_Refund";
    private const string UniqueSkillKillFocusEffectId = "E_Unique_Skill_Kill_Focus";
    private const string DamagePoisonedFixedEffectId = "E_Damage_Poisoned_Fixed";
    private const string DamageBleedingFixedEffectId = "E_Damage_Bleeding_Fixed";
    private const string DamageVulnerableArmorEffectId = "E_Damage_Vulnerable_Armor";
    private const string DamageWeakenedArmorEffectId = "E_Damage_Weakened_Armor";
    private const string DamageNonPoisonedApplyPoisonEffectId = "E_Damage_Non_Poisoned_Apply_Poison";
    private const string AllyBuffChargeEffectId = "E_Ally_Buff_Charge";
    private const string LowHpDamageReductionPercentEffectId = "E_Low_HP_Damage_Reduction_Percent";
    private const string ForcedMoveImmuneEffectId = "E_Forced_Move_Immune";
    private const string CrashDamageImmuneEffectId = "E_Crash_Damage_Immune";
    private const string GridEffectImmuneEffectId = "E_Grid_Effect_Immune";
    private const string OverhealToArmorEffectId = "E_Overheal_To_Armor";
    private const string HealingBlockedEffectId = "E_Healing_Blocked";
    private const string NoDamagePreviousTurnSmiteEffectId = "E_No_Damage_Previous_Turn_Smite";
    private const string OnceBattleEndTurnZeroCostChargeEffectId = "E_Once_Battle_End_Turn_Zero_Cost_Charge";
    private const string OnceBattleAttackMissChargeEffectId = "E_Once_Battle_Attack_Miss_Charge";
    private const string OnceBattleFullHpTargetDamagePercentEffectId = "E_Once_Battle_Full_HP_Target_Damage_Percent";
    private const string DamageTakenThisTurnStateId = "State_DamageTakenThisTurn";
    private const string TurnStartArmorEffectId = "E_Turn_Start_Armor";
    private const string TurnStartArmorPerUsedSlotEffectId = "E_Turn_Start_Armor_Per_Used_Slot";
    private const string TurnStartArmorPerEmptySlotEffectId = "E_Turn_Start_Armor_Per_Empty_Slot";
    private const string TurnStartChargeEffectId = "E_Turn_Start_Charge";
    private const string TurnStartFocusEffectId = "E_Turn_Start_Focus";
    private const string TurnStartCostRecoveryEffectId = "E_Turn_Start_Cost_Recovery";
    private const string TurnStartUniqueResourceRecoveryEffectId = "E_Turn_Start_Unique_Resource_Recovery";
    private const string TurnStartSwiftEffectId = "E_Turn_Start_Swift";
    private const string TurnStartBoostEffectId = "E_Turn_Start_Boost";
    private const string TurnStartSmiteEffectId = "E_Turn_Start_Smite";
    private const string TurnStartLifestealEffectId = "E_Turn_Start_Lifesteal";
    private const string LifestealEffectId = "E_Lifesteal";
    private const string TurnStartSmiteIfSlotsEmptyMaskEffectId = "E_Turn_Start_Smite_If_Slots_Empty_Mask";
    private const string TurnStartBoostIfSlotsEmptyMaskEffectId = "E_Turn_Start_Boost_If_Slots_Empty_Mask";
    private const string TurnStartBoostIfOneAttackCommandEffectId = "E_Turn_Start_Boost_If_One_Attack_Command";
    private const string TurnStartBoostIfAttackCountAtLeastEffectId = "E_Turn_Start_Boost_If_Attack_Command_Count_At_Least";
    private const string TurnStartAllEnemyVulnerableEffectId = "E_Turn_Start_All_Enemy_Vulnerable";
    private const string TurnStartAllEnemyWeakenEffectId = "E_Turn_Start_All_Enemy_Weaken";
    private const string TurnStartAllEnemyPoisonEffectId = "E_Turn_Start_All_Enemy_Poison";
    private const string TurnStartAllEnemyBleedEffectId = "E_Turn_Start_All_Enemy_Bleed";
    private const string CollisionTargetDamageDeltaEffectId = "E_Collision_Target_Damage_Delta";
    private const string CollisionChargeEffectId = "E_Collision_Charge";
    private const string CollisionKillFocusEffectId = "E_Collision_Kill_Focus";
    private const string RestHealPercentBonusEffectId = "E_Rest_Heal_Percent_Bonus";
    private const string ShopPriceDiscountPercentEffectId = "E_Shop_Price_Discount_Percent";
    private const string BattleRewardCurrencyPercentEffectId = "E_Battle_Reward_Currency_Percent";
    private const string BattleEndHealEffectId = "E_Battle_End_Heal";
    private const string HealValueDeltaEffectId = "E_Heal_Value_Delta";
    private const string SkillArmorValueDeltaEffectId = "E_Skill_Armor_Value_Delta";
    private const string PoisonValueDeltaEffectId = "E_Poison_Value_Delta";
    private const string BleedValueDeltaEffectId = "E_Bleed_Value_Delta";
    private const string ExplorationStartUniqueResourceEffectId = "E_Exploration_Start_Unique_Resource";
    private const string UniqueResourceMaxReachedBoostEffectId = "E_Unique_Resource_Max_Reached_Boost";
    private const string UniqueResourceMaxReachedSmiteEffectId = "E_Unique_Resource_Max_Reached_Smite";
    private const string UniqueResourceMaxReachedCostRecoveryEffectId = "E_Unique_Resource_Max_Reached_Cost_Recovery";
    private const string UniqueResourceMaxReachedArmorEffectId = "E_Unique_Resource_Max_Reached_Armor";
    private const string UniqueResourceMaxReachedSelfLowestAllyArmorEffectId = "E_Unique_Resource_Max_Reached_Self_Lowest_Ally_Armor";
    private const string RuneTargetDamageValueDeltaEffectId = "E_Rune_Target_Damage_Value_Delta";
    private const string RuneTargetKnockbackValueDeltaEffectId = "E_Rune_Target_Knockback_Value_Delta";
    private const string RuneTargetAttackCountDeltaEffectId = "E_Rune_Target_Attack_Count_Delta";
    private const string RuneTargetSkillCostDeltaEffectId = "E_Rune_Target_Skill_Cost_Delta";
    private const string RuneTargetArmorMultiplierEffectId = "E_Rune_Target_Armor_Multiplier";
    private const string RuneTargetBoostValueDeltaEffectId = "E_Rune_Target_Boost_Value_Delta";
    private const string RuneTargetHealValueDeltaEffectId = "E_Rune_Target_Heal_Value_Delta";
    private const string RuneTargetRangeExpandEffectId = "E_Rune_Target_Range_Expand";
    private const string RuneArmorThresholdSmiteEffectId = "E_Rune_Armor10_Smite";
    private const string RuneTurnStartLoseHpBoostEffectId = "E_Rune_Turn_Start_Lose_HP_Boost";
    private const string RuneLowHpDamagePercentEffectId = "E_Rune_Low_HP_Damage_Percent";
    private const string RuneFirstRegisteredAttackCountEffectId = "E_Rune_First_Registered_Skill_Attack_Count";
    private const string RuneMultiHitDamageDeltaEffectId = "E_Rune_Multi_Hit_Damage_Delta";
    private const string RunePierceHitBleedEffectId = "E_Rune_Pierce_Hit_Bleed";
    private const string RuneSingleTargetDamageDeltaEffectId = "E_Rune_Single_Target_Damage_Delta";
    private const string RuneKillUniqueResourceEffectId = "E_Rune_Kill_Unique_Resource";
    private const string RuneMaxResourceAllEnemyVulnerableEffectId = "E_Rune_Max_Unique_Resource_All_Enemy_Vulnerable";
    private const string RuneConsecutiveAttackFinalPierceEffectId = "E_Rune_Consecutive_Attack_Final_Pierce";
    private const string RuneStatusApplyArmorEffectId = "E_Rune_Status_Apply_Armor";
    private const string RuneAdjacentAllyBuffDeltaEffectId = "E_Rune_Adjacent_Ally_Buff_Delta";
    private const string RuneDebuffApplyPoisonEffectId = "E_Rune_Debuff_Apply_Poison";
    private const string RuneZeroManaNextFirstSkillFreeEffectId = "E_Rune_Zero_Mana_Next_First_Skill_Free";
    private const string RuneTurnStartAdjacentAllyHealEffectId = "E_Rune_Turn_Start_Adjacent_Ally_Heal";
    private const string RuneHighHpHealRemoveFirstDebuffEffectId = "E_Rune_High_HP_Heal_Remove_First_Debuff";
    private const string MoveFirstAttackPowerEffectId = "E_Move_First_Attack_Power";
    private const string PoisonApplyDoubleEffectId = "E_Poison_Apply_Double";
    private const string BleedingApplyDoubleEffectId = "E_Bleeding_Apply_Double";
    private const string MaxHpUpEffectId = "E_Max_HP_Up";
    private const string KillHealEffectId = "E_Kill_Heal";
    private const string SkillResourceGainUpEffectId = "E_Skill_Resource_Gain_Up";
    private const string BuffApplyDoubleEffectId = "E_Buff_Apply_Double";
    private const string MovePointUpEffectId = "E_Move_Point_Up";
    private const string MoveFirstAttackReadyStateId = "State_MoveFirstAttackPowerReady";
    private const string SmiteConsumedThisTurnStateId = "State_SmiteConsumedThisTurn";
    private const string SpiderWebMoveCostPenaltyEffectId = "E_Spider_Web";
    private const int SpiderWebActiveTurnCount = 1;
    public const int SpiderWebCostMultiplier = 2;

    private readonly struct EquipmentEffectEntry
    {
        public readonly string SourceId;
        public readonly SkillEffectEntry Entry;

        public EquipmentEffectEntry(string sourceId, SkillEffectEntry entry)
        {
            SourceId = sourceId;
            Entry = entry;
        }
    }

    public static void ApplyBattleStartEffects(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (runtime == null)
            return;

        ResetBattleOnlyEffectState(runtime);

        int baseMaxHP = GetRunAdjustedBaseMaxHP(runtime, masterData);

        int previousMaxHP = runtime.MaxHP > 0
            ? runtime.MaxHP
            : baseMaxHP;

        bool wasDead = runtime.CurrentHP <= 0;
        bool shouldFillHP = !wasDead && runtime.CurrentHP >= previousMaxHP;

        runtime.MaxHP = BattleErosionEffectService.ApplyPercent(
            Mathf.Max(1, baseMaxHP + GetMaxHPBonus(runtime, baseMaxHP)),
            BattleErosionEffectService.GetValue(BattleErosionEffectService.PartyMaxHPPercent),
            1);

        if (wasDead)
            runtime.CurrentHP = 1;
        else if (shouldFillHP)
            runtime.CurrentHP = runtime.MaxHP;
        else
            runtime.CurrentHP = Mathf.Clamp(runtime.CurrentHP, 1, runtime.MaxHP);

        int baseMaxCost = GetRunAdjustedBaseMaxCost(runtime, masterData);

        runtime.MaxCost = Mathf.Max(0, baseMaxCost + GetMaxCostBonus(runtime));
        runtime.CurrentCost = Mathf.Max(0, runtime.MaxCost + GetBattleStartCostBonus(runtime));

        int maxResource = masterData != null
            ? Mathf.Max(0, masterData.MaxResource)
            : UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime);
        int explorationStartResource = ConsumeExplorationStartUniqueResource(runtime);
        if (explorationStartResource > 0)
        {
            int previousResource = UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime);
            ApplyUniqueResourceGainSideEffects(
                runtime, explorationStartResource, previousResource, maxResource);
            UniqueResourceRuntimeUtility.AddDisplay(runtime, explorationStartResource, maxResource);
        }

        int battleStartResource = GetBattleStartUniqueResource(runtime, masterData);
        UniqueResourceRuntimeUtility.SetAtLeastDisplay(runtime, battleStartResource, maxResource);
        int addedHalfKarma = KarmaFixedPoint.AddHalfUnits(runtime, SumConfiguredEffectValues(runtime, StartHalfKarma) * KarmaFixedPoint.UnitsPerDisplayValue,
            maxResource, UniqueResourceRuntimeUtility.IsKarma(runtime));
        PublishRelicResult(runtime, StartHalfKarma, StartHalfKarma, addedHalfKarma);
        runtime.CurrentMoveLevel = Mathf.Max(0, GetEffectiveMoveValue(runtime, masterData));
        SyncMoveSkillForMoveValue(runtime);
        runtime.ClearReservedCosts();
    }

    public static void SyncMoveSkillForMoveValue(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return;

        runtime.MoveSkillId = MoveSkillLevelOneId;
    }

    public static int GetEffectiveMaxHP(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int baseMaxHP = GetRunAdjustedBaseMaxHP(runtime, masterData);

        return BattleErosionEffectService.ApplyPercent(
            Mathf.Max(1, baseMaxHP + GetMaxHPBonus(runtime, baseMaxHP)),
            BattleErosionEffectService.GetValue(BattleErosionEffectService.PartyMaxHPPercent),
            1);
    }

    public static int GetEffectiveMaxCost(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int baseMaxCost = GetRunAdjustedBaseMaxCost(runtime, masterData);

        return Mathf.Max(0, baseMaxCost + GetMaxCostBonus(runtime));
    }

    public static int GetEffectiveCostRecovery(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int baseRecovery = masterData != null
            ? Mathf.Max(0, masterData.CostRecovery)
            : runtime != null ? Mathf.Max(0, runtime.CostRecovery) : 0;

        int bonusRecovery = runtime != null ? runtime.BonusCostRecovery : 0;

        return Mathf.Max(0, baseRecovery + bonusRecovery + GetCostRecoveryBonus(runtime));
    }

    internal static int RecoverTurnMana(CharacterRuntimeData runtime, CharacterMasterData masterData)
    {
        if (runtime == null || runtime.IsDead)
            return 0;

        if (runtime.CostRecovery <= 0)
            runtime.CostRecovery = Mathf.Max(0, masterData?.CostRecovery ?? 0);
        int maxCost = runtime.MaxCost > 0 ? runtime.MaxCost : Mathf.Max(0, masterData?.MaxCost ?? 0);
        int recovery = GetEffectiveCostRecovery(runtime, masterData) + GetStatusStack(runtime, "E_Charge");
        int before = runtime.CurrentCost;
        runtime.CurrentCost = Mathf.Min(maxCost, before + Mathf.Max(0, recovery));
        int gained = Mathf.Max(0, runtime.CurrentCost - before);
        PublishRelicManaRegeneration(runtime, gained);
        return gained;
    }

    private static int GetRunAdjustedBaseMaxHP(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int runBonus = runtime != null ? runtime.RunMaxHPBonus : 0;
        int baseMaxHP = masterData != null
            ? Mathf.Max(1, masterData.MaxHP)
            : runtime != null ? Mathf.Max(1, runtime.MaxHP - runBonus) : 1;

        return Mathf.Max(1, baseMaxHP + runBonus);
    }

    private static int GetRunAdjustedBaseMaxCost(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int runBonus = runtime != null ? runtime.RunMaxCostBonus : 0;
        int baseMaxCost = masterData != null
            ? Mathf.Max(0, masterData.MaxCost)
            : runtime != null ? Mathf.Max(0, runtime.MaxCost - runBonus) : 0;

        return Mathf.Max(0, baseMaxCost + runBonus);
    }

    public static void ResetBattleOnlyEffectState(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return;

        if (runtime.AppliedBattleEquipmentEffectIds == null)
            runtime.AppliedBattleEquipmentEffectIds = new List<string>();
        else
            runtime.AppliedBattleEquipmentEffectIds.Clear();

        runtime.RelicMovedThisTurn = false;
        runtime.RelicMemoryUsedThisTurn = false;
        runtime.RelicPendingSwift = 0;
        runtime.RelicFirstVulnerableApplied = false;
        runtime.RelicFirstAllyBoostApplied = false;
        runtime.RelicFirstQualifyingAllyBoostApplied = false;
        runtime.RelicPartyArmorSlotMask = 0;
        runtime.RelicHadBoostAtTurnEnd = false;
        runtime.RelicTurnEndMana = -1;
        runtime.RelicPreviousMemorySlotMask = 0;
        runtime.RelicUsedMemorySlotMask = 0;
        runtime.RelicPendingArmor = 0;
        runtime.RelicMemoryUseCounts = new int[5];
        runtime.RelicAllyArmorAwardCounts = new int[5];
        runtime.RelicDealtDamage = false;
        runtime.RelicLostHP = false;
        runtime.RelicMemoryArmorGained = false;
        runtime.PendingNextTurnSmiteStack = 0;
        runtime.PendingNextTurnSmiteTurn = 0;
        runtime.PendingNextTurnBoostStack = 0;
        runtime.PendingNextTurnBoostTurn = 0;

        runtime.PendingUniqueResourceMaxBoost = 0;
        runtime.PendingUniqueResourceMaxSmite = 0;
        runtime.PendingUniqueResourceMaxCostRecovery = 0;
        runtime.PendingUniqueResourceMaxArmor = 0;
        runtime.PendingUniqueResourceMaxSelfLowestAllyArmor = 0;
        runtime.RuneNextTurnFirstSkillFreePending = false;
        runtime.RuneNextTurnFirstSkillFreeActive = false;
    }

    public static void MarkMovedBeforeNextAttack(CharacterRuntimeData runtime)
    {
        if (runtime != null) runtime.RelicMovedThisTurn = true;
        if (GetStatusStack(runtime, MoveFirstAttackPowerEffectId) <= 0)
            return;

        TryMarkBattleEffectApplied(runtime, MoveFirstAttackReadyStateId);
    }

    public static bool IsMoveFirstAttackPowerReady(CharacterRuntimeData runtime)
    {
        if (GetStatusStack(runtime, MoveFirstAttackPowerEffectId) <= 0)
            return false;

        return HasBattleEffectApplied(runtime, MoveFirstAttackReadyStateId);
    }

    public static void ClearMoveFirstAttackPowerIfAttack(
        CharacterRuntimeData runtime,
        SkillMasterData skillData)
    {
        if (runtime == null || skillData == null)
            return;

        if (skillData.SkillType != SkillType.Attack)
            return;

        RemoveBattleEffectApplied(runtime, MoveFirstAttackReadyStateId);
    }

    public static bool IsSmiteReady(CharacterRuntimeData runtime)
    {
        return GetStatusStack(runtime, "E_Smite") > 0 &&
               !HasBattleEffectApplied(runtime, SmiteConsumedThisTurnStateId);
    }

    public static bool TryConsumeSmiteForAttack(CharacterRuntimeData runtime)
    {
        if (!IsSmiteReady(runtime) || runtime.StatusEffects == null)
            return false;

        for (int i = runtime.StatusEffects.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = runtime.StatusEffects[i];
            if (status == null || status.EffectId != "E_Smite" || status.Stack <= 0)
                continue;

            status.Stack--;
            if (status.Stack <= 0)
                runtime.StatusEffects.RemoveAt(i);

            BattleDamageTextPopupUI.ShowCharacterStatusChange(runtime.CharacterId, "E_Smite", -1);
            TryMarkBattleEffectApplied(runtime, SmiteConsumedThisTurnStateId);
            ApplyTurnStartArmor(runtime, SumConfiguredEffectValues(runtime, SmiteArmor), SmiteArmor);
            return true;
        }

        return false;
    }

    public static void ResetSmiteTurnUsage(CharacterRuntimeData runtime)
    {
        RemoveBattleEffectApplied(runtime, SmiteConsumedThisTurnStateId);
    }

    public static void ApplyPlayerLifesteal(BattleEffectContext context, int dealtDamage)
    {
        if (context == null ||
            context.PlayerCaster == null ||
            context.PlayerCaster.RuntimeData == null ||
            dealtDamage <= 0)
        {
            return;
        }

        if (GetStatusStack(context.PlayerCaster.RuntimeData, LifestealEffectId) <= 0)
            return;

        int healAmount = Mathf.CeilToInt(dealtDamage * 0.3f);

        if (healAmount <= 0)
            return;

        BattleEffectUtility.HealPlayer(context.PlayerCaster, healAmount, context.PlayerCaster.RuntimeData);

        // Lifesteal stacks are consumed once per executed attack action,
        // not once per damaging hit. See ConsumePlayerLifestealOnAttack.
    }

    /// <summary>
    /// 공격 행동 1회마다 흡혈을 1 감소시킵니다. 적중 및 실제 피해 여부와 무관합니다.
    /// 다단히트 공격 중에는 회복 효과를 유지하고, 행동이 끝난 뒤 한 번 소모합니다.
    /// </summary>
    public static void ConsumePlayerLifestealOnAttack(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.StatusEffects == null)
            return;

        if (BattleStatusEffectService.TryConsumeOnTrigger(runtime.StatusEffects, LifestealEffectId))
            BattleDamageTextPopupUI.ShowCharacterStatusChange(runtime.CharacterId, LifestealEffectId, -1);
    }

    public static int GetKillHealAmount(CharacterRuntimeData runtime)
    {
        int stack = GetStatusStack(runtime, KillHealEffectId);

        if (runtime == null || stack <= 0)
            return 0;

        int maxHP = Mathf.Max(0, runtime.MaxHP);

        if (maxHP <= 0)
            return 0;

        return Mathf.Max(1, Mathf.CeilToInt(maxHP * 0.05f * stack));
    }

    public static void ApplyPlayerTurnStartEffects(
        CharacterRuntimeData runtime,
        int playerTurnNumber)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (runtime == null)
            return;

        BeginRelicTurn(runtime);
        runtime.RuneNextTurnFirstSkillFreeActive = runtime.RuneNextTurnFirstSkillFreePending;
        runtime.RuneNextTurnFirstSkillFreePending = false;
        ResetSmiteTurnUsage(runtime);
        ApplyQueuedNextTurnSmite(runtime, playerTurnNumber);
        ApplyQueuedNextTurnBoost(runtime, playerTurnNumber);
        ApplyQueuedUniqueResourceMaxRuneEffects(runtime);
        ApplyConfiguredTurnStartEffects(runtime, playerTurnNumber);
        ApplyNoDamagePreviousTurnEffect(runtime, playerTurnNumber);
        ApplyRuneTurnStartEffects(runtime, playerTurnNumber);

        if (playerTurnNumber == 2 &&
            HasRelic(runtime, "Relic_06") &&
            !HasConfiguredRelicEffect(runtime, "Relic_06", TurnStartArmorEffectId) &&
            TryMarkBattleEffectApplied(runtime, Relic06Turn2ArmorAppliedId))
        {
            int gainedArmor = ModifyArmorGain(runtime, 10);
            gainedArmor = Relic.Gameplay.Battle.BattleGainRules.AddShield(runtime, gainedArmor);
            BattleDamageTextPopupUI.ShowArmorGain(runtime.CharacterId, gainedArmor);
        }
    }

    public static int GetEffectiveMoveValue(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        // 캐릭터 마스터의 기본 이동값은 더 이상 사용하지 않습니다.
        // 이동 단계는 장비/룬 등 E_Move_Value 효과의 합계로만 결정합니다.
        return Mathf.Max(0, GetMoveValueBonus(runtime));
    }

    public static int ModifyUniqueResourceGain(
        CharacterRuntimeData runtime,
        int amount)
    {
        int safeAmount = Mathf.Max(0, amount);

        if (runtime == null || safeAmount <= 0)
            return safeAmount;

        if (runtime.CurrentResource <= 0)
            safeAmount += SumConfiguredEffectValues(runtime, UniqueResourceGainIfEmptyDeltaEffectId);

        return safeAmount;
    }

    public static void ApplyUniqueResourceGainSideEffects(
        CharacterRuntimeData runtime,
        int requestedAmount,
        int previousResource,
        int maxResource)
    {
        if (runtime == null || requestedAmount <= 0 || maxResource <= 0)
            return;

        if (previousResource < maxResource &&
            previousResource + requestedAmount >= maxResource)
        {
            ApplyUniqueResourceMaxReachedRuneEffects(runtime);
            ApplyRuneMaxResourceEnemyVulnerable(runtime);
        }

        if (previousResource < maxResource)
            return;

        int costRestorePerResource = SumConfiguredEffectValues(
            runtime,
            UniqueResourceOverflowToCostEffectId);

        if (costRestorePerResource <= 0)
            return;

        int restoredCost = requestedAmount * costRestorePerResource;
        int before = runtime.CurrentCost;
        runtime.CurrentCost = Mathf.Min(Mathf.Max(0, runtime.MaxCost), Mathf.Max(0, before) + restoredCost);
        BattleDamageTextPopupUI.ShowCostRecovery(runtime.CharacterId, runtime.CurrentCost - before);
        PublishRelicResult(runtime, UniqueResourceOverflowToCostEffectId, "ManaRecovery", runtime.CurrentCost - before);
    }

    private static void ApplyRuneMaxResourceEnemyVulnerable(CharacterRuntimeData runtime)
    {
        int value = SumConfiguredEffectValues(runtime, RuneMaxResourceAllEnemyVulnerableEffectId);
        if (value <= 0)
            return;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < monsters.Length; i++)
            if (monsters[i]?.RuntimeData != null && !monsters[i].RuntimeData.IsDead)
                BattleEffectUtility.AddStatusToMonster(monsters[i], "E_Vulnerable", value, 1);
    }

    private static int ConsumeExplorationStartUniqueResource(CharacterRuntimeData runtime)
    {
        if (runtime == null ||
            string.IsNullOrWhiteSpace(runtime.CharacterId) ||
            DataManager.Instance == null ||
            DataManager.Instance.BattleRuntimeStore == null)
        {
            return 0;
        }

        int amount = SumConfiguredEffectValues(runtime, ExplorationStartUniqueResourceEffectId);
        if (amount <= 0)
            return 0;

        BattleRuntimeData battleRuntime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();
        battleRuntime.AppliedExplorationStartRuneCharacterIds ??= new List<string>();

        string characterId = runtime.CharacterId.Trim();
        if (battleRuntime.AppliedExplorationStartRuneCharacterIds.Contains(characterId))
            return 0;

        battleRuntime.AppliedExplorationStartRuneCharacterIds.Add(characterId);
        DataManager.Instance.BattleRuntimeStore.Set(battleRuntime);
        return amount;
    }

    private static void ApplyUniqueResourceMaxReachedRuneEffects(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.IsDead)
            return;

        // Rune_52 / 57 / 62 / 67 / 72
        // 카르마가 최대에 도달한 순간에는 효과를 바로 주지 않고,
        // 다음 플레이어 턴 시작 시 적용할 수치만 예약합니다.
        runtime.PendingUniqueResourceMaxBoost += Mathf.Max(
            0,
            SumConfiguredEffectValues(runtime, UniqueResourceMaxReachedBoostEffectId));

        runtime.PendingUniqueResourceMaxSmite += Mathf.Max(
            0,
            SumConfiguredEffectValues(runtime, UniqueResourceMaxReachedSmiteEffectId));

        runtime.PendingUniqueResourceMaxCostRecovery += Mathf.Max(
            0,
            SumConfiguredEffectValues(runtime, UniqueResourceMaxReachedCostRecoveryEffectId));

        runtime.PendingUniqueResourceMaxArmor += Mathf.Max(
            0,
            SumConfiguredEffectValues(runtime, UniqueResourceMaxReachedArmorEffectId));

        runtime.PendingUniqueResourceMaxSelfLowestAllyArmor += Mathf.Max(
            0,
            SumConfiguredEffectValues(runtime, UniqueResourceMaxReachedSelfLowestAllyArmorEffectId));
    }

    private static void ApplyQueuedUniqueResourceMaxRuneEffects(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.IsDead)
            return;

        int boost = runtime.PendingUniqueResourceMaxBoost;
        int smite = runtime.PendingUniqueResourceMaxSmite;
        int costRecovery = runtime.PendingUniqueResourceMaxCostRecovery;
        int armor = runtime.PendingUniqueResourceMaxArmor;
        int partyArmor = runtime.PendingUniqueResourceMaxSelfLowestAllyArmor;

        runtime.PendingUniqueResourceMaxBoost = 0;
        runtime.PendingUniqueResourceMaxSmite = 0;
        runtime.PendingUniqueResourceMaxCostRecovery = 0;
        runtime.PendingUniqueResourceMaxArmor = 0;
        runtime.PendingUniqueResourceMaxSelfLowestAllyArmor = 0;

        if (boost > 0)
            AddTemporaryStatus(runtime, "E_Boost", boost, UniqueResourceMaxReachedBoostEffectId);

        if (smite > 0)
            AddTemporaryStatus(runtime, "E_Smite", smite, UniqueResourceMaxReachedSmiteEffectId);

        if (costRecovery > 0)
        {
            int maxCost = Mathf.Max(0, runtime.MaxCost);
            int previousMana = runtime.CurrentCost;
            runtime.CurrentCost = Mathf.Min(maxCost, Mathf.Max(0, previousMana) + costRecovery);
            BattleDamageTextPopupUI.ShowCostRecovery(runtime.CharacterId, runtime.CurrentCost - previousMana);
        }

        if (armor > 0)
            AddRuneTriggeredArmor(runtime, armor);

        if (partyArmor > 0)
        {
            AddRuneTriggeredArmor(runtime, partyArmor);

            CharacterRuntimeData lowestAlly = FindLowestHpLivingAlly(runtime);
            if (lowestAlly != null)
                AddRuneTriggeredArmor(lowestAlly, partyArmor);
        }
    }

    private static void AddRuneTriggeredArmor(CharacterRuntimeData runtime, int amount)
    {
        if (runtime == null || runtime.IsDead || amount <= 0)
            return;

        int gainedArmor = ModifyArmorGain(runtime, amount);
        if (gainedArmor <= 0)
            return;

        gainedArmor = Relic.Gameplay.Battle.BattleGainRules.AddShield(runtime, gainedArmor);
        BattleDamageTextPopupUI.ShowArmorGain(runtime.CharacterId, gainedArmor);
    }

    private static CharacterRuntimeData FindLowestHpLivingAlly(CharacterRuntimeData owner)
    {
        if (owner == null)
            return null;

        List<CharacterRuntimeData> party = GetCurrentPartyRuntimeData();
        CharacterRuntimeData best = null;
        int bestCurrentHp = int.MaxValue;

        for (int i = 0; i < party.Count; i++)
        {
            CharacterRuntimeData candidate = party[i];
            if (candidate == null || candidate.IsDead || candidate == owner || candidate.MaxHP <= 0)
                continue;

            int currentHp = Mathf.Max(0, candidate.CurrentHP);
            if (best == null || currentHp < bestCurrentHp)
            {
                best = candidate;
                bestCurrentHp = currentHp;
            }
        }

        return best;
    }

    public static void ApplyReservationCostModifiers(
        PlayerReservedCommand command,
        int slotIndex,
        bool isFirstMoveCommand,
        bool isLastTimelineSlot,
        bool isFirstSkillInSlot = true,
        bool hadEarlierMoveInSlot = false,
        int sameSlotMoveCostBeforeCommand = 0)
    {
        if (command == null)
            return;

        command.ResetCostsToBase();
        command.SetTimelineSlotIndex(slotIndex);
        command.SetSlotReservationContext(
            isFirstSkillInSlot,
            hadEarlierMoveInSlot,
            sameSlotMoveCostBeforeCommand);

        if (command.IsMoveContinuationCommand)
        {
            command.SetCosts(0, 0, 0, 0);
            command.MarkReservationCostModifiersApplied();
            return;
        }

        command.CostRelicResults.Clear();
        int hpCost = command.HPCost;
        int cost = command.Cost;
        int resourceCost = command.ResourceCost;
        int shieldCost = command.ShieldCost;

        if (IsMoveCommand(command) && (SumConfiguredEffectValues(command.UserRuntime, MoveCostZeroEffectId) > 0 ||
            SumConfiguredEffectValues(command.UserRuntime, ExclusiveFreeMove) > 0))
        {
            SumConfiguredEffectValues(command.UserRuntime, MoveCostZeroEffectId, command.CostRelicResults);
            SumConfiguredEffectValues(command.UserRuntime, ExclusiveFreeMove, command.CostRelicResults);
            command.SetCosts(0, 0, 0, 0);
            command.MarkReservationCostModifiersApplied();
            return;
        }

        if (isFirstMoveCommand && IsMoveCommand(command))
            cost = Mathf.Max(0, cost + SumConfiguredEffectValues(command.UserRuntime, FirstMoveCostDeltaEffectId));

        if (HasRelic(command.UserRuntime, "Relic_05") &&
            slotIndex == 0 &&
            !HasConfiguredRelicEffect(command.UserRuntime, "Relic_05", Slot1SkillCostDeltaEffectId))
        {
            ReduceFirstPositiveCost(
                ref hpCost,
                ref cost,
                ref resourceCost,
                ref shieldCost);
        }

        int attackResourceCostDelta = SelectAttackResourceCostDelta(command.SkillData, 1) != 0
            ? SumConfiguredRelicEffectValues(command.UserRuntime, AttackResourceCostDeltaEffectId, command.CostRelicResults) +
              SumConfiguredRelicEffectValues(command.UserRuntime, "E_Attack_Cost_Delta", command.CostRelicResults)
            : 0;
        // This discount belongs to the reservation. Do not queue a second activation at execution.
        int firstMemoryManaDelta = GetFirstMemoryManaDelta(command);
        command.SetCosts(hpCost, cost, resourceCost, shieldCost);
        int variableManaDelta = command.SkillData?.ReferenceResource == ReferenceResource.Cost
            ? firstMemoryManaDelta : 0;
        command.RecalculateVariableCostForAdditionalDelta(attackResourceCostDelta + variableManaDelta);
        hpCost = command.HPCost;
        cost = command.Cost;
        resourceCost = command.ResourceCost;
        shieldCost = command.ShieldCost;
        ApplyResourceCostDelta(
            command.SkillData != null
                ? command.SkillData.ReferenceResource
                : ReferenceResource.Cost,
            attackResourceCostDelta,
            ref hpCost,
            ref cost,
            ref resourceCost);

        cost = Mathf.Max(
            0,
            cost + firstMemoryManaDelta + GetConfiguredSkillCostDelta(
                command,
                slotIndex,
                isFirstSkillInSlot,
                hadEarlierMoveInSlot));
        resourceCost = Mathf.Max(0, resourceCost + GetConfiguredUniqueResourceCostDelta(command));

        if (ShouldApplyLowHp(runtime: command.UserRuntime))
        {
            int lowHpCostDelta = SumConfiguredEffectValues(
                command.UserRuntime,
                LowHpSkillCostDeltaEffectId, command.CostRelicResults);

            if (lowHpCostDelta < 0)
                ApplyNegativeCostDelta(ref hpCost, ref cost, ref resourceCost, ref shieldCost, lowHpCostDelta);
            else if (lowHpCostDelta > 0)
                cost += lowHpCostDelta;
        }

        if (command.UserRuntime.RuneNextTurnFirstSkillFreeActive &&
            RuneEffectRules.IsFirstNonMoveMemory(
                command.EarlierSkillReservationCount,
                IsMoveCommand(command)))
        {
            cost = 0;
        }

        if (IsMoveCommand(command))
        {
            int multiplier = Mathf.Max(
                command.MoveReservationCostMultiplier,
                GetSpiderWebMoveCostMultiplier(command.UserRuntime));

            if (multiplier > 1)
                cost *= multiplier;

            cost = BattleErosionEffectService.ModifyMoveFinalCost(cost);
            if (isFirstMoveCommand && SumConfiguredEffectValues(command.UserRuntime, FirstMoveFree) > 0)
            {
                SumConfiguredEffectValues(command.UserRuntime, FirstMoveFree, command.CostRelicResults);
                cost = 0;
            }
        }

        command.SetCosts(
            hpCost,
            cost,
            resourceCost,
            shieldCost);
        command.MarkReservationCostModifiersApplied();
    }

    public static int GetSpiderWebMoveCostMultiplier(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.StatusEffects == null)
            return 1;

        for (int i = 0; i < runtime.StatusEffects.Count; i++)
        {
            StatusEffectRuntimeData status = runtime.StatusEffects[i];

            if (status == null ||
                status.EffectId != SpiderWebMoveCostPenaltyEffectId ||
                status.TurnCount != SpiderWebActiveTurnCount ||
                status.Stack <= 0)
            {
                continue;
            }

            return SpiderWebCostMultiplier;
        }

        return 1;
    }

    public static bool TryApplyAndConsumeSpiderWebMoveCostPenalty(PlayerReservedCommand command)
    {
        if (command == null || !IsMoveCommand(command))
            return false;

        if (command.MoveReservationCostMultiplier > 1)
            return false;

        int multiplier = GetSpiderWebMoveCostMultiplier(command.UserRuntime);

        if (multiplier <= 1)
            return false;

        command.SetMoveReservationCostMultiplier(multiplier);
        return true;
    }

    public static bool TryConsumeSpiderWebMoveCostPenalty(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.StatusEffects == null)
            return false;

        for (int i = runtime.StatusEffects.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = runtime.StatusEffects[i];

            if (status == null || status.EffectId != SpiderWebMoveCostPenaltyEffectId)
                continue;

            runtime.StatusEffects.RemoveAt(i);
            return true;
        }

        return false;
    }

    public static int ModifyPassiveEffectStack(
        CharacterRuntimeData runtime,
        string effectId,
        int baseStack)
    {
        int stack = Mathf.Max(0, baseStack);

        if (effectId == "E_Armor")
            return ModifyArmorGain(runtime, stack);

        return stack;
    }

    public static string GetEffectivePlayerDamageEffectId(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        string effectId)
    {
        if (string.IsNullOrWhiteSpace(effectId))
            return effectId;

        string normalizedEffectId = effectId.Trim();

        if (normalizedEffectId != "E_Strike")
            return normalizedEffectId;

        if (command == null ||
            command.SkillData == null ||
            command.SkillData.SkillType != SkillType.Attack ||
            command.TimelineSlotIndex != LastTimelineSlotIndex)
        {
            return normalizedEffectId;
        }

        return RelicEffectRules.ResolveDamageEffectId(normalizedEffectId, command.TimelineSlotIndex,
            command.SkillData.SkillType == SkillType.Attack,
            SumConfiguredEffectValues(runtime, Slot5AttackPierceEffectId) > 0);
    }

    public static bool IsSlotBlockedByEquipment(CharacterRuntimeData runtime, int slotIndex)
    {
        if (runtime == null || slotIndex < 0)
            return false;

        int mask = SumConfiguredEffectValues(runtime, BlockedSlotMaskEffectId);
        int slotFlag = 1 << slotIndex;
        return (mask & slotFlag) != 0;
    }

    public static int GetMaxRegistrableSlotCount(CharacterRuntimeData runtime)
    {
        int configuredValue = SumConfiguredEffectValues(runtime, MaxRegistrableSlotCountEffectId);
        return configuredValue > 0 ? configuredValue : int.MaxValue;
    }

    public static float ModifyIncomingDamageToPlayer(
        CharacterRuntimeData runtime,
        float damage, bool publishResult = false)
    {
        float result = Mathf.Max(0f, damage);

        if (!ShouldApplyLowHp(runtime))
            return result;

        int reductionPercent = SumConfiguredEffectValues(
            runtime,
            LowHpDamageReductionPercentEffectId);

        if (reductionPercent <= 0)
            return result;

        float multiplier = Mathf.Clamp01(1f - reductionPercent / 100f);
        if (publishResult)
            PublishRelicResult(runtime, LowHpDamageReductionPercentEffectId, LowHpDamageReductionPercentEffectId,
                Mathf.CeilToInt(result) - Mathf.CeilToInt(result * multiplier));
        return result * multiplier;
    }

    public static void ApplyPlayerDamageDealtEffects(
        BattleEffectContext context,
        int dealtDamage,
        bool killedTarget)
    {
        if (context == null ||
            context.PlayerCaster == null ||
            context.PlayerCaster.RuntimeData == null ||
            context.MonsterTarget == null ||
            context.MonsterTarget.RuntimeData == null ||
            dealtDamage <= 0)
        {
            return;
        }

        CharacterRuntimeData runtime = context.PlayerCaster.RuntimeData;
        runtime.RelicDealtDamage = true;
        MonsterUnit target = context.MonsterTarget;

        ApplyTargetStatusDamageExtras(runtime, context.PlayerCaster, target);

        if (context.EffectId == "E_Pierce" || context.DamageIgnoresArmor)
        {
            int bleed = SumConfiguredEffectValues(runtime, RunePierceHitBleedEffectId);
            if (bleed > 0)
                BattleEffectUtility.AddStatusToMonster(target, "E_Bleed", bleed, 1, runtime);
        }

        bool targetKilledAfterExtras = killedTarget || target.RuntimeData.IsDead;
        if (!targetKilledAfterExtras)
            return;

        BattleEffectUtility.HandleRelicKill(runtime, target, false, context.PlayerCommand);
        if (target.RuntimeData.IsDead) context.ExecutionResult?.RecordKill(target.RuntimeData.RuntimeId);
    }

    public static void ApplyFinalConsecutivePierce(BattleEffectContext context)
    {
        var owner = context?.PlayerCaster?.RuntimeData;
        var target = context?.MonsterTarget;
        var command = context?.PlayerCommand;
        if (owner == null || owner.IsDead || target?.RuntimeData == null || target.RuntimeData.IsDead || command == null) return;
        int amount = BattleEffectUtility.GetRepeatedValue(
            SumConfiguredEffectValues(owner, RuneConsecutiveAttackFinalPierceEffectId), command.ConsecutiveAttackCountIfSequenceEnd);
        if (amount <= 0 || !command.TryMarkRuneFinalPierceApplied()) return;
        int damage = BattleEffectUtility.PierceDamageMonster(target, amount);
        if (damage <= 0) return;
        BattleEffectUtility.AddStatusToMonster(target, "E_Bleed",
            SumConfiguredEffectValues(owner, RunePierceHitBleedEffectId), 1, owner);
        bool killed = target.RuntimeData.IsDead && !BossPhaseTransition.IsPhaseOneBoss(target.RuntimeData.MonsterId);
        context.ExecutionResult?.RecordImpact(new SkillImpactResult {
            TargetRuntimeId = target.RuntimeData.RuntimeId, TargetGridIndex = target.MainGridIndex,
            Attempted = true, Hit = true, DamageAmount = damage, Killed = killed });
        BattleRunStatisticsRecorder.RecordDamageDealt(owner.CharacterId, damage, killed);
        if (killed) BattleEffectUtility.HandleRelicKill(owner, target, false, command);
    }

    public static void PrepareConsecutiveAttackRune(IReadOnlyList<BattleActionBatch> batches)
    {
        if (batches == null)
            return;

        Dictionary<string, List<PlayerReservedCommand>> chains = new();

        for (int batchIndex = 0; batchIndex < batches.Count; batchIndex++)
        {
            BattleActionBatch batch = batches[batchIndex];
            if (batch?.PlayerCommands == null)
                continue;

            for (int commandIndex = 0; commandIndex < batch.PlayerCommands.Count; commandIndex++)
            {
                PlayerReservedCommand command = batch.PlayerCommands[commandIndex];
                if (command?.UserRuntime == null)
                    continue;

                string runtimeId = command.UserRuntime.CharacterId ?? string.Empty;
                if (!chains.TryGetValue(runtimeId, out List<PlayerReservedCommand> chain))
                {
                    chain = new List<PlayerReservedCommand>();
                    chains.Add(runtimeId, chain);
                }

                bool isAttack = command.SkillData != null && command.SkillData.SkillType == SkillType.Attack;
                if (isAttack)
                {
                    chain.Add(command);
                    continue;
                }

                FinalizeAttackChain(chain);
            }
        }

        foreach (KeyValuePair<string, List<PlayerReservedCommand>> pair in chains)
            FinalizeAttackChain(pair.Value);
    }

    private static void FinalizeAttackChain(List<PlayerReservedCommand> chain)
    {
        if (chain == null || chain.Count <= 0)
            return;

        PlayerReservedCommand finalCommand = chain[chain.Count - 1];
        finalCommand.SetConsecutiveAttackCountIfSequenceEnd(chain.Count);
        chain.Clear();
    }

    public static bool ShouldBlockSelfBuff(BattleEffectContext context)
    {
        if (context == null ||
            context.PlayerCaster == null ||
            context.PlayerCaster.RuntimeData == null ||
            context.PlayerSkillData == null ||
            context.PlayerSkillData.SkillType != SkillType.Buff)
        {
            return false;
        }

        if (SumConfiguredEffectValues(
                context.PlayerCaster.RuntimeData,
                SelfBuffBlockedBuffValueDeltaEffectId) <= 0)
        {
            return false;
        }

        BattleCharacter buffTarget = context.PlayerTarget != null
            ? context.PlayerTarget
            : context.PlayerCaster;

        if (buffTarget == null || buffTarget.RuntimeData == null)
            return false;

        bool blocked = buffTarget.RuntimeData.CharacterId == context.PlayerCaster.RuntimeData.CharacterId;
        if (blocked) PublishRelicResult(context.PlayerCaster.RuntimeData, SelfBuffBlockedBuffValueDeltaEffectId,
            SelfBuffBlockedBuffValueDeltaEffectId, 1);
        return blocked;
    }

    public static void HandlePlayerBuffApplied(
        BattleEffectContext context,
        BattleCharacter buffTarget)
    {
        if (context == null ||
            context.PlayerCaster == null ||
            context.PlayerCaster.RuntimeData == null ||
            buffTarget == null ||
            buffTarget.RuntimeData == null ||
            context.PlayerCommand == null)
        {
            return;
        }

        CharacterRuntimeData runtime = context.PlayerCaster.RuntimeData;

        if (buffTarget.RuntimeData.CharacterId == runtime.CharacterId)
            return;

        int charge = SumConfiguredEffectValues(runtime, AllyBuffChargeEffectId);

        if (charge <= 0 || !context.PlayerCommand.TryMarkAllyBuffChargeApplied())
            return;

        AddPassiveStatus(runtime, "E_Charge", charge, AllyBuffChargeEffectId);
    }

    public static bool IgnoresLastSlotDuplicateCost(CharacterRuntimeData runtime)
    {
        return SumConfiguredEffectValues(runtime, LastSlotDuplicateCostIgnoreEffectId) > 0;
    }

    public static void ApplyReservationTurnStartEffects(
        CharacterRuntimeData runtime,
        int playerTurnNumber,
        int occupiedSlotCount,
        int emptySlotCount,
        int emptySlotMask,
        int attackSkillCommandCount)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (runtime == null)
            return;

        List<EquipmentEffectEntry> effects = CollectConfiguredEquipmentEffects(runtime);

        for (int i = 0; i < effects.Count; i++)
        {
            EquipmentEffectEntry effect = effects[i];
            SkillEffectEntry entry = effect.Entry;

            if (entry == null)
                continue;

            string applyKey =
                $"ReservationTurnStart:{effect.SourceId}:{entry.EffectId}:{playerTurnNumber}";
            int value = Mathf.Max(0, entry.ValueAmount);

            if (value <= 0)
                continue;

            switch (entry.EffectId)
            {
                case TurnStartArmorPerUsedSlotEffectId:
                    if (TryMarkBattleEffectApplied(runtime, applyKey))
                        ApplyTurnStartArmor(runtime, occupiedSlotCount * value, effect.SourceId);
                    break;

                case TurnStartArmorPerEmptySlotEffectId:
                    if (TryMarkBattleEffectApplied(runtime, applyKey))
                        ApplyTurnStartArmor(runtime, emptySlotCount * value, effect.SourceId);
                    break;

                case TurnStartSmiteIfSlotsEmptyMaskEffectId:
                    if (IsSlotMaskEmpty(emptySlotMask, entry.CountAmount) &&
                        TryMarkBattleEffectApplied(runtime, applyKey))
                    {
                        QueueNextTurnSmite(
                            runtime,
                            effect.SourceId,
                            value,
                            playerTurnNumber + 1);
                    }
                    break;

                case TurnStartBoostIfSlotsEmptyMaskEffectId:
                    if (IsSlotMaskEmpty(emptySlotMask, entry.CountAmount) &&
                        TryMarkBattleEffectApplied(runtime, applyKey))
                    {
                        QueueNextTurnBoost(
                            runtime,
                            effect.SourceId,
                            value,
                            playerTurnNumber + 1);
                    }
                    break;

            }
        }
    }

    public static void ApplyBeforeShieldReset(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.IsDead) return;
        int armorThreshold = SumConfiguredEffectValues(runtime, RuneArmorThresholdSmiteEffectId);
        if (RuneEffectRules.MeetsArmorThresholdAtTurnEnd(runtime.CurrentShield, armorThreshold))
            AddTemporaryStatus(runtime, "E_Smite", 1, RuneArmorThresholdSmiteEffectId);
    }

    public static void ApplyEndTurnTriggeredEffects(CharacterRuntimeData runtime)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (runtime == null)
            return;

        EndRelicTurn(runtime);
        int remainingCost = Mathf.Max(0, runtime.CurrentCost - runtime.ReservedCost);
        int flintMana = RelicEffectRules.ResolveTurnEndMana(runtime.RelicTurnEndMana, runtime.CurrentCost, 0);
        runtime.RelicTurnEndMana = -1;

        runtime.RuneNextTurnFirstSkillFreePending =
            SumConfiguredEffectValues(runtime, RuneZeroManaNextFirstSkillFreeEffectId) > 0 &&
            remainingCost <= 0;


        int recovery = SumConfiguredEffectValues(runtime, OnceBattleEndTurnZeroCostChargeEffectId);

        if (recovery <= 0 || flintMana > 0)
            return;

        RecoverRelicMana(runtime, OnceBattleEndTurnZeroCostChargeEffectId);
    }

    public static void TryApplyAttackMissCharge(CharacterRuntimeData runtime)
    {
        if (runtime == null)
            return;

        int recovery = SumConfiguredEffectValues(runtime, OnceBattleAttackMissChargeEffectId);

        if (recovery <= 0)
            return;

        RecoverRelicMana(runtime, OnceBattleAttackMissChargeEffectId);
    }

    public static float ModifyPlayerDamageToMonster(
        BattleEffectContext context,
        float damage)
    {
        float result = Mathf.Max(0f, damage);

        if (context?.PlayerCaster?.RuntimeData == null || context.MonsterTarget?.RuntimeData == null)
            return result;

        CharacterRuntimeData runtime = context.PlayerCaster.RuntimeData;
        MonsterRuntimeData targetRuntime = context.MonsterTarget.RuntimeData;

        result = ModifyLowHpRuneDamage(runtime, result);

        int hitCount = Mathf.Max(1, context.ActionHitCount);

        int livingEnemyCount = context.LivingEnemyCount;
        if (hitCount >= 3)
            result += SumConfiguredEffectValues(runtime, RuneMultiHitDamageDeltaEffectId);
        if (livingEnemyCount == 1)
            result += SumConfiguredEffectValues(runtime, RuneSingleTargetDamageDeltaEffectId);

        if (targetRuntime.MaxHP > 0 && targetRuntime.CurrentHP >= targetRuntime.MaxHP)
        {
            int multiplier = SumConfiguredEffectValues(runtime, OnceBattleFullHpTargetDamagePercentEffectId);
            if (multiplier > 0)
            {
                float before = result;
                result *= multiplier;
                if (context.IsApplyingEffect)
                    PublishRelicResult(runtime, OnceBattleFullHpTargetDamagePercentEffectId, "DamageBonus",
                        Mathf.CeilToInt(result - before), targetRuntime.RuntimeId, true);
            }
        }

        return result;
    }

    public static float ModifyLowHpRuneDamage(CharacterRuntimeData runtime, float damage)
    {
        int percent = SumConfiguredEffectValues(runtime, RuneLowHpDamagePercentEffectId);
        bool conditionMet = runtime != null &&
            RuneEffectRules.IsAtOrBelowHalfHp(runtime.CurrentHP, runtime.MaxHP);
        return RuneEffectRules.ApplyLowHpDamagePercent(damage, percent, conditionMet);
    }

    public static int GetCollisionTargetDamageDelta(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.IsDead)
            return 0;

        int amount = Mathf.Max(0, SumConfiguredEffectValues(runtime, CollisionTargetDamageDeltaEffectId));
        PublishRelicResult(runtime, CollisionTargetDamageDeltaEffectId, "DamageBonus", amount);
        return amount;
    }

    public static void ApplyPlayerCollisionEffects(
        BattleCharacter owner,
        BattleCharacter playerTarget,
        MonsterUnit monsterTarget,
        bool targetKilledOverride = false)
    {
        CharacterRuntimeData runtime = owner != null ? owner.RuntimeData : null;

        if (runtime == null || runtime.IsDead)
            return;

        bool targetKilled =
            targetKilledOverride ||
            (playerTarget != null && playerTarget.RuntimeData != null && playerTarget.RuntimeData.IsDead) ||
            (monsterTarget != null && monsterTarget.RuntimeData != null && monsterTarget.RuntimeData.IsDead);

        int charge = SumConfiguredEffectValues(runtime, CollisionChargeEffectId);

        if (charge > 0)
            RecoverRelicMana(runtime, CollisionChargeEffectId);

        if (!targetKilled)
            return;

        int karmaRecovery = SumConfiguredEffectValues(runtime, CollisionKillFocusEffectId);

        if (karmaRecovery > 0)
            RecoverUniqueResource(runtime, karmaRecovery, CollisionKillFocusEffectId);
    }

    public static int ModifyRestHealAmountForParty(int baseAmount)
    {
        return ApplyPercentBonus(
            baseAmount,
            SumConfiguredPartyEffectValues(RestHealPercentBonusEffectId));
    }

    public static int ModifyShopPrice(int basePrice)
    {
        int price = BattleErosionEffectService.ModifyShopPrice(Mathf.Max(0, basePrice));
        int discountPercent = Mathf.Clamp(
            SumConfiguredPartyEffectValues(ShopPriceDiscountPercentEffectId),
            0,
            100);

        if (discountPercent <= 0)
            return price;

        return Mathf.Max(0, Mathf.CeilToInt(price * (1f - discountPercent / 100f)));
    }

    public static int ModifyBattleRewardCurrencyAmount(int baseAmount)
    {
        return ApplyPercentBonus(
            baseAmount,
            SumConfiguredPartyEffectValues(BattleRewardCurrencyPercentEffectId));
    }

    public static void ApplyBattleEndHealToParty()
    {
        List<CharacterRuntimeData> partyRuntimes = GetCurrentPartyRuntimeData();

        for (int i = 0; i < partyRuntimes.Count; i++)
        {
            CharacterRuntimeData runtime = partyRuntimes[i];

            if (runtime == null || runtime.IsDead || runtime.MaxHP <= 0)
                continue;

            int heal = SumConfiguredEffectValues(runtime, BattleEndHealEffectId);

            if (heal <= 0 || ShouldBlockPlayerHealing(runtime))
                continue;

            int before = runtime.CurrentHP;
            runtime.CurrentHP = Mathf.Clamp(RuneEffectRules.SaturatingAdd(runtime.CurrentHP, heal), 1, runtime.MaxHP);
            HandleSelfHealing(runtime, runtime, before, runtime.CurrentHP - before);
            PublishRelicResult(runtime, BattleEndHealEffectId, "E_Cure", runtime.CurrentHP - before);
        }
    }

    public static bool IsForcedMoveImmune(CharacterRuntimeData runtime, bool publishResult = false)
    {
        bool immune = SumConfiguredEffectValues(runtime, ForcedMoveImmuneEffectId) > 0;
        if (immune && publishResult) PublishRelicResult(runtime, ForcedMoveImmuneEffectId, ForcedMoveImmuneEffectId, 1);
        return immune;
    }

    public static bool IsCrashDamageImmune(CharacterRuntimeData runtime, bool publishResult = false)
    {
        bool immune = SumConfiguredEffectValues(runtime, CrashDamageImmuneEffectId) > 0;
        if (immune && publishResult) PublishRelicResult(runtime, CrashDamageImmuneEffectId, CrashDamageImmuneEffectId, 1);
        return immune;
    }

    public static bool IgnoresGridEffects(CharacterRuntimeData runtime, bool publishResult = false)
    {
        bool immune = SumConfiguredEffectValues(runtime, GridEffectImmuneEffectId) > 0;
        if (immune && publishResult) PublishRelicResult(runtime, GridEffectImmuneEffectId, GridEffectImmuneEffectId, 1);
        return immune;
    }

    public static bool ShouldBlockPlayerHealing(CharacterRuntimeData runtime)
    {
        bool blocked = SumConfiguredEffectValues(runtime, HealingBlockedEffectId) > 0;
        if (blocked) PublishRelicResult(runtime, HealingBlockedEffectId, HealingBlockedEffectId, 1);
        return blocked;
    }

    public static int GetOverhealArmorAmount(CharacterRuntimeData runtime, int healValue)
    {
        if (runtime == null || healValue <= 0)
            return 0;

        if (runtime.MaxHP <= 0 || runtime.CurrentHP < runtime.MaxHP)
            return 0;

        int multiplier = SumConfiguredEffectValues(runtime, OverhealToArmorEffectId);
        int amount = Relic.Gameplay.Battle.BattleGainRules.Multiply(healValue, multiplier);
        PublishRelicResult(runtime, OverhealToArmorEffectId, "E_Armor", Relic.Gameplay.Battle.BattleGainRules.AvailableShieldGain(runtime, amount));
        return amount;
    }

    public static int ModifyArmorGainForPlayer(CharacterRuntimeData runtime, int baseValue)
    {
        int amount = ModifyArmorGain(runtime, baseValue);
        PublishRelicResult(runtime, ArmorGainPercentEffectId, "E_Armor",
            Relic.Gameplay.Battle.BattleGainRules.AvailableShieldGain(runtime, amount) -
            Relic.Gameplay.Battle.BattleGainRules.AvailableShieldGain(runtime, baseValue));
        return amount;
    }

    public static void MarkPlayerDamagedThisTurn(CharacterRuntimeData runtime)
    {
        TryMarkBattleEffectApplied(runtime, DamageTakenThisTurnStateId);
    }

    public static bool HasConfiguredEffect(CharacterRuntimeData runtime, string effectId) =>
        SumConfiguredEffectValues(runtime, effectId) > 0;

    public static void ApplyPassiveExtras(CharacterRuntimeData runtime)
    {
        // Rune 효과는 GameData EffectIds 기반으로 처리합니다.
        // 기존 Rune_01~25 하드코딩 패시브는 현재 룬 데이터와 충돌하므로 사용하지 않습니다.
    }

    public static int ModifyPlayerKnockbackValue(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry entry,
        int baseValue)
    {
        int value = Mathf.Max(0, baseValue);

        if (runtime == null || command == null || entry == null)
            return value;

        int runeKnockbackValue = SumConfiguredRuneEffectValues(
            runtime, RuneTargetKnockbackValueDeltaEffectId);

        // 전용 룬의 넉백 값은 추가 수치가 아니라 최종 넉백 거리입니다.
        // 예: 기본 1칸인 대지가르기에 Rune_54 값 3이 적용되면 최종 3칸 넉백입니다.
        if (runeKnockbackValue > 0)
            value = runeKnockbackValue;

        // 넉백 자체에 적용되는 일반 장비 보정이 있다면 함께 반영합니다.
        value += GetConfiguredEffectValueDelta(runtime, command, entry);

        return Mathf.Max(0, value);
    }

    public static int ModifyPlayerEffectValue(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry entry,
        int baseValue, List<BattleRelicEffectResult> results = null)
    {
        int value = Mathf.Max(0, baseValue);

        if (runtime == null || command == null || entry == null)
            return value;

        SkillType skillType = command.SkillData?.SkillType ?? SkillType.None;

        if (entry.EffectId == "E_Cure")
        {
            // 파편 보정을 먼저 확정한 뒤 유물 보정을 적용합니다.
            value += RuneEffectRules.ResolveGeneralRuneValueDelta(
                entry.EffectId,
                skillType,
                SumConfiguredRuneEffectValues(runtime, HealValueDeltaEffectId));
            value += SumConfiguredRuneEffectValues(
                runtime, RuneTargetHealValueDeltaEffectId);
            value += SumConfiguredRelicEffectValues(runtime, HealValueDeltaEffectId, results);
        }

        if (entry.EffectId == "E_Armor")
        {
            // 파편 배율도 유물보다 먼저 계산합니다.
            int armorMultiplier = SumConfiguredRuneEffectValues(
                runtime, RuneTargetArmorMultiplierEffectId);
            if (armorMultiplier > 1)
                value *= armorMultiplier;

            value += RuneEffectRules.ResolveGeneralRuneValueDelta(
                entry.EffectId,
                skillType,
                SumConfiguredRuneEffectValues(runtime, SkillArmorValueDeltaEffectId));
            value += SumConfiguredRelicEffectValues(runtime, SkillArmorValueDeltaEffectId, results);
        }

        if (entry.EffectId == "E_Poison")
        {
            value += RuneEffectRules.ResolveGeneralRuneValueDelta(
                entry.EffectId,
                skillType,
                SumConfiguredRuneEffectValues(runtime, PoisonValueDeltaEffectId));
            value += SumConfiguredRelicEffectValues(runtime, PoisonValueDeltaEffectId, results);
        }

        if (entry.EffectId == "E_Bleed")
        {
            value += RuneEffectRules.ResolveGeneralRuneValueDelta(
                entry.EffectId,
                skillType,
                SumConfiguredRuneEffectValues(runtime, BleedValueDeltaEffectId));
            value += SumConfiguredRelicEffectValues(runtime, BleedValueDeltaEffectId, results);
        }

        if (entry.EffectId == "E_Boost")
        {
            value += SumConfiguredRuneEffectValues(
                runtime, RuneTargetBoostValueDeltaEffectId);
        }

        if (IsPlayerDamageEffect(entry.EffectId))
        {
            value = ResolvePlayerDamageBaseValue(
                entry.EffectId,
                value,
                runtime.CurrentShield,
                runtime.MaxHP,
                runtime.CurrentHP);
            value = Mathf.Max(
                0,
                value + RuneEffectRules.ResolveGeneralRuneValueDelta(
                    entry.EffectId,
                    skillType,
                    SumConfiguredRuneEffectValues(runtime, AttackValueDeltaEffectId)) +
                SumConfiguredRuneEffectValues(
                    runtime, RuneTargetDamageValueDeltaEffectId));
            value = ApplyOrderedRelicDamageModifiers(runtime, command, value, results);
        }
        else
        {
            int configuredDelta = GetConfiguredEffectValueDelta(runtime, command, entry, results);
            value = Mathf.Max(0, value + configuredDelta);
        }

        if (IsLastTimelineSlot(command) &&
            HasRelic(runtime, "Relic_03") &&
            !HasConfiguredRelicEffect(runtime, "Relic_03", Slot5AttackValueDeltaEffectId) &&
            command.SkillData != null &&
            command.SkillData.SkillType == SkillType.Attack)
        {
            value += 1;
        }

        if (command.TimelineSlotIndex == 0 &&
            HasRelic(runtime, "Relic_04") &&
            !HasConfiguredRelicEffect(runtime, "Relic_04", Slot1DebuffValueDeltaEffectId) &&
            command.SkillData != null &&
            command.SkillData.SkillType == SkillType.Debuff)
        {
            value += 1;
        }

        value = Mathf.Max(0, value + RelicMemoryValueDelta(runtime, command, entry, results));
        if (IsRelicMemory(command) && IsPlayerDamageEffect(entry.EffectId) &&
            value < SumConfiguredEffectValues(runtime, MinimumMemoryDamage))
            value = SumConfiguredEffectValues(runtime, MinimumMemoryDamage, results);

        // 전투 중 획득한 적용량 변경 상태는 파편/유물 계산 이후에 반영합니다.
        // 같은 종류가 여러 개라면 StatusEffects에 기록된 부여 순서를 그대로 따릅니다.
        if (runtime.StatusEffects != null)
        {
            for (int i = 0; i < runtime.StatusEffects.Count; i++)
            {
                StatusEffectRuntimeData status = runtime.StatusEffects[i];
                if (status == null || status.Stack <= 0)
                    continue;

                if (entry.EffectId == "E_Poison" && status.EffectId == PoisonApplyDoubleEffectId)
                    value *= 2;
                else if (entry.EffectId == "E_Bleed" && status.EffectId == BleedingApplyDoubleEffectId)
                    value *= 2;
                else if (command.SkillData != null &&
                         command.SkillData.SkillType == SkillType.Buff &&
                         status.EffectId == BuffApplyDoubleEffectId)
                    value *= 2;
            }
        }

        return Mathf.Max(0, value);
    }

    public static int ModifyPlayerEffectCount(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry entry,
        int baseCount, List<BattleRelicEffectResult> results = null)
    {
        int count = Mathf.Max(0, baseCount);

        if (runtime == null || command == null || entry == null)
            return count;

        if (IsPlayerHitCountEffect(entry.EffectId) &&
            command.SkillData != null &&
            RuneEffectRules.ResolveFirstRegisteredAttackCountDelta(
                command.EarlierAttackReservationCount,
                command.SkillData.SkillType == SkillType.Attack) > 0)
        {
            count += SumConfiguredEffectValues(runtime, RuneFirstRegisteredAttackCountEffectId);
        }

        // 횟수 역시 기본값 + 파편 -> 유물 순서로 계산합니다.
        if (IsPlayerHitCountEffect(entry.EffectId) &&
            command.SkillData != null &&
            command.SkillData.SkillType == SkillType.Attack)
        {
            count = Mathf.Max(
                0,
                count + SumConfiguredRuneEffectValues(
                    runtime, RuneTargetAttackCountDeltaEffectId));

            count = Mathf.Max(
                0,
                count + SumConfiguredRelicEffectValues(runtime, AttackCountDeltaEffectId, results));
        }


        if (!IsPlayerHitCountEffect(entry.EffectId) ||
            command.SkillData == null ||
            command.SkillData.SkillType != SkillType.Attack)
        {
            return count;
        }

        int randomAttackCountDelta = SumConfiguredRelicEffectValues(runtime, RandomAttackCountDeltaEffectId, results);
        if (randomAttackCountDelta != 0 &&
            IsRelic07SelectedAttackSkill(runtime, command.SkillId))
        {
            count = Mathf.Max(0, count + randomAttackCountDelta);
        }

        if (HasRelic(runtime, "Relic_07") &&
            !HasConfiguredRelicEffect(runtime, "Relic_07", RandomAttackCountDeltaEffectId) &&
            IsRelic07SelectedAttackSkill(runtime, command.SkillId))
        {
            count += 1;
        }

        return count;
    }

    public static string GetEffectiveRangeId(
        CharacterRuntimeData runtime,
        SkillMasterData skillData)
    {
        if (skillData == null)
            return string.Empty;

        if (SumConfiguredRuneEffectValues(
                runtime, RuneTargetRangeExpandEffectId) > 0 &&
            skillData.RangeId == "Range_17")
        {
            return "Range_05";
        }

        if (SumConfiguredEffectValues(runtime, RangeDeltaEffectId) >= 2 &&
            skillData.RangeId == "Range_21")
        {
            return "Range_18";
        }

        return skillData.RangeId;
    }

    public static bool HasRune(CharacterRuntimeData runtime, string runeId)
    {
        if (runtime == null || runtime.EquippedRuneIds == null || string.IsNullOrWhiteSpace(runeId))
            return false;

        for (int i = 0; i < runtime.EquippedRuneIds.Length; i++)
        {
            if (runtime.EquippedRuneIds[i] == runeId)
                return true;
        }

        return false;
    }

    public static bool HasRelic(CharacterRuntimeData runtime, string relicId)
    {
        if (runtime == null || runtime.EquippedRelicIds == null || string.IsNullOrWhiteSpace(relicId))
            return false;

        for (int i = 0; i < runtime.EquippedRelicIds.Length; i++)
        {
            if (runtime.EquippedRelicIds[i] == relicId)
                return true;
        }

        return false;
    }

    public static bool IsMoveCommand(PlayerReservedCommand command)
    {
        if (command == null)
            return false;

        // Flip은 타임라인에 독립 행동으로 등록되지만 실제 이동 행동은 아닙니다.
        if (command.IsFacingFlipCommand)
            return false;

        if (command.ReservedMoveGridIndex >= 0)
            return true;

        SkillMasterData skillData = command.SkillData;

        if (skillData == null)
            return false;

        return skillData.Category == Category.Move;
    }

    private static int GetMaxHPBonus(CharacterRuntimeData runtime, int baseMaxHP)
    {
        int bonus = SumConfiguredEffectValues(runtime, MaxHpEffectId);

        if (HasRelic(runtime, "Relic_09") &&
            !HasConfiguredRelicEffect(runtime, "Relic_09", MaxHpEffectId))
        {
            bonus += 5;
        }

        int maxHpUpStack = GetStatusStack(runtime, MaxHpUpEffectId);
        if (maxHpUpStack > 0 && baseMaxHP > 0)
            bonus += Mathf.CeilToInt(baseMaxHP * 0.1f * maxHpUpStack);

        return bonus;
    }

    private static int GetMaxCostBonus(CharacterRuntimeData runtime)
    {
        int bonus = SumConfiguredEffectValues(runtime, MaxCostEffectId);

        if (HasRelic(runtime, "Relic_08") &&
            !HasConfiguredRelicEffect(runtime, "Relic_08", MaxCostEffectId))
        {
            bonus += 1;
        }

        return bonus;
    }

    private static int GetCostRecoveryBonus(CharacterRuntimeData runtime)
    {
        int bonus = GetStatusStack(runtime, SkillResourceGainUpEffectId) +
            SumConfiguredEffectValues(runtime, CostRecoveryDeltaEffectId);

        if (ShouldApplyHighHp(runtime))
            bonus += SumConfiguredEffectValues(runtime, HighHpCostRecoveryDeltaEffectId);

        return bonus;
    }

    private static int GetMoveValueBonus(CharacterRuntimeData runtime)
    {
        int bonus = SumConfiguredEffectValues(runtime, MoveValueEffectId);

        if (HasRelic(runtime, "Relic_10") &&
            !HasConfiguredRelicEffect(runtime, "Relic_10", MoveValueEffectId))
        {
            bonus += 8;
        }

        bonus += GetStatusStack(runtime, MovePointUpEffectId);

        return bonus;
    }

    private static int GetBattleStartCostBonus(CharacterRuntimeData runtime)
    {
        int bonus = SumConfiguredEffectValues(runtime, BattleStartCostEffectId);

        if (HasRelic(runtime, "Relic_01") &&
            !HasConfiguredRelicEffect(runtime, "Relic_01", BattleStartCostEffectId))
        {
            bonus += 2;
        }

        return bonus;
    }

    private static int GetBattleStartUniqueResource(
        CharacterRuntimeData runtime,
        CharacterMasterData masterData)
    {
        int resource = SumConfiguredEffectValues(runtime, BattleStartUniqueResourceEffectId);

        int maxResource = masterData != null
            ? Mathf.Max(0, masterData.MaxResource)
            : Mathf.Max(0, resource);

        return Mathf.Clamp(resource, 0, maxResource);
    }

    private static int ModifyArmorGain(CharacterRuntimeData runtime, int baseValue)
    {
        int value = Mathf.Max(0, baseValue);

        int delta = SumConfiguredEffectValues(runtime, ArmorGainDeltaEffectId);

        int percent = SumConfiguredEffectValues(runtime, ArmorGainPercentEffectId);
        return Relic.Gameplay.Battle.BattleGainRules.Armor(value, delta, percent);
    }

    private static void ApplyConfiguredTurnStartEffects(
        CharacterRuntimeData runtime,
        int playerTurnNumber)
    {
        List<EquipmentEffectEntry> effects = CollectConfiguredEquipmentEffects(runtime);

        for (int i = 0; i < effects.Count; i++)
        {
            EquipmentEffectEntry effect = effects[i];
            SkillEffectEntry entry = effect.Entry;

            if (entry == null || !MatchesConfiguredTurn(entry, playerTurnNumber))
                continue;

            string applyKey =
                $"TurnStart:{effect.SourceId}:{entry.EffectId}:{playerTurnNumber}";

            if (!TryMarkBattleEffectApplied(runtime, applyKey))
                continue;

            if (entry.EffectId == TurnStartArmorEffectId)
            {
                ApplyTurnStartArmor(runtime, Mathf.Max(0, entry.ValueAmount), effect.SourceId);

                continue;
            }

            if (entry.EffectId == TurnStartCostRecoveryEffectId)
            {
                ApplyTurnStartCostRecovery(runtime, Mathf.Max(0, entry.ValueAmount), effect.SourceId);
                continue;
            }

            if (entry.EffectId == TurnStartUniqueResourceRecoveryEffectId)
            {
                RecoverUniqueResource(runtime, Mathf.Max(0, entry.ValueAmount), effect.SourceId);
                continue;
            }

            if (TryApplyEnemyTurnStartStatusEffect(runtime, entry, effect.SourceId, playerTurnNumber))
                continue;

            if (TryApplyConditionalUniqueResourceTurnStartEffect(runtime, entry))
                continue;

            string statusEffectId = ResolveTurnStartStatusEffectId(entry.EffectId);

            if (string.IsNullOrWhiteSpace(statusEffectId))
                continue;

            AddTemporaryStatus(
                runtime,
                statusEffectId,
                Mathf.Max(0, entry.ValueAmount),
                effect.SourceId);
        }
    }

    private static void ApplyRuneTurnStartEffects(CharacterRuntimeData runtime, int playerTurnNumber)
    {
        if (runtime == null || runtime.IsDead)
            return;

        ApplyAdjacentAllyTurnStartHeal(runtime);

        int boost = SumConfiguredEffectValues(runtime, RuneTurnStartLoseHpBoostEffectId);
        if (boost > 0)
        {
            if (runtime.CurrentHP > 1) runtime.RelicLostHP = true;
            runtime.CurrentHP = Mathf.Max(1, runtime.CurrentHP - 3);
            AddTemporaryStatus(runtime, "E_Boost", boost, RuneTurnStartLoseHpBoostEffectId);
        }
    }

    public static int ModifyContextualPlayerEffectValue(BattleEffectContext context)
    {
        int value = Mathf.Max(0, context?.Value ?? 0);

        if (context?.PlayerCaster?.RuntimeData == null ||
            context.PlayerSkillData == null ||
            !RuneEffectRules.IsRadianceEffect(context.EffectId) ||
            context.PlayerTarget == null ||
            context.PlayerTarget.RuntimeData == null ||
            context.PlayerTarget.RuntimeData.CharacterId == context.PlayerCaster.RuntimeData.CharacterId)
        {
            return value;
        }

        GridManager grid = context.GridManager != null
            ? context.GridManager
            : Object.FindFirstObjectByType<GridManager>();

        if (!AreAdjacent(context.PlayerCaster, context.PlayerTarget, grid))
            return value;

        return value + SumConfiguredEffectValues(
            context.PlayerCaster.RuntimeData,
            RuneAdjacentAllyBuffDeltaEffectId);
    }

    // Called with the actual state delta, including relic and Infiltration bonuses.
    public static void HandlePoisonApplied(CharacterRuntimeData owner, int actualAmount)
    {
        if (owner == null || owner.IsDead || actualAmount <= 0) return;
        AddRuneTriggeredArmor(owner, BattleEffectUtility.GetRepeatedValue(actualAmount,
            SumConfiguredEffectValues(owner, RuneStatusApplyArmorEffectId)));
    }

    public static Relic.Gameplay.Battle.PoisonApplicationResult ApplyPoisonState(
        CharacterRuntimeData owner, MonsterRuntimeData target, int amount)
    {
        int rune = owner != null && !owner.IsDead ? SumConfiguredEffectValues(owner, RuneDebuffApplyPoisonEffectId) : 0;
        int relic = owner != null && !owner.IsDead ? SumConfiguredEffectValues(owner, PoisonApplyDelta) : 0;
        return Relic.Gameplay.Battle.BattlePoisonApplicationService.Execute(target,
            new Relic.Gameplay.Battle.PoisonApplicationCommand(target?.RuntimeId, owner?.CharacterId, amount, rune, relic));
    }

    public static int ModifyRunePoisonApplication(CharacterRuntimeData owner, int amount)
    {
        if (owner == null || owner.IsDead || amount <= 0) return amount;
        return RuneEffectRules.SaturatingAdd(amount,
            Mathf.Max(0, SumConfiguredEffectValues(owner, RuneDebuffApplyPoisonEffectId)));
    }

    public static void HandleSelfHealing(CharacterRuntimeData owner, CharacterRuntimeData target,
        int hpBefore, int actualHealing)
    {
        if (owner == null || target == null || owner.IsDead || owner.CharacterId != target.CharacterId) return;
        int armor = RuneEffectRules.ResolvePurificationArmor(hpBefore, target.MaxHP, actualHealing);
        AddRuneTriggeredArmor(target, BattleEffectUtility.GetRepeatedValue(armor,
            SumConfiguredEffectValues(owner, RuneHighHpHealRemoveFirstDebuffEffectId)));
    }

    private static void ApplyAdjacentAllyTurnStartHeal(CharacterRuntimeData owner)
    {
        int heal = SumConfiguredEffectValues(owner, RuneTurnStartAdjacentAllyHealEffectId);
        if (heal <= 0)
            return;

        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);
        GridManager grid = Object.FindFirstObjectByType<GridManager>();
        BattleCharacter ownerCharacter = null;

        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i]?.RuntimeData == owner ||
                characters[i]?.RuntimeData?.CharacterId == owner.CharacterId)
            {
                ownerCharacter = characters[i];
                break;
            }
        }

        if (ownerCharacter == null || grid == null)
            return;

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter ally = characters[i];
            if (ally == null || ally == ownerCharacter || ally.RuntimeData == null || ally.RuntimeData.IsDead)
                continue;

            if (AreAdjacent(ownerCharacter, ally, grid))
                BattleEffectUtility.AddStatusToPlayer(ally, "E_Heal", heal, 1, owner);
        }
    }

    private static bool AreAdjacent(BattleCharacter first, BattleCharacter second, GridManager grid)
    {
        if (first == null || second == null || grid == null ||
            first.CurrentGridIndex < 0 || second.CurrentGridIndex < 0)
        {
            return false;
        }

        Vector2Int firstCoord = grid.IndexToCoord(first.CurrentGridIndex);
        Vector2Int secondCoord = grid.IndexToCoord(second.CurrentGridIndex);
        return Mathf.Abs(firstCoord.x - secondCoord.x) + Mathf.Abs(firstCoord.y - secondCoord.y) == 1;
    }

    private static void ApplyNoDamagePreviousTurnEffect(
        CharacterRuntimeData runtime,
        int playerTurnNumber)
    {
        if (runtime == null)
            return;

        if (playerTurnNumber > 1 &&
            !HasBattleEffectApplied(runtime, DamageTakenThisTurnStateId))
        {
            int smite = SumConfiguredEffectValues(runtime, NoDamagePreviousTurnSmiteEffectId);

            if (smite > 0)
                AddTemporaryStatus(runtime, "E_Smite", smite, NoDamagePreviousTurnSmiteEffectId);
        }

        RemoveBattleEffectApplied(runtime, DamageTakenThisTurnStateId);
    }

    private static void ApplyTurnStartCostRecovery(CharacterRuntimeData runtime, int amount, string sourceId = null)
    {
        if (runtime == null || amount <= 0)
            return;

        int before = runtime.CurrentCost;
        runtime.CurrentCost = Mathf.Min(
            Mathf.Max(0, runtime.MaxCost),
            Mathf.Max(0, runtime.CurrentCost) + amount);
        BattleDamageTextPopupUI.ShowCostRecovery(runtime.CharacterId, runtime.CurrentCost - before);
        PublishRelicResult(runtime, sourceId, "ManaRecovery", runtime.CurrentCost - before);
    }

    private static void ApplyTurnStartUniqueResourceRecovery(CharacterRuntimeData runtime, int amount)
    {
        RecoverUniqueResource(runtime, amount);
    }

    private static int GetMaxUniqueResource(CharacterRuntimeData runtime)
    {
        if (runtime == null ||
            DataManager.Instance == null ||
            DataManager.Instance.CharacterDatabase == null ||
            !DataManager.Instance.CharacterDatabase.TryGet(
                runtime.CharacterId,
                out CharacterMasterData masterData) ||
            masterData == null)
        {
            return 0;
        }

        return Mathf.Max(0, masterData.MaxResource);
    }

    private static void RecoverUniqueResource(CharacterRuntimeData runtime, int amount, string sourceId = null)
    {
        if (runtime == null || amount <= 0)
            return;

        int maxResource = GetMaxUniqueResource(runtime);
        if (maxResource <= 0)
            return;

        int previousResource = UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime);
        int modifiedAmount = Mathf.Max(0, ModifyUniqueResourceGain(runtime, amount));

        ApplyUniqueResourceGainSideEffects(
            runtime,
            modifiedAmount,
            previousResource,
            maxResource);

        int gainedResource = UniqueResourceRuntimeUtility.AddDisplay(runtime, modifiedAmount, maxResource);
        if (UniqueResourceRuntimeUtility.IsKarma(runtime))
            BattleDamageTextPopupUI.ShowKarmaRecovery(runtime.CharacterId,
                gainedResource / (float)KarmaFixedPoint.UnitsPerDisplayValue);
        PublishRelicResult(runtime, sourceId, "E_Focus", UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime) - previousResource);

        if (UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime) == previousResource)
            return;

        PlayerHUDSlot[] hudSlots = Object.FindObjectsByType<PlayerHUDSlot>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < hudSlots.Length; i++)
        {
            if (hudSlots[i] != null)
                hudSlots[i].Refresh();
        }
    }

    private static void ApplyTurnStartArmor(CharacterRuntimeData runtime, int baseArmor, string sourceId = null)
    {
        if (runtime == null)
            return;

        int gainedArmor = ModifyArmorGainForPlayer(runtime, Mathf.Max(0, baseArmor));

        if (gainedArmor <= 0)
            return;

        gainedArmor = Relic.Gameplay.Battle.BattleGainRules.AddShield(runtime, gainedArmor);
        PublishRelicResult(runtime, sourceId, "E_Armor", gainedArmor);
        BattleDamageTextPopupUI.ShowArmorGain(runtime.CharacterId, gainedArmor);
    }

    private static bool TryApplyEnemyTurnStartStatusEffect(
        CharacterRuntimeData owner,
        SkillEffectEntry entry,
        string sourceId,
        int playerTurnNumber)
    {
        string statusEffectId = ResolveEnemyTurnStartStatusEffectId(entry?.EffectId);

        if (string.IsNullOrWhiteSpace(statusEffectId))
            return false;

        int stack = Mathf.Max(0, entry.ValueAmount);

        if (stack <= 0)
            return true;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < monsters.Length; i++)
        {
            MonsterUnit monster = monsters[i];

            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
                continue;

            int before = RelicStatusStack(monster.RuntimeData.StatusEffects, statusEffectId);
            BattleEffectUtility.AddStatusToMonster(monster, statusEffectId, stack, 1, owner);
            int actual = Mathf.Max(0, RelicStatusStack(monster.RuntimeData.StatusEffects, statusEffectId) - before);
            PublishRelicResult(owner, sourceId, statusEffectId, actual, monster.RuntimeData.RuntimeId, true, Mathf.Min(stack, actual));
        }

        // Each affected target has its own result; UI groups/queues those results.

        return true;
    }

    private static bool TryApplyConditionalUniqueResourceTurnStartEffect(
        CharacterRuntimeData runtime,
        SkillEffectEntry entry)
    {
        if (runtime == null || entry == null)
            return false;

        int threshold = ResolveUniqueResourceThreshold(entry.EffectId);

        if (threshold <= 0)
            return false;

        if (UniqueResourceRuntimeUtility.GetDisplayCurrent(runtime) < threshold)
            return true;

        if (entry.EffectId == UniqueResource3TurnStartArmorEffectId)
        {
            int gainedArmor = ModifyArmorGain(runtime, Mathf.Max(0, entry.ValueAmount));

            if (gainedArmor > 0)
            {
                gainedArmor = Relic.Gameplay.Battle.BattleGainRules.AddShield(runtime, gainedArmor);
                BattleDamageTextPopupUI.ShowArmorGain(runtime.CharacterId, gainedArmor);
            }

            return true;
        }

        string statusEffectId = entry.EffectId switch
        {
            UniqueResource3TurnStartAimingEffectId => "E_Aiming",
            UniqueResource3TurnStartBoostEffectId => "E_Boost",
            UniqueResource5TurnStartBoostEffectId => "E_Boost",
            _ => string.Empty
        };

        if (!string.IsNullOrWhiteSpace(statusEffectId))
            AddPassiveStatus(runtime, statusEffectId, Mathf.Max(0, entry.ValueAmount), entry.EffectId);

        return true;
    }

    private static int ResolveUniqueResourceThreshold(string effectId)
    {
        return effectId switch
        {
            UniqueResource3TurnStartAimingEffectId => 3,
            UniqueResource3TurnStartArmorEffectId => 3,
            UniqueResource3TurnStartBoostEffectId => 3,
            UniqueResource5TurnStartBoostEffectId => 5,
            _ => 0
        };
    }

    internal static int GetFirstMemoryManaDelta(PlayerReservedCommand command)
    {
        if (!IsRelicMemory(command) || command.EarlierSkillReservationCount != 0 ||
            !ShouldApplyHighHp(command.UserRuntime) || command.UserRuntime.RelicMemoryUsedThisTurn)
            return 0;

        return SumConfiguredRelicEffectValues(command.UserRuntime, HighHpFirstMemoryCost);
    }

    private static int GetConfiguredSkillCostDelta(
        PlayerReservedCommand command,
        int slotIndex,
        bool isFirstSkillInSlot,
        bool hadEarlierMoveInSlot)
    {
        if (command == null || command.SkillData == null)
            return 0;

        CharacterRuntimeData runtime = command.UserRuntime;
        SkillType skillType = command.SkillData.SkillType;
        int delta = RelicMemoryCostDelta(command, slotIndex) + SumConfiguredRuneEffectValues(
            runtime, RuneTargetSkillCostDeltaEffectId);

        if (skillType == SkillType.Buff)
            delta += SumConfiguredRelicEffectValues(runtime, BuffCostDeltaEffectId, command.CostRelicResults);

        if (skillType == SkillType.Debuff)
            delta += SumConfiguredRelicEffectValues(runtime, DebuffCostDeltaEffectId, command.CostRelicResults);

        if (IsMoveCommand(command))
            delta += SumConfiguredRelicEffectValues(runtime, MoveCostDeltaEffectId, command.CostRelicResults);

        if (skillType == SkillType.Buff && !hadEarlierMoveInSlot)
            delta += SumConfiguredRelicEffectValues(runtime, NoMoveInSlotBuffCostDeltaEffectId, command.CostRelicResults);

        if (skillType == SkillType.Debuff && hadEarlierMoveInSlot)
            delta += SumConfiguredRelicEffectValues(runtime, AfterMoveDebuffCostDeltaEffectId, command.CostRelicResults);

        if (IsUniqueResourceFull(runtime))
            delta += SumConfiguredRelicEffectValues(runtime, UniqueResourceMaxSkillCostDeltaEffectId, command.CostRelicResults);

        if (slotIndex == 0)
        {
            delta += SumConfiguredRelicEffectValues(runtime, Slot1SkillCostDeltaEffectId, command.CostRelicResults);

            if (isFirstSkillInSlot)
                delta += SumConfiguredRelicEffectValues(runtime, Slot1FirstSkillCostDeltaEffectId, command.CostRelicResults);
        }

        if (slotIndex == LastTimelineSlotIndex)
            delta += SumConfiguredRelicEffectValues(runtime, Slot5SkillCostDeltaEffectId, command.CostRelicResults);

        return delta;
    }

    public static bool UsesUniqueResource(SkillMasterData skillData)
    {
        return skillData != null &&
               skillData.ReferenceResource == ReferenceResource.UniqueResource;
    }

    public static int SelectAttackResourceCostDelta(
        SkillMasterData skillData,
        int configuredDelta)
    {
        return skillData != null && skillData.SkillType == SkillType.Attack
            ? configuredDelta
            : 0;
    }

    public static void ApplyResourceCostDelta(
        ReferenceResource resource,
        int delta,
        ref int hpCost,
        ref int cost,
        ref int resourceCost)
    {
        if (delta == 0)
            return;

        switch (resource)
        {
            case ReferenceResource.HP:
                hpCost = Mathf.Max(0, hpCost + delta);
                break;

            case ReferenceResource.UniqueResource:
                resourceCost = Mathf.Max(0, resourceCost + delta);
                break;

            case ReferenceResource.Cost:
            case ReferenceResource.MovePoint:
                cost = Mathf.Max(0, cost + delta);
                break;
        }
    }

    private static int GetConfiguredUniqueResourceCostDelta(PlayerReservedCommand command)
    {
        if (command == null || command.SkillData == null)
            return 0;

        if (command.SkillData.ReferenceResource != ReferenceResource.UniqueResource)
            return 0;

        if (command.SkillData.Category != Category.Unique)
            return 0;

        return SumConfiguredEffectValues(command.UserRuntime, UniqueResourceMinUseDeltaEffectId);
    }

    private static void ApplyTargetStatusDamageExtras(
        CharacterRuntimeData runtime,
        BattleCharacter caster,
        MonsterUnit target)
    {
        using var relicActivation = BattleRelicEffectEvents.BeginActivation();
        if (runtime == null || caster == null || target?.RuntimeData == null)
            return;

        int extraFixedDamage = 0;

        if (HasStatus(target.RuntimeData.StatusEffects, "E_Poison"))
            extraFixedDamage += SumConfiguredEffectValues(runtime, DamagePoisonedFixedEffectId);

        if (HasStatus(target.RuntimeData.StatusEffects, "E_Bleed"))
            extraFixedDamage += SumConfiguredEffectValues(runtime, DamageBleedingFixedEffectId);

        if (extraFixedDamage > 0)
        {
            int before = target.RuntimeData.CurrentHP + target.RuntimeData.CurrentShield;
            BattleEffectUtility.StatusDamageMonster(target, extraFixedDamage, showDamagePopup: false);
            int applied = before - target.RuntimeData.CurrentHP - target.RuntimeData.CurrentShield;
            if (applied > 0)
            {
                if (HasStatus(target.RuntimeData.StatusEffects, "E_Poison"))
                    PublishRelicResult(runtime, DamagePoisonedFixedEffectId, "E_Strike",
                        Mathf.Min(applied, SumConfiguredEffectValues(runtime, DamagePoisonedFixedEffectId)), target.RuntimeData.RuntimeId, true);
                if (HasStatus(target.RuntimeData.StatusEffects, "E_Bleed"))
                    PublishRelicResult(runtime, DamageBleedingFixedEffectId, "E_Strike",
                        Mathf.Min(applied, SumConfiguredEffectValues(runtime, DamageBleedingFixedEffectId)), target.RuntimeData.RuntimeId, true);
            }
        }

        int gainedArmor = 0;

        if (HasStatus(target.RuntimeData.StatusEffects, "E_Vulnerable"))
            gainedArmor = RuneEffectRules.SaturatingAdd(gainedArmor, SumConfiguredEffectValues(runtime, DamageVulnerableArmorEffectId));

        if (HasStatus(target.RuntimeData.StatusEffects, "E_Weaken"))
            gainedArmor = RuneEffectRules.SaturatingAdd(gainedArmor, SumConfiguredEffectValues(runtime, DamageWeakenedArmorEffectId));

        if (gainedArmor > 0)
        {
            BattleEffectUtility.AddShieldToPlayer(caster, gainedArmor);
            if (HasStatus(target.RuntimeData.StatusEffects, "E_Vulnerable"))
                PublishRelicResult(runtime, DamageVulnerableArmorEffectId, "E_Armor", SumConfiguredEffectValues(runtime, DamageVulnerableArmorEffectId));
            if (HasStatus(target.RuntimeData.StatusEffects, "E_Weaken"))
                PublishRelicResult(runtime, DamageWeakenedArmorEffectId, "E_Armor", SumConfiguredEffectValues(runtime, DamageWeakenedArmorEffectId));
        }

        if (!HasStatus(target.RuntimeData.StatusEffects, "E_Poison"))
        {
            int poison = SumConfiguredEffectValues(runtime, DamageNonPoisonedApplyPoisonEffectId);

            if (poison > 0)
            {
                int before = RelicStatusStack(target.RuntimeData.StatusEffects, "E_Poison");
                BattleEffectUtility.AddStatusToMonster(target, "E_Poison", poison, 1, runtime);
                int actual = Mathf.Max(0, RelicStatusStack(target.RuntimeData.StatusEffects, "E_Poison") - before);
                PublishRelicResult(runtime, DamageNonPoisonedApplyPoisonEffectId, "E_Poison", actual, target.RuntimeData.RuntimeId, true, Mathf.Min(poison, actual));
            }
        }
    }

    public static void ApplyKillTriggeredEffects(
        CharacterRuntimeData runtime,
        BattleCharacter caster,
        PlayerReservedCommand command)
    {
        if (runtime == null || runtime.IsDead)
            return;

        if (command != null &&
            command.SkillData != null &&
            command.SkillData.SkillType == SkillType.Attack &&
            command.TimelineSlotIndex == 0)
        {
            int focus = SumConfiguredEffectValues(runtime, Slot1AttackKillFocusEffectId);

            if (focus > 0)
                AddPassiveStatus(runtime, "E_Focus", focus, Slot1AttackKillFocusEffectId);
        }

        if (command != null &&
            command.SkillData != null &&
            command.SkillData.SkillType == SkillType.Attack &&
            command.TimelineSlotIndex == LastTimelineSlotIndex)
        {
            int refundToggle = SumConfiguredEffectValues(runtime, Slot5AttackKillCostRefundEffectId);

            if (refundToggle > 0)
                RefundCommandCost(runtime, command);
        }

        if (command != null && UsesUniqueResource(command.SkillData))
        {
            int focus = SumConfiguredEffectValues(runtime, UniqueSkillKillFocusEffectId);

            if (focus > 0)
                AddPassiveStatus(runtime, "E_Focus", focus, UniqueSkillKillFocusEffectId);
        }
    }

    private static void RefundCommandCost(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command)
    {
        if (runtime == null || command == null)
            return;

        int refund = Mathf.Max(0, command.Cost);

        if (refund <= 0)
            return;

        int maxCost = runtime.MaxCost > 0
            ? runtime.MaxCost
            : runtime.CurrentCost + refund;

        int before = runtime.CurrentCost;
        runtime.CurrentCost = Mathf.Min(maxCost, runtime.CurrentCost + refund);
        BattleDamageTextPopupUI.ShowCostRecovery(runtime.CharacterId, runtime.CurrentCost - before);
        PublishRelicResult(runtime, Slot5AttackKillCostRefundEffectId, "ManaRecovery", runtime.CurrentCost - before);
    }

    private static int GetConfiguredEffectValueDelta(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry entry, List<BattleRelicEffectResult> results = null)
    {
        if (runtime == null ||
            command == null ||
            command.SkillData == null ||
            entry == null)
        {
            return 0;
        }

        SkillType skillType = command.SkillData.SkillType;
        bool isDamageEffect = IsPlayerDamageEffect(entry.EffectId);
        int delta = 0;

        if (skillType == SkillType.Attack && isDamageEffect)
        {
            delta += SumConfiguredRelicEffectValues(runtime, AttackValueDeltaEffectId, results);

            if (command.TimelineSlotIndex == 0)
                delta += SumConfiguredRelicEffectValues(runtime, Slot1AttackValueDeltaEffectId, results);

            if (command.TimelineSlotIndex == LastTimelineSlotIndex)
                delta += SumConfiguredRelicEffectValues(runtime, Slot5AttackValueDeltaEffectId, results);

            if (command.HadEarlierMoveInSlot)
            {
                int perCost = SumConfiguredRelicEffectValues(runtime, AfterMoveAttackValuePerCostEffectId, results);
                delta += Mathf.Max(0, command.SameSlotMoveCostBeforeCommand) * perCost;
            }

            if (ShouldApplyLowHp(runtime))
                delta += SumConfiguredRelicEffectValues(runtime, LowHpAttackValueDeltaEffectId, results);
        }

        if (skillType == SkillType.Buff && !isDamageEffect)
        {
            delta += SumConfiguredRelicEffectValues(runtime, BuffValueDeltaEffectId, results);

            if (command.TimelineSlotIndex == 0)
                delta += SumConfiguredRelicEffectValues(runtime, Slot1BuffValueDeltaEffectId, results);

            if (ShouldApplyFullHp(runtime))
                delta += SumConfiguredRelicEffectValues(runtime, FullHpBuffValueDeltaEffectId, results);

            delta += SumConfiguredRelicEffectValues(runtime, SelfBuffBlockedBuffValueDeltaEffectId, results);
        }

        if (skillType == SkillType.Debuff && !isDamageEffect)
        {
            delta += SumConfiguredRelicEffectValues(runtime, DebuffValueDeltaEffectId, results);

            if (command.TimelineSlotIndex == 0)
                delta += SumConfiguredRelicEffectValues(runtime, Slot1DebuffValueDeltaEffectId, results);

            if (command.HadEarlierMoveInSlot)
                delta += SumConfiguredRelicEffectValues(runtime, AfterMoveDebuffValueDeltaEffectId, results);
        }

        return delta;
    }

    // Rune effects are matched by EffectIds rather than a removed TargetSkillId column.
    // Callers are responsible for checking the appropriate skill/effect conditions.
    private static int SumConfiguredRuneEffectValues(
        CharacterRuntimeData runtime,
        string effectId)
    {
        if (runtime?.EquippedRuneIds == null ||
            string.IsNullOrWhiteSpace(effectId) ||
            DataManager.Instance == null ||
            DataManager.Instance.RuneDatabase == null)
        {
            return 0;
        }

        int total = 0;
        for (int i = 0; i < runtime.EquippedRuneIds.Length; i++)
        {
            string runeId = runtime.EquippedRuneIds[i];
            if (string.IsNullOrWhiteSpace(runeId) ||
                !DataManager.Instance.RuneDatabase.TryGet(runeId, out RuneData rune) ||
                rune == null)
            {
                continue;
            }

            List<SkillEffectEntry> entries = ResolveRuneEntries(rune);
            for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
            {
                SkillEffectEntry entry = entries[entryIndex];
                if (entry != null && entry.EffectId == effectId)
                    total += GetRepeatedEntryValue(entry);
            }
        }

        return total;
    }

    private static int SumConfiguredRelicEffectValues(
        CharacterRuntimeData runtime,
        string effectId, List<BattleRelicEffectResult> results = null)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(effectId))
            return 0;

        int total = 0;
        List<EquipmentEffectEntry> effects = new();
        AddConfiguredRelicEffects(effects, runtime);

        for (int i = 0; i < effects.Count; i++)
        {
            SkillEffectEntry entry = effects[i].Entry;
            if (entry != null && entry.EffectId == effectId)
            {
                total += GetRepeatedEntryValue(entry);
                CollectRelicResult(results, runtime, effects[i].SourceId, effectId, GetRepeatedEntryValue(entry));
            }
        }

        return total;
    }

    private static int SumConfiguredEffectValues(
        CharacterRuntimeData runtime,
        string effectId, List<BattleRelicEffectResult> results = null)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(effectId))
            return 0;

        int total = 0;
        List<EquipmentEffectEntry> effects = CollectConfiguredEquipmentEffects(runtime);

        for (int i = 0; i < effects.Count; i++)
        {
            SkillEffectEntry entry = effects[i].Entry;

            if (entry == null || entry.EffectId != effectId)
                continue;

            total += GetRepeatedEntryValue(entry);
            if (effects[i].SourceId.StartsWith("Relic_", System.StringComparison.Ordinal))
                CollectRelicResult(results, runtime, effects[i].SourceId, effectId, GetRepeatedEntryValue(entry));
        }

        return total;
    }

    private static int SumConfiguredPartyEffectValues(string effectId)
    {
        if (string.IsNullOrWhiteSpace(effectId))
            return 0;

        int total = 0;
        List<CharacterRuntimeData> partyRuntimes = GetCurrentPartyRuntimeData();

        for (int i = 0; i < partyRuntimes.Count; i++)
            total += SumConfiguredEffectValues(partyRuntimes[i], effectId);

        return total;
    }

    private static List<CharacterRuntimeData> GetCurrentPartyRuntimeData()
    {
        List<CharacterRuntimeData> result = new();

        if (DataManager.Instance == null ||
            DataManager.Instance.CharacterRuntimeStore == null)
        {
            return result;
        }

        HashSet<string> addedIds = new(System.StringComparer.Ordinal);
        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        if (partyStore != null)
        {
            for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
            {
                string characterId = partyStore.GetCharacterId(i);

                if (string.IsNullOrWhiteSpace(characterId))
                    continue;

                characterId = characterId.Trim();

                if (!addedIds.Add(characterId))
                    continue;

                if (DataManager.Instance.CharacterRuntimeStore.TryGet(
                        characterId,
                        out CharacterRuntimeData runtime) &&
                    runtime != null)
                {
                    result.Add(runtime);
                }
            }
        }

        if (result.Count > 0)
            return result;

        IReadOnlyDictionary<string, CharacterRuntimeData> allCharacters =
            DataManager.Instance.CharacterRuntimeStore.GetAll();

        if (allCharacters == null)
            return result;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in allCharacters)
        {
            CharacterRuntimeData runtime = pair.Value;

            if (runtime == null || string.IsNullOrWhiteSpace(runtime.CharacterId))
                continue;

            if (addedIds.Add(runtime.CharacterId.Trim()))
                result.Add(runtime);
        }

        return result;
    }

    private static int ApplyPercentBonus(int baseAmount, int percent)
    {
        int amount = Mathf.Max(0, baseAmount);

        if (percent == 0)
            return amount;

        return Mathf.Max(0, Mathf.CeilToInt(amount * (1f + percent / 100f)));
    }

    private static bool ApplyCollisionExtraDamage(
        CharacterRuntimeData runtime,
        BattleCharacter playerTarget,
        MonsterUnit monsterTarget)
    {
        int extraDamage = SumConfiguredEffectValues(runtime, CollisionTargetDamageDeltaEffectId);

        if (extraDamage <= 0)
            return false;

        if (playerTarget != null &&
            playerTarget.RuntimeData != null &&
            !playerTarget.RuntimeData.IsDead &&
            playerTarget.RuntimeData.CharacterId != runtime.CharacterId &&
            !IsCrashDamageImmune(playerTarget.RuntimeData))
        {
            int hpBefore = playerTarget.RuntimeData.CurrentHP;
            BattleEffectUtility.StatusDamagePlayer(playerTarget, extraDamage);
            return hpBefore > 0 && playerTarget.RuntimeData.CurrentHP <= 0;
        }

        if (monsterTarget != null &&
            monsterTarget.RuntimeData != null &&
            !monsterTarget.RuntimeData.IsDead)
        {
            int hpBefore = monsterTarget.RuntimeData.CurrentHP;
            BattleEffectUtility.StatusDamageMonster(monsterTarget, extraDamage);
            return hpBefore > 0 && monsterTarget.RuntimeData.CurrentHP <= 0;
        }

        return false;
    }

    private static bool HasConfiguredRelicEffect(
        CharacterRuntimeData runtime,
        string relicId,
        string effectId)
    {
        if (runtime == null ||
            string.IsNullOrWhiteSpace(relicId) ||
            string.IsNullOrWhiteSpace(effectId) ||
            DataManager.Instance == null ||
            DataManager.Instance.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relic))
        {
            return false;
        }

        List<SkillEffectEntry> entries = ResolveRelicEntries(relic);

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].EffectId == effectId)
                return true;
        }

        return false;
    }

    private static List<EquipmentEffectEntry> CollectConfiguredEquipmentEffects(
        CharacterRuntimeData runtime)
    {
        List<EquipmentEffectEntry> result = new();

        if (runtime == null || DataManager.Instance == null)
            return result;

        AddConfiguredRuneEffects(result, runtime);
        AddConfiguredRelicEffects(result, runtime);
        return result;
    }

    private static void AddConfiguredRuneEffects(
        List<EquipmentEffectEntry> result,
        CharacterRuntimeData runtime)
    {
        if (result == null ||
            runtime?.EquippedRuneIds == null ||
            DataManager.Instance == null ||
            DataManager.Instance.RuneDatabase == null)
        {
            return;
        }

        for (int i = 0; i < runtime.EquippedRuneIds.Length; i++)
        {
            string runeId = runtime.EquippedRuneIds[i];

            if (string.IsNullOrWhiteSpace(runeId) ||
                !DataManager.Instance.RuneDatabase.TryGet(runeId, out RuneData rune) ||
                rune == null)
            {
                continue;
            }

            AddEntries(result, rune.RuneId, ResolveRuneEntries(rune));
        }
    }

    private static void AddConfiguredRelicEffects(
        List<EquipmentEffectEntry> result,
        CharacterRuntimeData runtime)
    {
        if (result == null ||
            runtime?.EquippedRelicIds == null ||
            DataManager.Instance == null ||
            DataManager.Instance.RelicDatabase == null)
        {
            return;
        }

        for (int i = 0; i < runtime.EquippedRelicIds.Length; i++)
        {
            string relicId = runtime.EquippedRelicIds[i];

            if (string.IsNullOrWhiteSpace(relicId) ||
                !DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relic) ||
                relic == null ||
                ActiveRelicEffectResolver.IsActiveRelic(relic))
            {
                continue;
            }

            AddEntries(result, relic.FragmentId, ResolveRelicEntries(relic));
        }
    }

    private static void AddEntries(
        List<EquipmentEffectEntry> result,
        string sourceId,
        List<SkillEffectEntry> entries)
    {
        if (result == null || entries == null)
            return;

        string normalizedSourceId = string.IsNullOrWhiteSpace(sourceId)
            ? "Unknown"
            : sourceId.Trim();

        for (int i = 0; i < entries.Count; i++)
        {
            SkillEffectEntry entry = entries[i];

            if (entry == null || string.IsNullOrWhiteSpace(entry.EffectId))
                continue;

            entry.EffectId = entry.EffectId.Trim();
            result.Add(new EquipmentEffectEntry(normalizedSourceId, entry));
        }
    }

    private static List<SkillEffectEntry> ResolveRelicEntries(RelicData relic)
    {
        if (relic == null)
            return new List<SkillEffectEntry>();

        // 유물은 현재 GameData의 EffectIds / ValueRate / CountRate를 기준으로 다시 파싱합니다.
        // 런타임에 남아 있는 이전 EffectEntries 캐시 때문에 새로 추가한 효과가 누락되는 것을 방지합니다.
        return SkillEffectParser.Parse(
            relic,
            DataManager.Instance != null ? DataManager.Instance.EffectDatabase : null);
    }

    private static List<SkillEffectEntry> ResolveRuneEntries(RuneData rune)
    {
        if (rune == null)
            return new List<SkillEffectEntry>();

        // 룬도 현재 GameData 값을 기준으로 매번 파싱합니다.
        // 이전 EffectEntries 캐시가 남아 새 EffectIds가 누락되는 것을 방지합니다.
        return SkillEffectParser.Parse(
            rune,
            DataManager.Instance != null ? DataManager.Instance.EffectDatabase : null);
    }

    private static int GetRepeatedEntryValue(SkillEffectEntry entry)
    {
        if (entry == null)
            return 0;

        return entry.ValueAmount * Mathf.Max(1, entry.CountAmount);
    }

    private static bool MatchesConfiguredTurn(
        SkillEffectEntry entry,
        int playerTurnNumber)
    {
        if (entry == null)
            return false;

        int configuredTurn = entry.CountAmount;
        return configuredTurn <= 0 || configuredTurn == playerTurnNumber;
    }

    private static string ResolveTurnStartStatusEffectId(string turnStartEffectId)
    {
        return turnStartEffectId switch
        {
            TurnStartChargeEffectId => "E_Charge",
            TurnStartFocusEffectId => "E_Focus",
            TurnStartSwiftEffectId => "E_Swift",
            TurnStartBoostEffectId => "E_Boost",
            TurnStartSmiteEffectId => "E_Smite",
            TurnStartLifestealEffectId => "E_Lifesteal",
            "E_Rune_Turn1_Ward" => RuneEffectRules.ResolveTurnStartRuneStatus("E_Rune_Turn1_Ward"),
            _ => string.Empty
        };
    }

    private static string ResolveEnemyTurnStartStatusEffectId(string turnStartEffectId)
    {
        return turnStartEffectId switch
        {
            TurnStartAllEnemyVulnerableEffectId => "E_Vulnerable",
            TurnStartAllEnemyWeakenEffectId => "E_Weaken",
            TurnStartAllEnemyPoisonEffectId => "E_Poison",
            TurnStartAllEnemyBleedEffectId => "E_Bleed",
            _ => string.Empty
        };
    }

    private static bool IsSlotMaskEmpty(int emptySlotMask, int requiredSlotMask)
    {
        int mask = Mathf.Max(0, requiredSlotMask);

        if (mask <= 0)
            return true;

        return (emptySlotMask & mask) == mask;
    }

    private static void QueueNextTurnSmite(
        CharacterRuntimeData runtime,
        string sourceId,
        int stack,
        int targetTurnNumber)
    {
        if (runtime == null || stack <= 0 || targetTurnNumber <= 0)
            return;

        if (runtime.PendingNextTurnSmiteTurn != targetTurnNumber)
        {
            runtime.PendingNextTurnSmiteTurn = targetTurnNumber;
            runtime.PendingNextTurnSmiteStack = 0;
        }

        runtime.PendingNextTurnSmiteStack += stack;
    }

    private static void ApplyQueuedNextTurnSmite(
        CharacterRuntimeData runtime,
        int playerTurnNumber)
    {
        if (runtime == null ||
            runtime.PendingNextTurnSmiteStack <= 0 ||
            runtime.PendingNextTurnSmiteTurn != playerTurnNumber)
        {
            return;
        }

        int stack = runtime.PendingNextTurnSmiteStack;
        runtime.PendingNextTurnSmiteStack = 0;
        runtime.PendingNextTurnSmiteTurn = 0;

        AddTemporaryStatus(runtime, "E_Smite", stack, TurnStartSmiteIfSlotsEmptyMaskEffectId);
    }

    private static void QueueNextTurnBoost(
        CharacterRuntimeData runtime,
        string sourceId,
        int stack,
        int targetTurnNumber)
    {
        if (runtime == null || stack <= 0 || targetTurnNumber <= 0)
            return;

        if (runtime.PendingNextTurnBoostTurn != targetTurnNumber)
        {
            runtime.PendingNextTurnBoostTurn = targetTurnNumber;
            runtime.PendingNextTurnBoostStack = 0;
        }

        runtime.PendingNextTurnBoostStack += stack;
    }

    private static void ApplyQueuedNextTurnBoost(
        CharacterRuntimeData runtime,
        int playerTurnNumber)
    {
        if (runtime == null ||
            runtime.PendingNextTurnBoostStack <= 0 ||
            runtime.PendingNextTurnBoostTurn != playerTurnNumber)
        {
            return;
        }

        int stack = runtime.PendingNextTurnBoostStack;
        runtime.PendingNextTurnBoostStack = 0;
        runtime.PendingNextTurnBoostTurn = 0;

        AddTemporaryStatus(runtime, "E_Boost", stack, TurnStartBoostIfSlotsEmptyMaskEffectId);
    }

    private static void AddTemporaryStatus(
        CharacterRuntimeData runtime,
        string effectId,
        int stack,
        string sourceId, CharacterRuntimeData sourceOwner = null)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(effectId) || stack <= 0)
            return;

        if (runtime.StatusEffects == null)
            runtime.StatusEffects = new List<StatusEffectRuntimeData>();

        for (int i = 0; i < runtime.StatusEffects.Count; i++)
        {
            StatusEffectRuntimeData existing = runtime.StatusEffects[i];
            if (existing == null || existing.EffectId != effectId)
                continue;

            existing.Stack = RuneEffectRules.SaturatingAdd(existing.Stack, stack);
            existing.TurnCount = Mathf.Max(existing.TurnCount, 1);
            existing.IsPassive = false;
            existing.SourceSkillId = sourceId;
            existing.SourceCharacterId = (sourceOwner ?? runtime).CharacterId;
            BattleDamageTextPopupUI.ShowCharacterStatusChange(runtime.CharacterId, effectId, stack);
            PublishRelicResult(sourceOwner ?? runtime, sourceId, effectId, stack, runtime.CharacterId);
            return;
        }

        runtime.StatusEffects.Add(new StatusEffectRuntimeData
        {
            EffectId = effectId,
            Stack = stack,
            TurnCount = 1,
            IsPassive = false,
            SourceSkillId = sourceId,
            SourceCharacterId = (sourceOwner ?? runtime).CharacterId
        });
        BattleDamageTextPopupUI.ShowCharacterStatusChange(runtime.CharacterId, effectId, stack);
        PublishRelicResult(sourceOwner ?? runtime, sourceId, effectId, stack, runtime.CharacterId);
    }

    private static void AddPassiveStatus(
        CharacterRuntimeData runtime,
        string effectId,
        int stack,
        string sourceId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(effectId) || stack <= 0)
            return;

        if (runtime.StatusEffects == null)
            runtime.StatusEffects = new List<StatusEffectRuntimeData>();

        runtime.StatusEffects.Add(new StatusEffectRuntimeData
        {
            EffectId = effectId,
            Stack = stack,
            TurnCount = 1,
            IsPassive = true,
            SourceSkillId = sourceId
        });
        PublishRelicResult(runtime, sourceId, effectId, stack);
    }

    private static bool IsRelic07SelectedAttackSkill(
        CharacterRuntimeData runtime,
        string skillId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(skillId))
            return false;

        List<string> attackSkillIds = GetEquippedAttackSkillIds(runtime);

        if (attackSkillIds.Count <= 0)
            return true;

        attackSkillIds.Sort(System.StringComparer.Ordinal);

        int selectedIndex = GetStableHash(runtime.CharacterId) % attackSkillIds.Count;
        return attackSkillIds[selectedIndex] == skillId;
    }

    private static List<string> GetEquippedAttackSkillIds(CharacterRuntimeData runtime)
    {
        List<string> result = new();

        AddAttackSkillId(result, runtime.UniqueSkillId);
        AddAttackSkillId(result, runtime.AbilitySkillId);

        if (runtime.EquippedSkillIds != null)
        {
            for (int i = 0; i < runtime.EquippedSkillIds.Length; i++)
                AddAttackSkillId(result, runtime.EquippedSkillIds[i]);
        }

        return result;
    }

    private static void AddAttackSkillId(List<string> result, string skillId)
    {
        if (result == null || string.IsNullOrWhiteSpace(skillId))
            return;

        if (result.Contains(skillId))
            return;

        if (DataManager.Instance == null || DataManager.Instance.SkillDatabase == null)
        {
            result.Add(skillId);
            return;
        }

        SkillMasterData skillData = DataManager.Instance.SkillDatabase.Get(skillId);

        if (skillData != null && skillData.SkillType == SkillType.Attack)
            result.Add(skillId);
    }

    private static int GetStableHash(string text)
    {
        unchecked
        {
            int hash = 23;

            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                    hash = hash * 31 + text[i];
            }

            return Mathf.Abs(hash);
        }
    }

    public static bool IsPlayerDamageEffect(string effectId)
    {
        return effectId == "E_Strike" || effectId == "E_Pierce" ||
               effectId == "E_MissingHPStrike" || effectId == "E_ArmorStrike" ||
               effectId == "E_RandomStrike" || effectId == "E_StrikeByVulnerable" ||
               effectId == "E_StrikeByTargetPoison" || effectId == "E_DamageUpIfBleeding" ||
               effectId == "E_StrikeCountByBuff" || effectId == "E_StrikeCountByDebuff";
    }

    public static bool UsesDamageParameterCount(string effectId) =>
        effectId == "E_StrikeByVulnerable" || effectId == "E_StrikeByTargetPoison";

    public static bool ShouldIgnoreArmor(CharacterRuntimeData runtime, PlayerReservedCommand command) =>
        command?.SkillData?.SkillType == SkillType.Attack &&
        command.TimelineSlotIndex == LastTimelineSlotIndex &&
        SumConfiguredEffectValues(runtime, Slot5AttackPierceEffectId) > 0;

    public static bool IsPlayerHitCountEffect(string effectId)
    {
        return IsPlayerDamageEffect(effectId) && !UsesDamageParameterCount(effectId);
    }

    public static int ResolvePlayerDamageBaseValue(
        string effectId,
        int effectValue,
        int currentShield,
        int maxHp,
        int currentHp)
    {
        int value = Mathf.Max(0, effectValue);

        if (effectId == "E_ArmorStrike")
            return NewSkillEffectRules.ResolveArmorStrikeDamage(currentShield, value);

        if (effectId == "E_MissingHPStrike")
        {
            int missingHp = Mathf.Max(0, maxHp - currentHp);
            return Mathf.Max(0, Mathf.CeilToInt(missingHp * (value / 100f)));
        }

        return value;
    }

    public static int ApplyDamageRelicModifier(
        int currentValue,
        string effectId,
        int modifierValue)
    {
        int value = Mathf.Max(0, currentValue);
        if (effectId == UniqueSkillValuePercentEffectId)
            return Mathf.Max(0, Mathf.CeilToInt(value * (1f + modifierValue / 100f)));

        return Mathf.Max(0, value + modifierValue);
    }

    private static int ApplyOrderedRelicDamageModifiers(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        int baseValue, List<BattleRelicEffectResult> results = null)
    {
        int value = Mathf.Max(0, baseValue);
        if (runtime == null || command?.SkillData == null)
            return value;

        List<EquipmentEffectEntry> effects = new();
        AddConfiguredRelicEffects(effects, runtime);
        for (int i = 0; i < effects.Count; i++)
        {
            SkillEffectEntry relicEffect = effects[i].Entry;
            if (relicEffect == null)
                continue;

            if (relicEffect.EffectId == UniqueSkillValuePercentEffectId)
            {
                if (UsesUniqueResource(command.SkillData))
                {
                    int before = value;
                    value = ApplyDamageRelicModifier(
                        value,
                        relicEffect.EffectId,
                        relicEffect.ValueAmount);
                    CollectRelicResult(results, runtime, effects[i].SourceId, relicEffect.EffectId, value - before);
                }
                continue;
            }

            int delta = GetRelicDamageDeltaForEntry(runtime, command, relicEffect);
            if (delta != 0)
            {
                int before = value;
                value = ApplyDamageRelicModifier(value, relicEffect.EffectId, delta);
                CollectRelicResult(results, runtime, effects[i].SourceId, relicEffect.EffectId, value - before);
            }
        }

        return value;
    }

    private static int GetRelicDamageDeltaForEntry(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry relicEffect)
    {
        if (runtime != null && relicEffect != null && IsRelicMemory(command))
        {
            int conditional = RelicEffectRules.ReservedMemoryDamageBonus(relicEffect.EffectId,
                command.RelicReservedMemoryCount, relicEffect.ValueAmount, relicEffect.CountAmount);
            if (conditional != 0) return conditional;
            if (relicEffect.EffectId == SoloFirstSlotDamage && CanApplySoloSlotDamage(command))
                return relicEffect.ValueAmount;
        }
        if (runtime == null || command?.SkillData == null || relicEffect == null ||
            command.SkillData.SkillType != SkillType.Attack)
        {
            return 0;
        }

        switch (relicEffect.EffectId)
        {
            case AttackValueDeltaEffectId:
                return relicEffect.ValueAmount;
            case Slot1AttackValueDeltaEffectId:
                return command.TimelineSlotIndex == 0 ? relicEffect.ValueAmount : 0;
            case Slot5AttackValueDeltaEffectId:
                return command.TimelineSlotIndex == LastTimelineSlotIndex
                    ? relicEffect.ValueAmount
                    : 0;
            case AfterMoveAttackValuePerCostEffectId:
                return command.HadEarlierMoveInSlot
                    ? Mathf.Max(0, command.SameSlotMoveCostBeforeCommand) * relicEffect.ValueAmount
                    : 0;
            case LowHpAttackValueDeltaEffectId:
                return ShouldApplyLowHp(runtime) ? relicEffect.ValueAmount : 0;
            default:
                return 0;
        }
    }

    private static bool ShouldDoubleBuffApplication(
        CharacterRuntimeData runtime,
        PlayerReservedCommand command,
        SkillEffectEntry entry)
    {
        if (GetStatusStack(runtime, BuffApplyDoubleEffectId) <= 0)
            return false;

        if (command == null || command.SkillData == null || entry == null)
            return false;

        if (command.SkillData.SkillType != SkillType.Buff)
            return false;

        return !IsPlayerHitCountEffect(entry.EffectId);
    }

    private static bool IsLastTimelineSlot(PlayerReservedCommand command)
    {
        return command != null && command.TimelineSlotIndex == LastTimelineSlotIndex;
    }

    private static bool ShouldApplyLowHp(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.MaxHP <= 0)
            return false;

        return runtime.CurrentHP / (float)runtime.MaxHP <= 0.3f;
    }

    private static bool ShouldApplyHighHp(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.MaxHP <= 0)
            return false;

        return runtime.CurrentHP / (float)runtime.MaxHP >= 0.9f;
    }

    private static bool ShouldApplyFullHp(CharacterRuntimeData runtime)
    {
        if (runtime == null || runtime.MaxHP <= 0)
            return false;

        return runtime.CurrentHP >= runtime.MaxHP;
    }

    private static bool IsUniqueResourceFull(CharacterRuntimeData runtime)
    {
        if (runtime == null ||
            DataManager.Instance == null ||
            DataManager.Instance.CharacterDatabase == null)
        {
            return false;
        }

        if (!DataManager.Instance.CharacterDatabase.TryGet(
                runtime.CharacterId,
                out CharacterMasterData masterData) ||
            masterData == null ||
            masterData.MaxResource <= 0)
        {
            return false;
        }

        return UniqueResourceRuntimeUtility.IsAtMax(runtime, masterData.MaxResource);
    }

    private static bool IsCharacter(CharacterRuntimeData runtime, string characterId)
    {
        return runtime != null && runtime.CharacterId == characterId;
    }

    private static bool TryMarkBattleEffectApplied(
        CharacterRuntimeData runtime,
        string effectId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(effectId))
            return false;

        if (runtime.AppliedBattleEquipmentEffectIds == null)
            runtime.AppliedBattleEquipmentEffectIds = new List<string>();

        if (runtime.AppliedBattleEquipmentEffectIds.Contains(effectId))
            return false;

        runtime.AppliedBattleEquipmentEffectIds.Add(effectId);
        return true;
    }

    private static bool HasBattleEffectApplied(
        CharacterRuntimeData runtime,
        string effectId)
    {
        if (runtime == null ||
            runtime.AppliedBattleEquipmentEffectIds == null ||
            string.IsNullOrWhiteSpace(effectId))
        {
            return false;
        }

        return runtime.AppliedBattleEquipmentEffectIds.Contains(effectId);
    }

    private static void RemoveBattleEffectApplied(
        CharacterRuntimeData runtime,
        string effectId)
    {
        if (runtime == null ||
            runtime.AppliedBattleEquipmentEffectIds == null ||
            string.IsNullOrWhiteSpace(effectId))
        {
            return;
        }

        runtime.AppliedBattleEquipmentEffectIds.Remove(effectId);
    }

    private static int GetStatusStack(
        CharacterRuntimeData runtime,
        string effectId)
    {
        if (runtime == null ||
            runtime.StatusEffects == null ||
            string.IsNullOrWhiteSpace(effectId))
        {
            return 0;
        }

        for (int i = 0; i < runtime.StatusEffects.Count; i++)
        {
            StatusEffectRuntimeData status = runtime.StatusEffects[i];

            if (status == null)
                continue;

            if (status.EffectId == effectId)
                return Mathf.Max(0, status.Stack);
        }

        return 0;
    }

    private static bool HasStatus(
        List<StatusEffectRuntimeData> statuses,
        string effectId)
    {
        if (statuses == null || string.IsNullOrWhiteSpace(effectId))
            return false;

        for (int i = 0; i < statuses.Count; i++)
        {
            StatusEffectRuntimeData status = statuses[i];

            if (status != null && status.EffectId == effectId)
                return Mathf.Max(0, status.Stack) > 0;
        }

        return false;
    }

    private static void ApplyNegativeCostDelta(
        ref int hpCost,
        ref int cost,
        ref int resourceCost,
        ref int shieldCost,
        int delta)
    {
        int remaining = Mathf.Abs(delta);

        while (remaining > 0)
        {
            int beforeHp = hpCost;
            int beforeCost = cost;
            int beforeResource = resourceCost;
            int beforeShield = shieldCost;

            ReduceFirstPositiveCost(
                ref hpCost,
                ref cost,
                ref resourceCost,
                ref shieldCost);

            if (beforeHp == hpCost &&
                beforeCost == cost &&
                beforeResource == resourceCost &&
                beforeShield == shieldCost)
            {
                return;
            }

            remaining--;
        }
    }

    private static void ReduceFirstPositiveCost(
        ref int hpCost,
        ref int cost,
        ref int resourceCost,
        ref int shieldCost)
    {
        if (cost > 0)
        {
            cost -= 1;
            return;
        }

        if (resourceCost > 0)
        {
            resourceCost -= 1;
            return;
        }

        if (shieldCost > 0)
        {
            shieldCost -= 1;
            return;
        }

        if (hpCost > 0)
            hpCost -= 1;
    }
}
