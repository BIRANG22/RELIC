public abstract class BattleEffectBase
{
    public abstract string EffectId { get; }
    public virtual bool IsPartyShared => false;
    public virtual bool AcceptsDeadTarget => false;

    public virtual bool CanApply(BattleEffectContext context)
    {
        return context != null && context.PlayerCaster?.RuntimeData?.IsDead != true &&
            context.MonsterCaster?.RuntimeData?.IsDead != true && (AcceptsDeadTarget ||
            (context.PlayerTarget?.RuntimeData?.IsDead != true && context.MonsterTarget?.RuntimeData?.IsDead != true));
    }

    public void Execute(BattleEffectContext context)
    {
        if (!CanApply(context))
            return;

        if (BattleEquipmentEffectService.ShouldBlockSelfBuff(context))
            return;

        int originalValue = context.Value;
        int vulnerableBefore = BattleEquipmentEffectService.RelicStatusStack(context.MonsterTarget?.RuntimeData?.StatusEffects, "E_Vulnerable");
        int monsterHpBeforeRelics = context.MonsterTarget?.RuntimeData?.CurrentHP ?? 0;
        bool wasApplying = context.IsApplyingEffect;
        context.IsApplyingEffect = true;
        try
        {
            context.Value = BattleEquipmentEffectService.ModifyContextualPlayerEffectValue(context);
            context.Value = BattleEquipmentEffectService.ModifyRelicVulnerableApplication(context, context.Value);

            var affectedMonster = context.PlayerCaster != null ? context.MonsterTarget?.RuntimeData : null;
            int hpBefore = affectedMonster != null ? affectedMonster.CurrentHP : 0;
            int shieldBefore = affectedMonster != null ? affectedMonster.CurrentShield : 0;
            int statusBefore = CountStatusStacks(affectedMonster);

            Apply(context);
            BattleEquipmentEffectService.RecordRelicVulnerableApplication(context, vulnerableBefore);
            if (monsterHpBeforeRelics > 0 && context.MonsterTarget?.RuntimeData?.IsDead == true)
                BattleEffectUtility.HandleRelicKill(context.PlayerCaster?.RuntimeData, context.MonsterTarget, false, context.PlayerCommand);

            if (context.PlayerCaster?.RuntimeData != null && affectedMonster != null &&
                (affectedMonster.CurrentHP < hpBefore || affectedMonster.CurrentShield < shieldBefore))
                context.PlayerCaster.RuntimeData.RelicDealtDamage = true;

            if (affectedMonster != null && !affectedMonster.IsDead &&
                (affectedMonster.CurrentHP != hpBefore ||
                 affectedMonster.CurrentShield != shieldBefore ||
                 CountStatusStacks(affectedMonster) != statusBefore))
            {
                affectedMonster.PendingPlayerEffectEscape = true;
            }


            if (context.PlayerSkillData != null &&
                context.PlayerSkillData.SkillType == Relic.Gameplay.Data.SkillType.Buff)
            {
                BattleCharacter buffTarget = context.PlayerTarget != null
                    ? context.PlayerTarget
                    : context.PlayerCaster;

                if (buffTarget != null)
                {
                    BattleEquipmentEffectService.HandlePlayerBuffApplied(context, buffTarget);
                    BattleRunStatisticsRecorder.RecordBuffApplied(
                        context.PlayerCaster?.RuntimeData?.CharacterId,
                        BattleEffectUtility.GetRepeatedValue(context));
                }
            }

        }
        finally
        {
            context.Value = originalValue;
            context.IsApplyingEffect = wasApplying;
        }
    }

    private static int CountStatusStacks(Relic.Gameplay.Data.MonsterRuntimeData monster)
    {
        if (monster?.StatusEffects == null)
            return 0;

        int total = monster.StatusEffects.Count;
        foreach (var status in monster.StatusEffects)
        {
            if (status != null)
                total = RuneEffectRules.SaturatingAdd(total, status.Stack);
        }
        return total;
    }

    protected abstract void Apply(BattleEffectContext context);
}
