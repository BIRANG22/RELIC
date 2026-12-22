using UnityEngine;

public sealed class RestoreManaPerHitTargetEffect : BattleEffectBase
{
    public override string EffectId => "E_RestoreManaPerHitTarget";
    protected override void Apply(BattleEffectContext context)
    {
        if (context?.PlayerCaster?.RuntimeData == null || context.ExecutionResult == null) return;
        int amount = NewSkillEffectRules.ResolveManaRestore(RuneEffectRules.SaturatingAdd(context.ExecutionResult.DistinctHitTargetCount, context.ExecutionResult.SuccessfulHitCount), context.Value);
        int previousMana = context.PlayerCaster.RuntimeData.CurrentCost;
        context.PlayerCaster.RuntimeData.CurrentCost = Mathf.Min(
            context.PlayerCaster.RuntimeData.MaxCost,
            RuneEffectRules.SaturatingAdd(previousMana, amount));
        BattleDamageTextPopupUI.ShowCostRecovery(context.PlayerCaster.transform,
            context.PlayerCaster.RuntimeData.CurrentCost - previousMana);
    }
}
