using UnityEngine;

public sealed class MissSelfDamageEffect : BattleEffectBase
{
    public override string EffectId => "E_MissSelfDamage";
    protected override void Apply(BattleEffectContext context)
    {
        if (context?.PlayerCaster == null || (context.ExecutionResult?.SuccessfulHitCount ?? 0) > 0) return;
        BattleEffectUtility.DamagePlayer(context.PlayerCaster, Mathf.Max(0, context.Value));
    }
}
