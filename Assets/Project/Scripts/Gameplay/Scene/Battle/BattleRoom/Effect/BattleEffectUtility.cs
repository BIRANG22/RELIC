using System.Collections.Generic;
using UnityEngine;
using Relic.Gameplay.Battle;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;

public static class BattleEffectUtility
{
    private const string BarrierEffectId = "E_Barrier";
    private const string BondEffectId = "E_Bond";

    // Scene adapter: core kill rewards only receive runtime snapshots and stable IDs.
    public static void HandleRelicKill(CharacterRuntimeData owner, MonsterUnit victim, bool wasBleeding = false, PlayerReservedCommand command = null)
    {
        if (owner == null || owner.IsDead || victim?.RuntimeData == null || !victim.RuntimeData.IsDead ||
            !string.IsNullOrEmpty(victim.RuntimeData.RelicDefeatedByCharacterId)) return;
        var units = Object.FindObjectsByType<MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        System.Array.Sort(units, (a, b) => string.CompareOrdinal(a.RuntimeData?.RuntimeId, b.RuntimeData?.RuntimeId));
        var enemies = new List<MonsterRuntimeData>();
        var before = new Dictionary<string, int>();
        foreach (var unit in units)
        {
            var runtime = unit.RuntimeData;
            if (runtime == null || string.IsNullOrEmpty(runtime.RuntimeId) || before.ContainsKey(runtime.RuntimeId)) continue;
            enemies.Add(runtime);
            before[runtime.RuntimeId] = BattleEquipmentEffectService.RelicStatusStack(runtime.StatusEffects, "E_Poison");
        }
        if (!BattleEquipmentEffectService.HandleRelicKill(owner, victim.RuntimeData, enemies, wasBleeding)) return;
        BattleEquipmentEffectService.ApplyKillTriggeredEffects(owner, null, command);
        foreach (var unit in units)
        {
            var runtime = unit.RuntimeData;
            if (runtime == null || string.IsNullOrEmpty(runtime.RuntimeId) || !before.TryGetValue(runtime.RuntimeId, out int old)) continue;
            if (BattleEquipmentEffectService.RelicStatusStack(runtime.StatusEffects, "E_Poison") <= old) continue;
            PlayStatusVfx(ResolveUnitAnimator(unit), "E_Poison");
            unit.ShowTemporaryHUDForEffect();
        }
    }

    public static System.Action<BattleCharacter> OnPlayerDamaged;
    public static System.Action<BattleCharacter> OnPlayerHudRefreshRequested;
    // Raised as soon as Swift is actually applied, before the skill animation finishes.
    public static System.Action<BattleCharacter> OnPlayerSwiftApplied;

    public static BattleCharacter GetPlayerTargetOrCaster(BattleEffectContext context)
    {
        if (context == null)
            return null;

        return context.PlayerTarget != null ? context.PlayerTarget : context.PlayerCaster;
    }

    public static MonsterUnit GetMonsterTargetOrCaster(BattleEffectContext context)
    {
        if (context == null)
            return null;

        return context.MonsterTarget != null ? context.MonsterTarget : context.MonsterCaster;
    }

    public static bool IsDeadPlayer(BattleCharacter target)
    {
        return target == null ||
               target.RuntimeData == null ||
               target.RuntimeData.IsDead;
    }

    public static bool AddOrStackStatus(
        List<StatusEffectRuntimeData> statusEffects,
        string effectId,
        int value,
        int count = 1, string sourceCharacterId = null)
    {
        if (statusEffects == null)
            return false;

        if (string.IsNullOrWhiteSpace(effectId))
            return false;

        int stack = GetRepeatedValue(value, count);

        if (stack <= 0)
            return false;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            StatusEffectRuntimeData status = statusEffects[i];

            if (status == null)
                continue;

            if (status.EffectId != effectId)
                continue;

            // 일반 스킬/효과로 얻는 상태는 패시브 상태와 분리해서 유지합니다.
            // 패시브 갱신 시 IsPassive 상태만 제거되므로 서로 합치면 일반 스택도 함께 사라질 수 있습니다.
            if (status.IsPassive)
                continue;
            int before = Mathf.Max(0, status.Stack);
            status.Stack = RuneEffectRules.SaturatingAdd(before, stack);
            if (status.Stack == before) return false;
            // Keep one stack per effect; periodic effects credit the latest contributor.
            if (!string.IsNullOrEmpty(sourceCharacterId)) status.SourceCharacterId = sourceCharacterId;
            status.TurnCount = Mathf.Max(status.TurnCount, 1);
            return true;
        }

