using UnityEngine;

public sealed class ValueUpOnHitEffect : BattleEffectBase
{
    public override string EffectId => "E_ValueUpOnHit";
    protected override void Apply(BattleEffectContext context)
    {
        if (context?.PlayerCaster?.RuntimeData == null || context.ExecutionResult == null || DataManager.Instance == null) return;
        int amount = NewSkillEffectRules.ResolveValueUpOnHit(
            context.ExecutionResult.SuccessfulHitCount,
            context.Value);
        DataManager.Instance.SkillRuntimeStore.AddBattleValueBonus(
            context.PlayerCaster.RuntimeData.CharacterId,
            context.PlayerSkillData?.SkillId,
            amount);
    }
}
