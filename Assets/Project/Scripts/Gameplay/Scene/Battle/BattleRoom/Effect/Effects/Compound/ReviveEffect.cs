using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class ReviveEffect : BattleEffectBase
{
    public override string EffectId => "E_Revive";
    public override bool AcceptsDeadTarget => true;
    public override bool CanApply(BattleEffectContext context) =>
        context?.PlayerTarget?.RuntimeData?.IsDead == true && BattleEffectUtility.GetRepeatedValue(context) > 0;
    protected override void Apply(BattleEffectContext context)
    {
        var unit = context.PlayerTarget;
        var runtime = unit.RuntimeData;
        if (runtime.MaxHP <= 0) return;
        runtime.CurrentHP = Mathf.Clamp(Mathf.CeilToInt(runtime.MaxHP * (BattleEffectUtility.GetRepeatedValue(context) / 100f)), 1, runtime.MaxHP);
        unit.GetComponent<BattleUnitAnimator>()?.PlayRevived();
        BattleEffectUtility.OnPlayerHudRefreshRequested?.Invoke(unit);
    }
}