        statusEffects.Add(new StatusEffectRuntimeData
        {
            EffectId = effectId,
            Stack = stack,
            TurnCount = 1,
            SourceCharacterId = sourceCharacterId
        });

        return true;
    }

    public static int GetRepeatedValue(int value, int count)
    {
        value = Mathf.Max(0, value);
        count = Mathf.Max(0, count);

        if (value <= 0 || count <= 0)
            return 0;

        return (int)System.Math.Min(int.MaxValue, (long)value * count);
    }

    public static int GetRepeatedValue(BattleEffectContext context)
    {
        if (context == null)
            return 0;

        return GetRepeatedValue(context.Value, context.Count);
    }

    public static bool AddStatusToDefaultTarget(
        BattleEffectContext context,
        string effectId)
    {
        if (context == null)
            return false;

        if (context.PlayerTarget != null)
            return AddStatusToPlayer(context.PlayerTarget, effectId, context.Value, context.Count, context.PlayerCaster?.RuntimeData);

        if (context.PlayerCaster != null)
            return AddStatusToPlayer(context.PlayerCaster, effectId, context.Value, context.Count, context.PlayerCaster?.RuntimeData);

        if (context.MonsterTarget != null)
            return AddStatusToMonster(context.MonsterTarget, effectId, context.Value, context.Count, context.PlayerCaster?.RuntimeData);

        if (context.MonsterCaster != null)
            return AddStatusToMonster(context.MonsterCaster, effectId, context.Value, context.Count);

        return false;
    }

    public static bool AddStatusToPlayer(
        BattleCharacter target,
        string effectId,
        int stack,
        int count = 1, CharacterRuntimeData sourceOwner = null)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return false;

        if (string.IsNullOrWhiteSpace(effectId) || GetRepeatedValue(stack, count) <= 0)
            return false;

        int original = GetRepeatedValue(stack, count);
        int total = effectId == "E_Boost" ? BattleEquipmentEffectService.ModifyRelicAllyBoost(sourceOwner, target.RuntimeData, original) : original;
        int prior = BattleEquipmentEffectService.RelicStatusStack(target.RuntimeData.StatusEffects, effectId);
        if (AddOrStackStatus(target.RuntimeData.StatusEffects, effectId, total, 1, sourceOwner?.CharacterId))
        {
            int applied = BattleEquipmentEffectService.RelicStatusStack(target.RuntimeData.StatusEffects, effectId) - prior;
            if (applied > 0) BattleEffectInfoFeed.Report(target, effectId, applied);
            BattleDamageTextPopupUI.ShowStatusChange(target.transform, effectId, total);
            if (effectId == "E_Boost") BattleEquipmentEffectService.RecordRelicAllyBoost(sourceOwner, target.RuntimeData, original, total);
            PlayStatusVfx(ResolveUnitAnimator(target), effectId);
            OnPlayerHudRefreshRequested?.Invoke(target);
            if (effectId == "E_Swift")
                OnPlayerSwiftApplied?.Invoke(target);
            return true;
        }

        return false;
    }

    public static bool AddStatusToMonster(
        MonsterUnit target,
        string effectId,
        int stack,
        int count = 1, CharacterRuntimeData sourceOwner = null)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return false;

        int original = GetRepeatedValue(stack, count);
        int total = original;
        int relicContribution = 0;
        bool applied;
        if (effectId == "E_Poison")
        {
            var result = BattleEquipmentEffectService.ApplyPoisonState(sourceOwner, target.RuntimeData, original);
            total = result.ActualAmount;
            relicContribution = result.RelicAmount;
            applied = result.Applied;
        }
        else
        {
            int before = BattleEquipmentEffectService.RelicStatusStack(target.RuntimeData.StatusEffects, effectId);
            applied = AddOrStackStatus(target.RuntimeData.StatusEffects, effectId, total, 1, sourceOwner?.CharacterId);
            if (applied) total = Mathf.Max(0, BattleEquipmentEffectService.RelicStatusStack(target.RuntimeData.StatusEffects, effectId) - before);
        }
        if (applied && effectId == "E_Poison") BattleEquipmentEffectService.HandlePoisonApplied(sourceOwner, total);
        if (applied && relicContribution > 0)
            BattleEquipmentEffectService.PublishRelicResult(sourceOwner, BattleEquipmentEffectService.PoisonApplyDelta,
                effectId, relicContribution, target.RuntimeData.RuntimeId, true);

        if (applied)
        {
            BattleEffectInfoFeed.Report(target, effectId, total);
            BattleDamageTextPopupUI.TryShowStatusChange(target.transform, effectId, total);
            PlayStatusVfx(ResolveUnitAnimator(target), effectId);
        }

        target.ShowTemporaryHUDForEffect();
        return applied;
    }

    public static void ApplyMovementBleed(BattleCharacter target)
    {
        if (target?.RuntimeData == null || target.RuntimeData.IsDead) return;
        int damage = BattleStatusEffectService.ConsumeBleedMoveStep(target.RuntimeData.StatusEffects);
        if (damage <= 0) return;
        BattleDamageTextPopupUI.ShowStatusChange(target.transform, "E_Bleed", -1);
        int beforeBleed = target.RuntimeData.CurrentHP;
        StatusDamagePlayer(target, damage);
        BattleEffectInfoFeed.ReportPeriodic(target, "E_Bleed", beforeBleed - target.RuntimeData.CurrentHP);
        if (target.RuntimeData.IsDead) ResolveUnitAnimator(target)?.PlayDead();
    }

    public static void ApplyMovementBleed(MonsterUnit target)
    {
        if (target?.RuntimeData == null || target.RuntimeData.IsDead) return;
        string source = target.RuntimeData.StatusEffects?.Find(s => s != null && s.EffectId == "E_Bleed" && s.Stack > 0)?.SourceCharacterId;
        int damage = BattleStatusEffectService.ConsumeBleedMoveStep(target.RuntimeData.StatusEffects);
        if (damage <= 0) return;
        BattleDamageTextPopupUI.ShowStatusChange(target.transform, "E_Bleed", -1);
        int beforeBleed = target.RuntimeData.CurrentHP;
        StatusDamageMonster(target, damage);
        BattleEffectInfoFeed.ReportPeriodic(target, "E_Bleed", beforeBleed - target.RuntimeData.CurrentHP);
        if (target.RuntimeData.IsDead) HandleRelicKill(BattleEquipmentEffectService.FindRelicOwner(source), target, true);
    }

    private static BattleUnitAnimator ResolveUnitAnimator(Component target)
    {
        if (target == null)
            return null;

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
            return animator;

        animator = target.GetComponentInChildren<BattleUnitAnimator>(true);

        if (animator != null)
            return animator;

        return target.GetComponentInParent<BattleUnitAnimator>();
    }

    private static void PlayStatusVfx(BattleUnitAnimator animator, string effectId)
    {
        if (animator == null)
            return;

        animator.PlayStatusVfx(effectId);
    }

    private static void PlayHealVfx(BattleUnitAnimator animator)
    {
        if (animator == null)
            return;

        animator.PlayHeal();
    }

    public static void DamagePlayer(BattleCharacter target, int damage, bool countDirectMonsterHit = false)
    {
        damage = Mathf.Max(0, damage);

        if (TryDistributeBondDamage(target, damage, out List<BondDamageShare> shares))
        {
            for (int i = 0; i < shares.Count; i++)
            {
                BondDamageShare share = shares[i];
                if (share.Damage <= 0)
                    continue;

                DamagePlayerInternal(
                    share.Target,
                    share.Damage,
                    countDirectMonsterHit && share.Target == target);
            }
            return;
        }

        DamagePlayerInternal(target, damage, countDirectMonsterHit);
    }

    private static void DamagePlayerInternal(BattleCharacter target, int damage, bool countDirectMonsterHit)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);
        damage = BattleEquipmentEffectService.ReduceAllRelicDamage(target.RuntimeData, damage);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        if (damage > 0 && TryBlockDamageWithBarrier(target))
            return;

        int hpBefore = target.RuntimeData.CurrentHP;

        int shieldDamage = Mathf.Min(target.RuntimeData.CurrentShield, damage);
        target.RuntimeData.CurrentShield -= shieldDamage;
        damage -= shieldDamage;

        if (damage > 0)
        {
            target.RuntimeData.CurrentHP =
                Mathf.Max(0, target.RuntimeData.CurrentHP - damage);
        }

        int hpDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        int appliedDamage = shieldDamage + hpDamage;
        BattleRunStatisticsRecorder.RecordDamageTaken(
            target.RuntimeData.CharacterId,
            appliedDamage,
            hpBefore > 0 && target.RuntimeData.CurrentHP <= 0);

        if (appliedDamage > 0)
        {
            BattleEquipmentEffectService.MarkPlayerDamagedThisTurn(target.RuntimeData);

            if (countDirectMonsterHit)
                BattleErosionRuntimeService.CountDirectMonsterHit();
        }

        if (target.RuntimeData.CurrentHP < hpBefore) target.RuntimeData.RelicLostHP = true;
        BattlePlayerIncapacitationService.Resolve(target.RuntimeData, hpBefore);
        BattleEffectInfoFeed.Report(target, "피해", hpDamage + shieldDamage);
        BattleDamageTextPopupUI.ShowDamageWithArmorLoss(target.transform, hpDamage, shieldDamage);

        OnPlayerDamaged?.Invoke(target);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
        {
            if (target.RuntimeData.IsDead)
                animator.PlayDead();
            else if (hpDamage > 0)
                animator.PlayHit();
            else if (shieldDamage > 0)
                animator.PlayGuard();
            else
                animator.PlayHit();
        }

        OnPlayerHudRefreshRequested?.Invoke(target);
    }

    public static int DamageMonster(MonsterUnit target, int damage, bool showDamagePopup = true)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return 0;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        if (damage > 0 && TryBlockDamageWithBarrier(target))
            return 0;

        int hpBefore = target.RuntimeData.CurrentHP;

        int shieldDamage = target.RuntimeData.AbsorbShieldDamage(damage);
        damage -= shieldDamage;

        if (damage > 0)
            target.RuntimeData.TakeDamage(damage);

        BossPhaseTransition.TryQueueIfDefeated(target);

        int hpDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        BattleEffectInfoFeed.Report(target, "피해", hpDamage + shieldDamage);
        BattleDamageTextPopupUI.ShowDamageWithArmorLoss(target.transform, hpDamage, shieldDamage, showDamagePopup);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
        {
            if (target.RuntimeData.IsDead)
            {
                // 아라벨라 1페이즈는 사망 대신 현재 행동 종료 후 2페이즈로 전환합니다.
                if (!BossPhaseTransition.IsPhaseOneBoss(target.RuntimeData.MonsterId))
                    animator.PlayDead();
            }
            else if (hpDamage > 0)
                animator.PlayHit();
            else if (shieldDamage > 0)
                animator.PlayGuard();
            else
                animator.PlayHit();
        }

        target.ShowTemporaryHUDForEffect();
        return shieldDamage + hpDamage;
    }

    public static void PierceDamagePlayer(BattleCharacter target, int damage, bool countDirectMonsterHit = false)
    {
        damage = Mathf.Max(0, damage);

        if (TryDistributeBondDamage(target, damage, out List<BondDamageShare> shares))
        {
            for (int i = 0; i < shares.Count; i++)
            {
                BondDamageShare share = shares[i];
                if (share.Damage <= 0)
                    continue;

                PierceDamagePlayerInternal(
                    share.Target,
                    share.Damage,
                    countDirectMonsterHit && share.Target == target);
            }
            return;
        }

        PierceDamagePlayerInternal(target, damage, countDirectMonsterHit);
    }

    private static void PierceDamagePlayerInternal(BattleCharacter target, int damage, bool countDirectMonsterHit)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);
        damage = BattleEquipmentEffectService.ReduceAllRelicDamage(target.RuntimeData, damage);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        if (damage > 0 && TryBlockDamageWithBarrier(target))
            return;

        int hpBefore = target.RuntimeData.CurrentHP;

        target.RuntimeData.CurrentHP =
            Mathf.Max(0, target.RuntimeData.CurrentHP - damage);

        int shownDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        BattleRunStatisticsRecorder.RecordDamageTaken(
            target.RuntimeData.CharacterId,
            shownDamage,
            hpBefore > 0 && target.RuntimeData.CurrentHP <= 0);

        if (shownDamage > 0)
        {
            BattleEquipmentEffectService.MarkPlayerDamagedThisTurn(target.RuntimeData);

            if (countDirectMonsterHit)
                BattleErosionRuntimeService.CountDirectMonsterHit();
        }

        if (target.RuntimeData.CurrentHP < hpBefore) target.RuntimeData.RelicLostHP = true;
        BattlePlayerIncapacitationService.Resolve(target.RuntimeData, hpBefore);
        BattleEffectInfoFeed.Report(target, "피해", shownDamage);
        BattleDamageTextPopupUI.Show(target.transform, shownDamage);

        OnPlayerDamaged?.Invoke(target);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
        {
            if (target.RuntimeData.IsDead)
                animator.PlayDead();
            else
                animator.PlayHit();
        }

        OnPlayerHudRefreshRequested?.Invoke(target);
    }

    public static int PierceDamageMonster(MonsterUnit target, int damage)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return 0;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        if (damage > 0 && TryBlockDamageWithBarrier(target))
            return 0;

        int hpBefore = target.RuntimeData.CurrentHP;

        target.RuntimeData.TakeDamage(damage);
        BossPhaseTransition.TryQueueIfDefeated(target);

        int shownDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        BattleEffectInfoFeed.Report(target, "피해", shownDamage);
        BattleDamageTextPopupUI.Show(target.transform, shownDamage);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
        {
            if (target.RuntimeData.IsDead)
            {
                // 아라벨라 1페이즈는 사망 대신 현재 행동 종료 후 2페이즈로 전환합니다.
                if (!BossPhaseTransition.IsPhaseOneBoss(target.RuntimeData.MonsterId))
                    animator.PlayDead();
            }
            else
                animator.PlayHit();
        }

        target.ShowTemporaryHUDForEffect();
        return shownDamage;
    }

    private static bool TryBlockDamageWithBarrier(BattleCharacter target)
    {
        if (target == null || target.RuntimeData == null)
            return false;

        if (!TryConsumeStatusStack(target.RuntimeData.StatusEffects, BarrierEffectId))
            return false;

        BattleEffectInfoFeed.Report(target, "피해", 0);
        BattleDamageTextPopupUI.ShowStatusChange(target.transform, BarrierEffectId, -1);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
            animator.PlayGuard();

        OnPlayerHudRefreshRequested?.Invoke(target);

        return true;
    }

    private static bool TryBlockDamageWithBarrier(MonsterUnit target)
    {
        if (target == null || target.RuntimeData == null)
            return false;

        if (!TryConsumeStatusStack(target.RuntimeData.StatusEffects, BarrierEffectId))
            return false;

        BattleEffectInfoFeed.Report(target, "피해", 0);
        BattleDamageTextPopupUI.ShowStatusChange(target.transform, BarrierEffectId, -1);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null)
            animator.PlayGuard();

        target.ShowTemporaryHUDForEffect();
        return true;
    }

    private static bool TryConsumeStatusStack(
        List<StatusEffectRuntimeData> statuses,
        string effectId)
    {
        if (statuses == null || string.IsNullOrWhiteSpace(effectId))
            return false;

        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            StatusEffectRuntimeData status = statuses[i];

            if (status == null || status.EffectId != effectId)
                continue;

            if (status.Stack > 1)
            {
                status.Stack--;
                status.TurnCount = Mathf.Max(status.TurnCount, 1);
            }
            else
            {
                statuses.RemoveAt(i);
            }

            return true;
        }

        return false;
    }

    public static void PoisonDamagePlayer(BattleCharacter target, int damage)
    {
        StatusDamagePlayerInternal(target, damage, true);
    }

    public static void StatusDamagePlayer(BattleCharacter target, int damage)
    {
        StatusDamagePlayerInternal(target, damage, false);
    }

    private static void StatusDamagePlayerInternal(BattleCharacter target, int damage, bool isPoison)
    {
        damage = Mathf.Max(0, damage);

        if (TryDistributeBondDamage(target, damage, out List<BondDamageShare> shares))
        {
            for (int i = 0; i < shares.Count; i++)
            {
                BondDamageShare share = shares[i];
                if (share.Damage <= 0)
                    continue;

                StatusDamagePlayerSingle(share.Target, share.Damage, isPoison);
            }
            return;
        }

        StatusDamagePlayerSingle(target, damage, isPoison);
    }

    private static void StatusDamagePlayerSingle(BattleCharacter target, int damage, bool isPoison)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);
        damage = BattleEquipmentEffectService.ReduceAllRelicDamage(target.RuntimeData, damage);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        int hpBefore = target.RuntimeData.CurrentHP;

        target.RuntimeData.CurrentHP =
            Mathf.Max(0, target.RuntimeData.CurrentHP - damage);

        int shownDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        BattleRunStatisticsRecorder.RecordDamageTaken(
            target.RuntimeData.CharacterId,
            shownDamage,
            hpBefore > 0 && target.RuntimeData.CurrentHP <= 0);

        if (shownDamage > 0)
            BattleEquipmentEffectService.MarkPlayerDamagedThisTurn(target.RuntimeData);

        if (target.RuntimeData.CurrentHP < hpBefore) target.RuntimeData.RelicLostHP = true;
        BattlePlayerIncapacitationService.Resolve(target.RuntimeData, hpBefore);
        if (isPoison)
        {
            BattleEffectInfoFeed.ReportPeriodic(target, "E_Poison", shownDamage);
            BattleDamageTextPopupUI.ShowPoisonDamage(target.transform, shownDamage);
        }
        else
            BattleDamageTextPopupUI.Show(target.transform, shownDamage);

        OnPlayerDamaged?.Invoke(target);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null && target.RuntimeData.IsDead)
            animator.PlayDead();

        OnPlayerHudRefreshRequested?.Invoke(target);
    }

    public static void PoisonDamageMonster(MonsterUnit target, int damage)
    {
        StatusDamageMonsterInternal(target, damage, true);
    }

    public static void StatusDamageMonster(MonsterUnit target, int damage, bool showDamagePopup = true)
    {
        StatusDamageMonsterInternal(target, damage, false, showDamagePopup);
    }

    private static void StatusDamageMonsterInternal(MonsterUnit target, int damage, bool isPoison,
        bool showDamagePopup = true)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        damage = ConfiguredDamageRules.ApplyIncoming(damage, target.RuntimeData.StatusEffects);

        if (damage > 0)
            BattleDamageTextPopupUI.PrepareTargetHud(target.transform);

        int hpBefore = target.RuntimeData.CurrentHP;

        target.RuntimeData.TakeDamage(damage);
        BossPhaseTransition.TryQueueIfDefeated(target);

        int shownDamage = Mathf.Max(0, hpBefore - target.RuntimeData.CurrentHP);
        if (isPoison)
        {
            BattleEffectInfoFeed.ReportPeriodic(target, "E_Poison", shownDamage);
            BattleDamageTextPopupUI.ShowPoisonDamage(target.transform, shownDamage);
        }
        else
            BattleDamageTextPopupUI.Show(target.transform, shownDamage, showDamagePopup);

        BattleUnitAnimator animator = target.GetComponent<BattleUnitAnimator>();

        if (animator != null && target.RuntimeData.IsDead &&
            !BossPhaseTransition.IsPhaseOneBoss(target.RuntimeData.MonsterId))
            animator.PlayDead();

        target.ShowTemporaryHUDForEffect();
    }

    private readonly struct BondDamageShare
    {
        public BattleCharacter Target { get; }
        public int Damage { get; }

        public BondDamageShare(BattleCharacter target, int damage)
        {
            Target = target;
            Damage = Mathf.Max(0, damage);
        }
    }

    private static bool TryDistributeBondDamage(
        BattleCharacter originalTarget,
        int damage,
        out List<BondDamageShare> shares)
    {
        shares = null;

        if (originalTarget == null ||
            originalTarget.RuntimeData == null ||
            originalTarget.RuntimeData.IsDead ||
            damage <= 0 ||
            !HasStatus(originalTarget.RuntimeData.StatusEffects, BondEffectId))
        {
            return false;
        }

        List<BattleCharacter> linked = new() { originalTarget };
        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < characters.Length; i++)
        {
            BattleCharacter character = characters[i];
            if (character == null ||
                character == originalTarget ||
                character.RuntimeData == null ||
                character.RuntimeData.IsDead ||
                !HasStatus(character.RuntimeData.StatusEffects, BondEffectId))
            {
                continue;
            }

            linked.Add(character);
        }

        if (linked.Count <= 1)
            return false;

        // 원래 피격자는 항상 첫 번째. 나머지는 캐릭터 ID 순으로 고정해 재현 가능한 분배를 만듭니다.
        linked.Sort(1, linked.Count - 1, Comparer<BattleCharacter>.Create((a, b) =>
            string.Compare(
                a?.RuntimeData?.CharacterId,
                b?.RuntimeData?.CharacterId,
                System.StringComparison.Ordinal)));

        int baseShare = damage / linked.Count;
        int remainder = damage % linked.Count;
        shares = new List<BondDamageShare>(linked.Count);

        for (int i = 0; i < linked.Count; i++)
        {
            // 나머지는 원래 피격자부터 1씩 배분합니다.
            int assigned = baseShare + (i < remainder ? 1 : 0);
            shares.Add(new BondDamageShare(linked[i], assigned));
        }

        return true;
    }

    private static bool HasStatus(List<StatusEffectRuntimeData> statuses, string effectId)
    {
        if (statuses == null || string.IsNullOrWhiteSpace(effectId))
            return false;

        for (int i = 0; i < statuses.Count; i++)
        {
            StatusEffectRuntimeData status = statuses[i];
            if (status != null && status.Stack > 0 && status.EffectId == effectId)
                return true;
        }

        return false;
    }

    public static void HealPlayer(BattleCharacter target, int value, CharacterRuntimeData sourceOwner = null, bool memory = false)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        value = Mathf.Max(0, value);

        if (BattleEquipmentEffectService.ShouldBlockPlayerHealing(target.RuntimeData))
            return;

        int baseHealingValue = value;
        value = BattleEquipmentEffectService.ModifyRelicHealing(sourceOwner, target.RuntimeData, value, memory);
        int overhealArmor = BattleEquipmentEffectService.GetOverhealArmorAmount(
            target.RuntimeData,
            value);

        if (overhealArmor > 0)
        {
            AddShieldToPlayer(target, overhealArmor);
            return;
        }

        int hpBefore = target.RuntimeData.CurrentHP;

        int maxHP = target.RuntimeData.MaxHP;

        if (maxHP <= 0)
        {
            target.RuntimeData.CurrentHP = RuneEffectRules.SaturatingAdd(target.RuntimeData.CurrentHP, value);
            int healedValue = Mathf.Max(0, target.RuntimeData.CurrentHP - hpBefore);
            BattleEquipmentEffectService.HandleRelicHealing(sourceOwner, target.RuntimeData, hpBefore, baseHealingValue, memory);

            if (healedValue > 0)
            {
                PlayHealVfx(ResolveUnitAnimator(target));
                BattleDamageTextPopupUI.ShowHealthRecovery(target.transform, healedValue);
                BattleEffectInfoFeed.ShowHealthRecovery(healedValue, target);
            }

            OnPlayerHudRefreshRequested?.Invoke(target);

            return;
        }

        target.RuntimeData.CurrentHP =
            Mathf.Min(maxHP, RuneEffectRules.SaturatingAdd(target.RuntimeData.CurrentHP, value));

        int healedAmount = Mathf.Max(0, target.RuntimeData.CurrentHP - hpBefore);
        BattleEquipmentEffectService.HandleRelicHealing(sourceOwner, target.RuntimeData, hpBefore, baseHealingValue, memory);
        if (healedAmount > 0)
        {
            PlayHealVfx(ResolveUnitAnimator(target));
            BattleDamageTextPopupUI.ShowHealthRecovery(target.transform, healedAmount);
            BattleEffectInfoFeed.ShowHealthRecovery(healedAmount, target);
        }

        OnPlayerHudRefreshRequested?.Invoke(target);
    }

    public static void HealMonster(MonsterUnit target, int value)
    {
        if (target == null || target.RuntimeData == null)
            return;

        value = Mathf.Max(0, value);
        int hpBefore = target.RuntimeData.CurrentHP;

        target.RuntimeData.Heal(value);

        int healedValue = Mathf.Max(0, target.RuntimeData.CurrentHP - hpBefore);
        if (healedValue > 0)
        {
            PlayHealVfx(ResolveUnitAnimator(target));
            BattleDamageTextPopupUI.ShowHealthRecovery(target.transform, healedValue);
            BattleEffectInfoFeed.ShowHealthRecovery(healedValue, target);
        }

        target.ShowTemporaryHUDForEffect();
    }

    public static void AddShieldToPlayer(BattleCharacter target, int value)
    {
        if (target == null || target.RuntimeData == null || target.RuntimeData.IsDead)
            return;

        int shieldValue = BattleEquipmentEffectService.ModifyArmorGainForPlayer(
            target.RuntimeData,
            Mathf.Max(0, value));

        if (shieldValue <= 0)
            return;

        shieldValue = Relic.Gameplay.Battle.BattleGainRules.AddShield(target.RuntimeData, shieldValue);
        BattleEffectInfoFeed.Report(target, "E_Armor", shieldValue);
        BattleDamageTextPopupUI.ShowArmorGain(target.transform, shieldValue);
        PlayStatusVfx(ResolveUnitAnimator(target), "E_Armor");
        OnPlayerHudRefreshRequested?.Invoke(target);
    }

    public static void AddShieldToMonster(MonsterUnit target, int value)
    {
        if (target == null || target.RuntimeData == null)
            return;

        int shieldValue = Mathf.Max(0, value);

        if (shieldValue <= 0)
            return;

        target.RuntimeData.AddTemporaryShield(shieldValue);
        BattleEffectInfoFeed.Report(target, "E_Armor", shieldValue);
        BattleDamageTextPopupUI.ShowArmorGain(target.transform, shieldValue);
        PlayStatusVfx(ResolveUnitAnimator(target), "E_Armor");
        target.ShowTemporaryHUDForEffect();
    }
}

